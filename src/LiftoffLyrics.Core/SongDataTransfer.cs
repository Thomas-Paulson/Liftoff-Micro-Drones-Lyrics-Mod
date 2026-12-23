using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Result of one import: one plain message and the old-file backup paths.</summary>
    public sealed class SongDataImportResult
    {
        public bool Ok;
        public bool NeedsNewerConfirmation;
        public string Message = string.Empty;
        public string[] BackupPaths = new string[0];
        public string[] NewerPaths = new string[0];
    }

    /// <summary>
    /// 1.161.11: backup and restore for the user data next to Songs.txt.
    /// The companion app does all work in its own process, so no game frame is used.
    /// Export stores the exact bytes of the user files in one text file with a short
    /// header (format, version and date). Import checks the whole file first, copies the
    /// old files aside, and only then writes the data back. A bad, partial or newer file
    /// never touches the existing data. A newer local file is never overwritten until
    /// the user says yes.
    /// </summary>
    public static class SongDataTransfer
    {
        public const int FormatVersion = 1;
        public const int FullFormatVersion = 2;
        public const string Magic = "Liftoff Lyrics user data export";
        public const string EndMarker = "end=ok";
        public const string LineSpotsFileName = "LineSpots.txt";
        public const string SongLooksFileName = "SongLooks.txt";
        public const string SongsFileName = "Songs.txt";
        public const string LyricOffsetsFileName = "LyricOffsets.txt";
        public const string MusicFolderName = "Music";
        public const string LyricsFolderName = "lyrics";
        public const string PredictionFolderName = "prediction";
        public const string ConfigFileName = "com.freebuff.liftofflyrics.cfg";
        public const string ConfigEntryPath = "config/" + ConfigFileName;
        public const string DefaultFileName = "LiftoffLyrics-data.txt";
        public const string ImportSuffix = ".before-import-";
        public const int MaxDataBytes = 32 * 1024 * 1024;
        public const int MaxExportBytes = 128 * 1024 * 1024;
        public const int MaxEntries = 5000;

        public const string BadFileMessage =
            "This data file is not a complete Liftoff Lyrics data export. Import was refused and your data was not changed.";

        public const string NewerFileMessage =
            "This data file is from a newer version of Liftoff Lyrics. Import was refused and your data was not changed.";

        public const string NewerLocalMessage =
            "Some files in the plugin folder are newer than this data export. Import was refused until you choose to overwrite them.";

        public const string NewerLocalQuestion =
            "Some files in the plugin folder are newer than this data export. Do you want to overwrite them and import anyway?";

        public const string ExportTitle = "Export data";
        public const string ImportTitle = "Import data";
        public const string PlayingQuestion =
            "A song is playing. Stop the song and click Import data again, or choose Yes to import now and apply the new data on the next song.";

        private sealed class ExportEntry
        {
            public string Path = string.Empty;
            public bool Present;
            public byte[] Data = new byte[0];
        }

        private sealed class ParsedExport
        {
            public DateTime ExportUtc;
            public readonly List<ExportEntry> Entries = new List<ExportEntry>();
        }

        private sealed class ImportAction
        {
            public string TargetPath = string.Empty;
            public string DisplayPath = string.Empty;
            public bool Present;
            public byte[] Data = new byte[0];
            public bool Existed;
            public string BackupPath = string.Empty;
        }

        /// <summary>Write the user data into one export file the user picked.</summary>
        public static bool Export(string dataFolder, string exportPath, string appVersion,
            DateTime utcNow, out string message)
        {
            message = string.Empty;
            if (string.IsNullOrWhiteSpace(dataFolder) || string.IsNullOrWhiteSpace(exportPath))
            {
                message = "Export data failed: no folder or file was chosen.";
                return false;
            }

            try
            {
                var version = (appVersion ?? string.Empty).Trim();
                if (version.Length == 0)
                {
                    version = "unknown";
                }

                var date = utcNow.ToUniversalTime()
                    .ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
                var configPath = ConfigPathFor(dataFolder);
                var hasFullData = File.Exists(Path.Combine(dataFolder, SongsFileName)) ||
                                  File.Exists(Path.Combine(dataFolder, LyricOffsetsFileName)) ||
                                  (!string.IsNullOrEmpty(configPath) && File.Exists(configPath)) ||
                                  Directory.Exists(Path.Combine(dataFolder, MusicFolderName)) ||
                                  Directory.Exists(Path.Combine(dataFolder, LyricsFolderName)) ||
                                  Directory.Exists(Path.Combine(dataFolder, PredictionFolderName));

                if (!hasFullData)
                {
                    bool spotsPresent, looksPresent;
                    var spots = ReadOptional(Path.Combine(dataFolder, LineSpotsFileName), out spotsPresent);
                    var looks = ReadOptional(Path.Combine(dataFolder, SongLooksFileName), out looksPresent);
                    if (spots == null || looks == null)
                    {
                        message = "Export data failed: a data file is too large to export.";
                        return false;
                    }

                    var legacy = new StringBuilder();
                    legacy.Append(Magic).Append('\n');
                    legacy.Append("format=").Append(FormatVersion.ToString(CultureInfo.InvariantCulture)).Append('\n');
                    legacy.Append("version=").Append(version).Append('\n');
                    legacy.Append("date=").Append(date).Append('\n');
                    AppendLegacySection(legacy, LineSpotsFileName, spotsPresent, spots);
                    AppendLegacySection(legacy, SongLooksFileName, looksPresent, looks);
                    legacy.Append(EndMarker).Append('\n');

                    WriteAtomic(exportPath, new UTF8Encoding(false).GetBytes(legacy.ToString()));
                    message = "Data exported to " + Path.GetFileName(exportPath) + ".";
                    return true;
                }

                var entries = new List<ExportEntry>();
                var rootFiles = new[]
                {
                    LineSpotsFileName, SongLooksFileName, SongsFileName, LyricOffsetsFileName
                };
                for (var i = 0; i < rootFiles.Length; i++)
                {
                    var entry = new ExportEntry { Path = rootFiles[i] };
                    var bytes = ReadOptional(Path.Combine(dataFolder, rootFiles[i]), out entry.Present);
                    if (bytes == null)
                    {
                        message = "Export data failed: a data file is too large to export.";
                        return false;
                    }

                    entry.Data = entry.Present ? bytes : new byte[0];
                    entries.Add(entry);
                }

                var configEntry = new ExportEntry { Path = ConfigEntryPath };
                if (!string.IsNullOrEmpty(configPath))
                {
                    var configBytes = ReadOptional(configPath, out configEntry.Present);
                    if (configBytes == null)
                    {
                        message = "Export data failed: the settings file is too large to export.";
                        return false;
                    }

                    configEntry.Data = configEntry.Present ? configBytes : new byte[0];
                }

                entries.Add(configEntry);

                var folders = new[] { MusicFolderName, LyricsFolderName, PredictionFolderName };
                for (var f = 0; f < folders.Length; f++)
                {
                    var folderPath = Path.Combine(dataFolder, folders[f]);
                    if (!Directory.Exists(folderPath))
                    {
                        continue;
                    }

                    var files = Directory.GetFiles(folderPath, "*", SearchOption.AllDirectories);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    for (var i = 0; i < files.Length; i++)
                    {
                        var relative = files[i].Substring(folderPath.Length)
                            .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                            .Replace('\\', '/');
                        if (relative.Length == 0)
                        {
                            continue;
                        }

                        var entry = new ExportEntry
                        {
                            Path = folders[f] + "/" + relative,
                            Present = true
                        };
                        var bytes = ReadOptional(files[i], out entry.Present);
                        if (bytes == null)
                        {
                            message = "Export data failed: a data file is too large to export.";
                            return false;
                        }

                        entry.Data = bytes;
                        entries.Add(entry);
                        if (entries.Count > MaxEntries)
                        {
                            message = "Export data failed: there are too many files to export.";
                            return false;
                        }
                    }
                }

                var sb = new StringBuilder();
                sb.Append(Magic).Append('\n');
                sb.Append("format=").Append(FullFormatVersion.ToString(CultureInfo.InvariantCulture)).Append('\n');
                sb.Append("version=").Append(version).Append('\n');
                sb.Append("date=").Append(date).Append('\n');
                sb.Append("entry.count=").Append(entries.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
                long encoded = sb.Length;
                for (var i = 0; i < entries.Count; i++)
                {
                    encoded += AppendEntry(sb, i, entries[i]);
                    if (encoded > MaxExportBytes)
                    {
                        message = "Export data failed: the data is too large to export.";
                        return false;
                    }
                }

                sb.Append(EndMarker).Append('\n');
                WriteAtomic(exportPath, new UTF8Encoding(false).GetBytes(sb.ToString()));
                message = "Data exported to " + Path.GetFileName(exportPath) + ".";
                return true;
            }
            catch (Exception)
            {
                message = "Export data failed: the file could not be written.";
                return false;
            }
        }

        /// <summary>The settings file that belongs to a plugin folder.</summary>
        public static string ConfigPathFor(string dataFolder)
        {
            if (string.IsNullOrWhiteSpace(dataFolder))
            {
                return string.Empty;
            }

            try
            {
                return Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(dataFolder, ".."),
                    ".."), "config", ConfigFileName));
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Check and import one export file. Existing files are never touched on a bad,
        /// partial, newer or unreadable file. Old files are copied first, then replaced
        /// with the exact exported bytes. A local file newer than the export is refused
        /// until the caller asks the user and retries with overwriteNewer set.
        /// </summary>
        public static SongDataImportResult Import(string dataFolder, string exportPath, DateTime utcNow)
        {
            return Import(dataFolder, exportPath, utcNow, false);
        }

        public static SongDataImportResult Import(string dataFolder, string exportPath, DateTime utcNow,
            bool overwriteNewer)
        {
            var result = new SongDataImportResult();
            if (string.IsNullOrWhiteSpace(dataFolder) || string.IsNullOrWhiteSpace(exportPath))
            {
                result.Message = BadFileMessage;
                return result;
            }

            string text;
            try
            {
                if (!File.Exists(exportPath) || new FileInfo(exportPath).Length > MaxExportBytes)
                {
                    result.Message = BadFileMessage;
                    return result;
                }

                text = File.ReadAllText(exportPath, new UTF8Encoding(false, true));
            }
            catch (Exception)
            {
                result.Message = BadFileMessage;
                return result;
            }

            ParsedExport parsed;
            string message;
            if (!TryParse(text, out parsed, out message))
            {
                result.Message = message;
                return result;
            }

            var actions = new List<ImportAction>();
            var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < parsed.Entries.Count; i++)
            {
                var entry = parsed.Entries[i];
                string target;
                string display;
                if (!TryResolveTarget(dataFolder, entry.Path, out target, out display))
                {
                    result.Message = BadFileMessage;
                    return result;
                }

                if (!seenTargets.Add(target))
                {
                    result.Message = BadFileMessage;
                    return result;
                }

                var exists = File.Exists(target);
                if (entry.Present || exists)
                {
                    actions.Add(new ImportAction
                    {
                        TargetPath = target,
                        DisplayPath = display,
                        Present = entry.Present,
                        Data = entry.Present ? entry.Data : new byte[0],
                        Existed = exists
                    });
                }
            }

            var newer = new List<string>();
            for (var i = 0; i < actions.Count; i++)
            {
                var action = actions[i];
                if (!action.Existed)
                {
                    continue;
                }

                try
                {
                    if (File.GetLastWriteTimeUtc(action.TargetPath) > parsed.ExportUtc.AddSeconds(1))
                    {
                        newer.Add(action.DisplayPath);
                    }
                }
                catch (Exception)
                {
                    // A file that cannot be checked is handled by the normal backup step.
                }
            }

            if (newer.Count > 0 && !overwriteNewer)
            {
                result.NeedsNewerConfirmation = true;
                result.NewerPaths = newer.ToArray();
                result.Message = NewerLocalMessage;
                return result;
            }

            var stamp = utcNow.ToUniversalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var backups = new List<string>();
            try
            {
                for (var i = 0; i < actions.Count; i++)
                {
                    var action = actions[i];
                    if (!action.Existed)
                    {
                        continue;
                    }

                    action.BackupPath = UniqueBackupPath(action.TargetPath, stamp);
                    string copyError;
                    if (!FileResilience.CopyShared(action.TargetPath, action.BackupPath, out copyError))
                    {
                        throw new IOException(copyError);
                    }

                    var suffix = action.BackupPath.Substring(action.TargetPath.Length);
                    var backupDisplay = action.DisplayPath + suffix;
                    backups.Add(backupDisplay);
                }
            }
            catch (Exception)
            {
                result.Message = "Import data failed: the old files could not be copied first, so no data was changed.";
                return result;
            }

            try
            {
                for (var i = 0; i < actions.Count; i++)
                {
                    var action = actions[i];
                    if (action.Present)
                    {
                        WriteAtomic(action.TargetPath, action.Data);
                    }
                    else if (File.Exists(action.TargetPath))
                    {
                        File.Delete(action.TargetPath);
                    }
                }
            }
            catch (Exception)
            {
                for (var i = 0; i < actions.Count; i++)
                {
                    RestoreTarget(actions[i].TargetPath, actions[i].Existed, actions[i].BackupPath);
                }

                result.Message = "Import data failed. The old data files were put back.";
                return result;
            }

            result.Ok = true;
            result.BackupPaths = backups.ToArray();
            if (backups.Count > 0)
            {
                result.Message = "Data imported. Copies of the old files are saved as " +
                    string.Join(", ", backups.ToArray()) + ".";
            }
            else
            {
                result.Message = "Data imported. There were no old data files to copy.";
            }

            return result;
        }

        private static long AppendEntry(StringBuilder sb, int index, ExportEntry entry)
        {
            var prefix = "entry." + index.ToString(CultureInfo.InvariantCulture) + ".";
            var start = sb.Length;
            sb.Append(prefix).Append("path=").Append(entry.Path).Append('\n');
            sb.Append(prefix).Append("present=").Append(entry.Present ? "1" : "0").Append('\n');
            sb.Append(prefix).Append("size=").Append((entry.Present ? entry.Data.Length : 0)
                .ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append(prefix).Append("data=").Append(entry.Present ? Convert.ToBase64String(entry.Data) : string.Empty)
                .Append('\n');
            return sb.Length - start;
        }

        private static void AppendLegacySection(StringBuilder sb, string name, bool present, byte[] data)
        {
            sb.Append(name).Append(".present=").Append(present ? "1" : "0").Append('\n');
            sb.Append(name).Append(".size=").Append((present ? data.Length : 0)
                .ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append(name).Append(".data=").Append(present ? Convert.ToBase64String(data) : string.Empty)
                .Append('\n');
        }

        private static byte[] ReadOptional(string path, out bool present)
        {
            string error;
            var bytes = FileResilience.ReadBytesShared(path, MaxDataBytes, out error);
            if (bytes == null)
            {
                if (!File.Exists(path))
                {
                    present = false;
                    return new byte[0];
                }

                if (error == "file is too large")
                {
                    present = false;
                    return null;
                }

                present = false;
                return null;
            }

            present = true;
            return bytes;
        }

        private static bool TryParse(string text, out ParsedExport parsed, out string message)
        {
            parsed = null;
            message = BadFileMessage;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            if (lines.Length == 0 || lines[0].TrimStart('\uFEFF') != Magic)
            {
                return false;
            }

            var last = lines.Length - 1;
            while (last > 0 && lines[last].Length == 0)
            {
                last--;
            }

            if (last <= 0 || lines[last] != EndMarker)
            {
                return false;
            }

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 1; i < last; i++)
            {
                var line = lines[i];
                if (line.Length == 0)
                {
                    return false;
                }

                var split = line.IndexOf('=');
                if (split <= 0)
                {
                    return false;
                }

                var key = line.Substring(0, split);
                if (values.ContainsKey(key))
                {
                    return false;
                }

                values[key] = line.Substring(split + 1);
            }

            string formatText;
            if (!values.TryGetValue("format", out formatText) ||
                !int.TryParse(formatText, NumberStyles.None, CultureInfo.InvariantCulture, out var format))
            {
                return false;
            }

            if (format > FullFormatVersion)
            {
                message = NewerFileMessage;
                return false;
            }

            if (format < 1)
            {
                return false;
            }

            string version, date;
            if (!values.TryGetValue("version", out version) || version.Trim().Length == 0 ||
                !values.TryGetValue("date", out date) || date.Trim().Length == 0)
            {
                return false;
            }

            DateTime when;
            if (!DateTime.TryParse(date, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out when))
            {
                return false;
            }

            if (format == 1)
            {
                return TryParseLegacy(values, when, out parsed);
            }

            if (!values.ContainsKey("entry.count") && values.ContainsKey(LineSpotsFileName + ".present"))
            {
                // A format 2 file with the old body is an unknown newer layout.
                message = NewerFileMessage;
                return false;
            }

            return TryParseFull(values, when, out parsed);
        }

        private static bool TryParseLegacy(Dictionary<string, string> values, DateTime when,
            out ParsedExport parsed)
        {
            parsed = null;
            var allowed = new HashSet<string>(StringComparer.Ordinal)
            {
                "format", "version", "date"
            };
            for (var i = 0; i < 2; i++)
            {
                var name = i == 0 ? LineSpotsFileName : SongLooksFileName;
                allowed.Add(name + ".present");
                allowed.Add(name + ".size");
                allowed.Add(name + ".data");
            }

            foreach (var key in values.Keys)
            {
                if (!allowed.Contains(key))
                {
                    return false;
                }
            }

            bool spotsPresent, looksPresent;
            byte[] spots, looks;
            if (!TryLegacySection(values, LineSpotsFileName, out spotsPresent, out spots) ||
                !TryLegacySection(values, SongLooksFileName, out looksPresent, out looks))
            {
                return false;
            }

            var result = new ParsedExport { ExportUtc = when };
            result.Entries.Add(new ExportEntry
            {
                Path = LineSpotsFileName,
                Present = spotsPresent,
                Data = spotsPresent ? spots : new byte[0]
            });
            result.Entries.Add(new ExportEntry
            {
                Path = SongLooksFileName,
                Present = looksPresent,
                Data = looksPresent ? looks : new byte[0]
            });
            parsed = result;
            return true;
        }

        private static bool TryParseFull(Dictionary<string, string> values, DateTime when,
            out ParsedExport parsed)
        {
            parsed = null;
            string countText;
            int count;
            if (!values.TryGetValue("entry.count", out countText) ||
                !int.TryParse(countText, NumberStyles.None, CultureInfo.InvariantCulture, out count) ||
                count < 0 || count > MaxEntries)
            {
                return false;
            }

            var allowed = new HashSet<string>(StringComparer.Ordinal)
            {
                "format", "version", "date", "entry.count"
            };
            for (var i = 0; i < count; i++)
            {
                var prefix = "entry." + i.ToString(CultureInfo.InvariantCulture) + ".";
                allowed.Add(prefix + "path");
                allowed.Add(prefix + "present");
                allowed.Add(prefix + "size");
                allowed.Add(prefix + "data");
            }

            foreach (var key in values.Keys)
            {
                if (!allowed.Contains(key))
                {
                    return false;
                }
            }

            var result = new ParsedExport { ExportUtc = when };
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            for (var i = 0; i < count; i++)
            {
                var prefix = "entry." + i.ToString(CultureInfo.InvariantCulture) + ".";
                string path, presentText, sizeText, dataText;
                if (!values.TryGetValue(prefix + "path", out path) ||
                    !values.TryGetValue(prefix + "present", out presentText) ||
                    !values.TryGetValue(prefix + "size", out sizeText) ||
                    !values.TryGetValue(prefix + "data", out dataText))
                {
                    return false;
                }

                if (!IsAllowedExportPath(path) || !seenPaths.Add(path))
                {
                    return false;
                }

                bool present;
                byte[] data;
                if (!TryDecode(presentText, sizeText, dataText, out present, out data))
                {
                    return false;
                }

                if (!present && (path.StartsWith(MusicFolderName + "/", StringComparison.Ordinal) ||
                                 path.StartsWith(LyricsFolderName + "/", StringComparison.Ordinal) ||
                                 path.StartsWith(PredictionFolderName + "/", StringComparison.Ordinal)))
                {
                    return false;
                }

                total += data.Length;
                if (total > MaxExportBytes)
                {
                    return false;
                }

                result.Entries.Add(new ExportEntry { Path = path, Present = present, Data = data });
            }

            parsed = result;
            return true;
        }

        private static bool IsAllowedExportPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.IndexOf('\n') >= 0 || path.IndexOf('\r') >= 0)
            {
                return false;
            }

            if (string.Equals(path, LineSpotsFileName, StringComparison.Ordinal) ||
                string.Equals(path, SongLooksFileName, StringComparison.Ordinal) ||
                string.Equals(path, SongsFileName, StringComparison.Ordinal) ||
                string.Equals(path, LyricOffsetsFileName, StringComparison.Ordinal) ||
                string.Equals(path, ConfigEntryPath, StringComparison.Ordinal))
            {
                return true;
            }

            var folders = new[] { MusicFolderName, LyricsFolderName, PredictionFolderName };
            string rest = null;
            for (var i = 0; i < folders.Length; i++)
            {
                var prefix = folders[i] + "/";
                if (path.StartsWith(prefix, StringComparison.Ordinal))
                {
                    rest = path.Substring(prefix.Length);
                    break;
                }
            }

            if (rest == null || rest.Length == 0 || rest.EndsWith("/", StringComparison.Ordinal))
            {
                return false;
            }

            if (rest.IndexOf('\\') >= 0 || rest.IndexOf(':') >= 0)
            {
                return false;
            }

            var invalid = Path.GetInvalidFileNameChars();
            var parts = rest.Split('/');
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (part.Length == 0 || part == "." || part == "..")
                {
                    return false;
                }

                if (part.IndexOfAny(invalid) >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryResolveTarget(string dataFolder, string entryPath,
            out string target, out string display)
        {
            target = string.Empty;
            display = entryPath;
            if (string.Equals(entryPath, LineSpotsFileName, StringComparison.Ordinal) ||
                string.Equals(entryPath, SongLooksFileName, StringComparison.Ordinal) ||
                string.Equals(entryPath, SongsFileName, StringComparison.Ordinal) ||
                string.Equals(entryPath, LyricOffsetsFileName, StringComparison.Ordinal))
            {
                target = Path.Combine(dataFolder, entryPath);
                return true;
            }

            if (string.Equals(entryPath, ConfigEntryPath, StringComparison.Ordinal))
            {
                target = ConfigPathFor(dataFolder);
                return target.Length > 0;
            }

            var folders = new[] { MusicFolderName, LyricsFolderName, PredictionFolderName };
            for (var i = 0; i < folders.Length; i++)
            {
                var prefix = folders[i] + "/";
                if (!entryPath.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var folderBase = Path.GetFullPath(Path.Combine(dataFolder, folders[i]));
                var parts = entryPath.Substring(prefix.Length).Split('/');
                var combined = folderBase;
                for (var p = 0; p < parts.Length; p++)
                {
                    combined = Path.Combine(combined, parts[p]);
                }

                var full = Path.GetFullPath(combined);
                var basePrefix = folderBase.TrimEnd(Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!full.StartsWith(basePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                target = full;
                return true;
            }

            return false;
        }

        private static bool TryLegacySection(Dictionary<string, string> values, string name,
            out bool present, out byte[] data)
        {
            present = false;
            data = new byte[0];
            string presentText, sizeText, dataText;
            if (!values.TryGetValue(name + ".present", out presentText) ||
                !values.TryGetValue(name + ".size", out sizeText) ||
                !values.TryGetValue(name + ".data", out dataText))
            {
                return false;
            }

            return TryDecode(presentText, sizeText, dataText, out present, out data);
        }

        private static bool TryDecode(string presentText, string sizeText, string dataText,
            out bool present, out byte[] data)
        {
            present = false;
            data = new byte[0];
            if (presentText != "0" && presentText != "1")
            {
                return false;
            }

            present = presentText == "1";
            int size;
            if (!int.TryParse(sizeText, NumberStyles.None, CultureInfo.InvariantCulture, out size) ||
                size < 0 || size > MaxDataBytes)
            {
                return false;
            }

            if (!present)
            {
                return size == 0 && dataText.Length == 0;
            }

            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(dataText);
            }
            catch (FormatException)
            {
                return false;
            }

            if (bytes.Length != size)
            {
                return false;
            }

            data = bytes;
            return true;
        }

        private static string UniqueBackupPath(string path, string stamp)
        {
            var basePath = path + ImportSuffix + stamp;
            if (!File.Exists(basePath))
            {
                return basePath;
            }

            for (var i = 2; i < 1000; i++)
            {
                var next = basePath + "-" + i.ToString(CultureInfo.InvariantCulture);
                if (!File.Exists(next))
                {
                    return next;
                }
            }

            return basePath + "-" + Guid.NewGuid().ToString("N");
        }

        private static void RestoreTarget(string path, bool existed, string backupPath)
        {
            try
            {
                if (existed && !string.IsNullOrEmpty(backupPath) && File.Exists(backupPath))
                {
                    string error;
                    FileResilience.WriteAtomicSharedBytes(path, File.ReadAllBytes(backupPath), out error);
                }
                else if (!existed && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void WriteAtomic(string path, byte[] bytes)
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string error;
            if (!FileResilience.WriteAtomicSharedBytes(path, bytes, out error))
            {
                throw new IOException(string.IsNullOrEmpty(error) ? "the file could not be written" : error);
            }
        }
    }
}
