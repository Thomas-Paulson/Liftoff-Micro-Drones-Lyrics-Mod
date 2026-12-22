using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.117.0: publish-readiness checks. One check per low-risk fix: quick start,
    /// clean release file list, installer/uninstaller behaviour, current docs,
    /// labels and save-failure feedback. No game or network is needed.
    /// </summary>
    internal static class PublishCheck
    {
        public static void Run()
        {
            Program.Section("publish readiness (1.117.0)");

            // 1. README is a short player page: quick start, controls and doc links.
            var readme = Read("README.md");
            var readmeBytes = File.ReadAllBytes("README.md");
            var quickStart = readme.IndexOf("## Quick start", StringComparison.Ordinal);
            var controlsAt = readme.IndexOf("## Controls", StringComparison.Ordinal);
            var docsAt = readme.IndexOf("## Docs", StringComparison.Ordinal);
            Program.Check(!(readmeBytes.Length >= 3 && readmeBytes[0] == 0xEF && readmeBytes[1] == 0xBB && readmeBytes[2] == 0xBF) &&
                          readme.Length < 2000 &&
                          quickStart >= 0 && controlsAt > quickStart && docsAt > controlsAt &&
                          Has(readme, "# Liftoff Lyrics 1.161.16",
                              "Lyrics as 3D neon signs in the world around you, in time with the song",
                              "Liftoff: Micro Drones", "BepInEx 5.4",
                              "LiftoffLyrics-1.161.16.zip", "INSTALL.bat",
                              "Start the game", "LiftoffLyricsControl.exe",
                              "docs/CONTROLS.md", "docs/TROUBLESHOOTING.md",
                              "docs/TESTING.md", "CHANGELOG.md") &&
                          !readme.Contains("SteamVR") && !readme.Contains("Quest 3") &&
                          !readme.Contains("Round 29") && !readme.Contains("Full offline suite prints"),
                "README is a short player page with the quick start, controls, doc links and no VR mention, changelog or round history");

            // 2. Release manifest: exact 29 entries, all exist, no dev/test junk.
            var manifestPath = "RELEASE-FILES.txt";
            var entries = File.Exists(manifestPath)
                ? File.ReadAllLines(manifestPath).Select(l => l.Trim()).Where(l => l.Length > 0).ToList()
                : new List<string>();
            var banned = new[]
            {
                "unity-shader", "TEST-SHEET.md", "READY_TO_TEST.md", "REPORT.md", "USAGE.md",
                "docs/TESTING.md", "audit-1to1.md", "hooks.md", "look-parity.md",
                "placement-parity.md", "safety.md", "INTRO-SYNC-DESIGN.md", "INSTALL_1.116.0.md",
                "INSTALL_1.117.0.md", "INSTALL_1.118.0.md", "INSTALL_1.119.0.md", "INSTALL_1.120.0.md",
                "INSTALL_1.121.0.md", "INSTALL_1.122.0.md", "INSTALL_1.123.0.md", "INSTALL_1.124.0.md", "INSTALL_1.125.0.md",
                "INSTALL_1.126.0.md", "INSTALL_1.127.0.md", "INSTALL_1.128.0.md", "INSTALL_1.129.0.md",
                "INSTALL_1.130.0.md", "INSTALL_1.131.0.md", "INSTALL_1.132.0.md", "INSTALL_1.133.0.md", "INSTALL_1.134.0.md", "INSTALL_1.135.0.md", "INSTALL_1.136.0.md", "INSTALL_1.137.0.md", "INSTALL_1.138.0.md", "INSTALL_1.139.0.md", "INSTALL_1.140.0.md", "INSTALL_1.141.0.md", "INSTALL_1.148.0.md", "INSTALL_1.153.0.md", "INSTALL_1.154.0.md", "INSTALL_1.155.0.md",                 "INSTALL_1.156.0.md", "INSTALL_1.156.1.md", "INSTALL_1.156.2.md", "INSTALL_1.156.3.md", "INSTALL_1.156.4.md", "INSTALL_1.156.5.md", "INSTALL_1.156.6.md", "INSTALL_1.156.44.md", "INSTALL_1.161.0.md", "INSTALL_1.161.1.md"
            };
            var payload = new[]
            {
                "BepInEx/plugins/LiftoffLyrics/ArchivoBlack-Regular.ttf",
                "BepInEx/plugins/LiftoffLyrics/LiftoffLyrics.dll",
                "BepInEx/plugins/LiftoffLyrics/LiftoffLyricsControl.exe",
                "BepInEx/plugins/LiftoffLyrics/MediaWatcher.ps1",
                "BepInEx/plugins/LiftoffLyrics/NeonGlyphs.txt",
                "BepInEx/plugins/LiftoffLyrics/SourceCheck.exe",
                "BepInEx/plugins/LiftoffLyrics/lyrics/example.lrc"
            };
            Program.Check(entries.Count == 29 && entries.Distinct(StringComparer.Ordinal).Count() == 29 &&
                          entries.All(e => e.StartsWith("BepInEx/", StringComparison.Ordinal)
                              ? payload.Contains(e)
                              : e == "SourceCheck.exe" || File.Exists(e.Replace('/', Path.DirectorySeparatorChar))) &&
                          payload.All(p => entries.Contains(p)) &&
                          !entries.Any(e => banned.Any(b => e.EndsWith(b, StringComparison.Ordinal))) &&
                          entries.Contains("INSTALL_1.161.16.md") && entries.Contains("RELEASE-FILES.txt") == false &&
                          !entries.Contains("docs/INTRO-SYNC-DESIGN.md") && entries.Contains("QUICKSTART.md") &&
                          entries.Contains("BepInEx/plugins/LiftoffLyrics/lyrics/example.lrc"),
                "RELEASE-FILES.txt lists 29 existing player-only entries with no dev, test or stale files");

            // 2a. Release rule: only one INSTALL_*.md at the repo top; older notes live in docs/install-history.
            var rootInstalls = Directory.GetFiles(".", "INSTALL_*.md", SearchOption.TopDirectoryOnly)
                .Select(p => Path.GetFileName(p)).OrderBy(n => n, StringComparer.Ordinal).ToList();
            var historyDir = Path.Combine("docs", "install-history");
            var historyFiles = Directory.Exists(historyDir)
                ? Directory.GetFiles(historyDir, "INSTALL_*.md").Select(p => Path.GetFileName(p)).ToList()
                : new List<string>();
            Program.Check(rootInstalls.Count == 1 && rootInstalls[0] == "INSTALL_1.161.16.md" &&
                          !File.Exists("INSTALL_1.161.0.md") &&
                          File.Exists(Path.Combine(historyDir, "INSTALL_1.161.3.md")) &&
                          File.Exists(Path.Combine(historyDir, "INSTALL_1.161.2.md")) &&
                          File.Exists(Path.Combine(historyDir, "INSTALL_1.161.1.md")) &&
                          File.Exists(Path.Combine(historyDir, "INSTALL_1.161.0.md")) &&
                          File.Exists(Path.Combine(historyDir, "INSTALL_1.156.45.md")) &&
                          historyFiles.Count >= 141 && !historyFiles.Contains("INSTALL_1.161.16.md") &&
                          Has(Read(Path.Combine(historyDir, "INSTALL_1.161.2.md")),
                              "# Liftoff Lyrics 1.161.2 - install and quick try", "## What changed in 1.161.2") &&
                          Has(Read(Path.Combine(historyDir, "INSTALL_1.161.1.md")),
                              "# Liftoff Lyrics 1.161.1 - install and quick try", "## What changed in 1.161.1"),
                "release rule: the repo top holds only the current INSTALL_1.161.16.md, older install notes are in docs/install-history, and more than one INSTALL_*.md at the repo top fails this check");

            var historyReadme = Read("docs", "install-history", "README.md");
            var history44 = Read("docs", "install-history", "INSTALL_1.156.44.md");
            var history51 = Read("docs", "install-history", "INSTALL_1.51.0.md");
            var historyNewestAt = historyReadme.IndexOf("INSTALL_1.156.44.md", StringComparison.Ordinal);
            var historyOldestAt = historyReadme.IndexOf("INSTALL_1.51.0.md", StringComparison.Ordinal);
            Program.Check(Has(historyReadme, "past install notes, newest first", "INSTALL_1.161.16.md", "INSTALL_1.161.3.md", "INSTALL_1.161.2.md", "INSTALL_1.161.1.md", "INSTALL_1.161.0.md", "INSTALL_1.156.45.md", "INSTALL_1.156.44.md") &&
                          historyNewestAt >= 0 && historyOldestAt > historyNewestAt &&
                          Has(history44, "# Liftoff Lyrics 1.156.44 - install and quick try", "## What changed in 1.156.44") &&
                          history51.Contains("Liftoff Lyrics 1.51.0"),
                "docs/install-history/README.md says these are past install notes, newest first, points to the current INSTALL_1.161.16.md, and the moved notes keep their names and content");

            // 2b. The release zip matches the manifest exactly and has no dev note.
            // The zip is built on Windows only; when it is not present here the check skips.
            var zipPath = Path.Combine("dist", "LiftoffLyrics-1.161.16.zip");
            if (!File.Exists(zipPath))
            {
                Program.Skip("dist/LiftoffLyrics-1.161.16.zip is not present in this workspace; " +
                             "zip manifest check skipped");
            }
            else
            {
                bool zipOk;
                using (var archive = ZipFile.OpenRead(zipPath))
                {
                    var names = archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name))
                        .Select(e => e.FullName.Replace('\\', '/')).OrderBy(n => n, StringComparer.Ordinal).ToList();
                    var expected = entries.OrderBy(n => n, StringComparer.Ordinal).ToList();
                    zipOk = names.SequenceEqual(expected, StringComparer.Ordinal) &&
                            !names.Any(n => n.EndsWith("INTRO-SYNC-DESIGN.md", StringComparison.Ordinal));
                }

                Program.Check(zipOk,
                    "dist/LiftoffLyrics-1.161.16.zip exists, matches RELEASE-FILES.txt and ships no design note");
            }

            // 3. Installer copies only current root docs and ends with the player next step.
            var installer = Read("Install.ps1");
            Program.Check(installer.Contains("$rootDocs = @(\"START-HERE.txt\", \"README.md\", \"SETTINGS.md\", \"QUICKSTART.md\")") &&
                          !installer.Contains("READY_TO_TEST.md") && !installer.Contains("TEST-SHEET.md") &&
                          !installer.Contains("REPORT.md") && !installer.Contains("USAGE.md") &&
                          installer.Contains("$existingLyrics.Count -eq 0 -and $existingMusic.Count -eq 0") &&
                          installer.Contains(".lrc\", \".srt\", \".vtt\", \".txt\"") &&
                          installer.Contains("Next: start Liftoff Micro Drones and play a song. Double-click LiftoffLyricsControl.exe") &&
                          Read("INSTALL.bat").Contains("Then double-click Verify.bat to check every file passed.") &&
                          !installer.Contains("Press F7, then quit"),
                "the installer copies only current root docs and ends with the player next step");

            // 4. UNINSTALL.bat reports failure and exits 1; manual copy guidance is clear.
            var uninstallBat = Read("UNINSTALL.bat");
            var uninstall = Read("Uninstall.ps1");
            Program.Check(uninstallBat.Contains("if errorlevel 1") &&
                          uninstallBat.Contains("Uninstall failed or PowerShell was blocked") &&
                          uninstallBat.Contains("exit /b 1") &&
                          uninstall.Contains("No Liftoff Lyrics backup folder was found in BepInEx.") &&
                          uninstall.Contains("If you copied the plugin folder by hand, delete this folder:") &&
                          uninstall.Contains("Keep Music, lyrics, LyricOffsets.txt and Songs.txt if you still want them."),
                "UNINSTALL.bat fails loudly and Uninstall.ps1 explains how to remove a manual copy by hand");

            // 5. Current docs agree on the config path, LED-only style, keys and versions.
            var controls = Read("docs", "CONTROLS.md");
            var troubleshooting = Read("docs", "TROUBLESHOOTING.md");
            var extra = Read("docs", "EXTRA-BEGINNING-SYNC.md");
            var quick = Read("QUICKSTART.md");
            var settings = Read("SETTINGS.md");
            var startHere = Read("START-HERE.txt");
            var installTxt = Read("INSTALL.txt");
            var installDoc = Read("INSTALL_1.161.16.md");
            var currentDocs = readme + controls + troubleshooting + extra + quick + settings + startHere + installTxt + installDoc;
            Program.Check(!currentDocs.Contains("BepInEx\\config\\LiftoffLyrics.cfg") &&
                          !currentDocs.Contains("BepInEx/config/LiftoffLyrics.cfg") &&
                          Has(controls, "The current release is 1.161.16.",
                              "Round 29 bug hunt 16 fixes (1.141.0)", "Round29Check", "4356 checks, 0 failed.",
                              "LiftoffLyrics-1.141.0.zip",
                              "Round 28 bug hunt 15 fixes (1.140.0)", "Round28Check", "4352 checks, 0 failed.",
                              "LiftoffLyrics-1.140.0.zip",
                              "Round 27 bug hunt 14 fixes (1.139.0)", "Round27Check", "4349 checks, 0 failed.",
                              "LiftoffLyrics-1.139.0.zip",
                              "Round 26 bug hunt 13 fixes (1.138.0)", "Round26Check", "4342 checks, 0 failed.",
                              "LiftoffLyrics-1.138.0.zip",
                              "Round 25 bug hunt 12 fixes (1.137.0)", "Round25Check", "4336 checks, 0 failed.",
                              "LiftoffLyrics-1.137.0.zip",
                              "Round 24 bug hunt 11 fixes (1.136.0)", "Round24Check", "4330 checks, 0 failed.",
                              "LiftoffLyrics-1.136.0.zip",
                              "Round 23 bug hunt 10 fixes (1.135.0)", "Round23Check", "4324 checks, 0 failed.",
                              "LiftoffLyrics-1.135.0.zip",
                              "Round 22 bug hunt 9 fixes (1.134.0)", "LiftoffLyrics-1.134.0.zip",
                              "Round 21 bug hunt 8 fixes (1.133.0)", "LiftoffLyrics-1.133.0.zip",
                              "Round 20 bug hunt 7 fixes (1.132.0)", "LiftoffLyrics-1.132.0.zip",
                              "Round 19 bug hunt 6 fixes (1.131.0)", "LiftoffLyrics-1.131.0.zip",
                              "Round 18 bug hunt 5 fixes (1.130.0)", "LiftoffLyrics-1.130.0.zip",
                              "Round 17 release-candidate consolidation (1.129.0)", "LiftoffLyrics-1.129.0.zip",
                              "Round 16 bug hunt 4 fixes (1.128.0)", "LiftoffLyrics-1.128.0.zip",
                              "Round 15 wording pass (1.127.0)", "LiftoffLyrics-1.127.0.zip",
                              "Round 14 upgrade path pass (1.126.0)", "LiftoffLyrics-1.126.0.zip",
                              "Round 13 bug-hunt fixes (1.125.0)", "LiftoffLyrics-1.125.0.zip",
                              "com.freebuff.liftofflyrics.cfg", "This song starts now: move the whole song so line one starts now.",
                              "Forget the timing for this recording", "Save offset for this recording",
                              "Round 12 end-to-end check (1.124.0)", "LiftoffLyrics-1.124.0.zip",
                              "Round 11 rules audit (1.123.0)", "LiftoffLyrics-1.123.0.zip",
                              "Round 10 rules conformance (1.122.0)", "LiftoffLyrics-1.122.0.zip",
                              "Round 9 bug hunt 2 (1.121.0)", "LiftoffLyrics-1.121.0.zip",
                              "Round 8 player files (1.120.0)", "LiftoffLyrics-1.120.0.zip",
                              "Round 7 hardening (1.119.0)", "LiftoffLyrics-1.119.0.zip",
                              "Bug hunt fixes (1.118.0)", "LiftoffLyrics-1.118.0.zip",
                              "Publish readiness and small fixes (1.117.0)", "LiftoffLyrics-1.117.0.zip") &&
                          Has(troubleshooting, "com.freebuff.liftofflyrics.cfg", "artist|title|length",
                              "Save offset for this recording", "forget the timing for this recording",
                              "offset must be between -600.0 and 600.0 s",
                              "clear the old value, then press `F3` at the first sung line (or nudge) to set it again",
                              "With `Remember timing per song` on, the mod saves the offset for this audio length",
                              "with it off, it applies live only and is not saved",
                              "this audio length") &&
                          !troubleshooting.Contains("That saves the offset for this audio length") &&
                          Has(extra, "com.freebuff.liftofflyrics.cfg", "saved for this recording",
                              "With `Remember timing per song` on, the mod saves the offset for this audio length",
                              "With it off, it applies live only and is not saved.",
                              "aligned, but could not save the offset") &&
                          !extra.Contains("saves an offset for that recording") &&
                          !extra.Contains("aligned, but could not save the song offset") &&
                          Has(quick, "com.freebuff.liftofflyrics.cfg", "LED by default", "for this audio length",
                              "F3", "Numpad 9", "Numpad +", "Remember timing per song",
                              "applies live only and is not saved") &&
                          Has(controls, "With `Remember timing per song` on, it saves the offset for this audio length",
                              "with it off, it applies live only and is not saved") &&
                          Has(settings, "Word style (Neon, Channel, LED, Block or Metal)", "Control window", "Align first line to now",
                              "Forget the timing for this recording",
                              "With Remember timing per song on, it saves the offset for this audio length; with it off, it applies live only and is not saved.") &&
                          !settings.Contains("save the offset for this recording") &&
                          !settings.Contains("Neon, Channel, LED, Block, Off") &&
                          !settings.Contains("docs/audit-1to1.md") &&
                          !settings.Contains("docs/look-parity.md") &&
                          !settings.Contains("docs/SMOOTH-SPAWN.md") &&
                          !controls.Contains("INTRO-SYNC-DESIGN.md") &&
                          !settings.Contains("| `F2` | No default action") &&
                          !settings.Contains("| `F3` | No default action") &&
                          Has(startHere, "1.161.16", "F3", "UNINSTALL.bat") &&
                          Has(installTxt, "1.161.16", "example.lrc", "INSTALL_1.161.16.md", "UNINSTALL.bat") &&
                          Has(Read("docs", "source-routes.md"), "SourceCheck 1.161.16") &&
                          Has(Read("docs", "lyrics-lookup.md"), "[ll-lookup:4]"),
                "current player docs use the real config path, LED-only keys, recording wording and current versions");

            // 6. App, F2, status and log labels say recording; error wording is shorter.
            var mainForm = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var mouseWindow = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var messages = Read("src", "LiftoffLyrics.Core", "UserMessages.cs");
            var settingsSource = Read("src", "LiftoffLyrics", "Settings.cs");
            Program.Check(mainForm.Contains("Save offset for this recording") &&
                          !mainForm.Contains("Save offset for this song") &&
                          mouseWindow.Contains("Save offset for this recording") &&
                          !mouseWindow.Contains("Save offset for this song") &&
                          runtime.Contains("Aligned first line to now; saved for this recording.") &&
                          runtime.Contains("\"Saved for this recording.\"") &&
                          !runtime.Contains("\"Saved for this song.\"") &&
                          mouseWindow.Contains("Saved timing is kept for ") &&
                          mouseWindow.Contains("this recording in LyricOffsets.txt") &&
                          messages.Contains("SaveOffsetFailed = \"could not save the offset\"") &&
                          messages.Contains("AlignNotSaved = \"aligned, but could not save the offset\"") &&
                          !messages.Contains("song offset") &&
                          settingsSource.Contains("With Remember timing per song on, the tap shift is saved for this song; with it off, it applies live only and is not saved.") &&
                          settingsSource.Contains("With Remember timing per song on, the mod saves the offset for this audio length so line one starts now; with it off, it applies live only and is not saved.") &&
                          !settingsSource.Contains("saved for that song") &&
                          !settingsSource.Contains("saves an offset for this song") &&
                          Has(installDoc, "Save offset for this recording", "could not save the offset"),
                "app, F2, status, log and error labels say recording and the shorter offset error wording");

            // 7. Nudge and reset show a save error instead of a false 0.0 s hint.
            var nudgeAt = runtime.IndexOf("private void Nudge(double seconds, double now)", StringComparison.Ordinal);
            var forgetAt = runtime.IndexOf("private void ForgetNudge(double now)", StringComparison.Ordinal);
            var startNowAt = runtime.IndexOf("private bool StartNow(double now)", StringComparison.Ordinal);
            var nudgeBlock = nudgeAt >= 0 && forgetAt > nudgeAt ? runtime.Substring(nudgeAt, forgetAt - nudgeAt) : string.Empty;
            var forgetBlock = forgetAt >= 0 && startNowAt > forgetAt ? runtime.Substring(forgetAt, startNowAt - forgetAt) : string.Empty;
            Program.Check(nudgeBlock.Contains("_nudges != null && !_nudges.LastSaveOk") &&
                          nudgeBlock.Contains("ShowErrorNow(UserMessages.SaveOffsetFailed)") &&
                          forgetBlock.Contains("_nudges != null && !_nudges.LastSaveOk") &&
                          forgetBlock.Contains("ShowErrorNow(UserMessages.SaveOffsetFailed)") &&
                          runtime.Contains("_conductor.ForgetNudge();"),
                "nudge and reset show a save error when LyricOffsets.txt cannot be written");

            // 8. Version and zip text in every current doc.
            var changelog = Read("CHANGELOG.md");
            var testing = Read("docs", "TESTING.md");
            var changelog153 = changelog.IndexOf("## 1.153.0", StringComparison.Ordinal);
            var changelog154 = changelog.IndexOf("## 1.154.0", StringComparison.Ordinal);
            var changelog155 = changelog.IndexOf("## 1.155.0", StringComparison.Ordinal);
            var changelog156 = changelog.IndexOf("## 1.156.1 -", StringComparison.Ordinal);
            var changelog157 = changelog.IndexOf("## 1.156.2 -", StringComparison.Ordinal);
            var changelogLatest = changelog.IndexOf("## 1.156.45", StringComparison.Ordinal);
            var changelogNew = changelog.IndexOf("## 1.156.25", StringComparison.Ordinal);
            var changelog24 = changelog.IndexOf("## 1.156.24", StringComparison.Ordinal);
            var changelogPrev = changelog.IndexOf("## 1.156.17", StringComparison.Ordinal);
            var changelog158 = changelog.IndexOf("## 1.156.6", StringComparison.Ordinal);
            var changelog161 = changelog.IndexOf("## 1.156.5", StringComparison.Ordinal);
            var changelog160 = changelog.IndexOf("## 1.156.4 -", StringComparison.Ordinal);
            var changelog159 = changelog.IndexOf("## 1.156.3 -", StringComparison.Ordinal);
            var changelog148 = changelog.IndexOf("## 1.148.0", StringComparison.Ordinal);
            var changelog141 = changelog.IndexOf("## 1.141.0", StringComparison.Ordinal);
            var changelog140 = changelog.IndexOf("## 1.140.0", StringComparison.Ordinal);
            var changelog139 = changelog.IndexOf("## 1.139.0", StringComparison.Ordinal);
            var changelog138 = changelog.IndexOf("## 1.138.0", StringComparison.Ordinal);
            var changelog137 = changelog.IndexOf("## 1.137.0", StringComparison.Ordinal);
            var changelog136 = changelog.IndexOf("## 1.136.0", StringComparison.Ordinal);
            var changelog135 = changelog.IndexOf("## 1.135.0", StringComparison.Ordinal);
            var changelog134 = changelog.IndexOf("## 1.134.0", StringComparison.Ordinal);
            var changelog133 = changelog.IndexOf("## 1.133.0", StringComparison.Ordinal);
            var changelog132 = changelog.IndexOf("## 1.132.0", StringComparison.Ordinal);
            var changelog131 = changelog.IndexOf("## 1.131.0", StringComparison.Ordinal);
            var changelog130 = changelog.IndexOf("## 1.130.0", StringComparison.Ordinal);
            var changelog129 = changelog.IndexOf("## 1.129.0", StringComparison.Ordinal);
            var changelog128 = changelog.IndexOf("## 1.128.0", StringComparison.Ordinal);
            var changelog127 = changelog.IndexOf("## 1.127.0", StringComparison.Ordinal);
            var changelog126 = changelog.IndexOf("## 1.126.0", StringComparison.Ordinal);
            var changelog125 = changelog.IndexOf("## 1.125.0", StringComparison.Ordinal);
            var changelog124 = changelog.IndexOf("## 1.124.0", StringComparison.Ordinal);
            var changelog123 = changelog.IndexOf("## 1.123.0", StringComparison.Ordinal);
            var changelog122 = changelog.IndexOf("## 1.122.0", StringComparison.Ordinal);
            var changelog121 = changelog.IndexOf("## 1.121.0", StringComparison.Ordinal);
            var changelog120 = changelog.IndexOf("## 1.120.0", StringComparison.Ordinal);
            var changelog119 = changelog.IndexOf("## 1.119.0", StringComparison.Ordinal);
            var changelog118 = changelog.IndexOf("## 1.118.0", StringComparison.Ordinal);
            var changelog117 = changelog.IndexOf("## 1.117.0", StringComparison.Ordinal);
            var changelog116 = changelog.IndexOf("## 1.116.0", StringComparison.Ordinal);
            Program.Check(                          changelogLatest >= 0 && changelogNew > changelogLatest && changelogNew >= 0 && changelog24 > changelogNew && changelogPrev > changelogNew && changelog161 >= 0 && changelogNew < changelog158 && changelog160 >= 0 && changelog159 >= 0 && changelog161 > changelog158 && changelog160 > changelog161 && changelog159 > changelog160 && changelog157 > changelog159 && changelog156 > changelog157 && changelog155 > changelog156 && changelog154 > changelog155 && changelog153 > changelog154 && changelog148 > changelog153 && changelog141 > changelog148 && changelog140 > changelog141 && changelog139 > changelog140 && changelog138 > changelog139 && changelog137 > changelog138 && changelog136 > changelog137 && changelog135 > changelog136 && changelog134 > changelog135 && changelog133 > changelog134 && changelog132 > changelog133 && changelog131 > changelog132 && changelog130 > changelog131 && changelog129 > changelog130 && changelog128 > changelog129 && changelog127 > changelog128 && changelog126 > changelog127 && changelog125 > changelog126 && changelog124 > changelog125 && changelog123 > changelog124 && changelog122 > changelog123 && changelog121 > changelog122 && changelog120 > changelog121 &&
                          changelog119 > changelog120 &&
                          changelog118 > changelog119 && changelog117 > changelog118 && changelog116 > changelog117 &&
                          Has(changelog, "## 1.156.45 - 2026-12-20",
                              "Install notes tidy", "docs/install-history/README.md",
                              "Release rule", "more than one `INSTALL_*.md` sits at the repo top",
                              "Release tag", "v1.156.45",
                              "5187 checks, 0 failed.",
                              "29 entries", "INSTALL_1.156.45.md", "INSTALL_1.156.44.md") &&
                          Has(changelog, "## 1.156.42 - 2026-12-20",
                              "unpacks the real 29-entry release zip into an empty folder",
                              "1200 frames at 60 fps", "10 report writes", "40 control status builds",
                              "three times in a row with the final zip present",
                              "docs/TUESDAY-CHECK.md", "5152 checks, 0 failed.",
                              "29 entries", "INSTALL_1.156.42.md", "INSTALL_1.156.41.md") &&
                          Has(changelog, "## 1.156.41 - 2026-12-20",
                              "3 h 15 min headless", "98 songs and 97 song changes",
                              "file writer thread and the log writer thread stayed alive",
                              "65 command paths were kept after 65 commands; after the fix 0 remain",
                              "46 to 66", "5145 checks, 0 failed.",
                              "29 entries", "INSTALL_1.156.41.md", "INSTALL_1.156.40.md") &&
                          Has(changelog, "## 1.156.40 - 2026-12-20",
                              "control protocol 2 rejects an older or unknown protocol", "VERSION MISMATCH",
                              "old `MediaWatcher.ps1` is not started", "Old `SourceCheck.exe`", "5112 checks, 0 failed.",
                              "29 entries", "INSTALL_1.156.40.md", "INSTALL_1.156.39.md") &&
                          Has(changelog, "## 1.156.38 - 2026-12-20",
                              "reserves its final mesh buffers once",
                              "same 5% song cap",
                              "HTML entity decoding",
                              "one-letter part",
                              "truncated `.emph.json`",
                              "5067 checks, 0 failed.", "29 entries", "INSTALL_1.156.38.md", "INSTALL_1.156.37.md") &&
                          Has(changelog, "## 1.156.36 - 2026-12-20",
                              "Bug-fix round for the emphasis system",
                              "accent", "size_swell",
                              "emph.json", "Make AI marks",
                              "5058 checks, 0 failed.", "29 entries", "INSTALL_1.156.36.md", "INSTALL_1.156.35.md") &&
                          Has(changelog, "## 1.156.33 - 2026-12-20",
                              "Flat-screen gameplay pass",
                              "Near air fallback",
                              "wrapped continuation row",
                              "on-screen line height preference",
                              "companion app style list",
                              "Diagnostic log",
                              "legacy no-effect key",
                              "On-screen lyrics at start",
                              "FlatGameplayPassCheck",
                              "4997 checks, 0 failed.", "29 entries", "INSTALL_1.156.33.md", "INSTALL_1.156.32.md") &&
                          Has(changelog, "## 1.156.25 - 2026-12-20",
                              "First-run pass",
                              "empty Music and lyrics",
                              "no lyric file",
                              "closest file names",
                              "once only",
                              "first-run line",
                              "no old key",
                              "next song pick",
                              "keeps the Music and lyrics folders",
                              "FirstRunPassCheck",
                              "4928 checks, 0 failed.", "29 entries", "INSTALL_1.156.25.md", "INSTALL_1.156.24.md") &&
                          Has(changelog, "## 1.156.24 - 2026-12-20",
                              "Other styles look pass",
                              "thin bright channel letter",
                              "dot-lit sign",
                              "brushed face and environment reflection",
                              "Off stays the old no-sign look",
                              "Channel and LED stay bright in a dark level",
                              "1.25x material boost on the same mesh with no size jump",
                              "OtherStylesLookPassCheck",
                              "5334", "3158", "654", "1760", "900", "310", "3924", "2188", "5244", "3068",
                              "4920 checks, 0 failed.", "29 entries", "INSTALL_1.156.24.md", "INSTALL_1.156.23.md") &&
                          Has(changelog, "## 1.156.23 - 2026-12-20",
                              "Neon look pass",
                              "thick round tube with a real glass wall",
                              "baked bright highlight line",
                              "soft glow band",
                              "unlit sides stay darker in a dark level",
                              "current word is brighter and fuller",
                              "Close, Mid and Far keep the same tube radius, gloss and soft glow",
                              "palette, accent and recent-word colour hit gas, outer glass, gloss and glow",
                              "glow keeps its hue",
                              "NeonLookPassCheck",
                              "2240", "1792", "1344",
                              "4912 checks, 0 failed.", "29 entries", "INSTALL_1.156.23.md", "INSTALL_1.156.22.md") &&
                          Has(changelog, "## 1.156.22 - 2026-12-20",
                              "Word timing pass",
                              "spreads its words across the line by syllable weight",
                              "first word on the line time and not later",
                              "F1 tap and F3 align first line to now shift the whole song with word spacing kept",
                              "Playback rates 0.5x, 1.25x and 2x keep the words on the real music",
                              "no word fires twice and none is skipped",
                              "song clock never goes backwards inside a cue",
                              "Pause and resume keeps the showing word",
                              "2-word line does not lag and a 20-word line does not rush",
                              "Split long lines behave as one line",
                              "WordTimingPassCheck",
                              "4903 checks, 0 failed.", "29 entries", "INSTALL_1.156.22.md", "INSTALL_1.156.21.md") &&
                          Has(changelog, "## 1.156.21 - 2026-12-20",
                              "Hard text layout pass",
                              "narrow I, l, i and 1 stay narrow",
                              "never right to left and never mid-word",
                              "real gap of at least 1.10 times the cap height",
                              "stands upright with no roll or tilt",
                              "turns only by yaw to stay readable",
                              "Floor text shows only when the player looks down",
                              "Fallback near-placement words stay within the configured placement distance",
                              "Ghost is off in a fresh config",
                              "20-letter word, a line of 12 words",
                              "current word is placed before the queue advances",
                              "HardLayoutPassCheck",
                              "4890 checks, 0 failed.", "29 entries", "INSTALL_1.156.21.md", "INSTALL_1.156.20.md") &&
                          Has(changelog, "## 1.156.20 - 2026-12-20",
                              "Long session pass",
                              "counts flat from 5 minutes to 2 hours",
                              "SessionRecoveryPassCheck",
                              "4859 checks, 0 failed.", "29 entries", "INSTALL_1.156.20.md", "INSTALL_1.156.19.md") &&
                          Has(changelog, "## 1.156.19 - 2026-12-20",
                              "Every mod setting has one saved config key and loads back the same after a restart",
                              "A setting changed in the game shows in F2 and the control app",
                              "Config saves keep only real settings",
                              "starts the mod on defaults, keeps the bad file as a `.bad` copy and logs it",
                              "read-only or locked config keeps changes in memory",
                              "Reset all settings to defaults` works from F2 Debug and the app",
                              "Two app copies or the game and the app writing at once",
                              "song removed from the folder is dropped quietly",
                              "SettingsPersistencePassCheck",
                              "4842 checks, 0 failed.", "29 entries", "INSTALL_1.156.19.md", "INSTALL_1.156.18.md") &&
                          Has(changelog, "## 1.156.18 - 2026-12-20",
                              "F10 now writes a full support report in `logs\\report.txt`",
                              "BepInEx version, game version, VR or flat, song, lyric file name, style, playback rate, offset, placed word count, frame rate average and the last 200 log lines",
                              "scrubs the Windows user name, full folder paths, Steam id, IP address and headset serial",
                              "about 64 KB at most; the oldest log lines drop first",
                              "locked, read-only or blocked report writes a short error to the log",
                              "capped at 256 KB and rolls to one old file",
                              "turns itself off after 120 seconds",
                              "earlier false Numpad Enter report step stays gone",
                              "player window shows no stack trace",
                              "LogReportPassCheck",
                              "4830 checks, 0 failed.", "29 entries", "INSTALL_1.156.18.md", "INSTALL_1.156.17.md") &&
                          Has(changelog, "## 1.156.17 - 2026-12-20",
                              "pooled sign now clears its old emphasis on hide and first show",
                              "style switch now keeps the palette position as well as the set song colour",
                              "style change retires every wall piece and gate",
                              "Offline style-switch checks cover every sign style on narrow letters",
                              "50 style switches on one phrase keep 10 materials and 5 cached word meshes",
                              "4805 checks, 0 failed.", "29 entries", "INSTALL_1.156.17.md", "INSTALL_1.156.16.md") &&
                          Has(changelog, "## 1.156.16 - 2026-12-20",
                              "missing music file, lyric folder, music folder or lyric file now names",
                              "Bad lyric text now loads what it can and logs what it skipped",
                              "SRT files now skip and log empty cue blocks and malformed cue times",
                              "10-minute song and a 400-character line load without a slow hang",
                              "song that stops or ends mid-line now trims later words on the shifted clock",
                              "Offline loading-pass checks cover missing and unreadable files",
                              "4794 checks, 0 failed.", "INSTALL_1.156.16.md", "INSTALL_1.156.15.md") &&
                          Has(changelog, "## 1.156.15 - 2026-12-20",
                              "Normal placement now uses the same near comfort guard as Tricks placement",
                              "one fixed world point at 2.0 m depth from the head camera axes",
                              "camera pre-cull callback after the headset pose",
                              "dock fly-in stays in front of the face for the whole slide",
                              "cached full-phrase length instead of building a substring",
                              "2 draw calls in LED and 8 in Neon at Close, Mid and Far LOD",
                              "4775 checks, 0 failed.", "INSTALL_1.156.15.md", "INSTALL_1.156.14.md") &&
                          Has(changelog, "## 1.156.13 - 2026-12-20",
                              "shrunk long word at the start of the HUD line now anchors the wrapped rows by its real height",
                              "HUD trim now checks the song clock and never fades out the docked phrase",
                              "too far away or too small on screen now docks to the HUD instead of shrinking to a dot",
                              "Docked text now keeps the same palette colour, accent colour, recent-word colour and emphasis swell rules",
                              "4-6 word cue hidden as one piece",
                              "4759 checks, 0 failed.", "INSTALL_1.156.13.md", "INSTALL_1.156.12.md") &&
                          Has(changelog, "## 1.156.12 - 2026-12-20",
                              "narrow layout, wrapped text, stacked buttons, a short Close button",
                              "buttons for word style, the accent colour, tap the beat, the song list, timing memory",
                              "Bad number box input in the companion app is refused with a clear short message",
                              "Offline control UI checks cover the narrow layout, the new controls, number input and command names",
                              "4754 checks, 0 failed.", "INSTALL_1.156.12.md", "INSTALL_1.156.11.md") &&
                          Has(changelog, "## 1.156.11 - 2026-12-20",
                              "chorus phrase now checks for a wall or floor between you and the phrase",
                              "far-wall rescue after the first word of a line now keeps the line origin and anchor",
                              "Every cue, including phrase pages and single words, now fixes the line origin",
                              "Offline placement-limit checks use fake rooms",
                              "4743 checks, 0 failed.", "INSTALL_1.156.11.md", "INSTALL_1.156.10.md") &&
                          Has(changelog, "## 1.156.10 - 2026-12-20",
                              "A second copy of a `Songs.txt` entry now keeps fields that only the first line had",
                              "A later zero line in `LyricOffsets.txt` now removes an earlier copy",
                              "When `Songs.txt` or `LyricOffsets.txt` is past 400 entries and a save fails",
                              "A busy or locked data file is now refused",
                              "read-only old config is kept whole",
                              "cache file could not be written no longer says it was saved",
                              "## 1.156.9 - 2026-12-20",
                              "first-run report now refreshes at most once a second",
                              "guarded frame steps and the control bridge now pass cached delegates",
                              "prediction song key are cached",
                              "HUD dock path computes its camera pose once per frame",
                              "Each live word is projected once per frame",
                              "Curved-letter placement reuses one list",
                              "4740 checks, 0 failed.", "29 entries", "INSTALL_1.156.10.md", "INSTALL_1.156.7.md") &&
                          Has(changelog, "## 1.156.7 - 2026-12-20",
                              "package DLL and control app report the same version",
                              "packager now refuses to build a zip when the built plugin, control app or SourceCheck version",
                              "read-only target folder or a locked target file is now caught",
                              "A running control app now stops install and uninstall",
                              "permission message instead of a raw .NET error",
                              "second UNINSTALL.bat run now says Liftoff Lyrics is not installed",
                              "4691 checks, 0 failed.", "29 entries", "INSTALL_1.156.7.md", "INSTALL_1.156.6.md") &&
                          Has(changelog, "## 1.156.6 - 2026-12-20",
                              "Changing the word style from the F2 control window now keeps the song's saved colour",
                              "Both halves of a split word now share one palette colour",
                              "A split word now keeps its Accent emphasis mark",
                              "Word replacement no longer picks one half of a split word",
                              "gate row count of 4",
                              "4685 checks, 0 failed.", "29 entries", "INSTALL_1.156.6.md", "INSTALL_1.156.5.md") &&
                          Has(changelog, "## 1.156.5 - 2026-12-19",
                              "blank or bad `status.txt` value for plate, shadow, HUD docking, occlusion docking or look quality",
                              "placement overlay switch is now saved in config",
                              "old-timing notice memory through a temp file",
                              "keys with mixed case or odd spacing now match the same song",
                              "Clearing a song offset now removes its old song key and every recording-length key",
                              "Logs and report events no longer contain lyric line or word text",
                              "Install and uninstall replace each file through a temp file and an atomic rename",
                              "4680 checks, 0 failed.", "29 entries", "INSTALL_1.156.5.md", "INSTALL_1.156.4.md") &&
                          Has(changelog, "## 1.156.4 - 2026-12-19",
                              "Cross-line old word replacement now allows a word exactly four places old",
                              "keeps the floor kind instead of curved", "drops the most-recent colour at once",
                              "media stop at the track end finishes the last line",
                              "Lines with the same timestamp keep the lyric file order",
                              "Tap targets include the first lines cue",
                              "4670 checks, 0 failed.", "29 entries", "INSTALL_1.156.4.md", "INSTALL_1.156.3.md") &&
                          Has(changelog, "## 1.156.3 - 2026-12-19",
                              "bad optional colour value", "no real lyric words", "custom shader gradient colours",
                              "stopped `MediaWatcher.ps1` process", "backup folders by numeric timestamp and suffix",
                              "4664 checks, 0 failed.", "29 entries", "INSTALL_1.156.3.md", "INSTALL_1.156.2.md") &&
                          Has(changelog, "## 1.156.2 - 2026-12-19",
                              "Turning emphasis colour back on", "Repeated hooks and repeated lines are Accent only",
                              "StrongHookScale",
                              "4650 checks, 0 failed.", "29 entries", "INSTALL_1.156.2.md", "INSTALL_1.156.1.md") &&
                          Has(changelog, "## 1.156.1 - 2026-12-19",
                              "lrc.red timeout", "word-check mark", "version matching now works both ways",
                              "Strong word", "newest word colour",
                              "4647 checks, 0 failed.", "29 entries", "INSTALL_1.156.1.md", "INSTALL_1.156.0.md") &&
                          Has(changelog, "## 1.156.0 - 2026-12-19",
                              "Neon glow strength now applies once", "Glow no longer dims with distance",
                              "Emphasis words", "ffd23a", "fff1d0", "lrc.red",
                              "4639 checks, 0 failed.", "29 entries", "INSTALL_1.156.0.md", "INSTALL_1.156.0.md") &&
                          Has(changelog, "## 1.155.0 - 2026-12-19",
                              "Neon glow strength now applies once", "Glow no longer dims with distance",
                              "Font neon signs no longer create the extra glow copy objects", "spread over four frames",
                              "4573 checks, 0 failed.", "29 entries", "INSTALL_1.155.0.md", "INSTALL_1.154.0.md") &&
                          Has(changelog, "## 1.154.0 - 2026-12-19",
                              "Floor signs stay upright and steady", "steeply down", "90 degrees",
                              "overlap guard fades out over 0.12 s", "frame clock", "popping off",
                              "Tricks soak now models the same overlap fade",
                              "4572 checks, 0 failed.", "29 entries", "INSTALL_1.154.0.md", "INSTALL_1.153.0.md") &&
                          Has(changelog, "## 1.153.0 - 2026-12-19",
                              "Tricks words clear cleanly on pause", "F6", "song ends", "new song clears",
                              "Tricks signs leave the live sign list", "spare word pool trims back",
                              "player clearance", "same frame", "0.5 m gap", "your eyes", "0.50 m", "just outside the wall or floor",
                              "Normal mode keeps its own fallback", "saved style and colour",
                              "Upgrade path from 1.141.0", "NaN or infinity", "Word style (LED only)", "under 20 m",
                              "Line-timed", "groups of three", "separate spots and times", "readable hold", "Word-timed songs keep their old timing",
                              "Tricks air words fit their per-letter panel", "Tricks worst-case update and placement hot paths reuse buffers", "max-live-words soak checks 24 live words",
                              "4566 checks, 0 failed.", "29 entries",
                              "## 1.148.0 - 2026-12-19", "Tricks words fade cleanly", "collision turns off when a word hides", "Floor words show only when you look down", "Tricks mode hides the HUD", "can replace an older word", "groups words in threes", "15 degrees", "share one tag", "## 1.141.0 - 2026-12-18", "4356 checks, 0 failed.",
                              "## 1.140.0 - 2026-12-18", "4352 checks, 0 failed.", "## 1.139.0 - 2026-12-18", "4349 checks, 0 failed.", "## 1.138.0 - 2026-12-18", "4342 checks, 0 failed.", "## 1.137.0 - 2026-12-18", "## 1.136.0 - 2026-12-18", "## 1.135.0 - 2026-12-18", "4336 checks, 0 failed.", "offset must be between -600.0 and 600.0 s", "4330 checks, 0 failed.", "## 1.134.0 - 2026-12-18", "## 1.133.0 - 2026-12-18", "## 1.132.0 - 2026-12-18", "## 1.131.0 - 2026-12-18",
                              "John A. Smith", "Thomas's Work Laptop", "Live at Wembley", "4324 checks, 0 failed.",
                              "Thomas & Work", "Beyoncé • Live", "4320 checks, 0 failed.",
                              "Renamed Edge profiles", "(1) Song", "4315 checks, 0 failed.", "## 1.130.0 - 2026-12-18", "## 1.129.0 - 2026-12-18", "## 1.118.0 - 2026-12-18",
                              "16 more pages", "Incognito", "(1999) Song", "paused regular YouTube tab", "old-timing notice",
                              "format 2", "Hello Goodbye", "comma-decimal",
                              "more than 35%", "3, then 3, then 1",
                              "Saved offsets from 1.122.0 and earlier",
                              "29 entries", "Release check") &&
                          Has(installDoc, "# Liftoff Lyrics 1.161.16 - install and quick try",
                              "LiftoffLyrics-1.161.16.zip",
                              "What changed in 1.161.16",
                              "What changed in 1.161.1",
                              "What changed in 1.156.45",
                              "Install notes tidy", "Release rule", "docs/install-history/README.md", "PublishCheck",
                              "RoundOneOneFiveSix44Check", "RoundOneOneFiveSix43Check", "RoundOneOneFiveSix42Check", "docs/TUESDAY-CHECK.md",
                              "5187 checks, 0 failed.",
                              "INSTALL_1.156.45.md",
                              "HitchPassCheck",
                              "empty Music and lyrics",
                              "no lyric file",
                              "closest file names",
                              "once only",
                              "first-run line",
                              "no old key",
                              "next song pick",
                              "keeps the Music and lyrics folders",
                              "FirstRunPassCheck",
                              "4928 checks, 0 failed.", "INSTALL_1.156.25.md", "INSTALL_1.156.24.md",
                              "RepoHygienePassCheck", "5096 checks, 0 failed.", "INSTALL_1.156.41.md",
                              "5067 checks, 0 failed.", "INSTALL_1.156.38.md") &&
                          Has(installDoc, "## What changed in 1.156.24",
                              "thin bright channel letter",
                              "dot-lit sign",
                              "brushed face and environment reflection",
                              "Off stays the plain old look",
                              "Channel and LED stay bright in a dark level",
                              "1.25x material boost on the same mesh with no size jump",
                              "OtherStylesLookPassCheck",
                              "5334", "3158", "654", "1760", "900", "310", "3924", "2188", "5244", "3068",
                              "4920 checks, 0 failed.", "INSTALL_1.156.24.md", "INSTALL_1.156.23.md") &&
                          Has(installDoc, "## What changed in 1.156.23",
                              "thick round tube with a real glass wall and gas core",
                              "baked bright highlight line along its length and a dark side",
                              "soft band around the tube that starts at zero alpha",
                              "unlit sides stay darker in a dark level",
                              "current word is 1.15x brighter",
                              "Close, Mid and Far keep the same tube radius, gloss and soft glow",
                              "palette, accent and recent-word colour reach gas, outer glass, gloss and glow",
                              "glow keeps its hue at peak 0.90",
                              "NeonLookPassCheck",
                              "2240", "1792", "1344",
                              "4912 checks, 0 failed.", "INSTALL_1.156.23.md", "INSTALL_1.156.22.md") &&
                          Has(installDoc, "## What changed in 1.156.22",
                              "spreads its words across the line by syllable weight",
                              "first word lands on the line time, not later",
                              "F1 tap and F3 align first line to now shift the whole song with word spacing kept",
                              "Playback at 0.5x, 1.25x and 2x keeps words on the real music",
                              "song clock never goes backwards inside a cue",
                              "Pause and resume holds the showing word",
                              "2-word line does not lag and a 20-word line does not rush",
                              "split long-line pages keep word order",
                              "WordTimingPassCheck",
                              "0.5x 0.078 s, 1.25x 0.028 s, 2x 0.122 s",
                              "4903 checks, 0 failed.", "INSTALL_1.156.22.md", "INSTALL_1.156.21.md") &&
                          Has(installDoc, "## What changed in 1.156.21", "Each letter keeps its own box with no stretching") &&
                          Has(installDoc, "## What changed in 1.156.20",
                              "2-hour play run with 20 songs",
                              "SessionRecoveryPassCheck", "4859 checks, 0 failed.") &&
                          Has(installDoc, "## What changed in 1.156.18",
                              "F10 writes `logs\\report.txt` with the mod version, BepInEx version, game version",
                              "removes the Windows user name, full folder paths, Steam id, IP address and headset serial",
                              "stays about 64 KB at most",
                              "capped at 256 KB and rolls to one old copy",
                              "turns itself off after 120 seconds",
                              "earlier false Numpad Enter report step stays gone",
                              "LogReportPassCheck",
                              "4830 checks, 0 failed.", "INSTALL_1.156.18.md", "INSTALL_1.156.17.md") &&
                          Has(installDoc, "## What changed in 1.156.17",
                              "pooled sign clears its old emphasis on hide and first show",
                              "style switch keeps the palette position, the set song colour, the accent colour and the recent-word colour",
                              "style change retires every wall piece and gate",
                              "Offline style-switch checks cover every sign style on narrow letters",
                              "50 style switches on one phrase keep 10 materials and 5 cached word meshes",
                              "4805 checks, 0 failed.", "INSTALL_1.156.17.md", "INSTALL_1.156.16.md") &&
                          Has(installDoc, "## What changed in 1.156.16",
                              "missing music file, lyric folder, music folder or lyric file now names",
                              "Bad lyric text now loads what it can and logs what it skipped",
                              "10-minute song and a 400-character line load without a slow hang",
                              "song that stops or ends mid-line now trims later words on the shifted clock",
                              "4794 checks, 0 failed.", "INSTALL_1.156.15.md",
                              "clean install now makes the Music and lyrics folders only when they are missing",
                              "BepInEx 5.4.23.3",
                              "Install and uninstall now name the file or folder in read-only and locked-file errors",
                              "Uninstall now checks every file and folder it will restore or remove before it starts",
                              "control app window title now shows the version",
                              "shrunk long word at the start of the HUD line now anchors the wrapped rows by its real height",
                              "HUD trim now checks the song clock and never fades out",
                              "too far away or too small on screen now docks to the HUD",
                              "Docked text now keeps the same palette colour, accent colour, recent-word colour and emphasis swell rules",
                              "narrow layout, wrapped text, stacked buttons, a short Close button",
                              "buttons for word style, the accent colour, tap the beat, the song list, timing memory",
                              "Bad number box input in the companion app is refused with a clear short message",
                              "Offline control UI checks cover the narrow layout, the new controls, number input and command names",
                              "4794 checks, 0 failed.", "INSTALL_1.156.11.md", "INSTALL_1.156.10.md",
                              "chorus phrase now checks for a wall or floor between you and the phrase",
                              "Offline placement-limit checks use fake rooms",
                              "Round 29 bug hunt 16 fixes (1.141.0)", "Round29Check", "4356 checks, 0 failed.",
                              "Round 28 bug hunt 15 fixes (1.140.0)",
                              "Round28Check", "4352 checks, 0 failed.",
                              "Round 27 bug hunt 14 fixes (1.139.0)",
                              "Round27Check", "4349 checks, 0 failed.",
                              "Round 26 bug hunt 13 fixes (1.138.0)",
                              "Round26Check", "4342 checks, 0 failed.",
                              "Round 25 bug hunt 12 fixes (1.137.0)",
                              "Round25Check", "4336 checks, 0 failed.",
                              "Round 24 bug hunt 11 fixes (1.136.0)",
                              "Round24Check", "4330 checks, 0 failed.",
                              "Round 23 bug hunt 10 fixes (1.135.0)",
                              "Round23Check", "4324 checks, 0 failed.",
                              "Round 22 bug hunt 9 fixes (1.134.0)",
                              "Round22Check", "4320 checks, 0 failed.",
                              "Round 21 bug hunt 8 fixes (1.133.0)",
                              "Round21Check", "4315 checks, 0 failed.",
                              "Round 20 bug hunt 7 fixes (1.132.0)",
                              "Round20Check", "4312 checks, 0 failed.",
                              "Round 19 bug hunt 6 fixes (1.131.0)",
                              "Round19Check", "4309 checks, 0 failed.",
                              "Round 18 bug hunt 5 fixes (1.130.0)",
                              "Round18Check", "4305 checks, 0 failed.",
                              "Round 17 release-candidate consolidation (1.129.0)",
                              "Round17Check", "4295 checks, 0 failed.",
                              "Round 16 bug hunt 4 fixes (1.128.0)",
                              "Round16Check", "4292 checks, 0 failed.",
                              "Round 15 wording pass (1.127.0)",
                              "Round15Check", "4280 checks, 0 failed.",
                              "Round 14 upgrade path pass (1.126.0)",
                              "Round14Check", "4279 checks, 0 failed.",
                              "Round 13 bug-hunt fixes (1.125.0)",
                              "Round13Check", "4275 checks, 0 failed.",
                              "Round 12 end-to-end check (1.124.0)",
                              "Round12Check", "4265 checks, 0 failed.",
                              "Round 11 rules audit (1.123.0)",
                              "Round11Check", "4260 checks, 0 failed.",
                              "Round 10 rules conformance (1.122.0)",
                              "Round10Check", "4248 checks, 0 failed.",
                              "Round 9 bug hunt 2 (1.121.0)", "Round9Check", "4239 checks, 0 failed.",
                              "Round 8 player files (1.120.0)", "Round8Check", "4232 checks, 0 failed.",
                              "Round 7 hardening (1.119.0)", "Round7Check", "4222 checks, 0 failed.",
                              "Bug hunt fixes (1.118.0)", "4211 checks, 0 failed.",
                              "Publish readiness and small fixes (1.117.0)", "30 entries",
                              "4196 checks, 0 failed.", "Windows check", "RELEASE-FILES.txt") &&
                          Has(testing, "# Liftoff Lyrics 1.161.16 - Windows test sheet",
                              "Expected offline result for 1.161.16", "6091 checks, 0 failed.", "4356 checks, 0 failed.",
                              "## Release check (1.161.16)", "1d. Fresh install and handoff", "1e. Messy music library", "1f. Companion app and bridge", "1g. Docs layout rule", "RoundOneOneFiveSix42Check", "RoundOneOneFiveSix43Check", "RoundOneOneFiveSix44Check",
                              "## First test after the blind cloud rounds",
                              "## 50. Round 29 bug hunt 16 fixes (1.141.0)", "Round29Check",
                              "## 49. Round 28 bug hunt 15 fixes (1.140.0)", "Round28Check",
                              "## 48. Round 27 bug hunt 14 fixes (1.139.0)", "Round27Check",
                              "## 47. Round 26 bug hunt 13 fixes (1.138.0)", "Round26Check",
                              "## 46. Round 25 bug hunt 12 fixes (1.137.0)", "Round25Check",
                              "## 45. Round 24 bug hunt 11 fixes (1.136.0)", "Round24Check",
                              "## 44. Round 23 bug hunt 10 fixes (1.135.0)", "Round23Check",
                              "## 43. Round 22 bug hunt 9 fixes (1.134.0)", "Round22Check",
                              "## 42. Round 21 bug hunt 8 fixes (1.133.0)", "Round21Check",
                              "## 41. Round 20 bug hunt 7 fixes (1.132.0)", "Round20Check",
                              "## 40. Round 19 bug hunt 6 fixes (1.131.0)", "Round19Check",
                              "## 39. Round 18 bug hunt 5 fixes (1.130.0)", "Round18Check",
                              "## 38. Round 16 bug hunt 4 fixes (1.128.0)", "Round16Check",
                              "## 37. Round 15 wording pass (1.127.0)", "Round15Check",
                              "## 36. Round 14 upgrade path pass (1.126.0)", "Round14Check",
                              "## 35. Round 13 bug-hunt fixes (1.125.0)", "Round13Check",
                              "## 34. Round 12 end-to-end check (1.124.0)", "Round12Check",
                              "## 33. Round 11 rules audit (1.123.0)", "Round11Check",
                              "## 32. Round 10 rules conformance (1.122.0)", "Round10Check",
                              "## 31. Round 9 bug hunt 2 (1.121.0)", "Round9Check",
                              "## 30. Round 8 player files (1.120.0)", "Round8Check",
                              "## 29. Round 7 hardening (1.119.0)", "Round7Check",
                              "## 28. Bug hunt fixes (1.118.0)", "BugHuntCheck", "4211 checks, 0 failed.",
                              "## 27. Publish readiness and small fixes (1.117.0)", "PublishCheck") &&
                          Has(quick, "1.161.16") && Has(settings, "Settings and files") &&
                          !Has(quick, "1.66") && !Has(startHere, "1.66") && !Has(installTxt, "1.66"),
                "changelog, install notes, test sheet and player guides carry 1.161.16 and the publish-ready text");

            // 9. Batch files all stop on failure; verifier checks the shipped files.
            var verifyBat = Read("Verify.bat");
            var installBat = Read("INSTALL.bat");
            var verify = Read("Verify.ps1");
            Program.Check(installBat.Contains("if errorlevel 1") &&
                          verifyBat.Contains("if errorlevel 1") &&
                          uninstallBat.Contains("if errorlevel 1") &&
                          Has(verify, "LiftoffLyrics.dll", "LiftoffLyricsControl.exe", "ArchivoBlack-Regular.ttf",
                              "NeonGlyphs.txt", "MediaWatcher.ps1", "SourceCheck.exe", "verify.txt") &&
                          File.Exists("Collect.bat") && File.Exists("Collect.ps1") &&
                          Has(installDoc, "Verify.bat", "RELEASE-FILES.txt") &&
                          Has(quick, "Collect.bat", "Numpad ."),
                "INSTALL, Verify and UNINSTALL batch files stop on failure and the verifier checks all six files");

            // 10. Built pieces and tools share the new version; no stale tool versions.
            var pluginProject = Read("src", "LiftoffLyrics", "LiftoffLyrics.csproj");
            var appProject = Read("app", "LiftoffLyricsControl", "LiftoffLyricsControl.csproj");
            var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
            var sourceCheck = Read("tools", "SourceCheck", "Program.cs");
            var sourceToolLookup = Read("tools", "SourceCheck", "LyricLookup.cs");
            Program.Check(Has(pluginProject, "<Version>1.161.16</Version>") &&
                          Has(appProject, "<Version>1.161.16</Version>") &&
                          Has(plugin, "PluginVersion = \"1.161.16\"") &&
                          Has(Read("src", "LiftoffLyrics.Core", "LyricLookup.cs"), "LiftoffLyrics/1.161.16") &&
                          Has(Read("src", "LiftoffLyrics.Core", "ControlAppSelfCheck.cs"), "\"1.161.16\"") &&
                          Has(sourceCheck, "Version = \"1.161.16\"") &&
                          Has(sourceToolLookup, "LiftoffLyrics/1.161.16") &&
                          !pluginProject.Contains("<Version>1.120.0</Version>") &&
                          !appProject.Contains("<Version>1.120.0</Version>") &&
                          !plugin.Contains("PluginVersion = \"1.120.0\""),
                "plugin, app, self-check and SourceCheck all report version 1.161.16");

            // 11. Release docs name the current version and no old version where it belongs.
            var releaseDocs = new[] { readme, startHere, installTxt, quick, settings, controls, troubleshooting, extra, installDoc };
            var stale = new[]
            {
                "installed plugin is 1.116.0",
                "installed plugin is 1.156.20",
                "installed plugin and control app are 1.156.20",
                "The current release is 1.156.20.",
                "# Liftoff Lyrics 1.156.20",
                "LiftoffLyrics-1.156.20.zip` into a new folder",
                "docs say 1.156.20",
                "installed plugin is 1.156.19",
                "installed plugin and control app are 1.156.19",
                "The current release is 1.156.19.",
                "# Liftoff Lyrics 1.156.19",
                "LiftoffLyrics-1.156.19.zip` into a new folder",
                "docs say 1.156.19",
                "installed plugin is 1.156.18",
                "installed plugin and control app are 1.156.18",
                "The current release is 1.156.18.",
                "# Liftoff Lyrics 1.156.18",
                "LiftoffLyrics-1.156.18.zip` into a new folder",
                "docs say 1.156.18",
                "installed plugin is 1.156.17",
                "installed plugin and control app are 1.156.17",
                "The current release is 1.156.17.",
                "# Liftoff Lyrics 1.156.17",
                "LiftoffLyrics-1.156.17.zip` into a new folder",
                "docs say 1.156.17",
                "installed plugin is 1.156.10",
                "installed plugin and control app are 1.156.10",
                "The current release is 1.156.10.",
                "# Liftoff Lyrics 1.156.10",
                "LiftoffLyrics-1.156.10.zip` into a new folder",
                "docs say 1.156.10",
                "installed plugin is 1.156.6",
                "installed plugin and control app are 1.156.6",
                "The current release is 1.156.6.",
                "# Liftoff Lyrics 1.156.6",
                "LiftoffLyrics-1.156.6.zip` into a new folder",
                "docs say 1.156.6",
                "installed plugin is 1.156.3.",
                "installed plugin and control app are 1.156.3.",
                "The current release is 1.156.3.",
                "# Liftoff Lyrics 1.156.3 -",
                "LiftoffLyrics-1.156.3.zip` into a new folder",
                "docs say 1.156.3",
                "installed plugin is 1.156.4.",
                "installed plugin and control app are 1.156.4.",
                "The current release is 1.156.4.",
                "# Liftoff Lyrics 1.156.4 ",
                "LiftoffLyrics-1.156.4.zip` into a new folder",
                "docs say 1.156.4",
                "installed plugin is 1.156.2.",
                "installed plugin and control app are 1.156.2.",
                "The current release is 1.156.2.",
                "# Liftoff Lyrics 1.156.2 -",
                "LiftoffLyrics-1.156.2.zip` into a new folder",
                "docs say 1.156.2",
                "installed plugin is 1.155.0",
                "installed plugin and control app are 1.155.0",
                "The current release is 1.155.0.",
                "# Liftoff Lyrics 1.155.0",
                "LiftoffLyrics-1.155.0.zip` into a new folder",
                "docs say 1.155.0",
                "installed plugin is 1.154.0",
                "installed plugin and control app are 1.154.0",
                "The current release is 1.154.0.",
                "# Liftoff Lyrics 1.154.0",
                "LiftoffLyrics-1.154.0.zip` into a new folder",
                "docs say 1.154.0",
                "installed plugin is 1.153.0",
                "installed plugin and control app are 1.153.0",
                "The current release is 1.153.0.",
                "# Liftoff Lyrics 1.153.0",
                "LiftoffLyrics-1.153.0.zip` into a new folder",
                "docs say 1.153.0",
                "installed plugin is 1.151.0",
                "installed plugin and control app are 1.151.0",
                "The current release is 1.151.0.",
                "# Liftoff Lyrics 1.151.0",
                "LiftoffLyrics-1.151.0.zip` into a new folder",
                "docs say 1.151.0",
                "installed plugin is 1.141.0",
                "installed plugin and control app are 1.141.0",
                "The current release is 1.141.0.",
                "# Liftoff Lyrics 1.141.0",
                "LiftoffLyrics-1.141.0.zip` into a new folder",
                "docs say 1.141.0",
                "installed plugin is 1.140.0",
                "installed plugin and control app are 1.140.0",
                "The current release is 1.140.0.",
                "# Liftoff Lyrics 1.140.0",
                "LiftoffLyrics-1.140.0.zip` into a new folder",
                "docs say 1.140.0",
                "installed plugin is 1.139.0",
                "installed plugin is 1.138.0",
                "installed plugin is 1.137.0",
                "installed plugin is 1.136.0",
                "installed plugin and control app are 1.139.0",
                "installed plugin and control app are 1.138.0",
                "installed plugin and control app are 1.137.0",
                "installed plugin and control app are 1.136.0",
                "installed plugin and control app are 1.135.0",
                "The current release is 1.139.0.",
                "The current release is 1.138.0.",
                "The current release is 1.137.0.",
                "The current release is 1.136.0.",
                "# Liftoff Lyrics 1.139.0",
                "# Liftoff Lyrics 1.138.0",
                "# Liftoff Lyrics 1.137.0",
                "# Liftoff Lyrics 1.136.0",
                "LiftoffLyrics-1.139.0.zip` into a new folder",
                "LiftoffLyrics-1.138.0.zip` into a new folder",
                "LiftoffLyrics-1.137.0.zip` into a new folder",
                "LiftoffLyrics-1.136.0.zip` into a new folder",
                "docs say 1.139.0",
                "docs say 1.138.0",
                "docs say 1.137.0",
                "docs say 1.136.0",
                "or press `Numpad 9` to clear the old value and set it again",
                "That saves the offset for this audio length"
            };
            var versionDocsOk = Has(readme, "# Liftoff Lyrics 1.161.16", "LiftoffLyrics-1.161.16.zip") &&
                                Has(startHere, "Liftoff Lyrics 1.161.16", "LiftoffLyrics-1.161.16.zip") &&
                                Has(installTxt, "Liftoff Lyrics 1.161.16", "LiftoffLyrics-1.161.16.zip", "INSTALL_1.161.16.md") &&
                                Has(quick, "Liftoff Lyrics 1.161.16", "LiftoffLyrics-1.161.16.zip") &&
                                Has(controls, "The current release is 1.161.16.", "Unzip `LiftoffLyrics-1.161.16.zip`") &&
                                Has(troubleshooting, "installed plugin and control app are 1.161.16", "installed plugin is 1.161.16") &&
                                Has(installDoc, "# Liftoff Lyrics 1.161.16 - install and quick try", "LiftoffLyrics-1.161.16.zip") &&
                                File.Exists(Path.Combine("docs", "install-history", "INSTALL_1.156.24.md")) &&
                                Has(Read("docs", "install-history", "INSTALL_1.156.24.md"), "# Liftoff Lyrics 1.156.24 - install and quick try", "LiftoffLyrics-1.156.24.zip") &&
                                Has(settings, "Settings and files") && extra.Length > 0 &&
                                File.Exists(Path.Combine("docs", "install-history", "INSTALL_1.156.6.md")) &&
                                Has(Read("docs", "install-history", "INSTALL_1.156.6.md"), "# Liftoff Lyrics 1.156.6 - install and quick try", "LiftoffLyrics-1.156.6.zip") &&
                                File.Exists(Path.Combine("docs", "install-history", "INSTALL_1.156.4.md")) &&
                                Has(Read("docs", "install-history", "INSTALL_1.156.4.md"), "# Liftoff Lyrics 1.156.4 - install and quick try", "LiftoffLyrics-1.156.4.zip") &&
                                File.Exists(Path.Combine("docs", "install-history", "INSTALL_1.156.3.md")) &&
                                Has(Read("docs", "install-history", "INSTALL_1.156.3.md"), "# Liftoff Lyrics 1.156.3 - install and quick try", "LiftoffLyrics-1.156.3.zip") &&
                                File.Exists(Path.Combine("docs", "install-history", "INSTALL_1.156.2.md")) &&
                                Has(Read("docs", "install-history", "INSTALL_1.156.2.md"), "# Liftoff Lyrics 1.156.2 - install and quick try", "LiftoffLyrics-1.156.2.zip") &&
                                File.Exists(Path.Combine("docs", "install-history", "INSTALL_1.156.1.md")) &&
                                Has(Read("docs", "install-history", "INSTALL_1.156.1.md"), "# Liftoff Lyrics 1.156.1 - install and quick try", "LiftoffLyrics-1.156.1.zip") &&
                                File.Exists(Path.Combine("docs", "install-history", "INSTALL_1.148.0.md")) &&
                                Has(Read("docs", "install-history", "INSTALL_1.148.0.md"), "# Liftoff Lyrics 1.148.0 - install and quick try", "LiftoffLyrics-1.148.0.zip") &&
                                File.Exists(Path.Combine("docs", "install-history", "INSTALL_1.155.0.md")) &&
                                Has(Read("docs", "install-history", "INSTALL_1.155.0.md"), "# Liftoff Lyrics 1.155.0 - install and quick try", "LiftoffLyrics-1.155.0.zip") &&
                                File.Exists(Path.Combine("docs", "install-history", "INSTALL_1.154.0.md")) &&
                                Has(Read("docs", "install-history", "INSTALL_1.154.0.md"), "# Liftoff Lyrics 1.154.0 - install and quick try", "LiftoffLyrics-1.154.0.zip") &&
                                Has(changelog, "## 1.154.0 - 2026-12-19") &&
                                File.Exists(Path.Combine("docs", "install-history", "INSTALL_1.153.0.md")) &&
                                Has(Read("docs", "install-history", "INSTALL_1.153.0.md"), "# Liftoff Lyrics 1.153.0 - install and quick try", "LiftoffLyrics-1.153.0.zip") &&
                                Has(changelog, "## 1.153.0 - 2026-12-19") &&
                                Has(changelog, "## 1.148.0 - 2026-12-19") &&
                                !changelog.Contains("## 1.149.0") && !changelog.Contains("## 1.150.0") &&
                                !changelog.Contains("## 1.151.0") && !changelog.Contains("## 1.152.0") &&
                                !releaseDocs.Any(d => stale.Any(s => d.Contains(s)));
            Program.Check(versionDocsOk,
                "all release docs name 1.161.16, old 1.156.24, 1.156.18, 1.156.10, 1.156.6, 1.156.4, 1.156.3, 1.156.2, 1.156.1, 1.155.0, 1.154.0 and 1.153.0 docs stay as history and no old version appears where the current one belongs");
        }

        private static bool Has(string text, params string[] parts)
        {
            for (var i = 0; i < parts.Length; i++)
            {
                if (text.IndexOf(parts[i], StringComparison.Ordinal) < 0)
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
