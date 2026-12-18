using System;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.120.0 round 8: audit of the files a Windows player runs. One offline check per fix:
    /// watcher atomic write and field limits, quoted/long titles, bracket-safe installer
    /// folders, permission messages, honest SourceCheck failure, atomic SourceCheck save,
    /// wording, clean watcher stop and the app self-check exit code.
    /// </summary>
    internal static class Round8Check
    {
        public static void Run()
        {
            Program.Section("round 8 player files (1.120.0)");

            // 1. Watcher writes a flushed temp file and swaps it in; never Move-Item over the old file.
            var watcher = Read("src", "LiftoffLyrics", "MediaWatcher.ps1");
            Program.Check(watcher.Contains("function Limit-Field([string]$value, [int]$max)") &&
                          watcher.Contains(".Replace(\"`t\", \" \")") &&
                          watcher.Contains("$title = Limit-Field $title 1000") &&
                          watcher.Contains("$artist = Limit-Field $artist 500") &&
                          watcher.Contains("$stream.Flush($true)") &&
                          watcher.Contains("[System.IO.File]::Replace($temp, $OutFile, $null)") &&
                          watcher.Contains("[System.IO.File]::Copy($temp, $OutFile, $true)") &&
                          !watcher.Contains("Move-Item") &&
                          !watcher.Contains("WriteAllText"),
                "the watcher writes a flushed temp file, swaps it atomically and never uses Move-Item on nowplaying.txt");

            // 2. Quoted, emoji, tabbed, = and very long titles survive the file format and browser parser.
            var longTitle = "Quote \"Live\" & Song = Remix \uD83C\uDFB5\tTabbed " + new string('x', 1400) + " end";
            var snapshot = new NowPlayingSnapshot
            {
                Title = longTitle,
                Artist = "Caf\u00e9 \"Band\" \uD83C\uDFB8",
                Album = longTitle,
                Source = "chrome.exe",
                SourceLabel = "Chrome",
                Position = 12.5,
                Duration = 240.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 1700000000.5
            };
            var parsed = NowPlayingFile.Parse(NowPlayingFile.Format(snapshot));
            string artist;
            string title;
            string site;
            var longTab = "Artist - " + longTitle + " - YouTube - Google Chrome";
            var parsedTab = BrowserTitle.TryParse(longTab, out artist, out title, out site);
            var longParsedTitle = title;
            var longSite = site;
            var edgeTab = BrowserTitle.TryParse("\u25b6 Daft Punk - Get \"Lucky\" \uD83C\uDFB5 - YouTube - Microsoft Edge", out artist, out title, out site);
            Program.Check(parsed.Title == longTitle && parsed.Artist == snapshot.Artist &&
                          parsed.SourceLabel == "Chrome" && parsed.HasPosition &&
                          Math.Abs(parsed.Position - 12.5) < 1e-9 &&
                          parsedTab && longParsedTitle.IndexOf("Quote", StringComparison.OrdinalIgnoreCase) >= 0 &&
                          longParsedTitle.Length > 1000 && longSite.Length > 0 &&
                          edgeTab && title.IndexOf("Lucky", StringComparison.OrdinalIgnoreCase) >= 0 &&
                          title.IndexOf("Get", StringComparison.OrdinalIgnoreCase) >= 0,
                "quoted, emoji, tabbed, = and very long titles survive nowplaying.txt and the browser title parser");

            // 3. Long browser window titles are shortened instead of skipped.
            var windowTitles = Read("src", "LiftoffLyrics.Core", "WindowTitles.cs");
            Program.Check(windowTitles.Contains("private const int MaxTitle = 2048;") &&
                          windowTitles.Contains("new StringBuilder(Math.Min(length, MaxTitle) + 1)") &&
                          !windowTitles.Contains("length > MaxTitle") &&
                          CountOf(windowTitles, "Math.Min(length, MaxTitle) + 1") == 2,
                "long browser window titles are read up to the new limit instead of being skipped");

            // 4. Installer and uninstaller create folders with .NET, so [ and ] in the game path work.
            var install = Read("Install.ps1");
            var uninstall = Read("Uninstall.ps1");
            Program.Check(install.Contains("function New-DirectorySafe") &&
                          install.Contains("[System.IO.Directory]::CreateDirectory($Path) | Out-Null") &&
                          uninstall.Contains("function New-DirectorySafe") &&
                          !install.Contains("New-Item -ItemType Directory") &&
                          !uninstall.Contains("New-Item -ItemType Directory") &&
                          install.Contains("[System.IO.File]::Replace($temp, $dest, $null)") &&
                          !install.Contains("Move-Item -LiteralPath $temp"),
                "installer and uninstaller create folders with .NET and replace files safely, including [ and ] paths");

            // 5. A folder the user cannot write explains what to do instead of showing only a raw error.
            Program.Check(install.Contains("function Stop-FailPermission") &&
                          install.Contains("run INSTALL.bat as administrator, or move the game to a folder you can write to") &&
                          install.Contains("$backupError -is [System.UnauthorizedAccessException]") &&
                          uninstall.Contains("function Stop-FailPermission") &&
                          uninstall.Contains("Run UNINSTALL.bat as administrator, or use a folder you can write to") &&
                          uninstall.Contains("Some files may already be restored. Fix the problem, then run UNINSTALL.bat again."),
                "a game folder without write permission shows a short message with the next step");

            // 6. Verify marks a SourceCheck file with no Result line as FAIL and the batch file stays open.
            var verify = Read("Verify.ps1");
            var verifyBat = Read("Verify.bat");
            Program.Check(verify.Contains("Add-Check $false \"SourceCheck result\" (\"no Result line in \"") &&
                          verify.Contains("run Collect.bat and send sourcecheck.txt") &&
                          !verify.Contains("; no Result line\"") &&
                          verify.Contains("if ($script:failures -gt 0) { exit 1 }") &&
                          verifyBat.Contains("if errorlevel 1") &&
                          verifyBat.Contains("pause") &&
                          verifyBat.Contains("exit /b 1"),
                "Verify fails a SourceCheck file with no Result line and Verify.bat pauses on failure");

            // 7. SourceCheck saves its report atomically and states only what it proved.
            var sourceCheck = Read("tools", "SourceCheck", "Program.cs");
            Program.Check(sourceCheck.Contains("stream.Flush(true)") &&
                          sourceCheck.Contains("File.Replace(temp, outFile, null)") &&
                          sourceCheck.Contains("Result: PASS - the player, the song and a fitting lyric file were read.") &&
                          !sourceCheck.Contains("its position and a fitting lyric file were read") &&
                          !sourceCheck.Contains("File.WriteAllText(outFile"),
                "SourceCheck writes its report atomically and the PASS line claims only what it checked");

            // 8. Player wording is consistent and says recording, not per song, with no duplicate status error.
            var mouse = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var media = Read("src", "LiftoffLyrics", "MediaSource.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            Program.Check(mouse.Contains("Saved timing is kept for ") &&
                          !mouse.Contains("Saved per song") &&
                          runtime.Contains("\"Saved for this recording (tap sync).\"") &&
                          !runtime.Contains("\"Saved for this song (tap sync).\"") &&
                          !form.Contains("\"Status file not found; waiting for the mod.\"") &&
                          media.Contains("NoteProblem(\"the helper file is missing; reinstall the mod\")") &&
                          Read("src", "LiftoffLyrics", "MediaWatcher.ps1").Length > 0,
                "player messages say recording, remove the duplicate app status error and give a next step for a missing watcher");

            // 9. The watcher process is killed and waited for on game quit; the script catches errors.
            Program.Check(media.Contains("public void Dispose()") &&
                          media.Contains("StopWatcher();") &&
                          media.Contains("_watcher.Kill();") &&
                          media.Contains("_watcher.WaitForExit(1000);") &&
                          watcher.Contains("while ((Get-Date) -lt $deadline)") &&
                          watcher.Contains("catch {") &&
                          watcher.Contains("Write-NowPlaying \"\" \"\" \"\" \"\" 0 0 1.0 $false $false \"stopped\"") &&
                          watcher.Contains("$MaxMinutes"),
                "the watcher stops when the game quits and catches errors without crashing");

            // 10. The app self-check is honest: a failure gives a nonzero exit code and the report is one line each.
            var appProgram = Read("app", "LiftoffLyricsControl", "Program.cs");
            var selfCheck = Read("src", "LiftoffLyrics.Core", "ControlAppSelfCheck.cs");
            var selfResult = ControlAppSelfCheck.Run();
            Program.Check(selfResult.Passed && selfResult.Failures == 0 && selfResult.Checks > 0 &&
                          selfCheck.Contains("result.Passed = result.Failures == 0 && result.Checks > 0;") &&
                          appProgram.Contains("return result.Passed ? 0 : 1;") &&
                          appProgram.Contains("FAIL  self-check: ") &&
                          appProgram.Contains("ControlAppSelfCheck.Run()"),
                "the app self-check has checks, fails on any failure and returns a nonzero exit code");
        }

        private static int CountOf(string text, string part)
        {
            var count = 0;
            var at = 0;
            while ((at = text.IndexOf(part, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += part.Length;
            }

            return count;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
