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

        public static string JsonPathFor(string lyricPath)
        {
            if (string.IsNullOrWhiteSpace(lyricPath))
            {
                return string.Empty;
            }

            return Path.ChangeExtension(lyricPath.Trim(), ".emph.json");
        }

        public static string TxtPathFor(string lyricPath)
        {
            if (string.IsNullOrWhiteSpace(lyricPath))
            {
                return string.Empty;
            }

            return Path.ChangeExtension(lyricPath.Trim(), ".emph.txt");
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
