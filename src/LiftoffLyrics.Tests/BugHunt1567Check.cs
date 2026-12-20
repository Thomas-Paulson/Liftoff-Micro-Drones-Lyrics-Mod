using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.7 bug-hunt checks for the install/upgrade/uninstall scripts and the packager:
    /// package version self-check, stale-build refusal, read-only/locked preflight,
    /// running control app guard, permission error detection and second uninstall.
    /// </summary>
    internal static class BugHunt1567Check
    {
        public static void Run()
        {
            Program.Section("1.156.7 bug hunt: install checks, package versions, permissions, second uninstall");
            InstallerChecksPackageVersions();
            PackagerChecksBuiltVersions();
            InstallerPreflightsReadOnlyAndLocked();
            ControlAppRunningStopsBothScripts();
            PermissionHelperCatchesInnerErrors();
            SecondUninstallReportsNotInstalled();
        }

        private static void InstallerChecksPackageVersions()
        {
            var install = Norm(Read("Install.ps1"));
            var precheck = Between(install, "$sourceDll = Join-Path $payload \"LiftoffLyrics.dll\"",
                "Write-Host (\"Liftoff Lyrics \"");
            var verify = Between(install, "$installedVersion = Get-FileVersionText",
                "Write-Pass \"Verify\"");
            var backupAt = install.IndexOf("New-DirectorySafe $backupDir", StringComparison.Ordinal);
            var precheckAt = install.IndexOf("package version mismatch", StringComparison.Ordinal);
            Program.Check(precheck.Contains("$sourceAppVersion = Get-FileVersionText") &&
                          precheck.Contains("Get-NormalizedVersion $sourceVersion") &&
                          precheck.Contains("Get-NormalizedVersion $sourceAppVersion") &&
                          precheck.Contains("Stop-Fail \"Source files\"") &&
                          precheckAt >= 0 && backupAt >= 0 && precheckAt < backupAt &&
                          verify.Contains("Get-NormalizedVersion $installedVersion") &&
                          verify.Contains("Get-NormalizedVersion $sourceVersion") &&
                          verify.Contains("Get-NormalizedVersion $installedAppVersion") &&
                          verify.Contains("Get-NormalizedVersion $sourceAppVersion"),
                "the installer refuses a zip whose DLL and control app versions differ before it makes a backup, and normalizes both versions again when it verifies the installed files");
        }

        private static void PackagerChecksBuiltVersions()
        {
            var packager = Norm(Read("scripts", "package.ps1"));
            var sourceAt = packager.IndexOf("Assert-BuiltVersion \"SourceCheck.exe\"", StringComparison.Ordinal);
            var stagingAt = packager.IndexOf("$staging = Join-Path", StringComparison.Ordinal);
            Program.Check(packager.Contains("function Assert-BuiltVersion") &&
                          packager.Contains("Assert-BuiltVersion \"LiftoffLyrics.dll\" $dll $version") &&
                          packager.Contains("Assert-BuiltVersion \"LiftoffLyricsControl.exe\" $control $version") &&
                          packager.Contains("Assert-BuiltVersion \"SourceCheck.exe\" $sourceCheck $version") &&
                          sourceAt >= 0 && stagingAt >= 0 && sourceAt < stagingAt,
                "the packager refuses to build the zip when the built plugin, control app or SourceCheck reports a version different from the plugin project");
        }

        private static void InstallerPreflightsReadOnlyAndLocked()
        {
            var install = Norm(Read("Install.ps1"));
            var preflight = Between(install, "$probePaths = New-Object", "# 5. Remove old root leftovers");
            var preflightAt = install.IndexOf("$probePaths = New-Object", StringComparison.Ordinal);
            var legacyRemoveAt = install.IndexOf("Remove-Item -LiteralPath $legacyPath -Force", StringComparison.Ordinal);
            Program.Check(preflight.Contains("New-DirectorySafe $parent") &&
                          preflight.Contains("[System.IO.File]::WriteAllText($probe, \"\")") &&
                          preflight.Contains("[System.IO.File]::Delete($probe)") &&
                          preflight.Contains("[System.IO.File]::Open($dest, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)") &&
                          preflight.Contains("Test-PermissionError $preflightError") &&
                          preflight.Contains("No files were replaced.") &&
                          preflightAt >= 0 && legacyRemoveAt >= 0 && preflightAt < legacyRemoveAt,
                "before removing old leftovers or replacing any mod file, the installer checks every target folder can be written and every existing target file can be opened for write, so a read-only folder or locked file stops it with no files replaced");
        }

        private static void ControlAppRunningStopsBothScripts()
        {
            var install = Norm(Read("Install.ps1"));
            var uninstall = Norm(Read("Uninstall.ps1"));
            var installGuard = install.IndexOf("Get-Process -Name \"LiftoffLyricsControl\"", StringComparison.Ordinal);
            var installBackup = install.IndexOf("New-DirectorySafe $backupDir", StringComparison.Ordinal);
            var uninstallGuard = uninstall.IndexOf("Get-Process -Name \"LiftoffLyricsControl\"", StringComparison.Ordinal);
            var uninstallRestore = uninstall.IndexOf("function Restore-FileAtomic", StringComparison.Ordinal);
            Program.Check(installGuard >= 0 && installBackup >= 0 && installGuard < installBackup &&
                          install.Contains("LiftoffLyricsControl.exe is running. Close it, then run INSTALL.bat again.") &&
                          uninstallGuard >= 0 && uninstallRestore >= 0 && uninstallGuard < uninstallRestore &&
                          uninstall.Contains("LiftoffLyricsControl.exe is running. Close it, then run UNINSTALL.bat again."),
                "a running LiftoffLyricsControl.exe stops install and uninstall before any backup, restore or file change");
        }

        private static void PermissionHelperCatchesInnerErrors()
        {
            var install = Norm(Read("Install.ps1"));
            var uninstall = Norm(Read("Uninstall.ps1"));
            var helper = Between(install, "function Test-PermissionError {", "function Write-Pass");
            Program.Check(helper.Contains("[System.UnauthorizedAccessException]") &&
                          helper.Contains("[System.Security.SecurityException]") &&
                          helper.Contains("$current.InnerException") &&
                          install.Contains("Test-PermissionError $backupError") &&
                          install.Contains("Test-PermissionError $_.Exception") &&
                          uninstall.Contains("function Test-PermissionError") &&
                          uninstall.Contains("Test-PermissionError $_.Exception") &&
                          !install.Contains("if ($backupError -is [System.UnauthorizedAccessException])") &&
                          !install.Contains("if ($_.Exception -is [System.UnauthorizedAccessException])") &&
                          !uninstall.Contains("if ($_.Exception -is [System.UnauthorizedAccessException])"),
                "permission failures from .NET method calls are found through their inner exceptions, so install and uninstall show the permission message instead of a raw .NET error");
        }

        private static void SecondUninstallReportsNotInstalled()
        {
            var uninstall = Norm(Read("Uninstall.ps1"));
            Program.Check(uninstall.Contains("$installedLeft = $false") &&
                          uninstall.Contains("if (-not $installedLeft)") &&
                          uninstall.Contains("Liftoff Lyrics is not installed in this game folder.") &&
                          uninstall.Contains("Liftoff Lyrics is not installed; nothing to remove") &&
                          uninstall.Contains("No Liftoff Lyrics backup folder was found in BepInEx.") &&
                          uninstall.Contains("Keep Music, lyrics, LyricOffsets.txt and Songs.txt if you still want them."),
                "a second UNINSTALL.bat run on a folder with no plugin files says Liftoff Lyrics is not installed, while a manual copy still shows the delete-folder steps");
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
