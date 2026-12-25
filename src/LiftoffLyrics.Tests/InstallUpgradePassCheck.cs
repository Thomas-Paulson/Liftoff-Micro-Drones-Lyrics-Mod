using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.15 install and upgrade path checks for a real Windows user: clean folders,
    /// protected user files, dated backup before any replace, uninstall scope and
    /// preflight, BepInEx version gate, clear target errors, and version in log/title.
    /// </summary>
    internal static class InstallUpgradePassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.15 install and upgrade path pass");
            CleanInstallCreatesFoldersOnlyWhenMissing();
            UpgradeKeepsUserFilesAndRefusesBadBackup();
            BackupIsDatedAndMatchesReplacedFiles();
            UninstallScopeAndControlAppGuard();
            BepInExMissingOrWrongVersionStops();
            InstallErrorsNameTargetAndCleanUp();
            UninstallPreflightsLockedReadOnlyTargets();
            LogAndAppTitleShowCurrentVersion();
        }

        private static void CleanInstallCreatesFoldersOnlyWhenMissing()
        {
            var install = Norm(Read("Install.ps1"));
            var folderBlock = Between(install, "# 1.156.15: the two user folders are made only when they are missing.", "$bepDir = Join-Path $gameRoot \"BepInEx\"");
            var createBlock = Between(install, "    foreach ($relDir in $missingDirs) {\n        $dirFull", "catch {");
            var payload = new[]
            {
                "LiftoffLyrics.dll", "LiftoffLyricsControl.exe", "ArchivoBlack-Regular.ttf",
                "NeonGlyphs.txt", "MediaWatcher.ps1", "SourceCheck.exe"
            };
            var filesOk = true;
            for (var i = 0; i < payload.Length; i++)
            {
                filesOk = filesOk &&
                          install.Contains("Add-InstallFile (Join-Path $payload \"" + payload[i] + "\") (Join-Path $pluginRel \"" + payload[i] + "\")");
            }

            var sampleOnlyWhenEmpty = install.Contains("$existingLyrics.Count -eq 0 -and $existingMusic.Count -eq 0") &&
                                      install.Contains("Where-Object { $_.Extension -in \".lrc\", \".srt\", \".vtt\", \".txt\" }") &&
                                      install.Contains("-AllowNew") &&
                                      install.Contains("if (Test-Path -LiteralPath $dest)") &&
                                      install.Contains("refusing to overwrite");
            Program.Check(filesOk &&
                          folderBlock.Contains("foreach ($userRel in @($musicRel, $lyricsRel))") &&
                          folderBlock.Contains("if (-not (Test-Path -LiteralPath $userDest -PathType Container))") &&
                          folderBlock.Contains("$missingDirs.Add($relDir)") &&
                          createBlock.Contains("New-DirectorySafe $dirFull") &&
                          install.Contains("$manifestLines.Add(\"dir|\" + $relDir)") &&
                          !install.Contains("New-DirectorySafe $musicDir") &&
                          !install.Contains("New-DirectorySafe $lyricsDir") &&
                          sampleOnlyWhenEmpty,
                "clean install copies the six plugin files, makes Music and lyrics only when missing, records new folders for uninstall, and adds the sample lyric only to an empty setup");
        }

        private static void UpgradeKeepsUserFilesAndRefusesBadBackup()
        {
            var install = Norm(Read("Install.ps1"));
            var backupAt = install.IndexOf("$script:targetForMessage = $backupDir\n    New-DirectorySafe $backupDir", StringComparison.Ordinal);
            var legacyRemoveAt = install.IndexOf("Remove-Item -LiteralPath $legacyPath -Force", StringComparison.Ordinal);
            var replaceAt = install.IndexOf("[System.IO.File]::Replace($temp, $dest, $null)", StringComparison.Ordinal);
            var backupCatch = Between(install, "catch {\n    $backupError = $_.Exception", "Write-Pass \"Backup\"");
            Program.Check(backupAt >= 0 && legacyRemoveAt > backupAt && replaceAt > backupAt &&
                          install.Contains("Copy-Item -LiteralPath $pluginDir -Destination $fullBackup -Recurse -Force") &&
                          backupCatch.Contains("Remove-Item -LiteralPath $backupDir -Recurse -Force") &&
                          backupCatch.Contains("Stop-Fail \"Backup\" $backupError.Message") &&
                          install.Contains("if ((Test-ProtectedRelativePath $Relative) -and -not $AllowNew)") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\Music\\song.ogg") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\lyrics\\a.lrc") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\LyricOffsets.txt") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\Songs.txt") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\config\\com.freebuff.liftofflyrics.cfg") &&
                          install.Contains("$legacyNames = @(\"LiftoffLyrics.dll\", \"SourceCheck.exe\", \"LiftoffLyricsControl.exe\"") &&
                          install.Contains("Write-Pass \"Kept folders\" \"Music, lyrics, LyricOffsets.txt, Songs.txt, logs, control, BepInEx\\config\""),
                "upgrade backs up before any replace, refuses to continue when the backup cannot be made, and keeps Music, lyrics, offsets, Songs.txt, logs, control and BepInEx config untouched");
        }

        private static void BackupIsDatedAndMatchesReplacedFiles()
        {
            var install = Norm(Read("Install.ps1"));
            var preflightCleanup = Between(install, "if ($null -ne $preflightError) {\n    # Leave the folder usable", "$script:targetForMessage = $preflightTarget");
            Program.Check(install.Contains("$name = \"LiftoffLyrics-backup-\" + $When.ToString(\"yyyyMMdd-HHmmss\"") &&
                          install.Contains("Copy-Item -LiteralPath $pluginDir -Destination $fullBackup -Recurse -Force") &&
                          install.Contains("$manifestLines.Add(\"file|\" + $entry.Relative + \"|\" + $entry.Relative)") &&
                          install.Contains("Copy-Item -LiteralPath $dest -Destination $backupFile -Force") &&
                          install.Contains("$manifestPath = Join-Path $backupDir \"manifest.txt\"") &&
                          preflightCleanup.Contains("Remove-Item -LiteralPath $backupDir -Recurse -Force") &&
                          preflightCleanup.Contains("Remove-Item -LiteralPath $dirFull -Force") &&
                          preflightCleanup.IndexOf("Remove-Item -LiteralPath $backupDir -Recurse -Force", StringComparison.Ordinal) >= 0,
                "the dated backup folder is made before any replace, holds an exact copy of the plugin folder and replaced files, and is removed with empty new folders when the write preflight fails");
        }

        private static void UninstallScopeAndControlAppGuard()
        {
            var uninstall = Norm(Read("Uninstall.ps1"));
            var appGuard = uninstall.IndexOf("Get-Process -Name \"LiftoffLyricsControl\"", StringComparison.Ordinal);
            var restoreAt = uninstall.IndexOf("function Restore-FileAtomic", StringComparison.Ordinal);
            var removeNew = Between(uninstall, "elseif ($entry.Kind -eq \"new\") {", "elseif ($entry.Kind -eq \"dir\") {");
            Program.Check(appGuard >= 0 && restoreAt > appGuard &&
                          uninstall.Contains("LiftoffLyricsControl.exe is running. Close it, then run UNINSTALL.bat again.") &&
                          uninstall.Contains("$entry.Kind -eq \"new\"") &&
                          removeNew.Contains("Remove-Item -LiteralPath $dest -Force") &&
                          uninstall.Contains("if ($children.Count -eq 0)") &&
                          uninstall.Contains("Remove only folders the installer itself created, and only when they are now empty") &&
                          !uninstall.Contains("Remove-Item -LiteralPath $gameRoot -Recurse") &&
                          !uninstall.Contains("Remove-Item -LiteralPath $bepDir -Recurse") &&
                          uninstall.Contains("Music, lyrics, LyricOffsets.txt, Songs.txt, logs and control were left in place."),
                "uninstall stops with a clear message when the control app is running, removes only manifest-added plugin files and empty folders it made, and never removes Music, lyrics, offsets or Songs.txt");
        }

        private static void BepInExMissingOrWrongVersionStops()
        {
            var install = Norm(Read("Install.ps1"));
            var finder = Norm(Read("FindGame.ps1"));
            var checkAt = install.IndexOf("Stop-Fail \"BepInEx version\"", StringComparison.Ordinal);
            var backupAt = install.IndexOf("New-DirectorySafe $backupDir", StringComparison.Ordinal);
            Program.Check(checkAt >= 0 && backupAt > checkAt &&
                          install.Contains("$bepMatch = [regex]::Match($bepVersion, '^(\\d+)\\.(\\d+)')") &&
                          install.Contains("$bepMatch.Groups[1].Value -ne \"5\" -or $bepMatch.Groups[2].Value -ne \"4\"") &&
                          install.Contains("BepInEx 5.4.23.3 is required") &&
                          install.Contains("https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3") &&
                          install.Contains("Nothing was changed.") &&
                          finder.Contains("Get BepInEx 5.4.23.3 from https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3") &&
                          finder.Contains("winhttp.dll is missing") &&
                          finder.Contains("BepInEx\\core is missing") &&
                          finder.Contains("BepInEx\\core is missing BepInEx.dll") &&
                          finder.Contains("Nothing was changed."),
                "missing BepInEx or a version other than 5.4 stops before any backup or file write and says to get BepInEx 5.4.23.3 and what to do");
        }

        private static void InstallErrorsNameTargetAndCleanUp()
        {
            var install = Norm(Read("Install.ps1"));
            var permission = Between(install, "function Stop-FailPermission {", "function Get-BackupFolderName");
            var preflight = Between(install, "$preflightTarget = $gameRoot", "if ($null -ne $preflightError) {");
            Program.Check(permission.Contains("$where = $script:targetForMessage") &&
                          permission.Contains("Cannot write \" + $where") &&
                          permission.Contains("Close the game and LiftoffLyricsControl.exe") &&
                          permission.Contains("run INSTALL.bat again") &&
                          preflight.Contains("$preflightTarget = $script:targetForMessage") &&
                          install.Contains("Stop-Fail \"Write check\" (\"Cannot replace \" + $preflightTarget + \" in the game folder: \" + $preflightError.Message") &&
                          install.Contains("No files were replaced."),
                "install permission and write-check errors name the file or folder and say what to do, and a failed preflight stops without replacing any file");
        }

        private static void UninstallPreflightsLockedReadOnlyTargets()
        {
            var uninstall = Norm(Read("Uninstall.ps1"));
            var preflightAt = uninstall.IndexOf("# Before restoring or removing anything", StringComparison.Ordinal);
            var restoreAt = uninstall.IndexOf("try {\n    foreach ($backup in $validBackups) {\n        foreach ($entry in $backup.Entries) {\n            $dest = Join-Path $gameRoot $entry.Relative\n            $script:targetForMessage = $dest", StringComparison.Ordinal);
            var preflight = Between(uninstall, "# Before restoring or removing anything", "if ($null -ne $preflightError) {");
            var restoreCatch = Between(uninstall, "catch {\n    $failedTarget = $script:targetForMessage", "foreach ($backup in $validBackups) {\n    $backupRel");
            Program.Check(preflightAt >= 0 && restoreAt > preflightAt &&
                          preflight.Contains("[System.IO.File]::WriteAllText($probe, \"\")") &&
                          preflight.Contains("[System.IO.File]::Open($dest, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)") &&
                          preflight.Contains("$preflightTarget = $script:targetForMessage") &&
                          preflight.Contains("[System.IO.File]::Exists($probe)") &&
                          uninstall.Contains("Stop-Fail \"Write check\" (\"Cannot restore or remove \" + $preflightTarget + \" in the game folder: \" + $preflightError.Message") &&
                          uninstall.Contains("No files were changed.") &&
                          restoreCatch.Contains("$failedTarget = $script:targetForMessage") &&
                          restoreCatch.Contains("Cannot restore or remove \" + $failedTarget") &&
                          restoreCatch.Contains("backup folders were kept") &&
                          uninstall.Contains("$where = $script:targetForMessage") &&
                          uninstall.Contains("Cannot write \" + $where"),
                "uninstall checks every restore/remove target before changing anything, names the locked or read-only file with next steps, and keeps backup folders usable if a restore fails");
        }

        private static void LogAndAppTitleShowCurrentVersion()
        {
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var packager = Norm(Read("scripts", "package.ps1"));
            Program.Check(plugin.Contains("PluginVersion = \"1.161.40\"") &&
                          plugin.Contains("Logger.Info(PluginName + \" \" + PluginVersion + \" loaded.") &&
                          protocol.Contains("AppVersion = \"1.161.40\"") &&
                          form.Contains("Text = \"Liftoff Lyrics Control \" + ControlProtocol.AppVersion;") &&
                          ControlProtocol.AppVersion == "1.161.40" &&
                          packager.Contains("Assert-BuiltVersion \"LiftoffLyrics.dll\" $dll $version") &&
                          packager.Contains("Assert-BuiltVersion \"LiftoffLyricsControl.exe\" $control $version") &&
                          packager.Contains("Assert-BuiltVersion \"SourceCheck.exe\" $sourceCheck $version"),
                "the game log line and the control app window title show 1.161.40, and the packager refuses a zip whose built DLL, app or SourceCheck has another version");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            var b = text.IndexOf(end, a + start.Length, StringComparison.Ordinal);
            return b < 0 ? text.Substring(a) : text.Substring(a, b - a);
        }
    }
}
