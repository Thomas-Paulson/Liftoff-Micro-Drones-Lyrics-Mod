using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Short one-line text for the app footer and error boxes. 1.73.0.</summary>
    public static class ControlAppText
    {
        public static string OneLine(string value, int maxLength = 200)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (maxLength <= 0)
            {
                maxLength = 200;
            }

            var sb = new StringBuilder(value.Length);
            var lastSpace = false;
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                var space = char.IsWhiteSpace(c) || char.IsControl(c);
                if (space)
                {
                    if (!lastSpace && sb.Length > 0)
                    {
                        sb.Append(' ');
                    }

                    lastSpace = true;
                }
                else
                {
                    sb.Append(c);
                    lastSpace = false;
                }
            }

            var clean = sb.ToString().Trim();
            if (clean.Length > maxLength)
            {
                // 1.119.0: keep surrogate pairs whole when a long or emoji title is shortened.
                var cut = Math.Max(0, maxLength - 3);
                if (cut > 0 && char.IsHighSurrogate(clean[cut - 1]))
                {
                    cut--;
                }

                clean = clean.Substring(0, cut).TrimEnd() + "...";
            }

            return clean;
        }

        /// <summary>The detail part of the reader's corrupt status message without the reader's
        /// own "status file is corrupt: " label. The app adds that label itself, so the
        /// footer shows the label once. 1.161.68.</summary>
        public static string CorruptDetail(string value)
        {
            var text = OneLine(value);
            const string label = "status file is corrupt: ";
            while (text.StartsWith(label, StringComparison.OrdinalIgnoreCase))
            {
                text = text.Substring(label.Length);
            }

            return text;
        }
    }

    /// <summary>Where the control app found the plugin folder. 1.73.0.</summary>
    public sealed class PluginFolderLocation
    {
        public string PluginFolder = string.Empty;
        public bool Found;
        public string How = string.Empty;
        public string Message = string.Empty;
    }

    /// <summary>
    /// Finds the plugin folder without relying on the current culture or a song name.
    /// Works with spaces and non-ASCII characters because every path is built with
    /// System.IO.Path. Only reads folders and files; it never writes.
    /// </summary>
    public static class ControlAppPaths
    {
        public const string PluginDllName = "LiftoffLyrics.dll";
        public const string WatcherName = "MediaWatcher.ps1";

        public static string ControlFolder(string pluginFolder)
        {
            return Path.Combine(pluginFolder ?? string.Empty, ControlProtocol.FolderName);
        }

        public static string CommandsFolder(string pluginFolder)
        {
            return Path.Combine(ControlFolder(pluginFolder), ControlProtocol.CommandsFolderName);
        }

        public static string StatusPath(string pluginFolder)
        {
            return Path.Combine(ControlFolder(pluginFolder), ControlProtocol.StatusFileName);
        }

        public static string ReportPath(string pluginFolder)
        {
            return DiagnosticsReportFile.PathFor(pluginFolder);
        }

        public static bool IsPluginFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                return false;
            }

            try
            {
                var full = Path.GetFullPath(folder.Trim().Trim('"'));
                if (!Directory.Exists(full))
                {
                    return false;
                }

                if (File.Exists(Path.Combine(full, PluginDllName)) ||
                    File.Exists(Path.Combine(full, WatcherName)))
                {
                    return true;
                }

                var control = Path.Combine(full, ControlProtocol.FolderName);
                return Directory.Exists(control) &&
                       File.Exists(Path.Combine(control, ControlProtocol.StatusFileName));
            }
            catch
            {
                return false;
            }
        }

        public static PluginFolderLocation FindPluginFolder(string baseDirectory, IList<string> gameRoots)
        {
            var result = new PluginFolderLocation();
            try
            {
                var start = SafeFullPath(baseDirectory);
                if (start.Length == 0)
                {
                    result.Message = "Plugin folder not found: the app folder is unknown.";
                    return result;
                }

                if (IsPluginFolder(start))
                {
                    result.PluginFolder = start;
                    result.Found = true;
                    result.How = "beside the app";
                    return result;
                }

                // The exe can sit in the game folder, BepInEx, plugins or a copy of the
                // plugin folder. Check each parent and the usual relative places.
                var dir = start;
                for (var depth = 0; depth < 9 && dir.Length > 0; depth++)
                {
                    if (FindNear(dir, result, "found near the app"))
                    {
                        return result;
                    }

                    string parent;
                    try
                    {
                        parent = Path.GetDirectoryName(dir);
                    }
                    catch
                    {
                        parent = null;
                    }

                    if (string.IsNullOrEmpty(parent) ||
                        string.Equals(parent, dir, StringComparison.OrdinalIgnoreCase))
                    {
                        break;
                    }

                    dir = SafeFullPath(parent);
                }

                if (gameRoots != null)
                {
                    for (var i = 0; i < gameRoots.Count; i++)
                    {
                        var root = SafeFullPath(gameRoots[i]);
                        if (root.Length == 0)
                        {
                            continue;
                        }

                        if (CheckRoot(root, result, "found in the game folder"))
                        {
                            return result;
                        }
                    }
                }

                result.Message =
                    "Plugin folder not found. Put LiftoffLyricsControl.exe in BepInEx\\plugins\\LiftoffLyrics.";
                return result;
            }
            catch (Exception exception)
            {
                result.Found = false;
                result.PluginFolder = string.Empty;
                result.Message = ControlAppText.OneLine("Plugin folder not found: " + exception.Message);
                return result;
            }
        }

        public static PluginFolderLocation FromExplicitFolder(string folder, string baseDirectory)
        {
            var result = new PluginFolderLocation();
            try
            {
                var clean = (folder ?? string.Empty).Trim().Trim('"');
                if (clean.Length == 0)
                {
                    result.Message = "Plugin folder path is empty.";
                    return result;
                }

                if (!Path.IsPathRooted(clean))
                {
                    var baseFull = SafeFullPath(baseDirectory);
                    if (baseFull.Length > 0)
                    {
                        clean = Path.Combine(baseFull, clean);
                    }
                }

                var full = SafeFullPath(clean);
                if (full.Length > 0 && Directory.Exists(full))
                {
                    result.PluginFolder = full;
                    result.Found = true;
                    result.How = "chosen on the command line";
                    return result;
                }

                result.Message = ControlAppText.OneLine("Plugin folder not found: " + (full.Length > 0 ? full : clean));
                return result;
            }
            catch (Exception exception)
            {
                result.Message = ControlAppText.OneLine("Plugin folder not found: " + exception.Message);
                return result;
            }
        }

        private static bool FindNear(string dir, PluginFolderLocation result, string how)
        {
            if (CheckRoot(dir, result, how))
            {
                return true;
            }

            if (CheckCandidate(Path.Combine(Path.Combine(Path.Combine(dir, "BepInEx"), "plugins"), "LiftoffLyrics"),
                    result, how))
            {
                return true;
            }

            if (CheckCandidate(Path.Combine(Path.Combine(dir, "plugins"), "LiftoffLyrics"), result, how))
            {
                return true;
            }

            return CheckCandidate(Path.Combine(dir, "LiftoffLyrics"), result, how);
        }

        private static bool CheckRoot(string root, PluginFolderLocation result, string how)
        {
            if (IsPluginFolder(root))
            {
                result.PluginFolder = SafeFullPath(root);
                result.Found = true;
                result.How = how;
                return true;
            }

            return CheckCandidate(Path.Combine(Path.Combine(Path.Combine(root, "BepInEx"), "plugins"), "LiftoffLyrics"),
                       result, how) ||
                   CheckCandidate(Path.Combine(Path.Combine(root, "plugins"), "LiftoffLyrics"), result, how) ||
                   CheckCandidate(Path.Combine(root, "LiftoffLyrics"), result, how);
        }

        private static bool CheckCandidate(string folder, PluginFolderLocation result, string how)
        {
            if (!IsPluginFolder(folder))
            {
                return false;
            }

            result.PluginFolder = SafeFullPath(folder);
            result.Found = true;
            result.How = how;
            return true;
        }

        private static string SafeFullPath(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    return string.Empty;
                }

                return Path.GetFullPath(path.Trim().Trim('"')).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Read Steam library paths from steamapps\libraryfolders.vdf. Supports both the
        /// current "path" "..." form and the older "1" "..." form. Read-only and safe.
        /// </summary>
        public static List<string> ParseLibraryFoldersVdf(string text)
        {
            var paths = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return paths;
            }

            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var tokens = ReadQuotedTokens(lines[i]);
                if (tokens.Count < 2)
                {
                    continue;
                }

                var key = tokens[0];
                var value = tokens[1];
                var isOldNumber = key.Length > 0;
                for (var c = 0; c < key.Length; c++)
                {
                    if (!char.IsDigit(key[c]))
                    {
                        isOldNumber = false;
                        break;
                    }
                }

                if (!string.Equals(key, "path", StringComparison.OrdinalIgnoreCase) && !isOldNumber)
                {
                    continue;
                }

                var clean = value.Trim();
                if (clean.Length == 0)
                {
                    continue;
                }

                var duplicate = false;
                for (var j = 0; j < paths.Count; j++)
                {
                    if (string.Equals(paths[j], clean, StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate)
                {
                    paths.Add(clean);
                }
            }

            return paths;
        }

        private static List<string> ReadQuotedTokens(string line)
        {
            var tokens = new List<string>();
            var i = 0;
            while (i < line.Length)
            {
                while (i < line.Length && line[i] != '"')
                {
                    i++;
                }

                if (i >= line.Length)
                {
                    break;
                }

                i++;
                var sb = new StringBuilder();
                while (i < line.Length)
                {
                    var c = line[i++];
                    if (c == '"')
                    {
                        break;
                    }

                    if (c == '\\' && i < line.Length)
                    {
                        var next = line[i];
                        if (next == '\\' || next == '"')
                        {
                            sb.Append(next);
                            i++;
                            continue;
                        }
                    }

                    sb.Append(c);
                }

                tokens.Add(sb.ToString());
            }

            return tokens;
        }
    }

    public enum ControlStatusReadState
    {
        Missing,
        Busy,
        Invalid,
        Stale,
        Unreadable,
        Ok
    }

    public sealed class ControlStatusReadResult
    {
        public ControlStatusReadState State;
        public ControlStatus Status;
        public string Message = string.Empty;
    }

    /// <summary>
    /// Reads control\status.txt for the desktop app. A sharing violation while the mod
    /// replaces the file returns Busy; a missing file returns Missing; a half-written or
    /// bad file returns Invalid; an old status returns Stale. It never throws.
    /// </summary>
    public static class ControlStatusReader
    {
        public static ControlStatusReadResult Read(string statusPath, double unixNow)
        {
            var result = new ControlStatusReadResult();
            try
            {
                if (string.IsNullOrWhiteSpace(statusPath))
                {
                    result.State = ControlStatusReadState.Missing;
                    result.Message = "status file path is empty";
                    return result;
                }

                // FileResilience.ReadText opens with FileShare.ReadWrite | FileShare.Delete,
                // so the mod can replace the status file while the app reads it.
                var read = FileResilience.ReadText(statusPath, 65536);
                if (read.State == SafeFileState.Missing)
                {
                    result.State = ControlStatusReadState.Missing;
                    result.Message = "status file not found";
                    return result;
                }

                if (read.State == SafeFileState.Busy)
                {
                    result.State = ControlStatusReadState.Busy;
                    result.Message = ControlAppText.OneLine("status file is busy: " + read.Message);
                    return result;
                }

                if (read.State == SafeFileState.Unreadable)
                {
                    result.State = ControlStatusReadState.Unreadable;
                    result.Message = ControlAppText.OneLine("cannot read status file: " + read.Message);
                    return result;
                }

                if (read.State != SafeFileState.Ok)
                {
                    result.State = ControlStatusReadState.Invalid;
                    result.Message = ControlAppText.OneLine("status file is corrupt: " + read.Message);
                    return result;
                }

                var raw = read.Text;
                ControlStatus status;
                string problem;
                if (!ControlProtocol.TryParseStatus(raw, out status, out problem))
                {
                    result.State = ControlStatusReadState.Invalid;
                    // 1.156.45: a protocol mismatch is one plain message with both versions,
                    // not a generic corrupt-file line.
                    result.Message = problem.StartsWith("protocol mismatch: ", StringComparison.Ordinal)
                        ? ControlAppText.OneLine(problem.Substring("protocol mismatch: ".Length))
                        : ControlAppText.OneLine("status file is not complete: " + problem);
                    return result;
                }

                if (status.UpdatedUnix - unixNow > ControlProtocol.StatusFutureSeconds ||
                    unixNow - status.UpdatedUnix > ControlProtocol.StatusStaleSeconds)
                {
                    result.State = ControlStatusReadState.Stale;
                    result.Message = "status file is stale";
                    return result;
                }

                result.State = ControlStatusReadState.Ok;
                result.Status = status;
                return result;
            }
            catch (Exception exception)
            {
                result.State = ControlStatusReadState.Unreadable;
                result.Message = ControlAppText.OneLine("status read failed: " + exception.Message);
                return result;
            }
        }
    }
}
