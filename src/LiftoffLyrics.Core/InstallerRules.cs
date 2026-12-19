using System;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Shared installer and verifier rules. The PowerShell scripts use the same names and
    /// formats; the offline tests check these helpers and the script text.
    /// </summary>
    public static class InstallerRules
    {
        public const string BackupPrefix = "LiftoffLyrics-backup-";
        public const string BackupStampFormat = "yyyyMMdd-HHmmss";

        public static readonly string[] PluginFileNames =
        {
            "LiftoffLyrics.dll",
            "LiftoffLyricsControl.exe",
            "ArchivoBlack-Regular.ttf",
            "NeonGlyphs.txt",
            "MediaWatcher.ps1",
            "SourceCheck.exe"
        };

        public static readonly string[] ProtectedNames =
        {
            "Music",
            "lyrics",
            "LyricOffsets.txt",
            "logs",
            "control"
        };

        public static string BackupFolderName(DateTime when, int suffix)
        {
            var name = BackupPrefix + when.ToString(BackupStampFormat, CultureInfo.InvariantCulture);
            if (suffix > 1)
            {
                name += "-" + suffix.ToString(CultureInfo.InvariantCulture);
            }

            return name;
        }

        /// <summary>
        /// Newest-first order key for a backup folder name. The suffix is a number, so
        /// "-10" is newer than "-2"; plain text sorting put "-2" first.
        /// </summary>
        public static long BackupSortKey(string folderName)
        {
            var name = (folderName ?? string.Empty).Trim().TrimEnd('/', '\\');
            var slash = name.LastIndexOfAny(new[] { '/', '\\' });
            if (slash >= 0)
            {
                name = name.Substring(slash + 1);
            }

            if (!name.StartsWith(BackupPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            var parts = name.Substring(BackupPrefix.Length).Split('-');
            if (parts.Length < 2 || parts.Length > 3 ||
                parts[0].Length != 8 || parts[1].Length != 6)
            {
                return 0;
            }

            long stamp;
            if (!long.TryParse(parts[0] + parts[1], NumberStyles.None,
                    CultureInfo.InvariantCulture, out stamp))
            {
                return 0;
            }

            var suffix = 1;
            if (parts.Length == 3 &&
                (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out suffix) ||
                 suffix < 1))
            {
                return 0;
            }

            return stamp * 100000L + suffix;
        }

        public static bool IsProtectedRelativePath(string relative)
        {
            if (string.IsNullOrWhiteSpace(relative))
            {
                return false;
            }

            var norm = relative.Replace('/', '\\').TrimStart('\\').ToLowerInvariant();
            if (norm == "bepinex\\config" || norm.StartsWith("bepinex\\config\\", StringComparison.Ordinal))
            {
                return true;
            }

            const string pluginPrefix = "bepinex\\plugins\\liftofflyrics\\";
            var inside = norm.StartsWith(pluginPrefix, StringComparison.Ordinal)
                ? norm.Substring(pluginPrefix.Length)
                : norm;
            if (inside == "lyricoffsets.txt" || inside == "songs.txt")
            {
                return true;
            }

            for (var i = 0; i < ProtectedNames.Length; i++)
            {
                var name = ProtectedNames[i].ToLowerInvariant();
                if (inside == name || inside.StartsWith(name + "\\", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public static string NormalizeVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var parts = text.Trim().Split('.');
            var count = parts.Length;
            while (count > 3 && parts[count - 1] == "0")
            {
                count--;
            }

            return string.Join(".", parts, 0, count);
        }
    }
}
