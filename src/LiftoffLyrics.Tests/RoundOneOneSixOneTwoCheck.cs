using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 checks before Thomas installs on Tuesday: a clean-folder install
    /// emulation from the real 1.161.1 zip, and the opt-in AI emphasis steps.
    /// No real network and no game are used.
    /// </summary>
    internal static class RoundOneOneSixOneTwoCheck
    {
        private const string ZipName = "LiftoffLyrics-1.161.1.zip";
        private const string ZipVersion = "1.161.1";
        private const string FakeKey = "gsk_1612_fake_secret_do_not_leak";
        private const string SampleLrc =
            "[00:01.00]WOW!! loud now here\n" +
            "[00:04.00]plain words number one here\n" +
            "[00:07.00]plain words number two here\n" +
            "[00:10.00]plain words number three here\n" +
            "[00:13.00]plain words number four here\n" +
            "[00:16.00]plain words number five here\n";

        public static void Run()
        {
            Program.Section("1.161.16 install emulation from 1.161.1 zip and AI emphasis safety");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.161.16 install emulation and AI emphasis safety");
            report.AppendLine();

            InstallEmulation(report);
            AiCases(report);
            AiOffChecks(report);

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "install-ai-1.161.16.txt"), report.ToString());
            Program.Note("wrote testout/install-ai-1.161.16.txt");
        }

        // ------------------------------------------------------------------ install

        private static void InstallEmulation(StringBuilder report)
        {
            var zipPath = Path.Combine("dist", ZipName);
            if (!File.Exists(zipPath))
            {
                Program.Skip("dist/" + ZipName + " is not present; install emulation skipped");
                return;
            }

            var bepInEx = FindBepInEx();
            if (bepInEx == null)
            {
                Program.Skip("BepInEx.dll 5.4 is not present; install emulation skipped");
                return;
            }

            var shell = FindPowerShell();
            if (shell == null)
            {
                Program.Skip("PowerShell is not present; install emulation skipped");
                return;
            }

            var root = Path.GetFullPath(Path.Combine("testout", "install-1.161.1"));
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            var package = Path.Combine(root, "unzipped");
            var game = Path.Combine(root, "game");
            Directory.CreateDirectory(Path.Combine(game, "BepInEx", "plugins"));
            Directory.CreateDirectory(Path.Combine(game, "BepInEx", "core"));
            ZipFile.ExtractToDirectory(zipPath, package);
            File.Copy(bepInEx, Path.Combine(game, "BepInEx", "core", "BepInEx.dll"));
            File.WriteAllText(Path.Combine(game, "winhttp.dll"), string.Empty);

            var names = new List<string>();
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                for (var i = 0; i < archive.Entries.Count; i++)
                {
                    var entry = archive.Entries[i];
                    if (!string.IsNullOrEmpty(entry.Name))
                    {
                        names.Add(entry.FullName.Replace('\\', '/'));
                    }
                }
            }

            var output = string.Empty;
            var errorOutput = string.Empty;
            var exitCode = -999;
            var timedOut = false;
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = shell,
                    WorkingDirectory = package,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                info.ArgumentList.Add("-NoProfile");
                info.ArgumentList.Add("-File");
                info.ArgumentList.Add(Path.Combine(package, "Install.ps1"));
                info.ArgumentList.Add("-GameDir");
                info.ArgumentList.Add(game);
                var dotnetRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT");
                var processPath = Environment.ProcessPath;
                var dotnetDir = string.Empty;
                if (!string.IsNullOrEmpty(processPath))
                {
                    var candidateDir = Path.GetDirectoryName(processPath);
                    if (!string.IsNullOrEmpty(candidateDir) &&
                        File.Exists(Path.Combine(candidateDir, "libhostfxr.so")))
                    {
                        dotnetDir = candidateDir;
                    }
                }

                if (string.IsNullOrEmpty(dotnetRoot) && dotnetDir.Length > 0)
                {
                    info.Environment["DOTNET_ROOT"] = dotnetDir;
                }

                if (dotnetDir.Length > 0)
                {
                    var childPath = info.Environment.ContainsKey("PATH")
                        ? info.Environment["PATH"]
                        : string.Empty;
                    if (childPath.IndexOf(dotnetDir, StringComparison.Ordinal) < 0)
                    {
                        info.Environment["PATH"] = dotnetDir + Path.PathSeparator + childPath;
                    }
                }

                using (var process = new Process { StartInfo = info })
                {
                    process.Start();
                    var outTask = process.StandardOutput.ReadToEndAsync();
                    var errTask = process.StandardError.ReadToEndAsync();
                    timedOut = !process.WaitForExit(60000);
                    if (timedOut)
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch (Exception)
                        {
                        }
                    }

                    output = outTask.Wait(5000) ? outTask.Result : string.Empty;
                    errorOutput = errTask.Wait(5000) ? errTask.Result : string.Empty;
                    exitCode = timedOut ? -999 : process.ExitCode;
                }
            }
            catch (Exception exception)
            {
                errorOutput = exception.GetType().Name + ": " + exception.Message;
            }

            report.AppendLine("Install command: " + shell + " Install.ps1 -GameDir " + game);
            report.AppendLine("Install exit code: " + exitCode + (timedOut ? " (timed out)" : string.Empty));
            foreach (var line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                report.AppendLine("  " + line);
            }

            if (errorOutput.Length > 0)
            {
                report.AppendLine("Install error output: " + errorOutput);
            }

            var installOk = exitCode == 0 &&
                            output.IndexOf("PASS  Verify: LiftoffLyrics " + ZipVersion, StringComparison.Ordinal) >= 0 &&
                            output.IndexOf("PASS  Done: Liftoff Lyrics " + ZipVersion, StringComparison.Ordinal) >= 0 &&
                            output.IndexOf("16 file(s) copied", StringComparison.Ordinal) >= 0 &&
                            output.IndexOf("FAIL", StringComparison.Ordinal) < 0;
            Program.Check(installOk,
                "clean-folder install emulation: the real " + ZipName + " unpacks into an empty game folder and Install.ps1 finishes with PASS Verify and PASS Done (exit " + exitCode + ")");

            var pluginRel = "BepInEx/plugins/LiftoffLyrics/";
            var rootDocs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "START-HERE.txt", "README.md", "SETTINGS.md", "QUICKSTART.md"
            };
            var copied = 0;
            var stayed = 0;
            var badPlacement = new List<string>();
            for (var i = 0; i < names.Count; i++)
            {
                var entry = names[i];
                var destRel = string.Empty;
                if (entry.StartsWith(pluginRel, StringComparison.OrdinalIgnoreCase))
                {
                    destRel = entry;
                }
                else if (rootDocs.Contains(entry) ||
                         (entry.StartsWith("docs/", StringComparison.OrdinalIgnoreCase) &&
                          entry.EndsWith(".md", StringComparison.OrdinalIgnoreCase)))
                {
                    destRel = pluginRel + "docs/" + Path.GetFileName(entry);
                }

                if (destRel.Length == 0)
                {
                    stayed++;
                    var source = Path.Combine(package, entry.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(source))
                    {
                        badPlacement.Add(entry + " (missing in unzipped folder)");
                    }

                    continue;
                }

                copied++;
                var sourcePath = Path.Combine(package, entry.Replace('/', Path.DirectorySeparatorChar));
                var destPath = Path.Combine(game, destRel.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(sourcePath) || !File.Exists(destPath) ||
                    !SameBytes(sourcePath, destPath))
                {
                    badPlacement.Add(entry + " -> " + destRel);
                }
            }

            var expectedCopied = 16;
            var expectedStayed = 13;
            Program.Check(names.Count == 29 && copied == expectedCopied && stayed == expectedStayed &&
                          badPlacement.Count == 0 && File.Exists(Path.Combine(package, "INSTALL.bat")) &&
                          File.Exists(Path.Combine(package, "INSTALL.txt")) &&
                          File.Exists(Path.Combine(package, "INSTALL_1.161.1.md")) &&
                          File.Exists(Path.Combine(package, "Collect.bat")) &&
                          File.Exists(Path.Combine(package, "Verify.bat")) &&
                          File.Exists(Path.Combine(package, "UNINSTALL.bat")) &&
                          File.Exists(Path.Combine(package, "SourceCheck.exe")),
                "all 29 zip entries are accounted for: 16 copied files match the zip byte for byte at " +
                "BepInEx/plugins/LiftoffLyrics (6 plugin files, the sample lyric and docs) and 13 installer, " +
                "collector and root files stay in the unzipped folder" +
                (badPlacement.Count > 0 ? " (bad: " + string.Join(", ", badPlacement.ToArray()) + ")" : string.Empty));

            var pluginFolder = Path.Combine(game, "BepInEx", "plugins", "LiftoffLyrics");
            var musicFolder = Path.Combine(pluginFolder, "Music");
            var backupFound = false;
            var bepDir = Path.Combine(game, "BepInEx");
            if (Directory.Exists(bepDir))
            {
                var backups = Directory.GetDirectories(bepDir, "LiftoffLyrics-backup-*");
                for (var i = 0; i < backups.Length; i++)
                {
                    if (File.Exists(Path.Combine(backups[i], "manifest.txt")))
                    {
                        backupFound = true;
                    }
                }
            }

            Program.Check(Directory.Exists(musicFolder) &&
                          Directory.GetFileSystemEntries(musicFolder).Length == 0 &&
                          Directory.Exists(Path.Combine(pluginFolder, "lyrics")) &&
                          File.Exists(Path.Combine(pluginFolder, "lyrics", "example.lrc")) &&
                          File.Exists(Path.Combine(pluginFolder, "LiftoffLyrics.dll")) &&
                          File.Exists(Path.Combine(pluginFolder, "LiftoffLyricsControl.exe")) &&
                          backupFound,
                "the installed plugin folder holds the six plugin files, docs, the sample lyric and an empty Music folder; the dated backup sits outside the plugin folder");

            var installedDllPath = Path.Combine(pluginFolder, "LiftoffLyrics.dll");
            var installedAppPath = Path.Combine(pluginFolder, "LiftoffLyricsControl.exe");
            var installedSourcePath = Path.Combine(pluginFolder, "SourceCheck.exe");
            var dllVersion = File.Exists(installedDllPath) ? FileVersionInfo.GetVersionInfo(installedDllPath).FileVersion : string.Empty;
            var appVersion = File.Exists(installedAppPath) ? FileVersionInfo.GetVersionInfo(installedAppPath).FileVersion : string.Empty;
            var sourceVersion = File.Exists(installedSourcePath) ? FileVersionInfo.GetVersionInfo(installedSourcePath).FileVersion : string.Empty;
            var dllProduct = File.Exists(installedDllPath) ? FileVersionInfo.GetVersionInfo(installedDllPath).ProductVersion : string.Empty;
            var appProduct = File.Exists(installedAppPath) ? FileVersionInfo.GetVersionInfo(installedAppPath).ProductVersion : string.Empty;
            var watcher = File.Exists(Path.Combine(pluginFolder, "MediaWatcher.ps1"))
                ? File.ReadAllText(Path.Combine(pluginFolder, "MediaWatcher.ps1"))
                : string.Empty;
            var zipFileVersion = ZipVersionFromName(ZipName);
            Program.Check(NormalizeVersion(dllVersion) == zipFileVersion &&
                          NormalizeVersion(appVersion) == zipFileVersion &&
                          NormalizeVersion(sourceVersion) == zipFileVersion &&
                          ProductMatches(dllProduct, zipFileVersion) &&
                          ProductMatches(appProduct, zipFileVersion) &&
                          watcher.IndexOf("$WatcherVersion = \"" + zipFileVersion + "\"", StringComparison.Ordinal) >= 0,
                "installed LiftoffLyrics.dll (" + dllVersion + "), LiftoffLyricsControl.exe (" +
                appVersion + "), SourceCheck.exe and MediaWatcher all report " + zipFileVersion +
                ", the same version as the zip name");

            var location = ControlAppPaths.FromExplicitFolder(pluginFolder, package);
            Program.Check(location != null && location.Found &&
                          string.Equals(location.PluginFolder, pluginFolder, StringComparison.OrdinalIgnoreCase),
                "the companion app finds the installed plugin folder at BepInEx/plugins/LiftoffLyrics");

            // Protocol 2 handshake on the installed folder: bridge writes a status file
            // the real app reader accepts, and the bridge accepts a protocol 2 command.
            var notes = new List<string>();
            var applied = new List<string>();
            var statusPath = ControlAppPaths.StatusPath(pluginFolder);
            var commandsFolder = ControlAppPaths.CommandsFolder(pluginFolder);
            var now = 1000.0;
            ControlStatusReadResult read = null;
            var bridge = new ControlBridge(pluginFolder);
            try
            {
                bridge.Tick(now, delegate
                {
                    return new ControlStatus
                    {
                        Version = zipFileVersion,
                        UpdatedUnix = now,
                        Song = "Install handshake",
                        Source = "Local file",
                        Playing = true
                    };
                }, delegate(ControlCommand command)
                {
                    applied.Add(command.Action + "|" + command.Key + "|" + command.Value + "|" + command.AppVersion);
                    return true;
                }, notes.Add);

                var deadline = DateTime.UtcNow.AddSeconds(3);
                while (DateTime.UtcNow < deadline)
                {
                    read = ControlStatusReader.Read(statusPath, now + 0.2);
                    if (read != null && read.State == ControlStatusReadState.Ok)
                    {
                        break;
                    }

                    Thread.Sleep(25);
                }

                var setCommand = new ControlCommand
                {
                    Action = ControlProtocol.Set,
                    Key = ControlSettings.GhostLineKey,
                    Value = "off",
                    AppVersion = zipFileVersion
                };
                Directory.CreateDirectory(commandsFolder);
                File.WriteAllText(Path.Combine(commandsFolder, "cmd-0001-install.cmd"),
                    ControlProtocol.FormatCommand(setCommand), new UTF8Encoding(false));
                for (var tick = 0; tick < 4 && applied.Count == 0; tick++)
                {
                    now += 1.0;
                    bridge.Tick(now, null, delegate(ControlCommand c)
                    {
                        applied.Add(c.Action + "|" + c.Key + "|" + c.Value + "|" + c.AppVersion);
                        return true;
                    }, notes.Add);
                }
            }
            finally
            {
                bridge.Dispose();
            }

            var rawStatus = File.Exists(statusPath) ? File.ReadAllText(statusPath) : string.Empty;
            Program.Check(ControlProtocol.ProtocolVersion == 2 &&
                          read != null && read.State == ControlStatusReadState.Ok &&
                          read.Status != null && read.Status.Protocol == 2 &&
                          read.Status.Version == zipFileVersion &&
                          rawStatus.IndexOf("protocol=2\n", StringComparison.Ordinal) >= 0 &&
                          applied.Count == 1 &&
                          applied[0] == "set|" + ControlSettings.GhostLineKey + "|off|" + zipFileVersion &&
                          notes.Count == 0,
                "control protocol 2 handshakes on the installed folder: the bridge writes protocol=2 status with plugin " +
                zipFileVersion + ", the app reader accepts it, and a protocol 2 set command is applied once");
        }

        private static bool SameBytes(string a, string b)
        {
            try
            {
                var left = File.ReadAllBytes(a);
                var right = File.ReadAllBytes(b);
                if (left.Length != right.Length)
                {
                    return false;
                }

                for (var i = 0; i < left.Length; i++)
                {
                    if (left[i] != right[i])
                    {
                        return false;
                    }
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string FindBepInEx()
        {
            var candidates = new[]
            {
                Path.Combine("tools", "refs", "lib", "BepInEx.dll"),
                Path.Combine("src", "LiftoffLyrics.E2E", "bin", "Release", "net8.0", "BepInEx.dll")
            };
            for (var i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                {
                    try
                    {
                        var info = FileVersionInfo.GetVersionInfo(candidates[i]);
                        if ((info.FileVersion ?? string.Empty).StartsWith("5.4", StringComparison.Ordinal))
                        {
                            return candidates[i];
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            return null;
        }

        private static string FindPowerShell()
        {
            var fromEnv = Environment.GetEnvironmentVariable("LIFTOFF_PWSH");
            if (!string.IsNullOrEmpty(fromEnv) && File.Exists(fromEnv))
            {
                return fromEnv;
            }

            var tempCandidate = Path.Combine(Path.GetTempPath(), "pwsh", "pwsh");
            if (File.Exists(tempCandidate))
            {
                return tempCandidate;
            }

            var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            var dirs = path.Split(Path.PathSeparator);
            var names = new[] { "pwsh", "pwsh.exe", "powershell", "powershell.exe" };
            for (var d = 0; d < dirs.Length; d++)
            {
                if (dirs[d].Length == 0)
                {
                    continue;
                }

                for (var n = 0; n < names.Length; n++)
                {
                    try
                    {
                        var full = Path.Combine(dirs[d], names[n]);
                        if (File.Exists(full))
                        {
                            return full;
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            return null;
        }

        private static string ZipVersionFromName(string name)
        {
            var stem = Path.GetFileNameWithoutExtension(name ?? string.Empty);
            var prefix = "LiftoffLyrics-";
            return stem.StartsWith(prefix, StringComparison.Ordinal) ? stem.Substring(prefix.Length) : string.Empty;
        }

        private static bool ProductMatches(string productVersion, string version)
        {
            if (string.IsNullOrEmpty(productVersion))
            {
                return false;
            }

            var plus = productVersion.IndexOf('+');
            var clean = plus >= 0 ? productVersion.Substring(0, plus) : productVersion;
            return NormalizeVersion(clean) == version;
        }

        private static string NormalizeVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var parts = new List<string>(text.Trim().Split('.'));
            while (parts.Count > 3 && parts[parts.Count - 1] == "0")
            {
                parts.RemoveAt(parts.Count - 1);
            }

            return string.Join(".", parts.ToArray());
        }

        // ------------------------------------------------------------------ AI cases

        private static void AiCases(StringBuilder report)
        {
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var oldPost = EmphasisAi.Post;
            var temp = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1612-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            var appDataEmpty = Path.Combine(temp, "appdata-empty");
            var appDataKey = Path.Combine(temp, "appdata-key");
            var keyFolder = Path.Combine(appDataKey, "LiftoffLyrics");
            Directory.CreateDirectory(appDataEmpty);
            Directory.CreateDirectory(keyFolder);
            var keyPath = Path.Combine(keyFolder, "groq.key");
            var messages = new List<string>();
            var allNoLeak = true;
            var allNoCrash = true;
            try
            {
                // 1. Missing key.
                Environment.SetEnvironmentVariable("APPDATA", appDataEmpty);
                var path = NewLyric(temp, "missing");
                var postCalls = 0;
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    postCalls++;
                    response = string.Empty;
                    error = "network error";
                    return false;
                };
                var missingOk = RunCase(path, "missing", ref postCalls, ref allNoCrash, ref allNoLeak, messages);
                Program.Check(missingOk && postCalls == 0,
                    "AI path with a missing key: returns one short plain message, makes no network call, writes no " +
                    ".emph file and leaves rule-based emphasis exactly the same");

                // 2. Empty key file.
                File.WriteAllText(keyPath, string.Empty);
                Environment.SetEnvironmentVariable("APPDATA", appDataKey);
                path = NewLyric(temp, "empty");
                postCalls = 0;
                var emptyOk = RunCase(path, "empty file", ref postCalls, ref allNoCrash, ref allNoLeak, messages);
                Program.Check(emptyOk && postCalls == 0,
                    "AI path with an empty key file: returns one short plain message, makes no network call, writes no " +
                    ".emph file and leaves rule-based emphasis exactly the same");

                // 3. Key file with trailing whitespace and a newline. The key is trimmed
                // before the call, and a failed call still gives one plain error.
                File.WriteAllText(keyPath, FakeKey + " \t\r\n\n");
                var resolved = EmphasisAi.ResolveKey();
                path = NewLyric(temp, "trailing");
                postCalls = 0;
                var sentKey = string.Empty;
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    postCalls++;
                    sentKey = key;
                    response = string.Empty;
                    error = "network error";
                    return false;
                };
                var trailingOk = RunCase(path, "trailing whitespace", ref postCalls, ref allNoCrash, ref allNoLeak, messages);
                Program.Check(trailingOk && resolved == FakeKey && sentKey == FakeKey && postCalls == 1,
                    "AI path with a key file with trailing spaces and newlines: the key is trimmed to the exact key, " +
                    "one plain error is shown when the call fails, no key leaks and rule-based emphasis stays the same");

                // 4. Unreachable endpoint: call the real HTTP client against a closed local port.
                File.WriteAllText(keyPath, FakeKey + "\n");
                path = NewLyric(temp, "unreachable");
                postCalls = 0;
                MethodInfo postJson = null;
                try
                {
                    postJson = typeof(EmphasisAi).GetMethod("PostJson",
                        BindingFlags.NonPublic | BindingFlags.Static);
                }
                catch (Exception)
                {
                }

                var port = 1;
                try
                {
                    var listener = new TcpListener(IPAddress.Loopback, 0);
                    listener.Start();
                    port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    listener.Stop();
                }
                catch (Exception)
                {
                }

                var closedUrl = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) +
                                "/openai/v1/chat/completions";
                var returnedError = string.Empty;
                var returnedResponse = string.Empty;
                var sentToReal = string.Empty;
                var realOk = false;
                if (postJson != null)
                {
                    EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                    {
                        postCalls++;
                        sentToReal = key;
                        try
                        {
                            var args = new object[] { closedUrl, key, body, null, null };
                            realOk = (bool)postJson.Invoke(null, args);
                            response = args[3] as string ?? string.Empty;
                            error = args[4] as string ?? string.Empty;
                        }
                        catch (Exception exception)
                        {
                            response = string.Empty;
                            error = "network error";
                            returnedResponse = exception.GetType().Name;
                        }

                        returnedResponse = response;
                        returnedError = error;
                        return realOk;
                    };
                }

                var watch = Stopwatch.StartNew();
                var unreachableOk = RunCase(path, "unreachable endpoint", ref postCalls, ref allNoCrash, ref allNoLeak, messages);
                watch.Stop();
                Program.Check(postJson != null && unreachableOk && postCalls == 1 && sentToReal == FakeKey &&
                              !realOk && returnedError == "network error" &&
                              returnedResponse.IndexOf(FakeKey, StringComparison.Ordinal) < 0 &&
                              returnedError.IndexOf(FakeKey, StringComparison.Ordinal) < 0 &&
                              watch.Elapsed.TotalSeconds < 15.0,
                    "AI path with an unreachable endpoint: the real HTTP client fails quickly with one short plain " +
                    "error, never crashes or names the key, writes no .emph file and keeps rule-based emphasis");

                allNoLeak = allNoLeak &&
                             !ContainsKeyInFolder("testout", FakeKey) &&
                             !ContainsKeyInFolder("logs", FakeKey);
                Program.Check(allNoLeak && allNoCrash && messages.Count == 4,
                    "AI error cases write the key nowhere: no message, response, log or exported .json/.txt holds it, " +
                    "and every case returned a short single-line message ending with rule-based emphasis is used");

                report.AppendLine("AI messages:");
                for (var i = 0; i < messages.Count; i++)
                {
                    report.AppendLine("  " + messages[i]);
                }
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
                try
                {
                    if (Directory.Exists(temp))
                    {
                        Directory.Delete(temp, true);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static string NewLyric(string root, string name)
        {
            var folder = Path.Combine(root, name);
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "Check - Song.lrc");
            File.WriteAllText(path, SampleLrc, new UTF8Encoding(false));
            return path;
        }

        private static bool RunCase(string lyricPath, string label, ref int postCalls, ref bool noCrash,
            ref bool noLeak, List<string> messages)
        {
            string message = string.Empty;
            var callOk = false;
            try
            {
                callOk = EmphasisAi.MakeMarksFromFile(lyricPath, out message);
            }
            catch (Exception exception)
            {
                noCrash = false;
                message = exception.GetType().Name + ": " + exception.Message;
            }

            message = message ?? string.Empty;
            messages.Add(label + ": " + message);
            var singleLine = message.Length > 0 && message.Length <= 160 &&
                             message.IndexOf('\n') < 0 && message.IndexOf('\r') < 0 &&
                             message.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) < 0;
            var plainError = !callOk && singleLine &&
                             message.IndexOf("rule-based emphasis is used", StringComparison.Ordinal) >= 0;
            var noFiles = !File.Exists(EmphasisExport.JsonPathFor(lyricPath)) &&
                          !File.Exists(EmphasisExport.TxtPathFor(lyricPath));
            var noKeyInMessage = message.IndexOf(FakeKey, StringComparison.Ordinal) < 0;
            var rulesOk = RuleBasedUnchanged(lyricPath);
            if (!plainError || !noFiles || !noKeyInMessage)
            {
                noLeak = false;
            }

            return plainError && noFiles && noKeyInMessage && rulesOk;
        }

        private static bool RuleBasedUnchanged(string lyricPath)
        {
            var track = LyricFormat.Parse(SampleLrc, lyricPath, 3.0).Finish();
            var read = EmphasisFile.LoadForTrack(track, lyricPath);
            var rules = Emphasis.Analyse(track);
            var plan = Emphasis.For(track);
            if (read.Found || plan == null || plan.Source != "rules" ||
                plan.EmphasisedWords != rules.EmphasisedWords || rules.EmphasisedWords < 1 ||
                plan.Lines.Length != rules.Lines.Length)
            {
                return false;
            }

            for (var l = 0; l < rules.Lines.Length; l++)
            {
                var left = plan.Lines[l];
                var right = rules.Lines[l];
                if (left == null || right == null || left.Length != right.Length)
                {
                    return false;
                }

                for (var w = 0; w < right.Length; w++)
                {
                    if (left[w].Tier != right[w].Tier ||
                        left[w].Kind != right[w].Kind ||
                        left[w].Fx != right[w].Fx ||
                        left[w].Hue != right[w].Hue ||
                        left[w].Score != right[w].Score ||
                        left[w].IsEmphasised != right[w].IsEmphasised ||
                        left[w].ColourHex != right[w].ColourHex ||
                        Math.Abs(left[w].HeightScale - right[w].HeightScale) > 1e-9 ||
                        Math.Abs(left[w].GasWhiteMix - right[w].GasWhiteMix) > 1e-9)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool ContainsKeyInFolder(string root, string key)
        {
            if (!Directory.Exists(root))
            {
                return false;
            }

            try
            {
                var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
                for (var i = 0; i < files.Length; i++)
                {
                    var info = new FileInfo(files[i]);
                    if (info.Length > 2000000)
                    {
                        continue;
                    }

                    var ext = Path.GetExtension(files[i]).ToLowerInvariant();
                    if (ext != ".txt" && ext != ".json" && ext != ".log" && ext != ".md" &&
                        ext != ".cfg" && ext != ".lrc" && ext != ".key")
                    {
                        continue;
                    }

                    if (File.ReadAllText(files[i]).IndexOf(key, StringComparison.Ordinal) >= 0)
                    {
                        return true;
                    }
                }
            }
            catch (Exception)
            {
            }

            return false;
        }

        // ------------------------------------------------------------------ AI off

        private static void AiOffChecks(StringBuilder report)
        {
            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var headless = Read("app", "LiftoffLyricsControl", "HeadlessProgram.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
            var defaultStatus = new ControlStatus();
            var defaultText = ControlProtocol.FormatStatus(defaultStatus);
            ControlStatus parsed;
            string problem;
            var parsedOk = ControlProtocol.TryParseStatus(defaultText, out parsed, out problem);
            Program.Check(ControlSettings.AiEmphasisDefault == false &&
                          ControlSettings.AiEmphasisKey == "ai_emphasis" &&
                          defaultStatus.AiEmphasis == false &&
                          parsedOk && parsed != null && !parsed.AiEmphasis &&
                          defaultText.IndexOf("ai_emphasis=on", StringComparison.Ordinal) < 0 &&
                          settings.IndexOf("config.Bind(style, \"AI emphasis (uses Groq)\", false", StringComparison.Ordinal) >= 0 &&
                          form.IndexOf("_chkAiEmphasis.Checked = ControlSettings.AiEmphasisDefault", StringComparison.Ordinal) >= 0,
                "AI emphasis is off by default in config, app and status, and an off status never sends ai_emphasis=on");

            var methodStart = form.IndexOf("private void RunMakeAiMarks()", StringComparison.Ordinal);
            var methodEnd = methodStart >= 0
                ? form.IndexOf("private void CycleDwell()", methodStart, StringComparison.Ordinal)
                : -1;
            var methodBody = methodStart >= 0 && methodEnd > methodStart
                ? form.Substring(methodStart, methodEnd - methodStart)
                : string.Empty;
            var guardAt = methodBody.IndexOf("if (!_lastStatus.AiEmphasis)", StringComparison.Ordinal);
            var guardReturn = guardAt >= 0 ? methodBody.IndexOf("return;", guardAt, StringComparison.Ordinal) : -1;
            var callAt = methodBody.IndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal);
            var firstAi = form.IndexOf("EmphasisAi.", StringComparison.Ordinal);
            // The Look tab also reads and saves the Groq key; neither path calls Groq.
            var firstAiOk = firstAi == form.IndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal) ||
                            firstAi == form.IndexOf("EmphasisAi.ResolveKey(", StringComparison.Ordinal);
            Program.Check(guardAt >= 0 && guardReturn > guardAt && callAt > guardReturn && firstAiOk &&
                          methodBody.IndexOf("turn on AI emphasis", StringComparison.Ordinal) >= 0 &&
                          form.IndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal) ==
                              form.LastIndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal) &&
                          headless.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                          runtime.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                          plugin.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                          plugin.IndexOf("HttpWebRequest", StringComparison.Ordinal) < 0 &&
                          plugin.IndexOf("api.groq.com", StringComparison.Ordinal) < 0,
                "with AI emphasis off the Make AI marks button returns before any Groq call; the plugin, runtime and headless app never touch the Groq path");

            // Behavioral check on the default-off path: with a status parsed from a
            // default control file, loading and running the rule-based emphasis path
            // touches no network handler and writes no .emph files.
            var oldPost = EmphasisAi.Post;
            var calls = 0;
            try
            {
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    calls++;
                    response = string.Empty;
                    error = "network error";
                    return false;
                };
                var path = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1612-off-" +
                                                     Guid.NewGuid().ToString("N") + ".lrc");
                File.WriteAllText(path, SampleLrc, new UTF8Encoding(false));
                try
                {
                    var track = LyricFormat.Parse(SampleLrc, path, 3.0).Finish();
                    var read = EmphasisFile.LoadForTrack(track, path);
                    var plan = Emphasis.For(track);
                    Program.Check(read.Found == false && plan != null && plan.Source == "rules" &&
                                  plan.EmphasisedWords >= 1 && calls == 0 &&
                                  !File.Exists(EmphasisExport.JsonPathFor(path)) &&
                                  !File.Exists(EmphasisExport.TxtPathFor(path)),
                        "AI emphasis off: the default status stays off, the rule-based emphasis loads, no .emph file is made and no network call is made");
                }
                finally
                {
                    try
                    {
                        if (File.Exists(path))
                        {
                            File.Delete(path);
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            finally
            {
                EmphasisAi.Post = oldPost;
            }

            report.AppendLine("AI off: default false; guarded Make AI marks call; no network call made");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
