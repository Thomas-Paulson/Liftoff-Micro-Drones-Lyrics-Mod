using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.104.0: a line needs at least one real letter or digit to become a lyric line.
    /// Instrumental markers, song symbols, dashes, punctuation only, bracketed labels
    /// and repeat counts such as (x2) are not words. A parenthesised group is only
    /// ignored when its whole content is a label or a repeat count, so (oh yeah) stays.
    /// </summary>
    public static class LyricLineFilter
    {
        private static readonly string[] LabelWords =
        {
            "instrumental", "inst", "chorus", "verse", "bridge", "intro", "outro",
            "interlude", "hook", "refrain", "solo", "spoken", "music", "break",
            "pre", "post", "guitar", "drum", "repeat", "end", "x"
        };

        public static bool HasRealWords(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                char closer;
                if (ch == '<')
                {
                    closer = '>';
                }
                else if (ch == '{')
                {
                    closer = '}';
                }
                else if (ch == '[')
                {
                    closer = ']';
                }
                else if (ch == '(')
                {
                    var end = text.IndexOf(')', i + 1);
                    if (end > i && IsMarkerGroup(text.Substring(i + 1, end - i - 1)))
                    {
                        i = end;
                        continue;
                    }

                    continue;
                }
                else
                {
                    if (IsWordChar(ch))
                    {
                        return true;
                    }

                    continue;
                }

                var close = text.IndexOf(closer, i + 1);
                if (close < 0)
                {
                    // An unclosed symbol is not a tag: keep looking for real words.
                    continue;
                }

                i = close;
            }

            return false;
        }

        private static bool IsWordChar(char ch)
        {
            return char.IsLetterOrDigit(ch);
        }

        private static bool IsMarkerGroup(string inner)
        {
            if (string.IsNullOrWhiteSpace(inner))
            {
                return true;
            }

            var hasWordChar = false;
            for (var i = 0; i < inner.Length; i++)
            {
                if (IsWordChar(inner[i]))
                {
                    hasWordChar = true;
                    break;
                }
            }

            if (!hasWordChar)
            {
                return true;
            }

            var tokens = inner.ToLowerInvariant()
                .Replace('\u00D7', 'x').Replace('\u2715', 'x')
                .Replace('-', ' ').Replace('_', ' ')
                .Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                return true;
            }

            for (var i = 0; i < tokens.Length; i++)
            {
                var token = tokens[i];
                if (IsRepeatCount(token) || IsLabelWord(token) || IsNumber(token))
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        private static bool IsRepeatCount(string token)
        {
            if (token.Length < 2)
            {
                return false;
            }

            if (token[0] == 'x')
            {
                for (var i = 1; i < token.Length; i++)
                {
                    if (!char.IsDigit(token[i]))
                    {
                        return false;
                    }
                }

                return true;
            }

            if (token[token.Length - 1] == 'x')
            {
                for (var i = 0; i < token.Length - 1; i++)
                {
                    if (!char.IsDigit(token[i]))
                    {
                        return false;
                    }
                }

                return true;
            }

            return false;
        }

        private static bool IsNumber(string token)
        {
            if (token.Length == 0)
            {
                return false;
            }

            for (var i = 0; i < token.Length; i++)
            {
                if (!char.IsDigit(token[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsLabelWord(string token)
        {
            for (var i = 0; i < LabelWords.Length; i++)
            {
                if (string.Equals(token, LabelWords[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Reads a timed lyric file. Tries LRC, then SRT, then a plain text file.
    /// Nothing is downloaded: the file comes from the local lyrics folder.
    /// </summary>
    public static class LyricFormat
    {
        public static LyricTrack Parse(string content, string fileName, double plainLineSeconds)
        {
            if (content == null)
            {
                content = string.Empty;
            }

            var extension = (fileName ?? string.Empty).ToLowerInvariant();
            LyricTrack track;
            if (extension.EndsWith(".lrc") || extension.EndsWith(".lrcx"))
            {
                track = LrcParser.Parse(content);
                if (track.Count == 0)
                {
                    // 1.108.0: a cached plain lyric from lyrics.ovh or LRCLIB has the .lrc
                    // name and header tags but no time stamps. Show its lines in order.
                    // 1.156.16: a normal lyric file saved as .lrc with no time stamps also
                    // loads as plain lines, so it never leaves a blank screen. A broken
                    // .lrc with an unclosed tag stays empty and reports what it skipped.
                    var cachedPlain =
                        content.IndexOf("[ll-source:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        content.IndexOf("[ll-id:", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (cachedPlain || ClosedTagsOnly(content))
                    {
                        var plain = PlainText.Parse(content, plainLineSeconds);
                        if (plain.Count > 0)
                        {
                            plain.Title = track.Title;
                            plain.Artist = track.Artist;
                            plain.Album = track.Album;
                            plain.LengthSeconds = track.LengthSeconds;
                            plain.SourceName = track.SourceName;
                            plain.SourceId = track.SourceId;
                            plain.SkippedEmpty = track.SkippedEmpty;
                            plain.SkippedPastEnd = track.SkippedPastEnd;
                            plain.ShortenedLines = track.ShortenedLines;
                            plain.LoadedAsPlain = true;
                            track = plain;
                        }
                    }
                }
            }
            else if (extension.EndsWith(".srt") || extension.EndsWith(".vtt"))
            {
                track = SrtParser.Parse(content);
            }
            else if (extension.EndsWith(".txt"))
            {
                // A plain naming does not always mean plain text: sniff it.
                if (content.IndexOf("-->", StringComparison.Ordinal) >= 0)
                {
                    track = SrtParser.Parse(content);
                }
                else if (LrcParser.LooksLikeLrc(content))
                {
                    track = LrcParser.Parse(content);
                }
                else
                {
                    track = PlainText.Parse(content, plainLineSeconds);
                }
            }
            else if (content.IndexOf("-->", StringComparison.Ordinal) >= 0)
            {
                track = SrtParser.Parse(content);
            }
            else if (LrcParser.LooksLikeLrc(content))
            {
                track = LrcParser.Parse(content);
            }
            else
            {
                track = PlainText.Parse(content, plainLineSeconds);
            }

            track.SourcePath = fileName ?? string.Empty;
            track = track.Finish();
            track.LoadNote = DescribeLoad(track);
            return track;
        }

        /// <summary>True when every "[" on a line has a closing "]".</summary>
        private static bool ClosedTagsOnly(string content)
        {
            var lines = Lines(content);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim().TrimStart('\uFEFF');
                if (line.Length > 0 && line[0] == '[' && line.IndexOf(']') < 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>One short log phrase for lines the loader skipped or shortened.</summary>
        private static string DescribeLoad(LyricTrack track)
        {
            if (track == null)
            {
                return string.Empty;
            }

            var parts = new List<string>(6);
            if (track.LoadedAsPlain)
            {
                parts.Add("no time stamps; loaded as plain lines");
            }

            if (track.SkippedUntimed > 0)
            {
                parts.Add("skipped " + track.SkippedUntimed + " line(s) with no time stamp");
            }

            if (track.SkippedBadTime > 0)
            {
                parts.Add("skipped " + track.SkippedBadTime + " malformed line(s)");
            }

            if (track.SkippedEmpty > 0)
            {
                parts.Add("skipped " + track.SkippedEmpty + " empty line(s)");
            }

            if (track.SkippedPastEnd > 0)
            {
                parts.Add("skipped " + track.SkippedPastEnd + " line(s) past the song end");
            }

            if (track.ShortenedLines > 0)
            {
                parts.Add("shortened " + track.ShortenedLines + " long line(s) to " +
                           LyricTrack.MaxLineCharacters + " characters");
            }

            return string.Join("; ", parts.ToArray());
        }

        internal static string[] Lines(string content)
        {
            return (content ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }

        /// <summary>
        /// True when the text carries enhanced LRC word tags such as &lt;00:12.34&gt;.
        /// Two tags are needed so one stray formatting angle bracket is not word timing.
        /// </summary>
        public static bool HasWordTags(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var tags = 0;
            for (var i = 0; i + 2 < text.Length; i++)
            {
                if (text[i] != '<' || !char.IsDigit(text[i + 1]))
                {
                    continue;
                }

                var close = text.IndexOf('>', i + 1);
                if (close <= i + 4)
                {
                    continue;
                }

                var content = text.Substring(i + 1, close - i - 1).Trim();
                if (IsWordTagTime(content))
                {
                    tags++;
                    if (tags >= 2)
                    {
                        return true;
                    }

                    i = close;
                }
            }

            return false;
        }

        private static bool IsWordTagTime(string content)
        {
            // mm:ss.xx, mm:ss.xxx or mm:ss; a timestamp, not a formatting tag like <i>.
            var colon = content.IndexOf(':');
            if (colon <= 0 || colon > 3 || colon + 2 >= content.Length)
            {
                return false;
            }

            for (var i = 0; i < content.Length; i++)
            {
                var ch = content[i];
                if (i == colon || ch == '.')
                {
                    continue;
                }

                if (!char.IsDigit(ch))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>LRC: "[mm:ss.xx] words", plus [ti:], [ar:], [al:], [offset:] metadata.</summary>
    public static class LrcParser
    {
        public static bool LooksLikeLrc(string content)
        {
            var lines = LyricFormat.Lines(content);
            for (var i = 0; i < lines.Length && i < 20; i++)
            {
                var line = lines[i].Trim().TrimStart('\uFEFF');
                if (line.Length < 6 || line[0] != '[')
                {
                    continue;
                }

                var close = line.IndexOf(']');
                if (close > 1)
                {
                    double ignored;
                    if (TryParseTime(line.Substring(1, close - 1), out ignored))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static LyricTrack Parse(string content)
        {
            var track = new LyricTrack();
            var starts = new List<double>();
            var texts = new List<string>();
            var rawWordTimes = new List<double[]>();
            var offsetSeconds = 0.0;

            var lines = LyricFormat.Lines(content);
            for (var i = 0; i < lines.Length; i++)
            {
                var raw = lines[i].Trim().TrimStart('\uFEFF');
                var rest = raw;
                if (rest.Length == 0)
                {
                    continue;
                }

                var times = new List<double>(1);
                while (rest.Length > 1 && rest[0] == '[')
                {
                    var close = rest.IndexOf(']');
                    if (close < 0)
                    {
                        break;
                    }

                    var tag = rest.Substring(1, close - 1);
                    rest = rest.Substring(close + 1).TrimStart();
                    double seconds;
                    if (TryParseTime(tag, out seconds))
                    {
                        times.Add(seconds);
                    }
                    else
                    {
                        offsetSeconds = ReadMetadata(track, tag, offsetSeconds);
                    }
                }

                if (times.Count == 0)
                {
                    if (rest.Trim().Length > 0)
                    {
                        if (raw.Length > 0 && raw[0] == '[')
                        {
                            track.SkippedBadTime++;
                        }
                        else
                        {
                            track.SkippedUntimed++;
                        }
                    }

                    continue;
                }

                double[] wordTimes;
                var text = ParseWordTagged(rest, out wordTimes);
                if (!LyricLineFilter.HasRealWords(text))
                {
                    // 1.99.0: a timed line with no words (empty, or only word/format tags)
                    // is not a lyric line. 1.104.0: symbols, dashes, labels and repeat
                    // counts are not words either. Their time is left in the gap.
                    track.SkippedEmpty++;
                    continue;
                }

                for (var t = 0; t < times.Count; t++)
                {
                    starts.Add(times[t]);
                    texts.Add(text);
                    if (wordTimes == null)
                    {
                        rawWordTimes.Add(null);
                    }
                    else
                    {
                        // Several timestamps on one line reuse the word tags, shifted by the
                        // time difference between the first and this occurrence.
                        var copy = new double[wordTimes.Length];
                        var delta = times[t] - times[0];
                        for (var w = 0; w < wordTimes.Length; w++)
                        {
                            copy[w] = wordTimes[w] >= 0.0 ? wordTimes[w] + delta : -1.0;
                        }

                        rawWordTimes.Add(copy);
                    }
                }
            }

            for (var i = 0; i < starts.Count; i++)
            {
                // [offset:+500] moves the words later by 500 ms.
                var start = starts[i] + offsetSeconds;
                if (track.LengthSeconds > 0.0 && start > track.LengthSeconds + 1e-6)
                {
                    track.SkippedPastEnd++;
                    continue;
                }

                var line = new TimedLine { Start = start, Text = texts[i] };
                var raw = rawWordTimes[i];
                if (raw != null)
                {
                    var words = new double[raw.Length];
                    for (var w = 0; w < raw.Length; w++)
                    {
                        words[w] = raw[w] >= 0.0 ? raw[w] + offsetSeconds : -1.0;
                    }

                    line.WordTimes = words;
                }

                track.Lines.Add(line);
            }

            track.HasTimings = track.Lines.Count > 0;
            return track;
        }

        /// <summary>"mm:ss", "mm:ss.xx", "mm:ss.mmm", "hh:mm:ss.xx".</summary>
        public static bool TryParseTime(string tag, out double seconds)
        {
            seconds = 0.0;
            if (string.IsNullOrEmpty(tag))
            {
                return false;
            }

            var parts = tag.Split(':');
            if (parts.Length < 2 || parts.Length > 3)
            {
                return false;
            }

            double[] values = new double[parts.Length];
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i].Replace(',', '.').Trim();
                if (part.Length == 0)
                {
                    return false;
                }

                for (var c = 0; c < part.Length; c++)
                {
                    var ch = part[c];
                    if (!char.IsDigit(ch) && ch != '.')
                    {
                        return false;
                    }
                }

                if (!double.TryParse(part, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out values[i]) ||
                    double.IsNaN(values[i]) || double.IsInfinity(values[i]) || values[i] < 0.0)
                {
                    return false;
                }
            }

            if (parts.Length == 2)
            {
                seconds = values[0] * 60.0 + values[1];
            }
            else
            {
                seconds = values[0] * 3600.0 + values[1] * 60.0 + values[2];
            }

            return !double.IsNaN(seconds) && !double.IsInfinity(seconds) && seconds >= 0.0 && seconds <= 86400.0;
        }

        private static double ReadMetadata(LyricTrack track, string tag, double offsetSeconds)
        {
            var colon = tag.IndexOf(':');
            if (colon <= 0)
            {
                return offsetSeconds;
            }

            var key = tag.Substring(0, colon).Trim().ToLowerInvariant();
            var value = tag.Substring(colon + 1).Trim();
            switch (key)
            {
                case "ti":
                    track.Title = value;
                    break;
                case "ar":
                    track.Artist = value;
                    break;
                case "al":
                    track.Album = value;
                    break;
                case "length":
                case "duration":
                    track.LengthSeconds = ReadLength(value);
                    break;
                case "ll-source":
                    track.SourceName = value;
                    break;
                case "ll-id":
                    track.SourceId = value;
                    break;
                case "offset":
                    double ms;
                    if (double.TryParse(value.TrimStart('+'), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out ms) &&
                        !double.IsNaN(ms) && !double.IsInfinity(ms) &&
                        Math.Abs(ms) <= 3600000.0)
                    {
                        return ms / 1000.0;
                    }

                    break;
            }

            return offsetSeconds;
        }

        /// <summary>A [length:] tag: "3:37", "03:37.50" or a plain count of seconds.</summary>
        public static double ReadLength(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return 0.0;
            }

            var text = value.Trim();
            var parts = text.Split(':');
            double total = 0.0;
            for (var i = 0; i < parts.Length; i++)
            {
                double part;
                if (!double.TryParse(parts[i], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out part) ||
                    double.IsNaN(part) || double.IsInfinity(part) || part < 0.0)
                {
                    return 0.0;
                }

                total = total * 60.0 + part;
            }

            return !double.IsNaN(total) && !double.IsInfinity(total) && total > 0.0 ? total : 0.0;
        }

        /// <summary>
        /// Remove enhanced-LRC word tags such as &lt;00:12.34&gt;, plus inline formatting
        /// tags, inline time tags and HTML entities. Collapse leftover double spaces.
        /// </summary>
        public static string StripInlineWordTags(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            return SrtParser.Collapse(SrtParser.StripTags(text));
        }

        /// <summary>
        /// 1.109.0: split a line into plain words and exact word start times from enhanced
        /// LRC tags such as &lt;00:12.34&gt;. Formatting tags and HTML entities are cleaned
        /// as before. When the line has no time tags the timing array is null and the old
        /// character-share word timing applies.
        /// </summary>
        internal static string ParseWordTagged(string text, out double[] wordTimes)
        {
            wordTimes = null;
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var decoded = SrtParser.DecodeEntities(text);
            var words = new List<string>(8);
            var times = new List<double>(8);
            var sb = new System.Text.StringBuilder(32);
            var pending = -1.0;
            var current = -1.0;
            var inWord = false;
            for (var i = 0; i < decoded.Length; i++)
            {
                var ch = decoded[i];
                char closer;
                if (ch == '<')
                {
                    closer = '>';
                }
                else if (ch == '{')
                {
                    closer = '}';
                }
                else if (ch == '[')
                {
                    closer = ']';
                }
                else if (ch == '>' || ch == '}' || ch == ']')
                {
                    continue;
                }
                else if (char.IsWhiteSpace(ch))
                {
                    if (sb.Length > 0)
                    {
                        words.Add(sb.ToString());
                        times.Add(current);
                        sb.Length = 0;
                    }

                    inWord = false;
                    current = -1.0;
                    continue;
                }
                else
                {
                    if (!inWord)
                    {
                        inWord = true;
                        current = pending >= 0.0 ? pending : -1.0;
                        pending = -1.0;
                    }

                    sb.Append(ch);
                    continue;
                }

                var close = decoded.IndexOf(closer, i + 1);
                if (close < 0)
                {
                    // An unclosed opener is dropped, but the real words after it stay.
                    continue;
                }

                if (ch == '<')
                {
                    var content = decoded.Substring(i + 1, close - i - 1).Trim();
                    double seconds;
                    if (TryParseTime(content, out seconds))
                    {
                        if (inWord)
                        {
                            if (current < 0.0)
                            {
                                current = seconds;
                            }
                        }
                        else
                        {
                            pending = seconds;
                        }
                    }
                }

                i = close;
            }

            if (sb.Length > 0)
            {
                words.Add(sb.ToString());
                times.Add(current);
            }

            var any = false;
            for (var i = 0; i < times.Count; i++)
            {
                if (times[i] >= 0.0)
                {
                    any = true;
                    break;
                }
            }

            if (any)
            {
                wordTimes = times.ToArray();
            }

            return string.Join(" ", words.ToArray());
        }
    }

    /// <summary>SubRip: numbered blocks with "hh:mm:ss,mmm --> hh:mm:ss,mmm" and one or more text lines.</summary>
    public static class SrtParser
    {
        public static LyricTrack Parse(string content)
        {
            var track = new LyricTrack();
            var lines = LyricFormat.Lines(content);
            var block = new List<string>();

            for (var i = 0; i <= lines.Length; i++)
            {
                var line = i < lines.Length ? lines[i].Trim().TrimStart('\uFEFF') : string.Empty;
                if (line.Length > 0)
                {
                    block.Add(line);
                    continue;
                }

                if (block.Count > 0)
                {
                    AddBlock(track, block);
                    block.Clear();
                }
            }

            track.HasTimings = track.Lines.Count > 0;
            return track;
        }

        private static void AddBlock(LyricTrack track, List<string> block)
        {
            var arrow = -1;
            for (var i = 0; i < block.Count; i++)
            {
                if (block[i].IndexOf("-->", StringComparison.Ordinal) >= 0)
                {
                    arrow = i;
                    break;
                }
            }

            if (arrow < 0)
            {
                return;
            }

            var timing = block[arrow];
            var split = timing.IndexOf("-->", StringComparison.Ordinal);
            double start;
            double end;
            if (!TryParseTime(timing.Substring(0, split).Trim(), out start))
            {
                track.SkippedBadTime++;
                return;
            }

            var tail = timing.Substring(split + 3).Trim();
            var space = tail.IndexOf(' ');
            if (space > 0)
            {
                tail = tail.Substring(0, space);
            }

            TryParseTime(tail, out end);

            var sb = new System.Text.StringBuilder();
            for (var i = arrow + 1; i < block.Count; i++)
            {
                if (block[i].Length == 0)
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.Append(' ');
                }

                sb.Append(StripTags(block[i]));
            }

            var text = Collapse(sb.ToString());
            if (!LyricLineFilter.HasRealWords(text))
            {
                track.SkippedEmpty++;
                return;
            }

            track.Lines.Add(new TimedLine { Start = start, End = end, Text = text });
        }

        /// <summary>"hh:mm:ss,mmm" or "hh:mm:ss.mmm" or "mm:ss,mmm".</summary>
        public static bool TryParseTime(string text, out double seconds)
        {
            seconds = 0.0;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var parts = text.Replace(',', '.').Split(':');
            if (parts.Length < 2 || parts.Length > 3)
            {
                return false;
            }

            double total = 0.0;
            for (var i = 0; i < parts.Length; i++)
            {
                double value;
                if (!double.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out value))
                {
                    return false;
                }

                // 1.113.0: NaN, Infinity and negative fields are not valid timestamps.
                if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
                {
                    return false;
                }

                total = total * 60.0 + value;
                if (double.IsNaN(total) || double.IsInfinity(total) || total > 86400.0)
                {
                    return false;
                }
            }

            seconds = total;
            return seconds >= 0.0;
        }

        /// <summary>
        /// Decode HTML entities, then remove angle, brace and bracket tags such as
        /// &lt;i&gt;, &lt;font ...&gt;, {\an8} and inline [mm:ss.xx] time tags. No raw
        /// tag or timestamp can pass through. An unclosed tag drops the rest of its text.
        /// </summary>
        internal static string StripTags(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var decoded = DecodeEntities(text);
            var sb = new System.Text.StringBuilder(decoded.Length);
            for (var i = 0; i < decoded.Length; i++)
            {
                var ch = decoded[i];
                char closer;
                if (ch == '<')
                {
                    closer = '>';
                }
                else if (ch == '{')
                {
                    closer = '}';
                }
                else if (ch == '[')
                {
                    closer = ']';
                }
                else if (ch == '>' || ch == '}' || ch == ']')
                {
                    continue;
                }
                else
                {
                    sb.Append(ch);
                    continue;
                }

                var close = decoded.IndexOf(closer, i + 1);
                if (close >= 0)
                {
                    i = close;
                }
                // An unclosed opener is dropped, but the real words after it stay.
            }

            return sb.ToString();
        }

        internal static string DecodeEntities(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('&') < 0)
            {
                return text ?? string.Empty;
            }

            var current = text;
            for (var pass = 0; pass < 3; pass++)
            {
                var sb = new System.Text.StringBuilder(current.Length);
                var changed = false;
                for (var i = 0; i < current.Length; i++)
                {
                    if (current[i] != '&')
                    {
                        sb.Append(current[i]);
                        continue;
                    }

                    var semi = current.IndexOf(';', i + 1);
                    if (semi < 0 || semi - i > 12)
                    {
                        sb.Append('&');
                        continue;
                    }

                    var entity = current.Substring(i + 1, semi - i - 1);
                    string replacement;
                    if (!TryDecodeEntity(entity, out replacement))
                    {
                        sb.Append('&');
                        continue;
                    }

                    sb.Append(replacement);
                    i = semi;
                    changed = true;
                }

                current = sb.ToString();
                if (!changed)
                {
                    break;
                }
            }

            return current;
        }

        private static bool TryDecodeEntity(string entity, out string replacement)
        {
            replacement = string.Empty;
            if (string.IsNullOrEmpty(entity))
            {
                return false;
            }

            if (entity[0] == '#')
            {
                var hex = entity.Length > 1 && (entity[1] == 'x' || entity[1] == 'X');
                var digits = hex ? entity.Substring(2) : entity.Substring(1);
                int code;
                if (digits.Length == 0 ||
                    !int.TryParse(digits, hex ? System.Globalization.NumberStyles.HexNumber :
                            System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out code) ||
                    code < 0 || code > 0x10FFFF || (code >= 0xD800 && code <= 0xDFFF))
                {
                    return false;
                }

                replacement = char.ConvertFromUtf32(code);
                return true;
            }

            switch (entity.ToLowerInvariant())
            {
                case "amp":
                    replacement = "&";
                    return true;
                case "lt":
                    replacement = "<";
                    return true;
                case "gt":
                    replacement = ">";
                    return true;
                case "quot":
                    replacement = "\"";
                    return true;
                case "apos":
                    replacement = "'";
                    return true;
                case "nbsp":
                    replacement = " ";
                    return true;
                case "ndash":
                    replacement = "\u2013";
                    return true;
                case "mdash":
                    replacement = "\u2014";
                    return true;
                case "hellip":
                    replacement = "\u2026";
                    return true;
                case "lsquo":
                    replacement = "\u2018";
                    return true;
                case "rsquo":
                    replacement = "\u2019";
                    return true;
                case "ldquo":
                    replacement = "\u201c";
                    return true;
                case "rdquo":
                    replacement = "\u201d";
                    return true;
                default:
                    return false;
            }
        }

        internal static string Collapse(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder(text.Length);
            var space = true;
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (ch == ' ' || ch == '\t')
                {
                    if (!space)
                    {
                        sb.Append(' ');
                    }

                    space = true;
                }
                else
                {
                    sb.Append(ch);
                    space = false;
                }
            }

            return sb.ToString().Trim();
        }
    }

    /// <summary>Words with no timing at all: each line gets a fixed slot, driven by the "starts now" key.</summary>
    public static class PlainText
    {
        public static LyricTrack Parse(string content, double lineSeconds)
        {
            if (double.IsNaN(lineSeconds) || double.IsInfinity(lineSeconds) || lineSeconds <= 0.2)
            {
                lineSeconds = 3.4;
            }

            var track = new LyricTrack { FallbackLineSeconds = lineSeconds };
            var lines = LyricFormat.Lines(content);
            var index = 0;
            for (var i = 0; i < lines.Length; i++)
            {
                var raw = lines[i].Trim().TrimStart('\uFEFF');
                var text = SrtParser.Collapse(SrtParser.StripTags(raw));
                if (!LyricLineFilter.HasRealWords(text))
                {
                    continue;
                }

                track.Lines.Add(new TimedLine
                {
                    Start = index * lineSeconds,
                    End = (index + 1) * lineSeconds,
                    Text = text
                });
                index++;
            }

            track.HasTimings = false;
            return track;
        }
    }
}
