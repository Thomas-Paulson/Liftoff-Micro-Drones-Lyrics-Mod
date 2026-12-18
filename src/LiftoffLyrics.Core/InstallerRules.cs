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
