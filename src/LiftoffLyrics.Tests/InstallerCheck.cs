using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for the 1.76.0 installer and verifier safety pass: backup naming,
    /// protected paths, script text and a small PowerShell bracket/quote lint.
    /// </summary>
    internal static class InstallerCheck
    {
        public static void Run()
        {
            Program.Section("installer safety: backup name, protected paths, PowerShell lint");

            var when = new DateTime(2026, 12, 17, 13, 45, 30);
            Program.Check(InstallerRules.BackupFolderName(when, 1) == "LiftoffLyrics-backup-20261217-134530" &&
                          InstallerRules.BackupFolderName(when, 2) == "LiftoffLyrics-backup-20261217-134530-2" &&
                          InstallerRules.BackupFolderName(when, 0) == "LiftoffLyrics-backup-20261217-134530",
                "the backup folder name is dated and gets a suffix when it already exists");

            Program.Check(InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\Music\\song.mp3") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\lyrics\\a.lrc") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\LyricOffsets.txt") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\logs\\report.txt") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\control\\status.txt") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\config\\BepInEx.cfg") &&
                          !InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\LiftoffLyrics.dll") &&
                          !InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\docs\\README.md"),
                "the protected path rule covers Music, lyrics, offsets, logs, control and BepInEx config");

            Program.Check(InstallerRules.NormalizeVersion("1.76.0.0") == "1.76.0" &&
                          InstallerRules.NormalizeVersion("1.76.0") == "1.76.0" &&
                          InstallerRules.NormalizeVersion("1.76.0.1") == "1.76.0.1" &&
                          InstallerRules.NormalizeVersion("") == string.Empty,
                "version text ignores trailing .0 parts for the DLL and app match");

            var install = Read("Install.ps1");
            Program.Check(install.Contains("function Get-BackupFolderName") &&
                          install.Contains("yyyyMMdd-HHmmss") &&
                          install.Contains("LiftoffLyrics-backup-") &&
                          install.Contains("Copy-Item -LiteralPath $pluginDir -Destination $fullBackup -Recurse -Force") &&
                          install.Contains("$fullBackupCopied = $true"),
                "the installer copies the existing plugin folder into a dated backup folder");

            Program.Check(install.Contains("function Test-ProtectedRelativePath") &&
                          install.Contains("'music', 'lyrics', 'logs', 'control'") &&
                          install.Contains("'lyricoffsets.txt'") &&
                          install.Contains("'bepinex\\config'") &&
                          install.Contains("refusing to overwrite") &&
                          install.Contains("-AllowNew"),
                "the installer refuses to overwrite Music, lyrics, offsets, logs, control or BepInEx config");

            Program.Check(install.Contains("$legacyNames = @(\"LiftoffLyrics.dll\", \"SourceCheck.exe\"") &&
                          install.Contains("Remove-Item -LiteralPath $legacyPath -Force") &&
                          install.Contains("$temp = $dest + \".new\"") &&
                          install.Contains("[System.IO.File]::Replace($temp, $dest, $null)") &&
                          install.Contains("version mismatch: DLL"),
                "old root leftovers are moved to backup and the new DLL, app and SourceCheck win");

            Program.Check(install.Contains("Write-Pass \"Files copied\"") &&
                          install.Contains("Write-Pass \"Backup folder\"") &&
                          install.Contains("Write-Pass \"Kept folders\"") &&
                          install.Contains("Music, lyrics, LyricOffsets.txt, Songs.txt, logs, control, BepInEx\\config"),
                "the installer reports files copied, the backup folder and the kept folders at the end");

            var verify = Read("Verify.ps1");
            Program.Check(verify.Contains("Find-PackageDll") &&
                          verify.Contains("Find-PackageApp") &&
                          verify.Contains("Get-NormalizedVersion") &&
                          verify.Contains("Package version") &&
                          verify.Contains("DLL version") &&
                          verify.Contains("Control app version") &&
                          verify.Contains("Package app version"),
                "Verify reads the package version and compares the installed DLL and app versions");

            Program.Check(verify.Contains("$requiredFiles = @(\"LiftoffLyrics.dll\", \"LiftoffLyricsControl.exe\", \"ArchivoBlack-Regular.ttf\", \"NeonGlyphs.txt\", \"MediaWatcher.ps1\", \"SourceCheck.exe\")") &&
                          verify.Contains("Plugin files") &&
                          verify.Contains("Old root files") &&
                          verify.Contains("$script:failures++") &&
                          verify.Contains("if ($script:failures -gt 0) { exit 1 }"),
                "Verify checks all six plugin files, old root leftovers and exits with a failure code");

            var verifyBat = Read("Verify.bat");
            Program.Check(verifyBat.Contains("Verify.ps1") &&
                          verifyBat.Contains("if errorlevel 1") &&
                          verifyBat.Contains("verify.txt") &&
                          verifyBat.Contains("exit /b 1"),
                "Verify.bat reports a failed check or blocked PowerShell and returns a failure code");

            var installBat = Read("INSTALL.bat");
            Program.Check(installBat.Contains("Install.ps1") &&
                          installBat.Contains("if errorlevel 1") &&
                          installBat.Contains("Install failed") &&
                          installBat.Contains("exit /b 1"),
                "INSTALL.bat stops on an installer failure instead of hiding it");

            var scripts = new[] { "Install.ps1", "Verify.ps1", "Uninstall.ps1", "FindGame.ps1" };
            for (var i = 0; i < scripts.Length; i++)
            {
                var path = scripts[i];
                var text = Read(path);
                string problem;
                var ok = PowerShellLint(text, out problem);
                Program.Check(ok, "PowerShell lint passes for " + path + (ok ? string.Empty : ": " + problem));
            }
        }

        private static bool PowerShellLint(string text, out string problem)
        {
            problem = string.Empty;
            if (string.IsNullOrEmpty(text))
            {
                problem = "empty script";
                return false;
            }

            var stack = new Stack<char>();
            var single = false;
            var dbl = false;
            var lineComment = false;
            var blockComment = false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                var next = i + 1 < text.Length ? text[i + 1] : '\0';
                if (lineComment)
                {
                    if (c == '\n')
                    {
                        lineComment = false;
                    }

                    continue;
                }

                if (blockComment)
                {
                    if (c == '#' && next == '>')
                    {
                        blockComment = false;
                        i++;
                    }

                    continue;
                }

                if (single)
                {
                    if (c == '\'')
                    {
                        if (next == '\'')
                        {
                            i++;
                        }
                        else
                        {
                            single = false;
                        }
                    }

                    continue;
                }

                if (dbl)
                {
                    if (c == '`')
                    {
                        i++;
                        continue;
                    }

                    if (c == '"')
                    {
                        dbl = false;
                    }

                    continue;
                }

                if (c == '<' && next == '#')
                {
                    blockComment = true;
                    i++;
                    continue;
                }

                if (c == '#')
                {
                    lineComment = true;
                    continue;
                }

                if (c == '\'')
                {
                    single = true;
                    continue;
                }

                if (c == '"')
                {
                    dbl = true;
                    continue;
                }

                if (c == '`')
                {
                    i++;
                    continue;
                }

                if (c == '{' || c == '(' || c == '[')
                {
                    stack.Push(c);
                    continue;
                }

                if (c == '}' || c == ')' || c == ']')
                {
                    var want = c == '}' ? '{' : (c == ')' ? '(' : '[');
                    if (stack.Count == 0 || stack.Pop() != want)
                    {
                        problem = "unmatched " + c + " at offset " + i;
                        return false;
                    }
                }
            }

            if (single || dbl)
            {
                problem = "unclosed string";
                return false;
            }

            if (blockComment)
            {
                problem = "unclosed block comment";
                return false;
            }

            if (stack.Count > 0)
            {
                problem = "unclosed " + stack.Peek();
                return false;
            }

            return true;
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
