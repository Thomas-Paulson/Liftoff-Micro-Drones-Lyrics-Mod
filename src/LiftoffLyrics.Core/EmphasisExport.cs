using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Shared writer for the per-song emphasis files. The mod's file writer and the app's
    /// AI action both call these two methods, so the JSON file and the text file always
    /// list the same entries in the same order with the same effect and hue.
    /// </summary>
    public static class EmphasisExport
    {
        public const int FileVersion = 1;
        private const int MaxSidecarNameLength = 200;

        public static string JsonPathFor(string lyricPath)
        {
            return EmphasisPathFor(lyricPath, ".emph.json");
        }

        public static string TxtPathFor(string lyricPath)
        {
            return EmphasisPathFor(lyricPath, ".emph.txt");
        }

        private static string EmphasisPathFor(string lyricPath, string suffix)
        {
            if (string.IsNullOrWhiteSpace(lyricPath))
            {
                return string.Empty;
            }

            var trimmed = lyricPath.Trim();
            string folder;
            string name;
            try
            {
                folder = Path.GetDirectoryName(trimmed);
                name = Path.GetFileName(trimmed);
            }
            catch (Exception)
            {
                return Path.ChangeExtension(trimmed, suffix);
            }

            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            var stem = Path.GetFileNameWithoutExtension(name);
            bool changed;
            var safeStem = SafeStem(stem, out changed);
            if (changed)
            {
                safeStem = safeStem + "_" + ShortHash(name);
            }

            var result = safeStem + suffix;
            if (result.Length > MaxSidecarNameLength)
            {
                var hash = "_" + ShortHash(name);
                var room = MaxSidecarNameLength - suffix.Length - hash.Length;
                if (room < 1)
                {
                    room = 1;
                }

                if (safeStem.Length > room)
                {
                    safeStem = safeStem.Substring(0, room);
                }

                result = safeStem + hash + suffix;
            }

            return string.IsNullOrEmpty(folder) ? result : Path.Combine(folder, result);
        }

        private static readonly string[] ReservedNames =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        private static bool ReservedName(string stem)
        {
            var name = (stem ?? string.Empty).Trim(' ', '.');
            var dot = name.IndexOf('.');
            if (dot >= 0)
            {
                name = name.Substring(0, dot).Trim(' ', '.');
            }

            if (name.Length == 0)
            {
                return false;
            }

            for (var i = 0; i < ReservedNames.Length; i++)
            {
                if (string.Equals(name, ReservedNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string SafeStem(string rawStem, out bool changed)
        {
            var raw = rawStem ?? string.Empty;
            var sb = new StringBuilder(raw.Length);
            changed = false;
            for (var i = 0; i < raw.Length; i++)
            {
                var ch = raw[i];
                if (char.IsSurrogate(ch))
                {
                    changed = true;
                    continue;
                }

                if (ch == '\\' || ch == '/' || ch == ':' || ch == '*' || ch == '?' || ch == '"' ||
                    ch == '<' || ch == '>' || ch == '|' || ch < 32)
                {
                    sb.Append('_');
                    changed = true;
                    continue;
                }

                sb.Append(ch);
            }

            var stem = sb.ToString().Trim(' ', '.');
            if (stem.Length != sb.Length)
            {
                changed = true;
            }

            if (stem.Length == 0)
            {
                stem = "song";
                changed = true;
            }

            if (ReservedName(stem))
            {
                stem = "_" + stem;
                changed = true;
            }

            return stem;
        }

        private static string ShortHash(string text)
        {
            ulong hash = 14695981039346656037UL;
            var bytes = Encoding.UTF8.GetBytes(text ?? string.Empty);
            for (var i = 0; i < bytes.Length; i++)
            {
                hash ^= bytes[i];
                hash *= 1099511628211UL;
            }

            return hash.ToString("x16", CultureInfo.InvariantCulture).Substring(0, 12);
        }

        public static string BuildJson(string song, string artist, string title, string source,
            string model, IList<EmphasisEntry> entries)
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"version\": ").Append(FileVersion).Append(",\n");
            sb.Append("  \"source\": ").Append(SimpleJson.Escape(source ?? string.Empty)).Append(",\n");
            sb.Append("  \"model\": ").Append(SimpleJson.Escape(model ?? string.Empty)).Append(",\n");
            sb.Append("  \"song\": ").Append(SimpleJson.Escape(song ?? string.Empty)).Append(",\n");
            sb.Append("  \"artist\": ").Append(SimpleJson.Escape(artist ?? string.Empty)).Append(",\n");
            sb.Append("  \"title\": ").Append(SimpleJson.Escape(title ?? string.Empty)).Append(",\n");
            sb.Append("  \"effects\": [");
            if (entries != null && entries.Count > 0)
            {
                sb.Append('\n');
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    sb.Append("    {\"line\": ").Append(entry.Line.ToString(CultureInfo.InvariantCulture));
                    sb.Append(", \"word\": ").Append(entry.Word.ToString(CultureInfo.InvariantCulture));
                    sb.Append(", \"time\": ").Append(entry.Time.ToString("0.###", CultureInfo.InvariantCulture));
                    sb.Append(", \"text\": ").Append(SimpleJson.Escape(entry.Text ?? string.Empty));
                    sb.Append(", \"effect\": ").Append(SimpleJson.Escape(entry.Effect ?? string.Empty));
                    sb.Append(", \"reason\": ").Append(SimpleJson.Escape(entry.Reason ?? string.Empty));
                    sb.Append(", \"hue\": ").Append(entry.Hue.ToString(CultureInfo.InvariantCulture));
                    sb.Append('}');
                    if (i + 1 < entries.Count)
                    {
                        sb.Append(',');
                    }

                    sb.Append('\n');
                }

                sb.Append("  ");
            }

            sb.Append("]\n}\n");
            return sb.ToString();
        }

        public static string BuildText(string song, string source, IList<EmphasisEntry> entries)
        {
            var sb = new StringBuilder();
            sb.Append("Liftoff Lyrics emphasis marks - ").Append(OneLine(song)).Append('\n');
            sb.Append("source: ").Append(OneLine(source)).Append('\n');
            sb.Append("line word  time    effect       hue  word            reason\n");
            if (entries != null)
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    sb.Append(entry.Line.ToString("0", CultureInfo.InvariantCulture)).Append(' ');
                    sb.Append(entry.Word.ToString("0", CultureInfo.InvariantCulture)).Append("     ");
                    sb.Append(entry.Time.ToString("0.00", CultureInfo.InvariantCulture)).Append("  ");
                    sb.Append(PadRight(entry.Effect, 12)).Append(' ');
                    sb.Append(entry.Hue.ToString("0", CultureInfo.InvariantCulture).PadLeft(3)).Append("  ");
                    sb.Append(PadRight(OneLine(entry.Text), 15)).Append(' ');
                    sb.Append(OneLine(entry.Reason)).Append('\n');
                }
            }

            return sb.ToString();
        }

        private static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '\r' || c == '\n' || c == '\t')
                {
                    sb.Append(' ');
                }
                else if (c >= ' ')
                {
                    sb.Append(c);
                }
            }

            return sb.ToString().Trim();
        }

        private static string PadRight(string text, int width)
        {
            text = text ?? string.Empty;
            return text.Length >= width ? text : text.PadRight(width);
        }
    }
}
