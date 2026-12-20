using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.128.0: remember that the old-timing notice was shown for the current
    /// LyricOffsets.txt and Songs.txt contents. The notice stays away until either
    /// file changes again; a later save writes the format marker and clears it too.
    /// </summary>
    public static class LegacyNoticeGate
    {
        public const string FileName = "old-timing-notice.txt";

        public static string StatePath(string controlFolder)
        {
            return Path.Combine(controlFolder ?? string.Empty, FileName);
        }

        /// <summary>Stable signature of both timing files, including their timestamps and contents.</summary>
        public static string Signature(string pluginFolder)
        {
            var root = pluginFolder ?? string.Empty;
            var sb = new StringBuilder();
            AppendFile(sb, Path.Combine(root, "LyricOffsets.txt"));
            sb.Append('|');
            AppendFile(sb, Path.Combine(root, "Songs.txt"));
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
                var hex = new StringBuilder(bytes.Length * 2);
                for (var i = 0; i < bytes.Length; i++)
                {
                    hex.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                }

                return hex.ToString();
            }
        }

        public static bool ShouldShow(string notice, string signature, string savedSignature)
        {
            if (string.IsNullOrEmpty(notice))
            {
                return false;
            }

            return !string.Equals(signature ?? string.Empty, savedSignature ?? string.Empty,
                StringComparison.Ordinal);
        }

        /// <summary>
        /// 1.131.0: show the notice when neither the saved file nor this app run has
        /// seen the current timing signature. A stale file plus a failed save still
        /// shows the notice once per run.
        /// </summary>
        public static bool ShouldShowOnce(string notice, string signature, string diskSaved,
            string runSaved)
        {
            return ShouldShow(notice, signature, diskSaved) &&
                   ShouldShow(notice, signature, runSaved);
        }

        public static string ReadSaved(string statePath)
        {
            try
            {
                return File.Exists(statePath) ? File.ReadAllText(statePath).Trim() : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static void Save(string statePath, string signature)
        {
            try
            {
                var folder = Path.GetDirectoryName(statePath);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                string error;
                FileResilience.WriteAtomic(statePath, signature ?? string.Empty, out error);
            }
            catch
            {
            }
        }

        private static void AppendFile(StringBuilder sb, string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    sb.Append("0");
                    return;
                }

                var info = new FileInfo(path);
                sb.Append("1:").Append(info.Length.ToString(CultureInfo.InvariantCulture)).Append(':')
                    .Append(info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture)).Append(':')
                    .Append(Convert.ToBase64String(File.ReadAllBytes(path)));
            }
            catch
            {
                sb.Append("?");
            }
        }
    }
}
