using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.12 offline checks around the companion app files, MediaWatcher.ps1,
    /// config files and song start or stop. No game and no network are used.
    /// </summary>
    internal static class RoundOneOneSixOneFourCheck
    {
        private const string Lrc =
            "[00:00.00]first line here\n" +
            "[00:05.00]second line here\n" +
            "[00:10.00]third line here\n";

        public static void Run()
        {
            Program.Section("1.161.12 companion app, MediaWatcher, config and song start checks");

            ConductorStopAndStart();
            ConfigFiles();
            MediaWatcherScript();
            CompanionApp();

            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.161.12 checks: app files, watcher script, config files and stop/start.");
            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.12.txt"), report.ToString());
        }

        // ------------------------------------------------------------------ song start and stop

        private static void ConductorStopAndStart()
        {
            var track = LyricFormat.Parse(Lrc, "start-stop.lrc", 3.4).Finish();

            // 1. An explicit stop in the middle of the song ends the song at once, so the
            // old line fades out and no old words stay on screen.
            var flow = NewConductor(track);
            flow.Poll(Snapshot("Stop Song", 6.0, 1.0, true, 14.0, MediaPlaybackState.Playing), 1.0, 1.0, 0.4);
            var stopped = flow.Poll(Snapshot("Stop Song", 6.2, 2.0, false, 14.0, MediaPlaybackState.Stopped), 2.0, 2.0, 0.4);
            Program.Check(stopped == ConductorEvent.Ended && !flow.HasSong && flow.Track == null &&
                          flow.LineIndex == -1 && flow.Queue.Remaining == 0,
                "stop mid-song: an explicit player stop raises Ended and clears the song, line and queue (event " +
                stopped.ToString() + ", hasSong=" + flow.HasSong + ")");

            // 2. Stop and start at once: the stop clears the old line, and the start
            // places the line due at the player position, with no old queue words.
            var quick = NewConductor(track);
            quick.Poll(Snapshot("Quick Song", 6.0, 1.0, true, 14.0, MediaPlaybackState.Playing), 1.0, 1.0, 0.4);
            var stopEvent = quick.Poll(Snapshot("Quick Song", 6.2, 2.0, false, 14.0, MediaPlaybackState.Stopped), 2.0, 2.0, 0.4);
            var startEvent = quick.Poll(Snapshot("Quick Song", 11.0, 2.2, true, 14.0, MediaPlaybackState.Playing), 2.2, 2.2, 0.4);
            var queue = quick.Queue.Window;
            var dueOnly = queue != null && queue.Count > 0;
            if (dueOnly)
            {
                for (var i = 0; i < queue.Count; i++)
                {
                    if (queue[i].Line != 2)
                    {
                        dueOnly = false;
                    }
                }
            }

            Program.Check(stopEvent == ConductorEvent.Ended &&
                          startEvent == ConductorEvent.SongChanged &&
                          quick.HasSong && quick.LineIndex == 2 && quick.Track != null &&
                          quick.Track.Count == 3 && dueOnly && quick.Queue.Remaining > 0,
                "stop and start quickly: the stop ends the old line and the new start places the due line 3 at once, with no old queue words (stop " +
                stopEvent + ", start " + startEvent + ", line " + (quick.LineIndex + 1) +
                ", queued " + quick.Queue.Remaining + ")");

            // 3. A normal pause still holds the words where they are.
            var paused = NewConductor(track);
            paused.Poll(Snapshot("Pause Song", 6.0, 1.0, true, 14.0, MediaPlaybackState.Playing), 1.0, 1.0, 0.4);
            var pauseEvent = paused.Poll(Snapshot("Pause Song", 6.2, 2.0, false, 14.0, MediaPlaybackState.Paused), 2.0, 2.0, 0.4);
            var held = paused.Poll(Snapshot("Pause Song", 6.2, 3.0, false, 14.0, MediaPlaybackState.Paused), 3.0, 3.0, 0.4);
            Program.Check(pauseEvent == ConductorEvent.Pause && held == ConductorEvent.None &&
                          paused.HasSong && paused.Paused && paused.LineIndex == 1,
                "pause mid-song still holds the current line and words (event " + pauseEvent + ", line " +
                (paused.LineIndex + 1) + ")");

            // 4. A song with no lyrics file and a song whose lyric file is empty: the
            // conductor has no words, never throws, and the first real line still lands
            // when a lyric set arrives while the song plays.
            var emptyTrack = LyricFormat.Parse(string.Empty, "empty.lrc", 3.4);
            var emptyCount = emptyTrack == null ? 0 : emptyTrack.Count;
            LyricTrack noLyrics = null;
            var emptyFlow = NewConductor(noLyrics);
            var startEmpty = emptyFlow.Poll(Snapshot("No Lyrics Song", 6.0, 1.0, true, 14.0,
                MediaPlaybackState.Playing), 1.0, 1.0, 0.4);
            var noWordsBefore = emptyFlow.SongKey.Length > 0 && !emptyFlow.HasSong && emptyFlow.Track == null;
            var deliverEmpty = emptyFlow.Deliver("Test Artist", "No Lyrics Song", emptyTrack);
            var deliverReal = emptyFlow.Deliver("Test Artist", "No Lyrics Song", track);
            Program.Check(emptyCount == 0 && startEmpty == ConductorEvent.SongChanged &&
                          noWordsBefore && !deliverEmpty &&
                          deliverReal && emptyFlow.Track != null && emptyFlow.LineIndex == 1,
                "song start with no lyrics file or an empty file: no words and no throw, and a real lyric set that arrives later places the due line (empty lines " +
                emptyCount + ", line " + (emptyFlow.LineIndex + 1) + ")");
        }

        private static LyricConductor NewConductor(LyricTrack track)
        {
            return new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, title) => track
            };
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix,
            bool playing, double duration, MediaPlaybackState state)
        {
            return new NowPlayingSnapshot
            {
                Artist = "Test Artist",
                Title = title,
                Source = "Test Player",
                SourceLabel = "Test Player",
                Position = position,
                Duration = duration,
                Playing = playing,
                PlaybackState = state,
                HasPosition = true,
                UpdatedUnix = unix
            };
        }

        // ------------------------------------------------------------------ config files

        private static void ConfigFiles()
        {
            var root = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1614-cfg-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                // A 1.156.x settings file (version 1, older keys only) opens and keeps its values.
                var oldPath = Path.Combine(root, "old.cfg");
                File.WriteAllText(oldPath,
                    "[1 - General]\nSettings version = 1\n\n" +
                    "[2 - Placement]\nWord height (m) = 0.42\n\n" +
                    "[9 - Keys]\nWord style (LED only) = F6\n", new UTF8Encoding(false));
                var oldResult = SettingsFileGuard.Prepare(oldPath, null);
                var oldHeight = SettingsUpgrade.ReadValueFromFile(oldPath, "2 - Placement", "Word height (m)");
                var oldKey = SettingsUpgrade.ReadLegacyStyleKey(oldPath);
                Program.Check(oldResult.State == SettingsFileState.Current && !oldResult.NeedsDefaults &&
                              oldHeight == "0.42" && oldKey == "F6",
                    "config from 1.156.x: opens as a current file and keeps its saved word height and key (state " +
                    oldResult.State + ", height '" + oldHeight + "', key '" + oldKey + "')");

                // A corrupt or cut-off file falls back to defaults and keeps a backup.
                var corruptPath = Path.Combine(root, "corrupt.cfg");
                File.WriteAllText(corruptPath, "[1 - General]\nSettings version = 1\nWord height", new UTF8Encoding(false));
                var corrupt = SettingsFileGuard.Prepare(corruptPath, null);
                var backupKept = !string.IsNullOrEmpty(corrupt.BackupPath) && File.Exists(corrupt.BackupPath);
                Program.Check(corrupt.State == SettingsFileState.Corrupt && corrupt.NeedsDefaults && backupKept,
                    "corrupt or truncated config: falls back to defaults and keeps a backup copy (state " +
                    corrupt.State + ", backup kept=" + backupKept + ")");

                // A missing file asks for defaults with no error.
                var missing = SettingsFileGuard.Prepare(Path.Combine(root, "missing.cfg"), null);
                Program.Check(missing.State == SettingsFileState.Missing && !missing.NeedsDefaults &&
                              !string.IsNullOrEmpty(missing.Message),
                    "missing config: reports missing and uses defaults without an error");

                // A read-only corrupt file: defaults in memory, backup kept, file never throws.
                var readOnlyPath = Path.Combine(root, "readonly-bad.cfg");
                File.WriteAllText(readOnlyPath, "[1 - General]\nSettings version = 1\nbroken line without equals\n",
                    new UTF8Encoding(false));
                File.SetAttributes(readOnlyPath, FileAttributes.ReadOnly);
                var readOnlyResult = SettingsFileGuard.Prepare(readOnlyPath, null);
                var readOnlyBackup = !string.IsNullOrEmpty(readOnlyResult.BackupPath) &&
                                     File.Exists(readOnlyResult.BackupPath);
                var readOnlyMessage = readOnlyResult.Message;
                try
                {
                    File.SetAttributes(readOnlyPath, FileAttributes.Normal);
                }
                catch (Exception)
                {
                }

                Program.Check(readOnlyResult.State == SettingsFileState.Corrupt &&
                              readOnlyResult.NeedsDefaults && readOnlyBackup &&
                              File.Exists(readOnlyPath),
                    "read-only corrupt config: loads defaults in memory and keeps the old file (message: " +
                    ControlAppText.OneLine(readOnlyMessage) + ")");

                // A read-only current config still prepares as current so the plugin starts.
                var readOnlyGoodPath = Path.Combine(root, "readonly-good.cfg");
                File.WriteAllText(readOnlyGoodPath,
                    "[1 - General]\nSettings version = 1\n\n[2 - Placement]\nWord height (m) = 0.45\n",
                    new UTF8Encoding(false));
                File.SetAttributes(readOnlyGoodPath, FileAttributes.ReadOnly);
                var readOnlyGood = SettingsFileGuard.Prepare(readOnlyGoodPath, null);
                var readOnlyValue = SettingsUpgrade.ReadValueFromFile(readOnlyGoodPath, "2 - Placement", "Word height (m)");
                try
                {
                    File.SetAttributes(readOnlyGoodPath, FileAttributes.Normal);
                }
                catch (Exception)
                {
                }

                Program.Check(readOnlyGood.State == SettingsFileState.Current && !readOnlyGood.NeedsDefaults &&
                              readOnlyValue == "0.45",
                    "read-only working config: still opens as current and keeps its value (height '" +
                    readOnlyValue + "')");
            }
            finally
            {
                try
                {
                    if (Directory.Exists(root))
                    {
                        Directory.Delete(root, true);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        // ------------------------------------------------------------------ MediaWatcher.ps1

        private static void MediaWatcherScript()
        {
            var scriptPath = Path.Combine("src", "LiftoffLyrics", "MediaWatcher.ps1");
            var script = File.Exists(scriptPath) ? File.ReadAllText(scriptPath) : string.Empty;
            var normalized = script.Replace("\r\n", "\n");
            Program.Check(script.StartsWith("# Liftoff Lyrics MediaWatcher " + ControlProtocol.AppVersion, StringComparison.Ordinal),
                "MediaWatcher.ps1 names the current version " + ControlProtocol.AppVersion);

            var lockAt = normalized.IndexOf("System.Threading.Mutex", StringComparison.Ordinal);
            var loopAt = normalized.IndexOf("while ((Get-Date) -lt $deadline)", StringComparison.Ordinal);
            var finallyAt = normalized.IndexOf("$watcherLock.ReleaseMutex()", StringComparison.Ordinal);
            var stoppedAt = normalized.IndexOf("Write-NowPlaying \"\" \"\" \"\" \"\" 0 0 1.0 $false $false \"stopped\"\n} finally", StringComparison.Ordinal);
            var cleanupAt = loopAt >= 0
                ? normalized.IndexOf("[System.IO.File]::Delete($temp)", loopAt, StringComparison.Ordinal)
                : -1;
            Program.Check(lockAt >= 0 && loopAt > lockAt && finallyAt > loopAt && stoppedAt > loopAt &&
                          cleanupAt > loopAt && normalized.Contains("if (-not $ownsLock)") &&
                          normalized.Contains("exit 0") &&
                          normalized.Contains("$OutFile = [System.IO.Path]::GetFullPath($OutFile)") &&
                          normalized.Contains("output folder not found") &&
                          normalized.Contains("Directory]::Exists($outDir)"),
                "MediaWatcher.ps1: one instance per output file (named mutex keyed by the output path), a second copy exits, the lock and temp file are cleaned on exit, a clean exit writes the stopped state, and a missing output folder exits before the Windows calls");

            var pwsh = FindPwsh();
            if (string.IsNullOrEmpty(pwsh))
            {
                Program.Skip("MediaWatcher.ps1 missing output folder run (pwsh not found)");
                return;
            }

            // Functional: a missing output folder must exit cleanly before the Windows
            // WinRT types are touched, with no hidden process left behind.
            var missingOut = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1614-no-such-folder-" +
                Guid.NewGuid().ToString("N"), "nowplaying.txt");
            var exitCode = -1;
            var errorText = string.Empty;
            var finished = RunPwsh(pwsh, scriptPath, missingOut, 8000, out exitCode, out errorText);
            Program.Check(finished && exitCode == 1 && errorText.IndexOf("output folder not found", StringComparison.OrdinalIgnoreCase) >= 0,
                "MediaWatcher.ps1 with a missing output folder: exits cleanly with a short message (finished=" + finished +
                ", exit=" + exitCode + ", text='" + ControlAppText.OneLine(errorText, 120) + "')");

            // Syntax: the whole script parses with no error.
            var parseOk = false;
            var parseText = string.Empty;
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = pwsh,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                info.ArgumentList.Add("-NoProfile");
                info.ArgumentList.Add("-NonInteractive");
                info.ArgumentList.Add("-Command");
                info.ArgumentList.Add("$t=$null;$e=$null;[System.Management.Automation.Language.Parser]::ParseFile('" +
                    scriptPath.Replace("'", "''") + "',[ref]$t,[ref]$e) | Out-Null; if ($e -and $e.Count -gt 0) { $e | ForEach-Object { Write-Output $_.Message }; exit 1 } else { Write-Output 'PARSE_OK'; exit 0 }");
                using (var process = Process.Start(info))
                {
                    if (process != null)
                    {
                        var output = process.StandardOutput.ReadToEnd();
                        var error = process.StandardError.ReadToEnd();
                        process.WaitForExit(8000);
                        parseText = (output + " " + error).Trim();
                        parseOk = process.HasExited && process.ExitCode == 0 &&
                                  parseText.IndexOf("PARSE_OK", StringComparison.Ordinal) >= 0;
                    }
                }
            }
            catch (Exception exception)
            {
                parseText = exception.Message;
            }

            Program.Check(parseOk, "MediaWatcher.ps1 parses with no PowerShell syntax error (" +
                                    ControlAppText.OneLine(parseText, 120) + ")");
        }

        private static string FindPwsh()
        {
            var local = Path.Combine(Path.GetTempPath(), "pwsh", "pwsh");
            if (File.Exists(local))
            {
                return local;
            }

            var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            var parts = path.Split(Path.PathSeparator);
            for (var i = 0; i < parts.Length; i++)
            {
                try
                {
                    var candidate = Path.Combine(parts[i], "pwsh");
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch (Exception)
                {
                }
            }

            return string.Empty;
        }

        private static bool RunPwsh(string pwsh, string scriptPath, string outFile, int timeoutMs,
            out int exitCode, out string errorText)
        {
            exitCode = -1;
            errorText = string.Empty;
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = pwsh,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                info.ArgumentList.Add("-NoProfile");
                info.ArgumentList.Add("-NonInteractive");
                info.ArgumentList.Add("-File");
                info.ArgumentList.Add(scriptPath);
                info.ArgumentList.Add("-OutFile");
                info.ArgumentList.Add(outFile);
                info.ArgumentList.Add("-MaxMinutes");
                info.ArgumentList.Add("1");
                using (var process = Process.Start(info))
                {
                    if (process == null)
                    {
                        return false;
                    }

                    var output = process.StandardOutput.ReadToEnd();
                    var error = process.StandardError.ReadToEnd();
                    if (!process.WaitForExit(timeoutMs))
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch (Exception)
                        {
                        }

                        return false;
                    }

                    errorText = (output + " " + error).Trim();
                    exitCode = process.ExitCode;
                    return true;
                }
            }
            catch (Exception exception)
            {
                errorText = exception.Message;
                return false;
            }
        }

        // ------------------------------------------------------------------ companion app

        private static void CompanionApp()
        {
            var appDll = Path.GetFullPath(Path.Combine("app", "LiftoffLyricsControl",
                "bin", "Release", "net8.0", "LiftoffLyricsControl.dll"));
            if (!File.Exists(appDll))
            {
                Program.Skip("1.161.12 companion app headless checks (app build not found at " + appDll + ")");
                return;
            }

            // 1. Missing plugin folder: the headless app exits at once with one short error.
            var missingFolder = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1614-missing-" + Guid.NewGuid().ToString("N"));
            var missing = RunHeadless(appDll, missingFolder, null, new[] { "QUIT" }, 5000);
            Program.Check(missing.Exited && missing.ExitCode == 2 &&
                          missing.Text.IndexOf("ERROR", StringComparison.Ordinal) >= 0 &&
                          missing.Text.IndexOf("Plugin folder not found", StringComparison.Ordinal) >= 0,
                "companion app with a missing plugin folder: exits with one short error and no hang (exit " +
                missing.ExitCode + ", text '" + ControlAppText.OneLine(missing.Text, 120) + "')");

            // 2. Read-only plugin folder: the app opens, stays alive, refuses a command
            // with one plain line, and exits cleanly with no heartbeat left behind.
            var readOnly = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1614-readonly-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(readOnly);
            var changedMode = false;
            try
            {
                try
                {
                    if (OperatingSystem.IsWindows())
                    {
                        throw new PlatformNotSupportedException("Windows uses file attributes, not Unix modes.");
                    }

                    File.SetUnixFileMode(readOnly, UnixFileMode.UserRead | UnixFileMode.UserExecute |
                        UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                        UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                    changedMode = true;
                }
                catch (Exception)
                {
                    changedMode = false;
                }

                var readRun = RunHeadless(appDll, readOnly, null, new[] { "SEND next_song", "QUIT" }, 6000);
                var readOnlyRefused = readRun.Text.IndexOf("COMMAND fail", StringComparison.Ordinal) >= 0;
                var readOnlyQuit = readRun.Exited && readRun.ExitCode == 0;
                var noPresence = !File.Exists(Path.Combine(readOnly, "control", "app.txt"));
                if (!changedMode || OperatingSystem.IsWindows())
                {
                    Program.Check(readOnlyQuit && noPresence,
                        "companion app in a read-only plugin folder: stays alive and exits cleanly (not a permission case on this OS)");
                }
                else
                {
                    Program.Check(readOnlyQuit && readOnlyRefused && noPresence &&
                                  readRun.Text.IndexOf("READY ", StringComparison.Ordinal) >= 0,
                        "companion app in a read-only plugin folder: opens, refuses a command with one plain line, stays alive and exits cleanly with no heartbeat left (refused=" +
                        readOnlyRefused + ", quit=" + readOnlyQuit + ", presence left=" + !noPresence + ")");
                }

                // 3. Refused or unknown input never stops the app; it keeps reading status
                // lines and exits on QUIT.
                var bad = RunHeadless(appDll, readOnly, null, new[] { "not a command", "QUIT" }, 6000);
                Program.Check(bad.Exited && bad.ExitCode == 0 &&
                              bad.Text.IndexOf("ERROR unknown input", StringComparison.Ordinal) >= 0,
                    "companion app with a refused or unknown command line: answers with one plain line and keeps running until QUIT (exit " +
                    bad.ExitCode + ")");
            }
            finally
            {
                if (changedMode && !OperatingSystem.IsWindows())
                {
                    try
                    {
                        File.SetUnixFileMode(readOnly, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                    }
                    catch (Exception)
                    {
                    }
                }

                try
                {
                    if (Directory.Exists(readOnly))
                    {
                        Directory.Delete(readOnly, true);
                    }
                }
                catch (Exception)
                {
                }
            }

            // 4. Two copies and the game-closed path are covered with real processes by
            // RoundOneOneFiveSix44Check. Here the source proof shows the app still uses
            // the file-based control folder (no port or pipe that can be taken).
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var headless = Read("app", "LiftoffLyricsControl", "HeadlessProgram.cs");
            var session = Read("src", "LiftoffLyrics.Core", "ControlAppSession.cs");
            Program.Check(                          session.Contains("public static ControlAppInstanceLock Acquire(") &&
                          headless.Contains("ControlAppInstanceLock.Acquire(") &&
                          form.Contains("ControlAppPaths.CommandsFolder(pluginFolder)") &&
                          !headless.Contains("TcpListener") && !form.Contains("NamedPipeServerStream"),
                "companion app uses the plugin folder files and one instance lock per folder, with no port or pipe to be taken");
        }

        private sealed class AppRun
        {
            public bool Exited;
            public int ExitCode = -1;
            public string Text = string.Empty;
        }

        private static AppRun RunHeadless(string appDll, string pluginFolder, string marker, string[] inputs, int timeoutMs)
        {
            var result = new AppRun();
            var dotnet = Environment.ProcessPath;
            if (string.IsNullOrEmpty(dotnet) || !Path.GetFileNameWithoutExtension(dotnet)
                    .Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            {
                dotnet = "dotnet";
            }

            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = dotnet,
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                info.ArgumentList.Add(appDll);
                info.ArgumentList.Add("--headless");
                info.ArgumentList.Add("--plugin");
                info.ArgumentList.Add(pluginFolder);
                if (!string.IsNullOrEmpty(marker))
                {
                    info.ArgumentList.Add("--game-marker");
                    info.ArgumentList.Add(marker);
                }

                info.ArgumentList.Add("--poll-ms");
                info.ArgumentList.Add("100");
                using (var process = Process.Start(info))
                {
                    if (process == null)
                    {
                        return result;
                    }

                    var output = new StringBuilder();
                    var outputThread = new Thread(delegate()
                    {
                        try
                        {
                            string line;
                            while ((line = process.StandardOutput.ReadLine()) != null)
                            {
                                lock (output)
                                {
                                    output.AppendLine(line);
                                }

                                if (line.StartsWith("READY ", StringComparison.Ordinal))
                                {
                                    // Give the first state line a moment, then send the inputs.
                                    Thread.Sleep(150);
                                    for (var i = 0; i < inputs.Length; i++)
                                    {
                                        try
                                        {
                                            process.StandardInput.WriteLine(inputs[i]);
                                            process.StandardInput.Flush();
                                        }
                                        catch (Exception)
                                        {
                                        }
                                    }
                                }
                            }
                        }
                        catch (Exception)
                        {
                        }
                    });
                    outputThread.IsBackground = true;
                    outputThread.Start();
                    var errThread = new Thread(delegate()
                    {
                        try
                        {
                            process.StandardError.ReadToEnd();
                        }
                        catch (Exception)
                        {
                        }
                    });
                    errThread.IsBackground = true;
                    errThread.Start();

                    result.Exited = process.WaitForExit(timeoutMs);
                    if (!result.Exited)
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch (Exception)
                        {
                        }
                    }
                    else
                    {
                        result.ExitCode = process.ExitCode;
                    }

                    outputThread.Join(1000);
                    lock (output)
                    {
                        result.Text = output.ToString();
                    }
                }
            }
            catch (Exception exception)
            {
                result.Text = "ERROR " + exception.Message;
            }

            return result;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
