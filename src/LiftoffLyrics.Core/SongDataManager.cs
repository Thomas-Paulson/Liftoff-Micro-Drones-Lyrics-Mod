using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>One song the mod remembers per-song data for.</summary>
    public sealed class StoredSongEntry
    {
        public string Key = string.Empty;
        public string DisplayName = string.Empty;
        public int LineSpotCount;
        public bool HasSavedLook;
    }

    /// <summary>The remembered song list, or one plain line when files are missing or damaged.</summary>
    public sealed class StoredSongListResult
    {
        public bool Ok;
        public string Message = string.Empty;
        public readonly List<StoredSongEntry> Songs = new List<StoredSongEntry>();
    }

    /// <summary>Result of a clear: one plain message and the old-file backup paths.</summary>
    public sealed class StoredSongClearResult
    {
        public bool Ok;
        public string Message = string.Empty;
        public string[] BackupPaths = new string[0];
    }

    /// <summary>
    /// 1.161.16: companion app view and clear of the per-song data files next to Songs.txt.
    /// The app works in its own process and only touches LineSpots.txt and SongLooks.txt
    /// (plus backup copies). Music, lyrics, Songs.txt and the running game are not touched.
    /// The file formats are the same small tab-separated formats the mod writes.
    /// </summary>
    public static class SongDataManager
    {
        public const string LineSpotsHeader = "# LiftoffLyrics lyric spots v1";
        public const string SongLooksHeader = "# LiftoffLyrics song looks v1";
        public const string UnavailableListMessage =
            "Stored song data is missing or damaged. Nothing can be cleared.";
        public const string UnavailableMessage =
            "Stored song data is missing or damaged. Nothing was cleared.";
        public const string EmptyMessage = "No stored song data yet.";
        public const string ClearOneQuestionPrefix = "Clear stored data for ";
        public const string ClearAllQuestion = "Clear all stored song data?";
        public const string ClearTitle = "Clear stored song data";
        public const string ClearOneNote =
            " A copy of the old files is kept first. Your music, lyrics and Songs.txt are not changed.";
        public const string ClearAllNote =
            " Copies of the old files are kept first. Your music, lyrics and Songs.txt are not changed.";
        public const string ClearOneConfirmSuffix = "?";
        public const int MaxFileBytes = 4 * 1024 * 1024;

        private const string LineSpotsFile = SongDataTransfer.LineSpotsFileName;
        private const string SongLooksFile = SongDataTransfer.SongLooksFileName;

        private sealed class FileText
        {
            public bool Exists;
            public bool Valid;
            public bool HasBom;
            public string Newline = "\n";
            public bool TrailingNewline;
            public List<string> Lines = new List<string>();
            public string Text = string.Empty;
        }

        private sealed class ParsedSpots
        {
            public readonly List<StoredSongEntry> Songs = new List<StoredSongEntry>();
        }

        /// <summary>
        /// Read both data files and return one row per remembered song. Missing, damaged
        /// or unknown-format files give Ok=false with one plain message and an empty list.
        /// </summary>
        public static StoredSongListResult List(string dataFolder)
        {
            var result = new StoredSongListResult();
            if (string.IsNullOrWhiteSpace(dataFolder))
            {
                result.Message = UnavailableListMessage;
                return result;
            }

            FileText spotsFile, looksFile;
            ParsedSpots spots;
            List<string> looks;
            if (!TryReadSpots(dataFolder, out spotsFile, out spots) ||
                !TryReadLooks(dataFolder, out looksFile, out looks))
            {
                result.Ok = false;
                result.Message = UnavailableListMessage;
                return result;
            }

            var byKey = new Dictionary<string, StoredSongEntry>(StringComparer.OrdinalIgnoreCase);
            var ordered = new List<StoredSongEntry>();
            for (var i = 0; i < spots.Songs.Count; i++)
            {
                var song = spots.Songs[i];
                StoredSongEntry entry;
                if (!byKey.TryGetValue(song.Key, out entry))
                {
                    entry = new StoredSongEntry { Key = song.Key, DisplayName = DisplayFor(song.Key) };
                    byKey[song.Key] = entry;
                    ordered.Add(entry);
                }

                entry.LineSpotCount = song.LineSpotCount;
            }

            for (var i = 0; i < looks.Count; i++)
            {
                StoredSongEntry entry;
                if (!byKey.TryGetValue(looks[i], out entry))
                {
                    entry = new StoredSongEntry { Key = looks[i], DisplayName = DisplayFor(looks[i]) };
                    byKey[looks[i]] = entry;
                    ordered.Add(entry);
                }

                entry.HasSavedLook = true;
            }

            ordered.Sort(delegate(StoredSongEntry a, StoredSongEntry b)
            {
                var byName = string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                return byName != 0 ? byName : string.Compare(a.Key, b.Key, StringComparison.Ordinal);
            });
            result.Ok = true;
            result.Songs.AddRange(ordered);
            result.Message = ordered.Count == 0 ? EmptyMessage : string.Empty;
            return result;
        }

        /// <summary>Clear one song from both data files. Old files are copied first.</summary>
        public static StoredSongClearResult ClearSong(string dataFolder, string key, DateTime utcNow)
        {
            var result = new StoredSongClearResult();
            if (string.IsNullOrWhiteSpace(dataFolder) || string.IsNullOrWhiteSpace(key))
            {
                result.Message = UnavailableMessage;
                return result;
            }

            FileText spotsFile, looksFile;
            ParsedSpots spots;
            List<string> looks;
            if (!TryReadSpots(dataFolder, out spotsFile, out spots) ||
                !TryReadLooks(dataFolder, out looksFile, out looks))
            {
                result.Message = UnavailableMessage;
                return result;
            }

            var found = false;
            for (var i = 0; i < spots.Songs.Count; i++)
            {
                if (string.Equals(spots.Songs[i].Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                for (var i = 0; i < looks.Count; i++)
                {
                    if (string.Equals(looks[i], key, StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                        break;
                    }
                }
            }

            if (!found)
            {
                result.Message = "That song is no longer in the stored song data. Nothing was cleared.";
                return result;
            }

            var spotsPath = Path.Combine(dataFolder, LineSpotsFile);
            var looksPath = Path.Combine(dataFolder, SongLooksFile);
            var backups = BackupBoth(spotsPath, looksPath, utcNow, result);
            if (backups == null)
            {
                return result;
            }

            var newSpots = RemoveSpotSong(spotsFile, key);
            var newLooks = RemoveLookSong(looksFile, key);
            try
            {
                if (!string.Equals(newSpots, spotsFile.Text, StringComparison.Ordinal))
                {
                    WriteFileText(spotsPath, spotsFile, newSpots);
                }

                if (!string.Equals(newLooks, looksFile.Text, StringComparison.Ordinal))
                {
                    WriteFileText(looksPath, looksFile, newLooks);
                }
            }
            catch (Exception)
            {
                RestoreBoth(spotsPath, looksPath, backups);
                result.Message = "Clear stored data failed. The old data files were put back.";
                return result;
            }

            result.Ok = true;
            result.BackupPaths = backups;
            result.Message = "Cleared stored data for " + DisplayFor(key) + "." + BackupNote(backups);
            return result;
        }

        /// <summary>Clear every song from both data files. Old files are copied first.</summary>
        public static StoredSongClearResult ClearAll(string dataFolder, DateTime utcNow)
        {
            var result = new StoredSongClearResult();
            if (string.IsNullOrWhiteSpace(dataFolder))
            {
                result.Message = UnavailableMessage;
                return result;
            }

            FileText spotsFile, looksFile;
            ParsedSpots spots;
            List<string> looks;
            if (!TryReadSpots(dataFolder, out spotsFile, out spots) ||
                !TryReadLooks(dataFolder, out looksFile, out looks))
            {
                result.Message = UnavailableMessage;
                return result;
            }

            if (spots.Songs.Count == 0 && looks.Count == 0)
            {
                result.Ok = true;
                result.Message = "There was no stored song data to clear.";
                return result;
            }

            var spotsPath = Path.Combine(dataFolder, LineSpotsFile);
            var looksPath = Path.Combine(dataFolder, SongLooksFile);
            var backups = BackupBoth(spotsPath, looksPath, utcNow, result);
            if (backups == null)
            {
                return result;
            }

            var newSpots = spotsFile.TrailingNewline ? LineSpotsHeader + spotsFile.Newline : LineSpotsHeader;
            var newLooks = looksFile.TrailingNewline ? SongLooksHeader + looksFile.Newline : SongLooksHeader;
            try
            {
                WriteFileText(spotsPath, spotsFile, newSpots);
                WriteFileText(looksPath, looksFile, newLooks);
            }
            catch (Exception)
            {
                RestoreBoth(spotsPath, looksPath, backups);
                result.Message = "Clear all stored song data failed. The old data files were put back.";
                return result;
            }

            result.Ok = true;
            result.BackupPaths = backups;
            result.Message = "Cleared all stored song data." + BackupNote(backups);
            return result;
        }

        // ------------------------------------------------------------------ reading and checking

        private static bool TryReadSpots(string folder, out FileText file, out ParsedSpots parsed)
        {
            file = ReadText(Path.Combine(folder, LineSpotsFile));
            parsed = new ParsedSpots();
            if (!file.Valid)
            {
                return false;
            }

            var header = false;
            StoredSongEntry current = null;
            var currentSpotLines = 0;
            for (var i = 0; i < file.Lines.Count; i++)
            {
                var line = file.Lines[i].Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                if (line[0] == '#')
                {
                    if (string.Equals(line, LineSpotsHeader, StringComparison.Ordinal))
                    {
                        header = true;
                    }

                    continue;
                }

                if (!header)
                {
                    return false;
                }

                var parts = line.Split('\t');
                if (string.Equals(parts[0], "song", StringComparison.Ordinal))
                {
                    if (current != null && currentSpotLines != current.LineSpotCount)
                    {
                        return false;
                    }

                    if (parts.Length < 4)
                    {
                        return false;
                    }

                    var key = parts[1].Trim();
                    var map = parts[2].Trim();
                    int declared;
                    if (key.Length == 0 || map.Length == 0 ||
                        !int.TryParse(parts[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out declared) ||
                        declared <= 0 || declared > 40)
                    {
                        return false;
                    }

                    current = new StoredSongEntry { Key = key, LineSpotCount = declared };
                    parsed.Songs.Add(current);
                    currentSpotLines = 0;
                    continue;
                }

                if (string.Equals(parts[0], "spot", StringComparison.Ordinal))
                {
                    if (current == null || parts.Length < 19)
                    {
                        return false;
                    }

                    currentSpotLines++;
                    if (currentSpotLines > current.LineSpotCount)
                    {
                        return false;
                    }

                    continue;
                }

                return false;
            }

            if (!header)
            {
                return false;
            }

            if (current != null && currentSpotLines != current.LineSpotCount)
            {
                return false;
            }

            return true;
        }

        private static bool TryReadLooks(string folder, out FileText file, out List<string> keys)
        {
            file = ReadText(Path.Combine(folder, SongLooksFile));
            keys = new List<string>();
            if (!file.Valid)
            {
                return false;
            }

            var header = false;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < file.Lines.Count; i++)
            {
                var line = file.Lines[i].Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                if (line[0] == '#')
                {
                    if (string.Equals(line, SongLooksHeader, StringComparison.Ordinal))
                    {
                        header = true;
                    }

                    continue;
                }

                if (!header)
                {
                    return false;
                }

                var parts = line.Split('\t');
                if (parts.Length < 3 || !string.Equals(parts[0], "look", StringComparison.Ordinal))
                {
                    return false;
                }

                var key = parts[1].Trim();
                if (key.Length == 0 || seen.Contains(key))
                {
                    return false;
                }

                var validFields = 0;
                for (var p = 2; p < parts.Length; p++)
                {
                    var field = parts[p].Trim();
                    var equals = field.IndexOf('=');
                    if (equals <= 0)
                    {
                        return false;
                    }

                    var name = field.Substring(0, equals).Trim().ToLowerInvariant();
                    var value = field.Substring(equals + 1).Trim();
                    if (name == "preset")
                    {
                        if (value.Length == 0)
                        {
                            return false;
                        }

                        validFields++;
                    }
                    else if (name == "scale" || name == "distance")
                    {
                        double number;
                        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) ||
                            double.IsNaN(number) || double.IsInfinity(number))
                        {
                            return false;
                        }

                        validFields++;
                    }
                    else
                    {
                        return false;
                    }
                }

                if (validFields == 0)
                {
                    return false;
                }

                seen.Add(key);
                keys.Add(key);
            }

            return header;
        }

        private static FileText ReadText(string path)
        {
            var file = new FileText();
            string error;
            var bytes = FileResilience.ReadBytesShared(path, MaxFileBytes, out error);
            if (bytes == null)
            {
                return file;
            }

            file.Exists = true;
            var offset = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                file.HasBom = true;
                offset = 3;
            }

            try
            {
                file.Text = new UTF8Encoding(false, true).GetString(bytes, offset, bytes.Length - offset);
            }
            catch (Exception)
            {
                return file;
            }

            if (file.Text.Length == 0)
            {
                return file;
            }

            file.Newline = file.Text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            file.TrailingNewline = file.Text.EndsWith("\n", StringComparison.Ordinal);
            var normal = file.Text.Replace("\r\n", "\n").Replace('\r', '\n');
            var lines = normal.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (i == lines.Length - 1 && lines[i].Length == 0 && file.TrailingNewline)
                {
                    break;
                }

                file.Lines.Add(lines[i]);
            }

            file.Valid = true;
            return file;
        }

        private static string DisplayFor(string key)
        {
            var clean = (key ?? string.Empty).Trim();
            if (clean.Length == 0)
            {
                return "(unknown song)";
            }

            return clean.Replace("|", " - ");
        }

        // ------------------------------------------------------------------ editing and backups

        private static string RemoveSpotSong(FileText file, string key)
        {
            var kept = new List<string>();
            var skipping = false;
            for (var i = 0; i < file.Lines.Count; i++)
            {
                var line = file.Lines[i];
                var trimmed = line.Trim();
                var parts = line.Split('\t');
                if (trimmed.Length > 0 && string.Equals(parts[0], "song", StringComparison.Ordinal))
                {
                    var songKey = parts.Length > 1 ? parts[1].Trim() : string.Empty;
                    skipping = string.Equals(songKey, key, StringComparison.OrdinalIgnoreCase);
                    if (!skipping)
                    {
                        kept.Add(line);
                    }

                    continue;
                }

                if (trimmed.Length > 0 && string.Equals(parts[0], "spot", StringComparison.Ordinal))
                {
                    if (!skipping)
                    {
                        kept.Add(line);
                    }

                    continue;
                }

                skipping = false;
                kept.Add(line);
            }

            return JoinLines(file, kept);
        }

        private static string RemoveLookSong(FileText file, string key)
        {
            var kept = new List<string>();
            for (var i = 0; i < file.Lines.Count; i++)
            {
                var line = file.Lines[i];
                var parts = line.Split('\t');
                if (string.Equals(parts[0], "look", StringComparison.Ordinal) && parts.Length > 1 &&
                    string.Equals(parts[1].Trim(), key, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                kept.Add(line);
            }

            return JoinLines(file, kept);
        }

        private static string JoinLines(FileText file, List<string> lines)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < lines.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(file.Newline);
                }

                sb.Append(lines[i]);
            }

            if (file.TrailingNewline && lines.Count > 0)
            {
                sb.Append(file.Newline);
            }

            return sb.ToString();
        }

        private static string[] BackupBoth(string spotsPath, string looksPath, DateTime utcNow,
            StoredSongClearResult result)
        {
            var stamp = utcNow.ToUniversalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var backups = new List<string>();
            try
            {
                var spotsBackup = UniqueBackupPath(spotsPath, stamp);
                string copyError;
                if (!FileResilience.CopyShared(spotsPath, spotsBackup, out copyError))
                {
                    throw new IOException(copyError);
                }

                backups.Add(spotsBackup);
                var looksBackup = UniqueBackupPath(looksPath, stamp);
                if (!FileResilience.CopyShared(looksPath, looksBackup, out copyError))
                {
                    throw new IOException(copyError);
                }

                backups.Add(looksBackup);
                var names = new string[backups.Count];
                for (var i = 0; i < backups.Count; i++)
                {
                    names[i] = Path.GetFileName(backups[i]);
                }

                result.BackupPaths = names;
                return backups.ToArray();
            }
            catch (Exception)
            {
                result.Message = "Clear stored data failed: the old files could not be copied first, so no data was changed.";
                return null;
            }
        }

        private static string BackupNote(string[] backups)
        {
            if (backups == null || backups.Length == 0)
            {
                return string.Empty;
            }

            var names = new string[backups.Length];
            for (var i = 0; i < backups.Length; i++)
            {
                names[i] = Path.GetFileName(backups[i]);
            }

            return " Copies of the old files are saved as " + string.Join(", ", names) + ".";
        }

        private static string UniqueBackupPath(string path, string stamp)
        {
            var basePath = path + SongDataTransfer.ImportSuffix + stamp;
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

        private static void RestoreBoth(string spotsPath, string looksPath, string[] backups)
        {
            try
            {
                if (backups != null && backups.Length >= 1 && File.Exists(backups[0]))
                {
                    RestoreFileAtomic(spotsPath, backups[0]);
                }

                if (backups != null && backups.Length >= 2 && File.Exists(backups[1]))
                {
                    RestoreFileAtomic(looksPath, backups[1]);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void RestoreFileAtomic(string path, string backup)
        {
            var bytes = File.ReadAllBytes(backup);
            string error;
            FileResilience.WriteAtomicSharedBytes(path, bytes, out error);
        }

        private static void WriteFileText(string path, FileText original, string text)
        {
            var body = new UTF8Encoding(false).GetBytes(text ?? string.Empty);
            var bytes = body;
            if (original.HasBom)
            {
                bytes = new byte[body.Length + 3];
                bytes[0] = 0xEF;
                bytes[1] = 0xBB;
                bytes[2] = 0xBF;
                Buffer.BlockCopy(body, 0, bytes, 3, body.Length);
            }

            string error;
            if (!FileResilience.WriteAtomicSharedBytes(path, bytes, out error))
            {
                throw new IOException(string.IsNullOrEmpty(error) ? "the file could not be written" : error);
            }
        }
    }
}
