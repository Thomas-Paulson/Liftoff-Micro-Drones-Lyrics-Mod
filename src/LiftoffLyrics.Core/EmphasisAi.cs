using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

namespace LiftoffLyrics.Core
{
    public sealed partial class EmphasisSourceLine
    {
        public string[] Words = new string[0];
        public double[] Times = new double[0];
        public double Start;
    }

    public sealed partial class EmphasisSource
    {
        public string Artist = string.Empty;
        public string Title = string.Empty;
        public string Song = string.Empty;
        public string LyricPath = string.Empty;
        public readonly List<EmphasisSourceLine> Lines = new List<EmphasisSourceLine>();

        public int TotalWords
        {
            get
            {
                var total = 0;
                for (var i = 0; i < Lines.Count; i++)
                {
                    total += Lines[i].Words != null ? Lines[i].Words.Length : 0;
                }

                return total;
            }
        }

        public static string BuildSongName(string artist, string title, string lyricPath)
        {
            if (!string.IsNullOrEmpty(artist) && !string.IsNullOrEmpty(title))
            {
                return artist + " - " + title;
            }

            if (!string.IsNullOrEmpty(title))
            {
                return title;
            }

            if (!string.IsNullOrEmpty(lyricPath))
            {
                return Path.GetFileNameWithoutExtension(lyricPath);
            }

            return "song";
        }
    }

    /// <summary>
    /// The optional AI emphasis helper. Only the desktop app calls the network. The plugin
    /// and the core only read the saved .emph.json file; the API key is never logged,
    /// written to a file or put in an error line.
    /// </summary>
    public static partial class EmphasisAi
    {
        public const string Model = "openai/gpt-oss-20b";
        public const string Endpoint = "https://api.groq.com/openai/v1/chat/completions";
        public const string KeyFolderName = "LiftoffLyrics";
        public const string KeyFileName = "groq.key";
        public const string EnvironmentKeyName = "Groq_Key";

        /// <summary>Reads Groq_Key first, then the user's %APPDATA% file. Never logs the value.</summary>
        public static string ResolveKey()
        {
            var env = Environment.GetEnvironmentVariable(EnvironmentKeyName);
            if (!string.IsNullOrWhiteSpace(env))
            {
                return env.Trim();
            }

            var folder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrWhiteSpace(folder))
            {
                folder = Environment.GetEnvironmentVariable("APPDATA");
            }

            if (string.IsNullOrWhiteSpace(folder))
            {
                return string.Empty;
            }

            var path = Path.Combine(Path.Combine(folder, KeyFolderName), KeyFileName);
            try
            {
                if (!File.Exists(path))
                {
                    return string.Empty;
                }

                var lines = File.ReadAllLines(path);
                for (var i = 0; i < lines.Length; i++)
                {
                    var clean = (lines[i] ?? string.Empty).Trim();
                    if (clean.Length > 0)
                    {
                        return clean;
                    }
                }
            }
            catch (Exception)
            {
                // A bad key file is the same as no key: one plain line, never the key text.
            }

            return string.Empty;
        }

        /// <summary>Build the numbered word list sent to the model.</summary>
        public static string BuildWordList(EmphasisSource source)
        {
            var sb = new StringBuilder();
            if (source == null)
            {
                return sb.ToString();
            }

            for (var l = 0; l < source.Lines.Count; l++)
            {
                var line = source.Lines[l];
                sb.Append("line ").Append(l.ToString(CultureInfo.InvariantCulture))
                    .Append(" start ").Append(line.Start.ToString("0.00", CultureInfo.InvariantCulture))
                    .Append('\n');
                for (var w = 0; w < line.Words.Length; w++)
                {
                    var time = w < line.Times.Length ? line.Times[w] : line.Start;
                    sb.Append("  word ").Append(w.ToString(CultureInfo.InvariantCulture))
                        .Append("  ").Append(time.ToString("0.00", CultureInfo.InvariantCulture))
                        .Append("  ").Append(line.Words[w]).Append('\n');
                }
            }

            return sb.ToString();
        }

        public static string BuildPrompt(EmphasisSource source)
        {
            var sb = new StringBuilder();
            sb.Append("You choose emphasis marks for one song's lyrics.\n");
            sb.Append("Return only JSON that matches the schema: {\"marks\":[...]}.\n");
            sb.Append("Rules:\n");
            sb.Append("- Mark across the whole song.\n");
            sb.Append("- Mark every occurrence of the main repeated hook.\n");
            sb.Append("- Never mark glue words such as the, a, an, and, or, to, of, in, on, at, for, with, is, are, was, were.\n");
            sb.Append("- At most one mark per line.\n");
            sb.Append("- Mark at most about 5% of the words. Hard cap: ");
            sb.Append(Math.Max(1, EmphasisEffects.SongCapFor(source != null ? source.TotalWords : 0))
                .ToString(CultureInfo.InvariantCulture));
            sb.Append(" marks.\n");
            sb.Append("- Use the full set of effect names: accent, strong, glow, dim, colour, pulse, flicker, bright_tube, outline, size_swell.\n");
            sb.Append("- Across one song use several different effects, at least three, not only one.\n");
            sb.Append("- Favour glow, colour and strong for real hooks: use glow on repeated hooks, colour with a hue on one main hook, and strong on another strong hook. Use the other effects where they fit the word.\n");
            sb.Append("- Keep each reason to a few words, at most 8 words.\n");
            sb.Append("- For effect colour set hue from 0 to 359; for other effects set hue to 0.\n");
            sb.Append("- line and word are 0-based indexes from the list. time is the word start time in seconds.\n\n");
            if (source != null && !string.IsNullOrEmpty(source.Song))
            {
                sb.Append("Song: ").Append(source.Song).Append("\n\n");
            }

            sb.Append(BuildWordList(source));
            return sb.ToString();
        }

        public static string BuildRequestBody(EmphasisSource source)
        {
            var sb = new StringBuilder();
            sb.Append("{\"model\":");
            SimpleJson.AppendString(sb, Model);
            sb.Append(",\"temperature\":0.2,\"reasoning_effort\":\"low\",\"max_completion_tokens\":2048,\"messages\":[{\"role\":\"system\",\"content\":");
            SimpleJson.AppendString(sb, "You are a careful lyric emphasis editor. Return strict JSON only.");
            sb.Append("},{\"role\":\"user\",\"content\":");
            SimpleJson.AppendString(sb, BuildPrompt(source));
            sb.Append("}],\"response_format\":{\"type\":\"json_schema\",\"json_schema\":{\"name\":\"emphasis_marks\",\"strict\":true,\"schema\":");
            sb.Append("{\"type\":\"object\",\"properties\":{\"marks\":{\"type\":\"array\",\"items\":");
            sb.Append("{\"type\":\"object\",\"properties\":{");
            sb.Append("\"line\":{\"type\":\"integer\"},");
            sb.Append("\"word\":{\"type\":\"integer\"},");
            sb.Append("\"time\":{\"type\":\"number\"},");
            sb.Append("\"effect\":{\"type\":\"string\",\"enum\":[");
            for (var i = 0; i < EmphasisEffects.Names.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }

                SimpleJson.AppendString(sb, EmphasisEffects.Names[i]);
            }

            sb.Append("]},");
            sb.Append("\"reason\":{\"type\":\"string\"},");
            sb.Append("\"hue\":{\"type\":\"integer\"}");
            sb.Append("},\"required\":[\"line\",\"word\",\"time\",\"effect\",\"reason\",\"hue\"],\"additionalProperties\":false}");
            sb.Append("}},\"required\":[\"marks\"],\"additionalProperties\":false}");
            sb.Append("}}}");
            return sb.ToString();
        }

        /// <summary>Validate a model JSON reply against the numbered lyric words.</summary>
        public static bool ValidateMarks(EmphasisSource source, string content, out List<EmphasisEntry> entries,
            out int rejected, out string problem)
        {
            entries = new List<EmphasisEntry>();
            rejected = 0;
            problem = string.Empty;
            if (source == null)
            {
                problem = "no words";
                return false;
            }

            var clean = (content ?? string.Empty).Trim();
            if (clean.StartsWith("```", StringComparison.Ordinal))
            {
                var first = clean.IndexOf('\n');
                var last = clean.LastIndexOf("```", StringComparison.Ordinal);
                if (first >= 0 && last > first)
                {
                    clean = clean.Substring(first + 1, last - first - 1).Trim();
                }
            }

            object root;
            string jsonError;
            if (!SimpleJson.TryParse(clean, out root, out jsonError))
            {
                problem = "AI reply is not valid JSON";
                return false;
            }

            var map = root as Dictionary<string, object>;
            object marksValue;
            var list = map != null && map.TryGetValue("marks", out marksValue)
                ? marksValue as List<object>
                : null;
            if (list == null)
            {
                problem = "AI reply has no marks list";
                return false;
            }

            var total = source.TotalWords;
            var cap = Math.Max(1, EmphasisEffects.SongCapFor(total));
            var acceptedLines = new HashSet<int>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (var i = 0; i < list.Count; i++)
            {
                var item = list[i] as Dictionary<string, object>;
                if (item == null)
                {
                    rejected++;
                    continue;
                }

                var line = JsonInt(item, "line", -1);
                var word = JsonInt(item, "word", -1);
                if (line < 0 || line >= source.Lines.Count)
                {
                    rejected++;
                    continue;
                }

                var row = source.Lines[line];
                if (word < 0 || word >= row.Words.Length)
                {
                    rejected++;
                    continue;
                }

                var key = line.ToString(CultureInfo.InvariantCulture) + "|" +
                          word.ToString(CultureInfo.InvariantCulture);
                if (seen.Contains(key) || acceptedLines.Contains(line) || entries.Count >= cap)
                {
                    rejected++;
                    continue;
                }

                EmphasisFx fx;
                if (!EmphasisEffects.TryParse(JsonString(item, "effect"), out fx) || fx == EmphasisFx.None)
                {
                    rejected++;
                    continue;
                }

                var text = row.Words[word] ?? string.Empty;
                if (EmphasisEffects.IsGlueWord(text))
                {
                    rejected++;
                    continue;
                }

                var reason = CleanReason(JsonString(item, "reason"));
                if (reason.Length == 0)
                {
                    rejected++;
                    continue;
                }

                double time;
                if (!JsonDouble(item, "time", out time) || time < 0.0 ||
                    double.IsNaN(time) || double.IsInfinity(time))
                {
                    rejected++;
                    continue;
                }

                var actual = word < row.Times.Length ? row.Times[word] : row.Start;
                if (time > 0.0 && Math.Abs(time - actual) > 2.0)
                {
                    rejected++;
                    continue;
                }

                var hue = JsonInt(item, "hue", 0);
                if (hue < 0 || hue > 359)
                {
                    rejected++;
                    continue;
                }

                entries.Add(new EmphasisEntry
                {
                    Line = line,
                    Word = word,
                    Time = actual > 0.0 ? actual : time,
                    Text = text,
                    Effect = EmphasisEffects.Name(fx),
                    Fx = fx,
                    Reason = reason,
                    Hue = fx == EmphasisFx.Colour ? hue : 0
                });
                seen.Add(key);
                acceptedLines.Add(line);
            }

            if (entries.Count == 0)
            {
                problem = rejected > 0
                    ? "AI reply had no valid marks; rule-based emphasis is used."
                    : "AI reply had no marks; rule-based emphasis is used.";
                return false;
            }

            return true;
        }

        /// <summary>Build marks for a lyric file from the app, with no key or network use.</summary>
        public static bool MakeMarksFromFile(string lyricPath, out string message)
        {
            message = string.Empty;
            if (string.IsNullOrWhiteSpace(lyricPath) || !File.Exists(lyricPath))
            {
                message = "Make AI marks: no lyric file for the current song.";
                return false;
            }

            var read = FileResilience.ReadTextWithLatin1Fallback(lyricPath);
            if (read.State != SafeFileState.Ok)
            {
                message = "Make AI marks: lyric file could not be read; rule-based emphasis is used.";
                return false;
            }

            var source = ParseSource(lyricPath, read.Text);
            if (source.TotalWords == 0)
            {
                message = "Make AI marks: no words in the lyric file; rule-based emphasis is used.";
                return false;
            }

            return MakeMarks(source, out message);
        }

        private static bool MakeMarks(EmphasisSource source, out string message)
        {
            message = string.Empty;
            var jsonPath = string.IsNullOrWhiteSpace(source.LyricPath) ? string.Empty : Path.ChangeExtension(source.LyricPath.Trim(), ".emph.json");
            if (IsCachedAiFile(jsonPath))
            {
                message = "AI marks already saved for this song; no new call.";
                return true;
            }

            var key = ResolveKey();
            if (string.IsNullOrEmpty(key))
            {
                message = "No Groq key. Put groq.key in %APPDATA%\\LiftoffLyrics; rule-based emphasis is used.";
                return false;
            }

            string responseText;
            string error;
            if (!PostJson(Endpoint, key, BuildRequestBody(source), out responseText, out error))
            {
                message = "Make AI marks failed: " + SafeError(error) + "; rule-based emphasis is used.";
                return false;
            }

            string content;
            object parsed;
            string parseError;
            if (!SimpleJson.TryParse(responseText, out parsed, out parseError))
            {
                message = "Make AI marks failed: bad reply; rule-based emphasis is used.";
                return false;
            }

            if (!TryExtractContent(parsed, out content))
            {
                message = "Make AI marks failed: no reply text; rule-based emphasis is used.";
                return false;
            }

            List<EmphasisEntry> entries;
            int rejected;
            string problem;
            if (!ValidateMarks(source, content, out entries, out rejected, out problem))
            {
                message = "Make AI marks: " + problem;
                return false;
            }

            string writeError;
            if (!EmphasisFilesWrite(source, entries, out writeError))
            {
                message = "Make AI marks failed to write the file: " + SafeError(writeError) +
                          "; rule-based emphasis is used.";
                return false;
            }

            message = "AI marks saved: " + entries.Count.ToString(CultureInfo.InvariantCulture) +
                      " effects" + (rejected > 0 ? " (" + rejected.ToString(CultureInfo.InvariantCulture) +
                                                   " bad entries skipped)" : string.Empty) +
                      ". Reload the song to use them.";
            return true;
        }

        private static bool EmphasisFilesWrite(EmphasisSource source, List<EmphasisEntry> entries,
            out string error)
        {
            return WriteAiFiles(source, entries, out error);
        }

        private static bool IsCachedAiFile(string jsonPath)
        {
            if (string.IsNullOrEmpty(jsonPath) || !File.Exists(jsonPath))
            {
                return false;
            }

            var read = FileResilience.ReadText(jsonPath, 512 * 1024);
            if (read.State != SafeFileState.Ok)
            {
                return false;
            }

            object root;
            string error;
            if (!SimpleJson.TryParse(read.Text, out root, out error))
            {
                return false;
            }

            var map = root as Dictionary<string, object>;
            if (map == null || !string.Equals(JsonString(map, "source"), "ai", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            object effects;
            var list = map.TryGetValue("effects", out effects) ? effects as List<object> : null;
            return list != null && list.Count > 0;
        }

        private static bool PostJson(string url, string key, string body, out string response,
            out string error)
        {
            response = string.Empty;
            error = string.Empty;
            try
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                }
                catch (Exception)
                {
                    // Older Mono runtime: keep the default protocol.
                }

                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "POST";
                request.ContentType = "application/json";
                request.Accept = "application/json";
                request.Timeout = 60000;
                request.ReadWriteTimeout = 60000;
                request.UserAgent = "LiftoffLyricsControl";
                request.Headers["Authorization"] = "Bearer " + key;
                var bytes = new UTF8Encoding(false).GetBytes(body ?? string.Empty);
                request.ContentLength = bytes.Length;
                using (var stream = request.GetRequestStream())
                {
                    stream.Write(bytes, 0, bytes.Length);
                }

                using (var reply = (HttpWebResponse)request.GetResponse())
                using (var stream = reply.GetResponseStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    response = reader.ReadToEnd();
                }

                if (response.Length > 512 * 1024)
                {
                    error = "reply is too large";
                    return false;
                }

                return true;
            }
            catch (WebException exception)
            {
                error = "network error";
                try
                {
                    if (exception.Response != null)
                    {
                        using (var reply = (HttpWebResponse)exception.Response)
                        using (var stream = reply.GetResponseStream())
                        using (var reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            var bodyText = reader.ReadToEnd();
                            if (bodyText.Length > 0 && bodyText.Length < 400)
                            {
                                error = "HTTP " + (int)reply.StatusCode;
                            }
                            else
                            {
                                error = "HTTP " + (int)reply.StatusCode;
                            }
                        }
                    }
                }
                catch (Exception)
                {
                }
            }
            catch (Exception)
            {
                error = "network error";
            }

            return false;
        }

        private static bool TryExtractContent(object root, out string content)
        {
            content = string.Empty;
            var map = root as Dictionary<string, object>;
            object choicesValue;
            var choices = map != null && map.TryGetValue("choices", out choicesValue)
                ? choicesValue as List<object>
                : null;
            if (choices == null || choices.Count == 0)
            {
                return false;
            }

            var first = choices[0] as Dictionary<string, object>;
            object messageValue;
            var message = first != null && first.TryGetValue("message", out messageValue)
                ? messageValue as Dictionary<string, object>
                : null;
            if (message == null)
            {
                return false;
            }

            content = JsonString(message, "content");
            return content.Length > 0;
        }

        private static string SafeError(string error)
        {
            var clean = (error ?? string.Empty).Trim();
            if (clean.Length == 0)
            {
                clean = "network error";
            }

            clean = clean.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            if (clean.Length > 120)
            {
                clean = clean.Substring(0, 120);
            }

            return clean;
        }

        private static string CleanReason(string text)
        {
            var clean = (text ?? string.Empty).Trim().Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            if (clean.Length > 60)
            {
                clean = clean.Substring(0, 60).Trim();
            }

            var words = clean.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > 8)
            {
                clean = string.Join(" ", words, 0, 8);
            }

            return clean;
        }

        private static string JsonString(Dictionary<string, object> map, string key)
        {
            object value;
            return map.TryGetValue(key, out value) ? value as string ?? string.Empty : string.Empty;
        }

        private static int JsonInt(Dictionary<string, object> map, string key, int fallback)
        {
            object value;
            if (!map.TryGetValue(key, out value) || !(value is double))
            {
                return fallback;
            }

            var number = (double)value;
            if (number < int.MinValue || number > int.MaxValue ||
                Math.Abs(number - Math.Round(number)) > 1e-6)
            {
                return fallback;
            }

            return (int)Math.Round(number);
        }

        private static bool JsonDouble(Dictionary<string, object> map, string key, out double value)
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

        private static string[] SplitWords(string text)
        {
            return (text ?? string.Empty).Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static bool WriteAiFiles(EmphasisSource source, List<EmphasisEntry> entries, out string error)
        {
            error = string.Empty;
            var jsonPath = string.IsNullOrWhiteSpace(source.LyricPath) ? string.Empty : Path.ChangeExtension(source.LyricPath.Trim(), ".emph.json");
            var txtPath = string.IsNullOrWhiteSpace(source.LyricPath) ? string.Empty : Path.ChangeExtension(source.LyricPath.Trim(), ".emph.txt");
            if (string.IsNullOrEmpty(jsonPath))
            {
                error = "no lyric path";
                return false;
            }

            var json = BuildFileJson(source, entries);
            var txt = BuildFileText(source, entries);
            if (!FileResilience.WriteAtomicShared(jsonPath, json, out error))
            {
                return false;
            }

            return FileResilience.WriteAtomicShared(txtPath, txt, out error);
        }

        private static string BuildFileJson(EmphasisSource source, List<EmphasisEntry> entries)
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"version\": 1,\n");
            sb.Append("  \"source\": \"ai\",\n");
            sb.Append("  \"model\": ").Append(SimpleJson.Escape(Model)).Append(",\n");
            sb.Append("  \"song\": ").Append(SimpleJson.Escape(source.Song ?? string.Empty)).Append(",\n");
            sb.Append("  \"artist\": ").Append(SimpleJson.Escape(source.Artist ?? string.Empty)).Append(",\n");
            sb.Append("  \"title\": ").Append(SimpleJson.Escape(source.Title ?? string.Empty)).Append(",\n");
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

        private static string BuildFileText(EmphasisSource source, List<EmphasisEntry> entries)
        {
            var sb = new StringBuilder();
            sb.Append("Liftoff Lyrics emphasis marks - ").Append(OneLine(source.Song)).Append('\n');
            sb.Append("source: ai\n");
            sb.Append("line word  time    effect       hue  word            reason\n");
            if (entries != null)
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    sb.Append(entry.Line.ToString("0", CultureInfo.InvariantCulture)).Append(' ');
                    sb.Append(entry.Word.ToString("0", CultureInfo.InvariantCulture)).Append("     ");
                    sb.Append(entry.Time.ToString("0.00", CultureInfo.InvariantCulture)).Append("  ");
                    sb.Append((entry.Effect ?? string.Empty).PadRight(12)).Append(' ');
                    sb.Append(PadLeft(entry.Hue.ToString("0", CultureInfo.InvariantCulture), 3)).Append("  ");
                    sb.Append(PadRight(OneLine(entry.Text), 15)).Append(' ');
                    sb.Append(OneLine(entry.Reason)).Append('\n');
                }
            }

            return sb.ToString();
        }

        private static string OneLine(string text)
        {
            return (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
        }

        private static string PadRight(string text, int width)
        {
            text = text ?? string.Empty;
            return text.Length >= width ? text : text.PadRight(width);
        }

        private static string PadLeft(string text, int width)
        {
            text = text ?? string.Empty;
            return text.Length >= width ? text : text.PadLeft(width);
        }

        /// <summary>
        /// Lightweight reader for the app: enhanced LRC word tags, line LRC and plain lines.
        /// It keeps the numbered word order of the lyric file for the AI request.
        /// </summary>
        public static EmphasisSource ParseSource(string lyricPath, string content)
        {
            var source = new EmphasisSource { LyricPath = lyricPath ?? string.Empty };
            var stem = Path.GetFileNameWithoutExtension(lyricPath ?? string.Empty);
            var dash = stem.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0)
            {
                source.Artist = stem.Substring(0, dash).Trim();
                source.Title = stem.Substring(dash + 3).Trim();
            }
            else
            {
                source.Title = stem;
            }

            source.Song = EmphasisSource.BuildSongName(source.Artist, source.Title, lyricPath);
            var rawLines = (content ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var i = 0; i < rawLines.Length; i++)
            {
                var raw = rawLines[i].Trim();
                if (raw.Length == 0)
                {
                    continue;
                }

                var lineStart = 0.0;
                var rest = raw;
                var hasTime = false;
                while (rest.StartsWith("[", StringComparison.Ordinal))
                {
                    var close = rest.IndexOf(']');
                    if (close <= 1)
                    {
                        break;
                    }

                    var tag = rest.Substring(1, close - 1);
                    double time;
                    if (TryLrcTime(tag, out time))
                    {
                        lineStart = time;
                        hasTime = true;
                        rest = rest.Substring(close + 1);
                    }
                    else
                    {
                        break;
                    }
                }

                if (!hasTime)
                {
                    continue;
                }

                var line = ParseWordLine(rest, lineStart);
                if (line.Words.Length > 0 && HasRealWord(line.Words))
                {
                    source.Lines.Add(line);
                }
            }

            // Give every line an end time from the next line, and fill missing word times
            // by the same syllable share for plain LRC lines.
            for (var l = 0; l < source.Lines.Count; l++)
            {
                var line = source.Lines[l];
                var end = l + 1 < source.Lines.Count ? source.Lines[l + 1].Start : line.Start + 3.4;
                if (end < line.Start)
                {
                    end = line.Start;
                }

                if (line.Times.Length != line.Words.Length)
                {
                    line.Times = new double[line.Words.Length];
                    for (var w = 0; w < line.Times.Length; w++)
                    {
                        line.Times[w] = -1.0;
                    }
                }

                var any = false;
                for (var w = 0; w < line.Times.Length; w++)
                {
                    if (line.Times[w] >= 0.0)
                    {
                        any = true;
                        break;
                    }
                }

                if (any)
                {
                    continue;
                }

                var totalWeight = 0.0;
                for (var w = 0; w < line.Words.Length; w++)
                {
                    totalWeight += WordWeight(line.Words[w]);
                }

                if (totalWeight <= 0.0)
                {
                    totalWeight = line.Words.Length;
                }

                var before = 0.0;
                for (var w = 0; w < line.Words.Length; w++)
                {
                    line.Times[w] = line.Start + (end - line.Start) * (before / totalWeight);
                    before += WordWeight(line.Words[w]);
                }
            }

            return source;
        }

        private static EmphasisSourceLine ParseWordLine(string text, double lineStart)
        {
            var line = new EmphasisSourceLine { Start = lineStart };
            var words = new List<string>();
            var times = new List<double>();
            var buffer = new StringBuilder();
            var currentTime = lineStart;
            var tagged = false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '<')
                {
                    var close = text.IndexOf('>', i + 1);
                    double time;
                    if (close > i + 1 && TryLrcTime(text.Substring(i + 1, close - i - 1), out time))
                    {
                        FlushWords(buffer.ToString(), currentTime, words, times);
                        buffer.Length = 0;
                        currentTime = time;
                        tagged = true;
                        i = close;
                        continue;
                    }
                }

                buffer.Append(c);
            }

            FlushWords(buffer.ToString(), currentTime, words, times);
            line.Words = words.ToArray();
            line.Times = times.ToArray();
            if (!tagged)
            {
                for (var i = 0; i < line.Times.Length; i++)
                {
                    line.Times[i] = -1.0;
                }
            }

            return line;
        }

        private static void FlushWords(string text, double time, List<string> words, List<double> times)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var split = SplitWords(text.Trim());
            for (var i = 0; i < split.Length; i++)
            {
                if (split[i].Length == 0)
                {
                    continue;
                }

                words.Add(split[i]);
                times.Add(time);
            }
        }

        private static bool TryLrcTime(string tag, out double seconds)
        {
            seconds = 0.0;
            var colon = tag.IndexOf(':');
            if (colon <= 0)
            {
                return false;
            }

            int minutes;
            if (!int.TryParse(tag.Substring(0, colon), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out minutes) || minutes < 0)
            {
                return false;
            }

            var rest = tag.Substring(colon + 1);
            double sec;
            if (!double.TryParse(rest.Replace(',', '.'), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out sec) || sec < 0.0)
            {
                return false;
            }

            seconds = minutes * 60.0 + sec;
            return true;
        }

        private static bool HasRealWord(string[] words)
        {
            for (var i = 0; i < words.Length; i++)
            {
                var text = words[i] ?? string.Empty;
                for (var c = 0; c < text.Length; c++)
                {
                    if (char.IsLetterOrDigit(text[c]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static double WordWeight(string word)
        {
            var weight = 0.0;
            var text = word ?? string.Empty;
            for (var i = 0; i < text.Length; i++)
            {
                if (char.IsLetterOrDigit(text[i]))
                {
                    weight += 1.0;
                }
            }

            return Math.Max(1.0, weight);
        }
    }
}
