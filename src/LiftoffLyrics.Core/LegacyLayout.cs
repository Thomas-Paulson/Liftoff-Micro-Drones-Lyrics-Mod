using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>What a one-time old-layout migration did.</summary>
    public sealed class LegacyMigrationResult
    {
        public int FilesMoved;
        public int DuplicatesRemoved;
        public int CachesRenamed;
        public int EmphasisRenamed;
        public int Failures;
        public string Message = string.Empty;

        public bool Changed
        {
            get
            {
                return FilesMoved > 0 || DuplicatesRemoved > 0 || CachesRenamed > 0 ||
                       EmphasisRenamed > 0 || Failures > 0;
            }
        }
    }

    /// <summary>
    /// 1.156.39: migrate an older plugin folder layout once, without losing a file.
    /// Old default lyric/cache folders (Lyrics, Cache and Songs) are merged into the
    /// current lyrics folder; audio files from an old Songs folder go to Music. Old
    /// cache names (before 1.156.38) and their .emph files are renamed to the current
    /// safe name next to the same lyric. An existing different file is never
    /// overwritten: the old file is kept with a .legacy-2 suffix. A missing or locked
    /// file is left in place and reported. This type never throws.
    /// </summary>
    public static class LegacyLayout
    {
        public static readonly string[] LegacyFolders = { "Cache", "Songs", "Lyrics" };
        private static readonly string[] AudioExtensions =
        {
            ".mp3", ".ogg", ".wav", ".flac", ".m4a", ".opus", ".aiff", ".aif", ".wma"
        };

        public static LegacyMigrationResult Migrate(string pluginFolder, string lyricsFolder,
            string cacheFolder, string songFolder)
        {
            var result = new LegacyMigrationResult();
            try
            {
                if (string.IsNullOrEmpty(pluginFolder))
                {
                    return result;
                }

                var root = Path.GetFullPath(pluginFolder);
                var lyrics = string.IsNullOrEmpty(lyricsFolder)
                    ? Path.Combine(root, FolderRules.DefaultLyricsFolder)
                    : Path.GetFullPath(lyricsFolder);
                var cache = string.IsNullOrEmpty(cacheFolder) ? lyrics : Path.GetFullPath(cacheFolder);
                var songs = string.IsNullOrEmpty(songFolder)
                    ? Path.Combine(root, FolderRules.DefaultSongFolder)
                    : Path.GetFullPath(songFolder);

                for (var i = 0; i < LegacyFolders.Length; i++)
                {
                    var legacyName = LegacyFolders[i];
                    var oldDir = Path.Combine(root, legacyName);
                    if (!Directory.Exists(oldDir))
                    {
                        continue;
                    }

                    if (SamePath(oldDir, lyrics) || SamePath(oldDir, cache) || SamePath(oldDir, songs))
                    {
                        continue;
                    }

                    MergeFolder(oldDir, lyrics, songs, result);
                }

                MigrateCacheNames(lyrics, result);
                if (!SamePath(lyrics, cache))
                {
                    MigrateCacheNames(cache, result);
                }

                if (result.Changed)
                {
                    var parts = new List<string>();
                    if (result.FilesMoved > 0)
                    {
                        parts.Add("moved " + result.FilesMoved.ToString() + " old file(s) into the new folders");
                    }

                    if (result.DuplicatesRemoved > 0)
                    {
                        parts.Add("removed " + result.DuplicatesRemoved.ToString() + " identical duplicate(s)");
                    }

                    if (result.CachesRenamed > 0)
                    {
                        parts.Add("renamed " + result.CachesRenamed.ToString() + " old cache file(s)");
                    }

                    if (result.EmphasisRenamed > 0)
                    {
                        parts.Add("renamed " + result.EmphasisRenamed.ToString() + " emphasis file(s)");
                    }

                    if (result.Failures > 0)
                    {
                        parts.Add(result.Failures.ToString() + " file(s) were left in place");
                    }

                    result.Message = "Layout: " + string.Join(", ", parts.ToArray()) + ".";
                }
            }
            catch (Exception exception)
            {
                result.Failures++;
                result.Message = "Layout: old layout migration stopped (" + OneLine(exception.Message) +
                                 "); the kept files still work.";
            }

            return result;
        }

        /// <summary>
        /// Return the current cache path for a song. When only an old-name cache file
        /// from an earlier version exists, move it and its .emph files to the current
        /// name once. Never throws.
        /// </summary>
        public static string EnsureCachePath(string folder, string artist, string title)
        {
            try
            {
                var current = LyricCache.PathFor(folder, artist, title);
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder) || File.Exists(current))
                {
                    return current;
                }

                var wantedKey = TitleClean.Key(artist, title);
                if (wantedKey.Length == 0)
                {
                    return current;
                }

                var files = Directory.GetFiles(folder, "*.lrc");
                for (var i = 0; i < files.Length; i++)
                {
                    var candidate = files[i];
                    if (SamePath(candidate, current) || IsBackupName(Path.GetFileName(candidate)))
                    {
                        continue;
                    }

                    var read = FileResilience.ReadText(candidate, 2 * 1024 * 1024);
                    if (read.State != SafeFileState.Ok || !IsCacheFile(read.Text))
                    {
                        continue;
                    }

                    var fileArtist = LyricCache.HeaderValue(read.Text, "ar", string.Empty);
                    var fileTitle = LyricCache.HeaderValue(read.Text, "ti", string.Empty);
                    if (fileArtist.Length == 0 || fileTitle.Length == 0)
                    {
                        continue;
                    }

                    if (!string.Equals(TitleClean.Key(fileArtist, fileTitle), wantedKey,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!MoveCachePair(candidate, current, false, new LegacyMigrationResult()))
                    {
                        continue;
                    }

                    if (File.Exists(current))
                    {
                        return current;
                    }
                }
            }
            catch (Exception)
            {
                // A missing, locked or read-only folder keeps the normal path.
            }

            try
            {
                return LyricCache.PathFor(folder, artist, title);
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static void MergeFolder(string oldDir, string lyricsFolder, string songFolder,
            LegacyMigrationResult result)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(oldDir, "*", SearchOption.AllDirectories);
            }
            catch (Exception)
            {
                result.Failures++;
                return;
            }

            for (var i = 0; i < files.Length; i++)
            {
                var source = files[i];
                try
                {
                    var name = Path.GetFileName(source);
                    if (IsBackupName(name))
                    {
                        continue;
                    }

                    var relative = source.Substring(oldDir.Length)
                        .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    var extension = Path.GetExtension(source).ToLowerInvariant();
                    var isAudio = Array.IndexOf(AudioExtensions, extension) >= 0;
                    var targetRoot = isAudio ? songFolder : lyricsFolder;
                    var target = Path.Combine(targetRoot, relative);
                    var parent = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(parent))
                    {
                        Directory.CreateDirectory(parent);
                    }

                    if (File.Exists(target))
                    {
                        if (FilesSame(source, target))
                        {
                            if (TryDelete(source))
                            {
                                result.DuplicatesRemoved++;
                            }
                            else
                            {
                                result.Failures++;
                            }

                            continue;
                        }

                        target = UniquePath(target);
                    }

                    if (MoveFileSafe(source, target))
                    {
                        result.FilesMoved++;
                    }
                    else
                    {
                        result.Failures++;
                    }
                }
                catch (Exception)
                {
                    result.Failures++;
                }
            }

            RemoveEmptyFolders(oldDir);
        }

        private static void MigrateCacheNames(string folder, LegacyMigrationResult result)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return;
            }

            string[] files;
            try
            {
                files = Directory.GetFiles(folder, "*.lrc");
            }
            catch (Exception)
            {
                result.Failures++;
                return;
            }

            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < files.Length; i++)
            {
                var source = files[i];
                try
                {
                    var sourceName = Path.GetFileName(source);
                    if (IsBackupName(sourceName))
                    {
                        continue;
                    }

                    var read = FileResilience.ReadText(source, 2 * 1024 * 1024);
                    if (read.State != SafeFileState.Ok || !IsCacheFile(read.Text))
                    {
                        continue;
                    }

                    var artist = LyricCache.HeaderValue(read.Text, "ar", string.Empty);
                    var title = LyricCache.HeaderValue(read.Text, "ti", string.Empty);
                    if (artist.Length == 0 || title.Length == 0)
                    {
                        continue;
                    }

                    var wantedName = LyricCache.FileName(artist, title);
                    if (string.IsNullOrEmpty(wantedName) ||
                        string.Equals(sourceName, wantedName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var target = Path.Combine(folder, wantedName);
                    if (File.Exists(target))
                    {
                        if (FilesSame(source, target))
                        {
                            MoveEmphasis(source, target, true, result);
                            if (TryDelete(source))
                            {
                                result.DuplicatesRemoved++;
                            }
                            else
                            {
                                result.Failures++;
                            }
                        }

                        continue;
                    }

                    if (MoveCachePair(source, target, true, result))
                    {
                        result.CachesRenamed++;
                    }
                    else
                    {
                        result.Failures++;
                    }
                }
                catch (Exception)
                {
                    result.Failures++;
                }
            }
        }

        private static bool MoveCachePair(string oldLyric, string newLyric, bool countEmphasis,
            LegacyMigrationResult result)
        {
            try
            {
                if (File.Exists(newLyric))
                {
                    return true;
                }

                MoveEmphasis(oldLyric, newLyric, countEmphasis, result);
                if (!MoveFileSafe(oldLyric, newLyric))
                {
                    return false;
                }

                return File.Exists(newLyric);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void MoveEmphasis(string oldLyric, string newLyric, bool count,
            LegacyMigrationResult result)
        {
            var pairs = new[]
            {
                Path.ChangeExtension(oldLyric, ".emph.json"), EmphasisFile.JsonPathFor(newLyric)
            };
            var txt = new[]
            {
                Path.ChangeExtension(oldLyric, ".emph.txt"), EmphasisFile.TxtPathFor(newLyric)
            };
            MoveOneEmphasis(pairs[0], pairs[1], count, result);
            MoveOneEmphasis(txt[0], txt[1], count, result);
        }

        private static void MoveOneEmphasis(string source, string target, bool count,
            LegacyMigrationResult result)
        {
            try
            {
                if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(target) ||
                    !File.Exists(source))
                {
                    return;
                }

                if (SamePath(source, target))
                {
                    return;
                }

                if (File.Exists(target))
                {
                    if (FilesSame(source, target))
                    {
                        TryDelete(source);
                    }

                    return;
                }

                if (MoveFileSafe(source, target) && count)
                {
                    result.EmphasisRenamed++;
                }
            }
            catch (Exception)
            {
                if (count)
                {
                    result.Failures++;
                }
            }
        }

        private static bool MoveFileSafe(string source, string target)
        {
            try
            {
                if (SamePath(source, target))
                {
                    return true;
                }

                if (File.Exists(target))
                {
                    return false;
                }

                try
                {
                    File.Move(source, target);
                    return File.Exists(target) && !File.Exists(source);
                }
                catch (IOException)
                {
                    // A different drive cannot be moved in one step: copy, verify, then remove.
                }

                File.Copy(source, target, false);
                if (!File.Exists(target) || new FileInfo(target).Length != new FileInfo(source).Length)
                {
                    try { File.Delete(target); } catch (Exception) { }
                    return false;
                }

                return TryDelete(source);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool FilesSame(string a, string b)
        {
            try
            {
                var left = new FileInfo(a);
                var right = new FileInfo(b);
                if (!left.Exists || !right.Exists || left.Length != right.Length)
                {
                    return false;
                }

                using (var first = new FileStream(a, FileMode.Open, FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete))
                using (var second = new FileStream(b, FileMode.Open, FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete))
                {
                    var bufferA = new byte[8192];
                    var bufferB = new byte[8192];
                    while (true)
                    {
                        var readA = first.Read(bufferA, 0, bufferA.Length);
                        var readB = second.Read(bufferB, 0, bufferB.Length);
                        if (readA != readB)
                        {
                            return false;
                        }

                        if (readA <= 0)
                        {
                            return true;
                        }

                        for (var i = 0; i < readA; i++)
                        {
                            if (bufferA[i] != bufferB[i])
                            {
                                return false;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsCacheFile(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            return text.IndexOf("[ll-source:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("[ll-id:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("[ll-word:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("[ll-miss:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("[ll-lookup:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("[ll-track:", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsBackupName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            return name.IndexOf(".bad-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf(".old-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf(".legacy-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
        }

        private static string UniquePath(string target)
        {
            var folder = Path.GetDirectoryName(target) ?? string.Empty;
            var stem = Path.GetFileNameWithoutExtension(target);
            var extension = Path.GetExtension(target);
            for (var number = 2; number < 10000; number++)
            {
                var next = Path.Combine(folder, stem + ".legacy-" + number.ToString() + extension);
                if (!File.Exists(next))
                {
                    return next;
                }
            }

            return Path.Combine(folder, stem + ".legacy-" + Guid.NewGuid().ToString("N") + extension);
        }

        private static bool TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                return !File.Exists(path);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void RemoveEmptyFolders(string root)
        {
            try
            {
                var folders = Directory.GetDirectories(root, "*", SearchOption.AllDirectories);
                Array.Sort(folders, delegate(string a, string b)
                {
                    return b.Length.CompareTo(a.Length);
                });
                for (var i = 0; i < folders.Length; i++)
                {
                    try
                    {
                        if (Directory.GetFiles(folders[i]).Length == 0 &&
                            Directory.GetDirectories(folders[i]).Length == 0)
                        {
                            Directory.Delete(folders[i], false);
                        }
                    }
                    catch (Exception)
                    {
                    }
                }

                if (Directory.GetFiles(root).Length == 0 && Directory.GetDirectories(root).Length == 0)
                {
                    Directory.Delete(root, false);
                }
            }
            catch (Exception)
            {
            }
        }

        private static bool SamePath(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
            {
                return false;
            }

            try
            {
                var left = Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var right = Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var comparison = Path.DirectorySeparatorChar == '\\'
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal;
                return string.Equals(left, right, comparison);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string OneLine(string text)
        {
            return (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
        }
    }
}
