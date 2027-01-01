using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.85 checks: mixed install and protocol, old leftovers, release zip hash and
    /// the app version mismatch warning.
    /// </summary>
    internal static class RoundOneOneFiveSix40Check
    {
        public static void Run()
        {
            Program.Section("1.161.85 mixed install, old leftovers, zip hash and version warning checks");
            MixedProtocolRejectsBeforeAnyChange();
            OldLeftoversAreNotTrusted();
            ReleaseZipUnpacksCleanWithMatchingHash();
            AppShowsVersionsAndWarnsOnMismatch();
            InstallDocHasCurrentSteps();
        }

        private static void MixedProtocolRejectsBeforeAnyChange()
        {
            ControlCommand command;
            string problem;
            var oldCommand = "protocol=1\napp_version=1.156.39\naction=set\nkey=word_height\nvalue=0.60\n";
            Program.Check(ControlProtocol.ProtocolVersion == 2 &&
                          ControlProtocol.AppVersion == "1.161.85" &&
                          !ControlProtocol.TryParseCommand(oldCommand, out command, out problem) &&
                          command == null &&
                          problem.Contains("protocol 1 is older than") &&
                          problem.Contains("plugin 1.161.85") &&
                          problem.Contains("control app is 1.156.39"),
                "an old protocol 1 command from app 1.156.39 is rejected before any change with one plain message naming both versions");

            var oldNoVersion = "protocol=1\naction=set\nkey=word_height\nvalue=0.60\n";
            Program.Check(!ControlProtocol.TryParseCommand(oldNoVersion, out command, out problem) &&
                          problem.Contains("plugin 1.161.85") &&
                          problem.Contains("control app version is not stated"),
                "an old app command with no app version still names the plugin and says the app version is not stated");

            var unknown = "protocol=9\napp_version=9.9.9\naction=nudge\nvalue=0.1\n";
            Program.Check(!ControlProtocol.TryParseCommand(unknown, out command, out problem) &&
                          problem.Contains("protocol 9 is unknown to") &&
                          problem.Contains("plugin 1.161.85") &&
                          problem.Contains("control app is 9.9.9"),
                "an unknown protocol command is rejected with one plain message naming both versions");

            var sent = new ControlCommand { Action = ControlProtocol.Set, Key = "ghost_line", Value = "off" };
            sent.AppVersion = ControlProtocol.AppVersion;
            var sentText = ControlProtocol.FormatCommand(sent);
            ControlCommand parsed;
            Program.Check(sentText.Contains("protocol=2\n") &&
                          sentText.Contains("app_version=1.161.85\n") &&
                          ControlProtocol.TryParseCommand(sentText, out parsed, out problem) &&
                          parsed != null && parsed.AppVersion == "1.161.85",
                "the new app sends protocol 2 and its own version, and the plugin accepts it");

            // The bridge never calls apply for an old command, and it writes nothing to the
            // settings or .emph files. One note line is logged.
            var root = Temp("mixed");
            try
            {
                var commands = Path.Combine(root, "control", "commands");
                Directory.CreateDirectory(commands);
                var settings = Path.Combine(root, "com.freebuff.liftofflyrics.cfg");
                var emph = Path.Combine(root, "song.emph.json");
                File.WriteAllText(settings, "Setting = Saved\n");
                File.WriteAllText(emph, "{\"version\":1,\"marks\":[{\"line\":0,\"word\":0,\"effect\":\"accent\"}]}");
                File.WriteAllText(Path.Combine(commands, "cmd-0001-old.cmd"), oldCommand);
                var applied = 0;
                var notes = new List<string>();
                var bridge = new ControlBridge(root);
                bridge.Tick(1000.0, null, delegate(ControlCommand c)
                {
                    applied++;
                    return true;
                }, line => notes.Add(line));
                Program.Check(applied == 0 && notes.Count == 1 &&
                              notes[0].IndexOf("Control command ignored", StringComparison.Ordinal) >= 0 &&
                              notes[0].IndexOf("protocol 1 is older than", StringComparison.Ordinal) >= 0 &&
                              notes[0].IndexOf("plugin 1.161.85", StringComparison.Ordinal) >= 0 &&
                              notes[0].IndexOf("control app is 1.156.39", StringComparison.Ordinal) >= 0 &&
                              File.ReadAllText(settings) == "Setting = Saved\n" &&
                              File.ReadAllText(emph).Contains("\"effect\":\"accent\""),
                    "the plugin bridge rejects an old command with one plain log line and never touches settings or .emph files");
            }
            finally
            {
                Cleanup(root);
            }

            // New app with old plugin 1.156.39: old status file protocol 1 is rejected with
            // both versions, and its settings are not applied.
            root = Temp("status");
            try
            {
                var statusPath = Path.Combine(root, "status.txt");
                var oldStatus = ControlProtocol.FormatStatus(new ControlStatus
                {
                    Version = "1.156.39",
                    UpdatedUnix = 2000.0,
                    Song = "Old Plugin Song"
                }).Replace("protocol=2", "protocol=1");
                File.WriteAllText(statusPath, oldStatus);
                var result = ControlStatusReader.Read(statusPath, 2000.5);
                Program.Check(result != null && result.State == ControlStatusReadState.Invalid &&
                              result.Status == null &&
                              result.Message.Contains("Protocol 1 from plugin 1.156.39 is older than") &&
                              result.Message.Contains("this app 1.161.85 (protocol 2)") &&
                              result.Message.Contains("Use one release for the mod and the app."),
                    "the new app rejects an old protocol 1 status with one plain message naming plugin 1.156.39 and app 1.161.85, and applies nothing");

                var missingProtocol = oldStatus.Replace("protocol=1\n", string.Empty);
                File.WriteAllText(statusPath, missingProtocol);
                var missing = ControlStatusReader.Read(statusPath, 2000.5);
                Program.Check(missing != null && missing.State == ControlStatusReadState.Invalid &&
                              missing.Status == null && missing.Message.Contains("Protocol is missing from plugin 1.156.39") &&
                              missing.Message.Contains("This app is 1.161.85 and uses protocol 2"),
                    "a status with no protocol is rejected with one plain message naming both versions");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void OldLeftoversAreNotTrusted()
        {
            var current = NowPlayingFile.Format(new NowPlayingSnapshot
            {
                Title = "Current Song", Artist = "Current Artist", UpdatedUnix = 1000.0
            });
            var old = "title=Old Song\nartist=Old Artist\nposition=12\nduration=200\nplaying=1\nupdated=1000.0\n";
            Program.Check(NowPlayingFile.HasCurrentWatcherMarker(current) &&
                          !NowPlayingFile.HasCurrentWatcherMarker(old) &&
                          current.StartsWith(NowPlayingFile.WatcherMarkerPrefix + "1.161.85\n", StringComparison.Ordinal) &&
                          NowPlayingFile.Parse(old).Title == "Old Song",
                "only a watcher file with the current 1.161.85 marker is trusted, while old files still parse as data only");

            var watcher = Read("src", "LiftoffLyrics", "MediaWatcher.ps1");
            var mediaSource = Read("src", "LiftoffLyrics", "MediaSource.cs");
            Program.Check(watcher.StartsWith("# Liftoff Lyrics MediaWatcher 1.161.85", StringComparison.Ordinal) &&
                          watcher.Contains("$WatcherVersion = \"1.161.85\"") &&
                          watcher.Contains("# liftofflyrics-watcher=$WatcherVersion") &&
                          mediaSource.Contains("private const string WatcherHeader = \"# Liftoff Lyrics MediaWatcher \"") &&
                          mediaSource.Contains("scriptText.IndexOf(WatcherHeader + ControlProtocol.AppVersion") &&
                          mediaSource.Contains("if (!scriptCurrent)") &&
                          mediaSource.Contains("Media: ignored old or wrong ") &&
                          mediaSource.Contains("if (!NowPlayingFile.HasCurrentWatcherMarker(raw))"),
                "the current MediaWatcher.ps1 names 1.161.85, and the plugin never starts an old script or trusts an old nowplaying.txt");

            var install = Read("Install.ps1");
            Program.Check(install.Contains("$oldStale = ($oldFile.Name -match '(?i)^sync')") &&
                          install.Contains("\".dll\", \".exe\", \".ps1\", \".bat\", \".cmd\", \".bundle\", \".manifest\"") &&
                          install.Contains("\".tmp\", \".temp\", \".partial\", \".part\", \".new\", \".old\", \".yml\", \".yaml\"") &&
                          install.Contains("$legacyPaths.Add($oldFile.FullName)") &&
                          install.Contains("Remove-Item -LiteralPath $legacyPath -Force") &&
                          install.Contains("if ($seenRel.Contains($oldRel) -or (Test-ProtectedRelativePath $oldRel)) { continue }"),
                "the installer backs up and removes old helpers, old DLLs/EXEs, temp or partial files and leftover sync scripts while protecting user files");

            var verify = Read("Verify.ps1");
            Program.Check(verify.Contains("\"SourceCheck version\"") &&
                          verify.Contains("\"SourceCheck report version\"") &&
                          verify.Contains("Liftoff Lyrics SourceCheck\\s+([^\\s]+)") &&
                          verify.Contains("old report ") &&
                          verify.Contains("does not match package "),
                "Verify checks the installed SourceCheck.exe version and the report version, so an old SourceCheck report is not trusted as a PASS");

            var program = Read("tools", "SourceCheck", "Program.cs");
            Program.Check(program.Contains("Version = \"1.161.85\"") &&
                          program.Contains("Liftoff Lyrics SourceCheck \" + Version"),
                "the current SourceCheck.exe names version 1.161.85 in its report");
        }

        private static void ReleaseZipUnpacksCleanWithMatchingHash()
        {
            var manifest = File.ReadAllLines("RELEASE-FILES.txt")
                .Select(l => l.Trim()).Where(l => l.Length > 0).OrderBy(l => l, StringComparer.Ordinal).ToList();
            var zipPath = Path.Combine("dist", "LiftoffLyrics-1.161.85.zip");
            if (!File.Exists(zipPath))
            {
                Program.Skip("dist/LiftoffLyrics-1.161.85.zip is not present here; zip unpack and hash check skipped");
                return;
            }

            var root = Temp("zip");
            try
            {
                var unpacked = Path.Combine(root, "unpacked");
                ZipFile.ExtractToDirectory(zipPath, unpacked);
                var actual = Directory.GetFiles(unpacked, "*", SearchOption.AllDirectories)
                    .Select(p => p.Substring(unpacked.Length + 1).Replace('\\', '/'))
                    .OrderBy(p => p, StringComparer.Ordinal).ToList();
                var allFilesExist = actual.Count == 29 && actual.SequenceEqual(manifest, StringComparer.Ordinal) &&
                                    actual.All(p => new FileInfo(Path.Combine(unpacked,
                                        p.Replace('/', Path.DirectorySeparatorChar))).Length > 0);
                var noForbidden = !actual.Any(p =>
                    p.EndsWith(".key", StringComparison.OrdinalIgnoreCase) ||
                    p.IndexOf(".key", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    p.StartsWith("testout/", StringComparison.OrdinalIgnoreCase) ||
                    p.StartsWith("bin/", StringComparison.OrdinalIgnoreCase) ||
                    p.StartsWith("obj/", StringComparison.OrdinalIgnoreCase) ||
                    p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                    p.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
                    p.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) ||
                    p.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) ||
                    p.EndsWith(".yml", StringComparison.OrdinalIgnoreCase) ||
                    p.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase) ||
                    (p.StartsWith("sync", StringComparison.OrdinalIgnoreCase) &&
                     (p.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase) ||
                      p.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) ||
                      p.EndsWith(".bat", StringComparison.OrdinalIgnoreCase))) ||
                    p.EndsWith(".user", StringComparison.OrdinalIgnoreCase));
                var unpackedDll = Path.Combine(unpacked, "BepInEx", "plugins", "LiftoffLyrics", "LiftoffLyrics.dll");
                var builtDll = Path.Combine("src", "LiftoffLyrics", "bin", "Release", "netstandard2.1", "LiftoffLyrics.dll");
                var hashMatch = File.Exists(unpackedDll) && File.Exists(builtDll) &&
                                string.Equals(Sha256(unpackedDll), Sha256(builtDll), StringComparison.OrdinalIgnoreCase);
                var shippedBinaries = new[]
                {
                    "BepInEx/plugins/LiftoffLyrics/LiftoffLyrics.dll",
                    "BepInEx/plugins/LiftoffLyrics/LiftoffLyricsControl.exe",
                    "BepInEx/plugins/LiftoffLyrics/SourceCheck.exe",
                    "SourceCheck.exe"
                };
                var cleanDebug = true;
                var dirtyBinary = string.Empty;
                for (var i = 0; i < shippedBinaries.Length; i++)
                {
                    var binaryPath = Path.Combine(unpacked, shippedBinaries[i].Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(binaryPath) || !HasCleanDebugPaths(binaryPath))
                    {
                        cleanDebug = false;
                        dirtyBinary = shippedBinaries[i];
                        break;
                    }
                }

                Program.Check(allFilesExist && cleanDebug,
                    "the shipped plugin, control app and SourceCheck binaries hold no build machine, user folder or workspace path in their debug records" +
                    (dirtyBinary.Length > 0 ? " (found in " + dirtyBinary + ")" : string.Empty));
                Program.Check(allFilesExist && noForbidden && hashMatch &&
                              actual.Contains("BepInEx/plugins/LiftoffLyrics/lyrics/example.lrc") &&
                              actual.Contains("BepInEx/plugins/LiftoffLyrics/LiftoffLyricsControl.exe") &&
                              actual.Contains("INSTALL_1.161.85.md") &&
                              !actual.Contains("INSTALL_1.156.39.md") &&
                              !actual.Contains("RELEASE-FILES.txt"),
                    "the 29 zip entries unpack to the right folders, the plugin DLL SHA-256 matches the built Release DLL, and no .key, dev-only or test-output file is inside");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void AppShowsVersionsAndWarnsOnMismatch()
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var session = Norm(Read("src", "LiftoffLyrics.Core", "ControlAppSession.cs"));
            Program.Check(form.Contains("_lblVersion.Text = \"Version: \" + pluginVersion + \"   App: \" + ControlProtocol.AppVersion") &&
                          form.Contains("var versionMismatch = !string.Equals(status.Version, ControlProtocol.AppVersion") &&
                          form.Contains("\"   VERSION MISMATCH\"") &&
                          form.Contains("if (versionMismatch)") &&
                          form.Contains("ShowStatusError(\"Version mismatch: plugin is \" + pluginVersion + \", app is \"") &&
                          form.Contains("\". Use one release for both.\"") &&
                          form.Contains("if (result.Message.StartsWith(\"Protocol \", StringComparison.Ordinal))") &&
                          form.Contains("ShowStatusError(\"Plugin and app do not match. \" + ControlAppText.OneLine(result.Message))") &&
                          form.Contains("ControlCommandWriter.Write(") &&
                          session.Contains("command.AppVersion = ControlProtocol.AppVersion;"),
                "the app shows the plugin version and its own version, marks a mismatch plainly, and sends its own version with each command");

            var statusText = ControlProtocol.FormatStatus(new ControlStatus
            {
                Version = "1.156.39", UpdatedUnix = 2000.0, Song = "Demo"
            });
            ControlStatus parsed;
            string problem;
            Program.Check(ControlProtocol.TryParseStatus(statusText, out parsed, out problem) &&
                          parsed.Version == "1.156.39" &&
                          parsed.Version != ControlProtocol.AppVersion,
                "a same-protocol status from another build keeps its plugin version so the app can warn about it");
        }

        private static void InstallDocHasCurrentSteps()
        {
            var doc = Read("INSTALL_1.161.85.md");
            Program.Check(doc.Contains("# Liftoff Lyrics 1.161.85 - install and quick try") &&
                          doc.Contains("LiftoffLyrics-1.161.85.zip") &&
                          doc.Contains("## What changed in 1.161.85") &&
                          doc.Contains("## What changed in 1.156.45") &&
                          doc.Contains("## What changed in 1.156.39") &&
                          doc.Contains("BepInEx\\plugins\\LiftoffLyrics") &&
                          doc.Contains("BepInEx\\config\\com.freebuff.liftofflyrics.cfg") &&
                          doc.Contains("%APPDATA%\\LiftoffLyrics\\groq.key") &&
                          doc.Contains("newest 5") &&
                          doc.Contains("The game does not show the mod") &&
                          doc.Contains("Keep your existing `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs` and `control`") &&
                          doc.Contains("protocol 2") &&
                          doc.Contains("VERSION MISMATCH") &&
                          !Directory.Exists(Path.Combine("docs", "install-history")),
                "INSTALL_1.161.85.md gives exact paths, upgrade steps and the mixed version and old leftover rules, and old duplicate install notes are out of the tree");
        }

        private static bool HasCleanDebugPaths(string binaryPath)
        {
            var bytes = File.ReadAllBytes(binaryPath);
            var root = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/');
            var rootUtf8 = Encoding.UTF8.GetString(bytes);
            var rootUnicode = Encoding.Unicode.GetString(bytes);
            var windowsRoot = root.Replace('/', '\\');
            if (rootUtf8.IndexOf(root, StringComparison.OrdinalIgnoreCase) >= 0 ||
                rootUtf8.IndexOf(windowsRoot, StringComparison.OrdinalIgnoreCase) >= 0 ||
                rootUnicode.IndexOf(root, StringComparison.OrdinalIgnoreCase) >= 0 ||
                rootUnicode.IndexOf(windowsRoot, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            for (var i = 0; i + 3 < bytes.Length; i++)
            {
                if (bytes[i] != (byte)'.' || bytes[i + 1] != (byte)'p' ||
                    bytes[i + 2] != (byte)'d' || bytes[i + 3] != (byte)'b')
                {
                    continue;
                }

                var start = i;
                while (start > 0 && bytes[start - 1] >= 0x20 && bytes[start - 1] < 0x7f)
                {
                    start--;
                }

                var end = i + 4;
                while (end < bytes.Length && bytes[end] >= 0x20 && bytes[end] < 0x7f)
                {
                    end++;
                }

                var token = Encoding.ASCII.GetString(bytes, start, end - start);
                if ((token.IndexOf('/') >= 0 || token.IndexOf('\\') >= 0) &&
                    !token.StartsWith("/_/", StringComparison.Ordinal))
                {
                    return false;
                }

                i = end - 1;
            }

            return true;
        }

        private static string Sha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                var hash = sha.ComputeHash(stream);
                var sb = new StringBuilder(hash.Length * 2);
                for (var i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }

                return sb.ToString();
            }
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(new[] { FindRoot() }.Concat(parts).ToArray()));
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n");
        }

        private static string FindRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "LiftoffLyrics.sln")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }

            return Directory.GetCurrentDirectory();
        }

        private static string Temp(string name)
        {
            var dir = Path.Combine(Path.GetTempPath(), "ll-15640-" + name + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void Cleanup(string dir)
        {
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
