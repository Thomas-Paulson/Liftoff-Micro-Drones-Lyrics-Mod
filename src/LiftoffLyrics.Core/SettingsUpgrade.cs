using System;
using System.IO;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Reads one value from an older config file by section and key. Used once to carry a
    /// custom key binding over when a setting is renamed. Never throws.
    /// </summary>
    public static class SettingsUpgrade
    {
        public const string KeysSection = "9 - Keys";
        public const string LegacyStyleKey = "Word style (LED only)";
        public const string StyleKey = "Word style";

        /// <summary>The saved custom word-style key from 1.141.0 and older, or empty.</summary>
        public static string ReadLegacyStyleKey(string configPath)
        {
            return ReadValueFromFile(configPath, KeysSection, LegacyStyleKey);
        }

        public static string ReadValueFromFile(string path, string section, string key)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return string.Empty;
                }

                var read = FileResilience.ReadText(path);
                if (read.State != SafeFileState.Ok)
                {
                    return string.Empty;
                }

                return ReadValue(read.Text, section, key);
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>Read a plain key = value line from one section, without touching disk.</summary>
        public static string ReadValue(string text, string section, string key)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(section) ||
                string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            var raw = text;
            if (raw.Length > 0 && raw[0] == '\uFEFF')
            {
                raw = raw.Substring(1);
            }

            var lines = raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var current = string.Empty;
            var found = false;
            var value = string.Empty;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                if (line[0] == '[')
                {
                    if (line.Length < 3 || line[line.Length - 1] != ']')
                    {
                        return string.Empty;
                    }

                    current = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }

                if (found || !string.Equals(current, section, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var equals = line.IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }

                var name = line.Substring(0, equals).Trim();
                if (!string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                value = line.Substring(equals + 1).Trim();
                if (value.Length >= 2 &&
                    ((value[0] == '"' && value[value.Length - 1] == '"') ||
                     (value[0] == '\'' && value[value.Length - 1] == '\'')))
                {
                    value = value.Substring(1, value.Length - 2);
                }

                found = true;
            }

            return found ? value : string.Empty;
        }
    }
}
