using System;
using System.Collections.Generic;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>One known config entry, ready to write into the settings file.</summary>
    public sealed class SettingsTextEntry
    {
        public string Section = string.Empty;
        public string Key = string.Empty;
        public string Value = string.Empty;
        public string DescriptionBlock = string.Empty;
    }

    /// <summary>
    /// 1.156.19: writes only the entries the mod still knows. Old or removed keys are
    /// dropped, a missing key is written with its default, and the file is built in memory
    /// so it can go through the atomic writer as one whole file.
    /// </summary>
    public static class SettingsText
    {
        public static string Format(IList<SettingsTextEntry> entries)
        {
            var sb = new StringBuilder(4096);
            if (entries == null || entries.Count == 0)
            {
                return string.Empty;
            }

            var sections = new List<string>();
            var bySection = new Dictionary<string, List<SettingsTextEntry>>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.Section) || string.IsNullOrEmpty(entry.Key))
                {
                    continue;
                }

                List<SettingsTextEntry> list;
                if (!bySection.TryGetValue(entry.Section, out list))
                {
                    list = new List<SettingsTextEntry>();
                    bySection[entry.Section] = list;
                    sections.Add(entry.Section);
                }

                list.Add(entry);
            }

            for (var s = 0; s < sections.Count; s++)
            {
                if (sb.Length > 0)
                {
                    sb.Append("\r\n");
                }

                sb.Append('[').Append(sections[s]).Append("]\r\n");
                var list = bySection[sections[s]];
                for (var i = 0; i < list.Count; i++)
                {
                    var entry = list[i];
                    if (!string.IsNullOrEmpty(entry.DescriptionBlock))
                    {
                        AppendBlock(sb, entry.DescriptionBlock);
                    }

                    sb.Append(entry.Key).Append(" = ").Append(entry.Value ?? string.Empty).Append("\r\n");
                    sb.Append("\r\n");
                }
            }

            return sb.ToString();
        }

        private static void AppendBlock(StringBuilder sb, string block)
        {
            var text = block.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n');
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append("\r\n");
                }

                sb.Append(lines[i]);
            }

            sb.Append("\r\n");
        }
    }
}
