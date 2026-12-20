using System;
using System.Collections.Generic;
using System.IO;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Reads the local music folder: song files and .m3u / .m3u8 playlists. Everything here
    /// is plain text and paths, so the playlist rules can be tested without the game.
    /// </summary>
    public sealed class LocalPlaylist
    {
        public string Name = string.Empty;
        public List<string> Files = new List<string>();
    }

    public static class LocalPlaylists
    {
        public const string AllSongsName = "All songs";

        public static readonly string[] AudioExtensions = { ".ogg", ".wav", ".mp3" };
        public static readonly string[] PlaylistExtensions = { ".m3u", ".m3u8" };

        /// <summary>True for a song file the player can load: .ogg, .wav or .mp3.</summary>
        public static bool IsAudio(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            var extension = Path.GetExtension(path);
            for (var i = 0; i < AudioExtensions.Length; i++)
            {
                if (string.Equals(extension, AudioExtensions[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True for a playlist file: .m3u or .m3u8.</summary>
        public static bool IsPlaylist(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            var extension = Path.GetExtension(path);
            for (var i = 0; i < PlaylistExtensions.Length; i++)
            {
                if (string.Equals(extension, PlaylistExtensions[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Read the Music folder into playlists. A missing folder is made; a bad playlist
        /// file is skipped with one plain note. Never throws. 1.89.0.
        /// </summary>
        public static List<LocalPlaylist> ScanFolder(string folder, out string problem,
            out List<string> notes)
        {
            var playlists = new List<LocalPlaylist>();
            problem = string.Empty;
            notes = new List<string>();
            try
            {
                if (string.IsNullOrWhiteSpace(folder))
                {
                    problem = "the song folder path is empty";
                    return playlists;
                }

                Directory.CreateDirectory(folder);
                var found = CollectFiles(folder, notes);

                var all = new LocalPlaylist { Name = AllSongsName };
                var playlistFiles = new List<string>();
                for (var i = 0; i < found.Count; i++)
                {
                    if (IsAudio(found[i]))
                    {
                        all.Files.Add(found[i]);
                    }
                    else if (IsPlaylist(found[i]))
                    {
                        playlistFiles.Add(found[i]);
                    }
                }

                if (all.Files.Count > 0)
                {
                    playlists.Add(all);
                }

                for (var p = 0; p < playlistFiles.Count; p++)
                {
                    var name = NameOf(playlistFiles[p]);
                    var read = FileResilience.ReadTextWithLatin1Fallback(playlistFiles[p]);
                    if (read.State == SafeFileState.Missing)
                    {
                        notes.Add("playlist '" + name + "' was not found; skipped");
                        continue;
                    }

                    if (read.State == SafeFileState.Empty)
                    {
                        notes.Add("playlist '" + name + "' is empty; skipped");
                        continue;
                    }

                    if (read.State != SafeFileState.Ok)
                    {
                        notes.Add("playlist '" + name + "' is corrupt (" + read.Message +
                                  "); skipped");
                        continue;
                    }

                    if (!string.IsNullOrEmpty(read.Message))
                    {
                        notes.Add("playlist '" + name + "': " + read.Message);
                    }

                    var entries = ParseM3u(read.Text);
                    var list = new LocalPlaylist { Name = name };
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (var e = 0; e < entries.Count; e++)
                    {
                        var path = Resolve(entries[e], folder, folder);
                        if (path != null && seen.Add(path))
                        {
                            list.Files.Add(path);
                        }
                    }

                    if (list.Files.Count > 0)
                    {
                        playlists.Add(list);
                    }
                    else
                    {
                        notes.Add("playlist '" + name + "' has no song files; skipped");
                    }
                }
            }
            catch (Exception exception)
            {
                problem = "the song folder could not be read: " + exception.Message;
            }

            return playlists;
        }

        /// <summary>The entries of an .m3u file: one path a line, comment lines with # skipped.</summary>
        public static List<string> ParseM3u(string text)
        {
            var entries = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return entries;
            }

            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                entries.Add(line);
            }

            return entries;
        }

        /// <summary>
        /// The song file a playlist entry names, or null. An absolute path is used as it is;
        /// a relative path is looked for beside the playlist first, then in the music folder,
        /// and then by its bare file name in those two folders.
        /// </summary>
        public static string Resolve(string entry, string playlistDir, string musicDir)
        {
            if (string.IsNullOrEmpty(entry))
            {
                return null;
            }

            var text = entry.Trim().Trim('"');
            if (text.Length == 0)
            {
                return null;
            }

            var bare = text;
            try
            {
                bare = Path.GetFileName(text);
            }
            catch (Exception)
            {
                // Keep the entry as written.
            }

            var candidates = new List<string>(5);
            try
            {
                if (Path.IsPathRooted(text))
                {
                    candidates.Add(text);
                }
                else
                {
                    if (!string.IsNullOrEmpty(playlistDir))
                    {
                        candidates.Add(Path.Combine(playlistDir, text));
                    }

                    if (!string.IsNullOrEmpty(musicDir))
                    {
                        candidates.Add(Path.Combine(musicDir, text));
                    }
                }

                if (!string.IsNullOrEmpty(bare))
                {
                    if (!string.IsNullOrEmpty(playlistDir))
                    {
                        candidates.Add(Path.Combine(playlistDir, bare));
                    }

                    if (!string.IsNullOrEmpty(musicDir))
                    {
                        candidates.Add(Path.Combine(musicDir, bare));
                    }
                }
            }
            catch (Exception)
            {
                return null;
            }

            for (var i = 0; i < candidates.Count; i++)
            {
                try
                {
                    if (IsAudio(candidates[i]) && File.Exists(candidates[i]))
                    {
                        return Path.GetFullPath(candidates[i]);
                    }
                }
                catch (Exception)
                {
                    // A bad path is skipped like a missing file.
                }
            }

            return null;
        }

        /// <summary>
        /// 1.156.45: every song and playlist file in this folder and its subfolders.
        /// Files are in a fixed case-insensitive full-path order. A subfolder that
        /// cannot be read is skipped with one plain note; folder links are skipped so
        /// a loop cannot hang the scan. The root folder read still goes to the caller.
        /// </summary>
        internal static List<string> CollectFiles(string folder, List<string> notes)
        {
            var files = new List<string>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return files;
            }

            files.AddRange(Directory.GetFiles(folder));
            var pending = new Queue<string>();
            string[] rootDirs;
            try
            {
                rootDirs = Directory.GetDirectories(folder);
            }
            catch (Exception)
            {
                AddFolderNote(notes, folder);
                files.Sort(StringComparer.OrdinalIgnoreCase);
                return files;
            }

            Array.Sort(rootDirs, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < rootDirs.Length; i++)
            {
                pending.Enqueue(rootDirs[i]);
            }

            while (pending.Count > 0)
            {
                var dir = pending.Dequeue();
                try
                {
                    var attributes = File.GetAttributes(dir);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }
                }
                catch (Exception)
                {
                    AddFolderNote(notes, dir);
                    continue;
                }

                string[] dirFiles;
                try
                {
                    dirFiles = Directory.GetFiles(dir);
                }
                catch (Exception)
                {
                    AddFolderNote(notes, dir);
                    continue;
                }

                files.AddRange(dirFiles);
                string[] subDirs;
                try
                {
                    subDirs = Directory.GetDirectories(dir);
                }
                catch (Exception)
                {
                    continue;
                }

                Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < subDirs.Length; i++)
                {
                    pending.Enqueue(subDirs[i]);
                }
            }

            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files;
        }

        private static void AddFolderNote(List<string> notes, string folder)
        {
            if (notes != null)
            {
                notes.Add("folder '" + Path.GetFileName(folder) + "' could not be read; skipped");
            }
        }

        /// <summary>The readable name of a playlist file or a song file: its name without extension.</summary>
        public static string NameOf(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return string.Empty;
            }

            try
            {
                return Path.GetFileNameWithoutExtension(path);
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
