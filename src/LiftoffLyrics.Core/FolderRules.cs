using System;
using System.IO;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The song and lyric folders. Each one can be a folder name under the plugin folder or
    /// a full path. The default layout stays Music and lyrics, so existing files are found.
    /// </summary>
    public static class FolderRules
    {
        public const string DefaultSongFolder = "Music";
        public const string DefaultLyricsFolder = "lyrics";

        /// <summary>Trim a folder value. An empty or invalid value falls back to the default.</summary>
        public static string Clean(string value, string fallback)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
            {
                text = text.Substring(1, text.Length - 2).Trim();
            }

            if (text.Length == 0)
            {
                return fallback ?? string.Empty;
            }

            var invalid = Path.GetInvalidPathChars();
            for (var i = 0; i < invalid.Length; i++)
            {
                if (text.IndexOf(invalid[i]) >= 0)
                {
                    return fallback ?? string.Empty;
                }
            }

            return text;
        }

        /// <summary>Resolve a folder value against the plugin folder. Never throws.</summary>
        public static string Resolve(string pluginFolder, string value, string fallback)
        {
            var root = pluginFolder ?? string.Empty;
            var text = Clean(value, fallback);
            try
            {
                var combined = Path.IsPathRooted(text) ? text : Path.Combine(root, text);
                return Path.GetFullPath(combined);
            }
            catch (Exception)
            {
                try
                {
                    return Path.Combine(root, fallback ?? string.Empty);
                }
                catch (Exception)
                {
                    return fallback ?? string.Empty;
                }
            }
        }

        /// <summary>
        /// True when the cache folder value is the shipped default. Then the lookup cache
        /// follows the lyrics folder, so a custom lyrics folder keeps its own cache.
        /// </summary>
        public static bool IsDefaultCache(string value)
        {
            var text = Clean(value, DefaultLyricsFolder);
            return string.Equals(text, DefaultLyricsFolder, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(text, "Cache", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(text, "Songs", StringComparison.OrdinalIgnoreCase);
        }

        public static string ResolveCache(string pluginFolder, string cacheValue, string lyricsFolderPath)
        {
            if (IsDefaultCache(cacheValue))
            {
                return lyricsFolderPath ?? string.Empty;
            }

            return Resolve(pluginFolder, cacheValue, DefaultLyricsFolder);
        }

        /// <summary>True when two folder paths point at the same place.</summary>
        public static bool Same(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
            {
                return false;
            }

            try
            {
                var left = Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var right = Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'),
                    StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
