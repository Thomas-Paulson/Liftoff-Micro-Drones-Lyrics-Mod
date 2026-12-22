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
        public string Message = string.Empty;
        public string[] BackupPaths = new string[0];
    }

    /// <summary>
    /// 1.161.11: backup and restore for the two per-song data files next to Songs.txt.
    /// The companion app does all work in its own process, so no game frame is used.
    /// Export stores the exact bytes of both files in one small text file with a short
    /// header (format, version and date). Import checks the whole file first, copies the
    /// old files aside, and only then writes the data back. A bad, partial or newer file
    /// never touches the existing data.
    /// </summary>
    public static class SongDataTransfer
    {
        public const int FormatVersion = 1;
        public const string Magic = "Liftoff Lyrics user data export";
        public const string EndMarker = "end=ok";
        public const string LineSpotsFileName = "LineSpots.txt";
        public const string SongLooksFileName = "SongLooks.txt";
        public const string DefaultFileName = "LiftoffLyrics-data.txt";
        public const string ImportSuffix = ".before-import-";
        public const int MaxDataBytes = 4 * 1024 * 1024;
        public const int MaxExportBytes = 16 * 1024 * 1024;

        public const string BadFileMessage =
            "This data file is not a complete Liftoff Lyrics data export. Import was refused and your data was not changed.";

        public const string NewerFileMessage =
            "This data file is from a newer version of Liftoff Lyrics. Import was refused and your data was not changed.";

        public const string ExportTitle = "Export data";
        public const string ImportTitle = "Import data";
        public const string PlayingQuestion =
            "A song is playing. Stop the song and click Import data again, or choose Yes to import now and apply the new data on the next song.";

        private sealed class ParsedExport
        {
            public bool SpotsPresent;
            public byte[] Spots = new byte[0];
            public bool LooksPresent;
            public byte[] Looks = new byte[0];
        }

        /// <summary>Write both data files into one export file the user picked.</summary>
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
                bool spotsPresent, looksPresent;
                var spots = ReadOptional(Path.Combine(dataFolder, LineSpotsFileName), out spotsPresent);
                var looks = ReadOptional(Path.Combine(dataFolder, SongLooksFileName), out looksPresent);
                if (spots == null || looks == null)
                {
                    message = "Export data failed: a data file is too large to export.";
                    return false;
                }

                var version = (appVersion ?? string.Empty).Trim();
                if (version.Length == 0)
                {
                    version = "unknown";
                }

                var sb = new StringBuilder();
                sb.Append(Magic).Append('\n');
                sb.Append("format=").Append(FormatVersion.ToString(CultureInfo.InvariantCulture)).Append('\n');
                sb.Append("version=").Append(version).Append('\n');
                sb.Append("date=").Append(utcNow.ToUniversalTime()
                    .ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)).Append('\n');
                AppendSection(sb, LineSpotsFileName, spotsPresent, spots);
                AppendSection(sb, SongLooksFileName, looksPresent, looks);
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

        /// <summary>
        /// Check and import one export file. Existing files are never touched on a bad,
        /// partial, newer or unreadable file. Old files are copied first, then replaced
        /// with the exact exported bytes.
        /// </summary>
        public static SongDataImportResult Import(string dataFolder, string exportPath, DateTime utcNow)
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

            var spotsPath = Path.Combine(dataFolder, LineSpotsFileName);
            var looksPath = Path.Combine(dataFolder, SongLooksFileName);
            var spotsExisted = File.Exists(spotsPath);
            var looksExisted = File.Exists(looksPath);
            var stamp = utcNow.ToUniversalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var spotsBackup = string.Empty;
            var looksBackup = string.Empty;
            var backups = new List<string>();

            try
            {
                if (spotsExisted)
                {
                    spotsBackup = UniqueBackupPath(spotsPath, stamp);
                    File.Copy(spotsPath, spotsBackup, false);
                    backups.Add(Path.GetFileName(spotsBackup));
                }

                if (looksExisted)
                {
                    looksBackup = UniqueBackupPath(looksPath, stamp);
                    File.Copy(looksPath, looksBackup, false);
                    backups.Add(Path.GetFileName(looksBackup));
                }
            }
            catch (Exception)
            {
                result.Message = "Import data failed: the old files could not be copied first, so no data was changed.";
                return result;
            }

            try
            {
                ApplyTarget(spotsPath, parsed.SpotsPresent, parsed.Spots);
                ApplyTarget(looksPath, parsed.LooksPresent, parsed.Looks);
            }
            catch (Exception)
            {
                RestoreTarget(spotsPath, spotsExisted, spotsBackup);
                RestoreTarget(looksPath, looksExisted, looksBackup);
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

        private static void AppendSection(StringBuilder sb, string name, bool present, byte[] data)
        {
            sb.Append(name).Append(".present=").Append(present ? "1" : "0").Append('\n');
            sb.Append(name).Append(".size=").Append((present ? data.Length : 0)
                .ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append(name).Append(".data=").Append(present ? Convert.ToBase64String(data) : string.Empty)
                .Append('\n');
        }

        private static byte[] ReadOptional(string path, out bool present)
        {
            if (!File.Exists(path))
            {
                present = false;
                return new byte[0];
            }

            var info = new FileInfo(path);
            if (info.Length > MaxDataBytes)
            {
                present = false;
                return null;
            }

            present = true;
            return File.ReadAllBytes(path);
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

            if (format > FormatVersion)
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

            var result = new ParsedExport();
            if (!TrySection(values, LineSpotsFileName, out result.SpotsPresent, out result.Spots) ||
                !TrySection(values, SongLooksFileName, out result.LooksPresent, out result.Looks))
            {
                return false;
            }

            parsed = result;
            message = string.Empty;
            return true;
        }

        private static bool TrySection(Dictionary<string, string> values, string name,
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

        private static void ApplyTarget(string path, bool present, byte[] data)
        {
            if (!present)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                return;
            }

            WriteAtomic(path, data);
        }

        private static void RestoreTarget(string path, bool existed, string backupPath)
        {
            try
            {
                if (existed && !string.IsNullOrEmpty(backupPath) && File.Exists(backupPath))
                {
                    File.Copy(backupPath, path, true);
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

            var temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(temp, bytes);
                File.Copy(temp, path, true);
            }
            finally
            {
                try
                {
                    if (File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
