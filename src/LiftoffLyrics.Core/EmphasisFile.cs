using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>The result of reading or validating one song emphasis file.</summary>
    public sealed class EmphasisFileRead
    {
        public bool Found;
        public bool Valid;
        public string Path = string.Empty;
        public string Source = string.Empty;
        public string Message = string.Empty;
        public int Rejected;
        public readonly List<EmphasisEntry> Entries = new List<EmphasisEntry>();
    }

    /// <summary>
    /// The per-song emphasis file. The JSON file lists every marked word with its line,
    /// word index, time, effect and reason. The text file is the same list for people.
    /// A missing, wrong or partly bad file never stops the song.
    /// </summary>
    public static class EmphasisFile
    {
        public const int FileVersion = 1;
        public const string JsonSuffix = ".emph.json";
        public const string TxtSuffix = ".emph.txt";

        public static string JsonPathFor(string lyricPath)
        {
            if (string.IsNullOrWhiteSpace(lyricPath))
            {
                return string.Empty;
            }

            return Path.ChangeExtension(lyricPath.Trim(), JsonSuffix);
        }

        public static string TxtPathFor(string lyricPath)
        {
            if (string.IsNullOrWhiteSpace(lyricPath))
            {
                return string.Empty;
            }

            return Path.ChangeExtension(lyricPath.Trim(), TxtSuffix);
        }

        /// <summary>Word start time used in the file and in the checks.</summary>
        public static double WordTime(LyricTrack track, int line, int word)
        {
            if (track == null || track.Lines == null || line < 0 || line >= track.Lines.Count)
            {
                return 0.0;
            }

            var lyric = track.Lines[line];
            if (lyric == null)
            {
                return 0.0;
            }

            if (lyric.WordTimes != null && word >= 0 && word < lyric.WordTimes.Length)
            {
                var time = lyric.WordTimes[word];
                if (!double.IsNaN(time) && !double.IsInfinity(time) && time >= 0.0)
                {
                    return time;
                }
            }

            return lyric.Start;
        }

        public static int TotalWords(LyricTrack track)
        {
            if (track == null || track.Lines == null)
            {
                return 0;
            }

            var total = 0;
            for (var i = 0; i < track.Lines.Count; i++)
            {
                var line = track.Lines[i];
                if (line != null && line.Words != null)
                {
                    total += line.Words.Length;
                }
            }

            return total;
        }

        /// <summary>Read and validate the JSON file, then replace the track emphasis plan.</summary>
        public static EmphasisFileRead LoadForTrack(LyricTrack track, string lyricPath)
        {
            var result = new EmphasisFileRead();
            if (track == null)
            {
                return result;
            }

            var path = JsonPathFor(lyricPath);
            result.Path = path;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return result;
            }

            result.Found = true;
            var read = FileResilience.ReadText(path, 512 * 1024);
            if (read.State != SafeFileState.Ok)
            {
                result.Message = "Emphasis file could not be read; rule-based emphasis used.";
                return result;
            }

            object root;
            string error;
            if (!SimpleJson.TryParse(read.Text, out root, out error))
            {
                result.Message = "Emphasis file is not valid JSON; rule-based emphasis used.";
                return result;
            }

            var map = root as Dictionary<string, object>;
            if (map == null)
            {
                result.Message = "Emphasis file has the wrong shape; rule-based emphasis used.";
                return result;
            }

            result.Source = GetString(map, "source");
            var version = GetInt(map, "version", 0);
            if (version != FileVersion)
            {
                result.Message = "Emphasis file has an unknown version; rule-based emphasis used.";
                return result;
            }

            object effectsValue;
            var list = map.TryGetValue("effects", out effectsValue) ? effectsValue as List<object> : null;
            if (list == null)
            {
                result.Message = "Emphasis file has no effects list; rule-based emphasis used.";
                return result;
            }

            var totalWords = TotalWords(track);
            var cap = Math.Max(1, Emphasis.SongCapFor(totalWords));
            var acceptedLines = new HashSet<int>();
            var rejectedCells = new HashSet<string>(StringComparer.Ordinal);
            var raw = new List<EmphasisEntry>();

            for (var i = 0; i < list.Count; i++)
            {
                var item = list[i] as Dictionary<string, object>;
                if (item == null)
                {
                    result.Rejected++;
                    continue;
                }

                EmphasisEntry entry;
                string problem;
                if (!TryReadEntry(track, item, false, out entry, out problem))
                {
                    result.Rejected++;
                    var badLine = GetInt(item, "line", -1);
                    var badWord = GetInt(item, "word", -1);
                    rejectedCells.Add(badLine.ToString(CultureInfo.InvariantCulture) + "|" +
                                      badWord.ToString(CultureInfo.InvariantCulture));
                    continue;
                }

                if (acceptedLines.Contains(entry.Line))
                {
                    result.Rejected++;
                    rejectedCells.Add(entry.Line.ToString(CultureInfo.InvariantCulture) + "|" +
                                      entry.Word.ToString(CultureInfo.InvariantCulture));
                    continue;
                }

                if (raw.Count >= cap)
                {
                    result.Rejected++;
                    rejectedCells.Add(entry.Line.ToString(CultureInfo.InvariantCulture) + "|" +
                                      entry.Word.ToString(CultureInfo.InvariantCulture));
                    continue;
                }

                acceptedLines.Add(entry.Line);
                raw.Add(entry);
            }

            if (raw.Count == 0)
            {
                result.Message = result.Rejected > 0
                    ? "Emphasis file has no valid entries; rule-based emphasis used."
                    : "Emphasis file has no entries; rule-based emphasis used.";
                return result;
            }

            var rules = Emphasis.Analyse(track);
            var rows = new EmphasisMark[track.Lines.Count][];
            for (var l = 0; l < rows.Length; l++)
            {
                var count = track.Lines[l] != null && track.Lines[l].Words != null
                    ? track.Lines[l].Words.Length
                    : 0;
                rows[l] = new EmphasisMark[count];
            }

            var plan = new EmphasisPlan
            {
                Lines = rows,
                SongCap = cap,
                CapsSignalOn = rules.CapsSignalOn,
                Source = result.Rejected > 0 ? "file with rule fallback" : "file"
            };

            // A bad entry leaves the existing rule-based mark at that word, so a partly
            // broken file still gives a complete result and never stops the song.
            for (var l = 0; l < rows.Length; l++)
            {
                for (var w = 0; w < rows[l].Length; w++)
                {
                    var key = l.ToString(CultureInfo.InvariantCulture) + "|" +
                              w.ToString(CultureInfo.InvariantCulture);
                    if (rejectedCells.Contains(key))
                    {
                        rows[l][w] = rules.At(l, w);
                    }
                }
            }

            for (var i = 0; i < raw.Count; i++)
            {
                var entry = raw[i];
                var mark = new EmphasisMark
                {
                    Tier = entry.Fx == EmphasisFx.Strong ? EmphasisTier.Strong : EmphasisTier.Accent,
                    Kind = EmphasisKind.None,
                    Fx = entry.Fx,
                    Hue = entry.Hue,
                    Score = 100 - i,
                    HasStrongSignal = entry.Fx == EmphasisFx.Strong,
                    Reason = entry.Reason
                };
                rows[entry.Line][entry.Word] = mark;
            }

            for (var l = 0; l < rows.Length; l++)
            {
                for (var w = 0; w < rows[l].Length; w++)
                {
                    if (rows[l][w].IsEmphasised)
                    {
                        plan.EmphasisedWords++;
                    }
                }
            }

            track.Emphasis = plan;
            result.Valid = true;
            result.Entries.AddRange(raw);
            result.Message = result.Rejected > 0
                ? "Emphasis file loaded; " + result.Rejected.ToString(CultureInfo.InvariantCulture) +
                  " bad entries skipped and rule-based marks used."
                : "Emphasis file loaded.";
            return result;
        }

        public static bool TryReadEntry(LyricTrack track, Dictionary<string, object> item, bool ai,
            out EmphasisEntry entry, out string problem)
        {
            entry = null;
            problem = string.Empty;
            if (track == null || item == null)
            {
                problem = "empty entry";
                return false;
            }

            var line = GetInt(item, "line", -1);
            var word = GetInt(item, "word", -1);
            if (line < 0 || line >= track.Lines.Count)
            {
                problem = "line out of range";
                return false;
            }

            var lyric = track.Lines[line];
            var words = lyric != null && lyric.Words != null ? lyric.Words : WordSplitter.Empty;
            if (word < 0 || word >= words.Length)
            {
                problem = "word out of range";
                return false;
            }

            var effectName = GetString(item, "effect");
            EmphasisFx fx;
            if (!EmphasisEffects.TryParse(effectName, out fx) || fx == EmphasisFx.None)
            {
                problem = "unknown effect";
                return false;
            }

            var reason = CleanText(GetString(item, "reason"), 12, 80);
            if (reason.Length == 0)
            {
                problem = "missing reason";
                return false;
            }

            double time;
            if (!TryGetDouble(item, "time", out time) || time < 0.0 || double.IsNaN(time) || double.IsInfinity(time))
            {
                problem = "bad time";
                return false;
            }

            var actualTime = WordTime(track, line, word);
            if (time > 0.0 && Math.Abs(time - actualTime) > 2.0)
            {
                problem = "time does not match the word";
                return false;
            }

            var hue = GetInt(item, "hue", 0);
            if (hue < 0 || hue > 359)
            {
                problem = "hue out of range";
                return false;
            }

            var text = words[word] ?? string.Empty;
            if (ai && EmphasisEffects.IsGlueWord(text))
            {
                problem = "glue word";
                return false;
            }

            entry = new EmphasisEntry
            {
                Line = line,
                Word = word,
                Time = actualTime > 0.0 ? actualTime : time,
                Text = text,
                Effect = EmphasisEffects.Name(fx),
                Fx = fx,
                Reason = reason,
                Hue = hue
            };
            return true;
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

        public static bool WriteFiles(string lyricPath, string song, string artist, string title,
            string source, string model, IList<EmphasisEntry> entries, out string error)
        {
            error = string.Empty;
            var jsonPath = JsonPathFor(lyricPath);
            var txtPath = TxtPathFor(lyricPath);
            if (string.IsNullOrEmpty(jsonPath))
            {
                error = "no lyric path";
                return false;
            }

            var json = BuildJson(song, artist, title, source, model, entries);
            var txt = BuildText(song, source, entries);
            try
            {
                var jsonFolder = Path.GetDirectoryName(jsonPath);
                if (!string.IsNullOrEmpty(jsonFolder) && !Directory.Exists(jsonFolder))
                {
                    error = "folder not found";
                    return false;
                }
            }
            catch (Exception)
            {
                error = "bad path";
                return false;
            }

            if (!FileResilience.WriteAtomicShared(jsonPath, json, out error))
            {
                return false;
            }

            if (!FileResilience.WriteAtomicShared(txtPath, txt, out error))
            {
                return false;
            }

            return true;
        }

        /// <summary>One readable line per word that has an effect, for logs and test output.</summary>
        public static string DescribePlan(LyricTrack track, EmphasisPlan plan)
        {
            var sb = new StringBuilder();
            if (track == null || plan == null)
            {
                return string.Empty;
            }

            for (var l = 0; l < track.Lines.Count; l++)
            {
                var line = track.Lines[l];
                var words = line != null && line.Words != null ? line.Words : WordSplitter.Empty;
                for (var w = 0; w < words.Length; w++)
                {
                    var mark = plan.At(l, w);
                    if (!mark.IsEmphasised)
                    {
                        continue;
                    }

                    sb.Append("line ").Append(l.ToString("0", CultureInfo.InvariantCulture));
                    sb.Append(" word ").Append(w.ToString("0", CultureInfo.InvariantCulture));
                    sb.Append("  ").Append(WordTime(track, l, w).ToString("0.00", CultureInfo.InvariantCulture));
                    sb.Append("  ").Append(PadRight(mark.EffectName, 12));
                    sb.Append("  ").Append(OneLine(words[w])).Append('\n');
                }
            }

            return sb.ToString();
        }

        private static string GetString(Dictionary<string, object> map, string key)
        {
            object value;
            return map.TryGetValue(key, out value) ? value as string ?? string.Empty : string.Empty;
        }

        private static int GetInt(Dictionary<string, object> map, string key, int fallback)
        {
            object value;
            if (!map.TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }

            if (value is double)
            {
                var number = (double)value;
                if (number < int.MinValue || number > int.MaxValue || Math.Abs(number - Math.Round(number)) > 1e-6)
                {
                    return fallback;
                }

                return (int)Math.Round(number);
            }

            return fallback;
        }

        private static bool TryGetDouble(Dictionary<string, object> map, string key, out double value)
        {
            value = 0.0;
            object raw;
            if (!map.TryGetValue(key, out raw) || !(raw is double))
            {
                return false;
            }

            value = (double)raw;
            return true;
        }

        private static string CleanText(string text, int maxWords, int maxChars)
        {
            var clean = OneLine(text);
            if (clean.Length > maxChars)
            {
                clean = clean.Substring(0, maxChars).Trim();
            }

            var words = clean.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > maxWords)
            {
                clean = string.Join(" ", words, 0, maxWords);
            }

            return clean;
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
