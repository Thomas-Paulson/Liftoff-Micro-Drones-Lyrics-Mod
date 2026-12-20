using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Turns what a browser tab or a player reports into a plain song name, and builds the
    /// variants the lyric lookup tries. YouTube titles carry a lot of noise: "Official
    /// Video", "Lyrics", "4K", brackets, emoji. None of that is part of the song.
    /// </summary>
    public static class TitleClean
    {
        // Multi-word phrases that are always noise, wherever they appear.
        private static readonly string[] InlineNoise =
        {
            "official music video", "official lyric video", "official visualizer", "official video",
            "live stream", "live stream replay", "official live stream",
            "official audio", "official hd", "lyric video", "lyrics video", "with lyrics",
            "audio only", "high quality", "full song", "new song", "music video", "out now",
            "free download", "video official", "audio official"
        };

        // A segment (between dashes or pipes) made only of these words is a label, not a name.
        private static readonly HashSet<string> NoiseWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "official", "video", "audio", "lyric", "lyrics", "music", "hd", "hq", "uhd", "4k", "8k",
            "stream", "streaming", "channel",
            "1080p", "720p", "mv", "m", "v", "visualizer", "visualiser", "remaster", "remastered",
            "explicit", "clean", "version", "extended", "radio", "edit", "clip", "premiere", "premier",
            "video", "only", "free", "download", "quality", "high", "full"
        };

        // Site names that sit at the end of a media session title.
        private static readonly HashSet<string> SiteWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "youtube", "youtube music", "vevo", "topic", "spotify", "soundcloud", "deezer", "tidal",
            "music video", "official"
        };

        // Words that are noise only when they are the last word of the title.
        private static readonly string[] TrailingNoise =
        {
            "lyrics", "lyric", "4k", "8k", "hd", "hq", "1080p", "720p", "vevo", "topic"
        };

        private static readonly string[] GuestPhrases =
        {
            "feat.", "feat", "featuring", "ft.", "ft", "prod.", "produced by", "prod by"
        };

        // Words that make a bracket or a trailing phrase an edition label, not a version
        // of the song with different timing. "Remastered 2011", "2022 Remaster",
        // "Radio Edit", "Album Version" and "CD Pro Version" name the same recording.
        // "Live", "Remix", "Acoustic", "Demo" and "Reggae Mix" are not here: those are
        // different recordings and keep their own names.
        private static readonly HashSet<string> EditionWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "remaster", "remastered", "radio", "edit", "album", "single", "version",
            "explicit", "clean", "deluxe", "edition", "bonus", "anniversary", "mono",
            "stereo", "cd", "pro"
        };

        /// <summary>Remove the noise words, the brackets and the emoji. Keep the real name.</summary>
        public static string Clean(string raw)
        {
            return CleanCore(raw, false);
        }

        private static string CleanCore(string raw, bool exactSeparators)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            var text = RemoveEmoji(raw);
            text = StripNoiseBrackets(text);

            // Drop whole segments that are labels or site names: "Title | Official Audio".
            text = DropNoiseSegments(text);

            for (var i = 0; i < InlineNoise.Length; i++)
            {
                text = RemovePhrase(text, InlineNoise[i]);
            }

            text = StripVevoSuffix(text);
            for (var i = 0; i < GuestPhrases.Length; i++)
            {
                text = RemoveTail(text, GuestPhrases[i]);
            }

            text = DropTrailingWord(text);
            text = StripVevoSuffix(text);
            text = FixPunctuation(text, exactSeparators);
            // 1.135.0: a dangling dash, middle dot or bullet at either end is not part of
            // the name. A separator inside a real name (AC-DC, AC•DC, Beyoncé • Live) stays.
            return text.Trim(' ', '-', '\u2013', '\u2014', '\u2015', '\u2022', '\u00b7').Trim();
        }

        /// <summary>
        /// Strip noise brackets such as "(Official Video)" and "[HD]", but keep brackets
        /// that are part of the real title, such as "(Live at the Forum '76)".
        /// </summary>
        private static string StripNoiseBrackets(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            var i = 0;
            while (i < text.Length)
            {
                var open = text[i];
                if (!IsOpenBracket(open))
                {
                    sb.Append(open);
                    i++;
                    continue;
                }

                var depth = 0;
                var j = i;
                for (; j < text.Length; j++)
                {
                    if (IsOpenBracket(text[j]))
                    {
                        depth++;
                    }
                    else if (IsCloseBracket(text[j]))
                    {
                        depth--;
                        if (depth == 0)
                        {
                            break;
                        }
                    }
                }

                if (j >= text.Length || depth != 0)
                {
                    sb.Append(text.Substring(i));
                    break;
                }

                var content = text.Substring(i + 1, j - i - 1);
                if (!IsNoiseBracket(content))
                {
                    sb.Append(text.Substring(i, j - i + 1));
                }

                i = j + 1;
            }

            return sb.ToString();
        }

        private static bool IsOpenBracket(char ch)
        {
            return ch == '(' || ch == '[' || ch == '{' || ch == '\u3010' || ch == '\u300c';
        }

        private static bool IsCloseBracket(char ch)
        {
            return ch == ')' || ch == ']' || ch == '}' || ch == '\u3011' || ch == '\u300d';
        }

        private static bool IsNoiseBracket(string content)
        {
            var trimmed = (content ?? string.Empty).Trim();
            if (trimmed.Length == 0 || IsNoiseSegment(trimmed) || IsEditionLabel(trimmed))
            {
                return true;
            }

            var lower = trimmed.ToLowerInvariant();
            if (lower == "live stream" || lower == "live streaming" ||
                lower == "official live stream" || lower == "stream")
            {
                return true;
            }

            for (var i = 0; i < InlineNoise.Length; i++)
            {
                if (lower.StartsWith(InlineNoise[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            // A guest credit in brackets, such as "(feat. Kimbra)" or "(ft. Guest)".
            for (var i = 0; i < GuestPhrases.Length; i++)
            {
                var phrase = GuestPhrases[i];
                if (lower == phrase || lower.StartsWith(phrase + " ", StringComparison.Ordinal) ||
                    lower.StartsWith(phrase + ".", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Strip brackets. When <paramref name="keepContent"/> is false the whole bracketed
        /// part goes; when true, only the brackets go. Clean() uses the gentler rule above,
        /// so meaningful brackets stay part of the real title.
        /// </summary>
        public static string StripBrackets(string text, bool keepContent)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            var depth = 0;
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (ch == '(' || ch == '[' || ch == '{' || ch == '\u3010' || ch == '\u300c')
                {
                    depth++;
                    continue;
                }

                if (ch == ')' || ch == ']' || ch == '}' || ch == '\u3011' || ch == '\u300d')
                {
                    if (depth > 0)
                    {
                        depth--;
                    }

                    continue;
                }

                if (depth > 0)
                {
                    if (keepContent)
                    {
                        sb.Append(ch);
                    }

                    continue;
                }

                sb.Append(ch);
            }

            return sb.ToString();
        }

        /// <summary>Drop characters outside the usual text: emoji, symbols, box drawing.</summary>
        public static string RemoveEmoji(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (char.IsHighSurrogate(ch))
                {
                    if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    {
                        i++;
                    }

                    continue;
                }

                if (char.IsLowSurrogate(ch))
                {
                    continue;
                }

                // Keep the separators DropNoiseSegments splits on, above all the pipe
                // in a Spotify media-session title: "Song - Artist | Spotify".
                if (ch == '|' || ch == '~')
                {
                    sb.Append(ch);
                    continue;
                }

                var category = char.GetUnicodeCategory(ch);
                if (category == UnicodeCategory.OtherSymbol || category == UnicodeCategory.MathSymbol ||
                    category == UnicodeCategory.ModifierSymbol || category == UnicodeCategory.Format)
                {
                    continue;
                }

                sb.Append(ch);
            }

            return sb.ToString();
        }

        /// <summary>Split on -, |, / and ~ and drop the parts that say nothing about the song.</summary>
        private static string DropNoiseSegments(string text)
        {
            var parts = Split(text);
            if (parts.Count <= 1)
            {
                return text;
            }

            var kept = new List<string>(parts.Count);
            var dropped = false;
            for (var i = 0; i < parts.Count; i++)
            {
                var part = parts[i].Trim();
                if (part.Length == 0)
                {
                    continue;
                }

                if (IsNoiseSegment(part))
                {
                    dropped = true;
                    continue;
                }

                kept.Add(part);
            }

            if (!dropped || kept.Count == 0)
            {
                return text;
            }

            return string.Join(" - ", kept.ToArray());
        }

        private static bool IsNoiseSegment(string part)
        {
            var trimmed = part.Trim();
            if (trimmed.Length == 0)
            {
                return true;
            }

            var lower = trimmed.ToLowerInvariant();
            if (SiteWords.Contains(lower))
            {
                return true;
            }

            // "Official Audio", "HD 4K", "Lyric Video": every word is a label word.
            var words = lower.Split(new[] { ' ', '.', ',', '!', '?' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return true;
            }

            for (var i = 0; i < words.Length; i++)
            {
                if (!NoiseWords.Contains(words[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static List<string> Split(string text)
        {
            var parts = new List<string>(4);
            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (ch == '-' || ch == '\u2013' || ch == '\u2014' || ch == '\u2015' || ch == '|' || ch == '/' || ch == '~')
                {
                    parts.Add(sb.ToString());
                    sb.Length = 0;
                    continue;
                }

                sb.Append(ch);
            }

            parts.Add(sb.ToString());
            return parts;
        }

        private static string RemovePhrase(string text, string phrase)
        {
            var index = text.IndexOf(phrase, StringComparison.OrdinalIgnoreCase);
            while (index >= 0)
            {
                var before = index == 0 || !char.IsLetterOrDigit(text[index - 1]);
                var afterIndex = index + phrase.Length;
                var after = afterIndex >= text.Length || !char.IsLetterOrDigit(text[afterIndex]);
                if (!before || !after)
                {
                    index = text.IndexOf(phrase, index + 1, StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                var start = index;
                var end = afterIndex;
                while (start > 0 && IsSeparator(text[start - 1]))
                {
                    start--;
                }

                while (end < text.Length && IsSeparator(text[end]))
                {
                    end++;
                }

                text = text.Remove(start, end - start).Trim();
                index = text.IndexOf(phrase, StringComparison.OrdinalIgnoreCase);
            }

            return text;
        }

        /// <summary>Remove a phrase and everything after it ("feat. Someone").</summary>
        private static string RemoveTail(string text, string phrase)
        {
            var search = 0;
            while (search < text.Length)
            {
                var index = text.IndexOf(phrase, search, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                {
                    return text;
                }

                var before = index == 0 || !char.IsLetterOrDigit(text[index - 1]);
                var afterIndex = index + phrase.Length;
                var after = afterIndex >= text.Length || !char.IsLetterOrDigit(text[afterIndex]);
                if (!before || !after)
                {
                    search = index + 1;
                    continue;
                }

                var cut = index;
                while (cut > 0 && IsSeparator(text[cut - 1]))
                {
                    cut--;
                }

                return text.Substring(0, cut).Trim();
            }

            return text;
        }

        /// <summary>Remove a VEVO suffix, attached or spaced: "tameimpalaVEVO" and "Song VEVO".</summary>
        private static string StripVevoSuffix(string text)
        {
            var trimmed = (text ?? string.Empty).TrimEnd();
            if (trimmed.Length > 4 && trimmed.EndsWith("VEVO", StringComparison.OrdinalIgnoreCase))
            {
                var rest = trimmed.Substring(0, trimmed.Length - 4).TrimEnd(' ', '-', '|', '/', '_', ',');
                return rest.Length > 0 ? rest : trimmed;
            }

            return trimmed;
        }

        /// <summary>Drop a last word such as "Lyrics" or "4K" when it adds nothing.</summary>
        private static string DropTrailingWord(string text)
        {
            var trimmed = text.TrimEnd();
            for (var i = 0; i < TrailingNoise.Length; i++)
            {
                var word = TrailingNoise[i];
                if (trimmed.Length < word.Length + 1)
                {
                    continue;
                }

                if (!trimmed.EndsWith(word, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var before = trimmed.Length - word.Length - 1;
                if (!char.IsLetterOrDigit(trimmed[before]))
                {
                    var rest = trimmed.Substring(0, before).Trim();
                    if (rest.Length > 2)
                    {
                        trimmed = rest;
                    }
                }
            }

            return trimmed;
        }

        /// <summary>
        /// True when every word is an edition word (remaster, radio edit, album version,
        /// CD Pro Version ...) or a four-digit year, and at least one is an edition word.
        /// </summary>
        private static bool IsEditionLabel(string text)
        {
            var trimmed = (text ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                return false;
            }

            var words = trimmed.Split(new[] { ' ', '.', ',', '-', '_', '/', '(', ')', '[', ']' },
                StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return false;
            }

            var hasEdition = false;
            for (var i = 0; i < words.Length; i++)
            {
                if (IsYear(words[i]))
                {
                    continue;
                }

                if (!EditionWords.Contains(words[i]))
                {
                    return false;
                }

                hasEdition = true;
            }

            return hasEdition;
        }

        private static bool IsYear(string word)
        {
            if (word == null || word.Length != 4)
            {
                return false;
            }

            for (var i = 0; i < word.Length; i++)
            {
                if (!char.IsDigit(word[i]))
                {
                    return false;
                }
            }

            int year;
            return int.TryParse(word, out year) && year >= 1900 && year <= 2099;
        }

        private static bool IsSeparator(char ch)
        {
            return ch == '-' || ch == '|' || ch == '/' || ch == ',' || ch == ':' || ch == '~' || ch == '_' ||
                   ch == '\u2022' || ch == '\u00b7' || char.IsWhiteSpace(ch);
        }

        /// <summary>
        /// Collapse spaces and separators but keep the artist/title dash: "- Artist  -  Title -"
        /// becomes "Artist - Title".
        /// </summary>
        private static string FixPunctuation(string text, bool exactSeparators)
        {
            var sb = new StringBuilder(text.Length);
            var dash = false;
            var space = false;
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (!exactSeparators && (ch == '\u2013' || ch == '\u2014' || ch == '\u2015'))
                {
                    // A browser tab often separates with an en dash: "Queen – Title".
                    dash = true;
                    space = true;
                    continue;
                }

                if (ch == '-')
                {
                    // A hyphen inside a name stays (Jay-Z); a spaced dash is a divider.
                    var spaced = (i > 0 && char.IsWhiteSpace(text[i - 1])) ||
                                 (i + 1 < text.Length && char.IsWhiteSpace(text[i + 1]));
                    if (spaced)
                    {
                        dash = true;
                        space = true;
                    }
                    else
                    {
                        if (sb.Length > 0 && space)
                        {
                            sb.Append(' ');
                        }

                        space = false;
                        sb.Append('-');
                    }

                    continue;
                }

                // 1.156.38: a slash or underscore inside a name is part of the name
                // (AC/DC, Hello_World); do not turn it into a spaced dash on screen.
                if (!exactSeparators && (ch == '|' || ch == '~'))
                {
                    dash = true;
                    space = true;
                    continue;
                }

                if (char.IsWhiteSpace(ch))
                {
                    space = true;
                    continue;
                }

                if (ch == '"' || ch == '\'')
                {
                    if (i == 0 || i == text.Length - 1)
                    {
                        continue;
                    }
                }

                if (sb.Length > 0)
                {
                    if (dash)
                    {
                        sb.Append(" - ");
                    }
                    else if (space)
                    {
                        sb.Append(' ');
                    }
                }

                dash = false;
                space = false;
                sb.Append(ch);
            }

            return sb.ToString().Trim(' ', '-');
        }

        /// <summary>
        /// Search forms of a cleaned title, best first: the title itself, the title without a
        /// trailing bracketed note such as "(Breaking Bad)", and the title without a trailing
        /// dash part such as "- From the Film". The full title always stays first.
        /// </summary>
        public static IList<string> SearchTitles(string title)
        {
            var list = new List<string>(4);
            var clean = Clean(title);
            if (clean.Length == 0)
            {
                return list;
            }

            Add(list, clean);
            Add(list, RemoveLeadingCounter(clean));
            var withoutBrackets = RemoveTrailingBrackets(clean);
            Add(list, withoutBrackets);
            Add(list, RemoveTrailingSegments(withoutBrackets));
            Add(list, RemoveTrailingSegments(clean));
            return list;
        }

        /// <summary>
        /// 1.134.0: the same title without a leading tab-counter form such as "(100) ".
        /// The full title stays first, so a real name still tries its own form before this one.
        /// </summary>
        private static string RemoveLeadingCounter(string text)
        {
            var trimmed = (text ?? string.Empty).TrimStart();
            if (trimmed.Length < 4 || trimmed[0] != '(')
            {
                return trimmed;
            }

            var close = trimmed.IndexOf(')');
            if (close <= 1)
            {
                return trimmed;
            }

            var last = close - 1;
            if (trimmed[last] == '+')
            {
                if (last == 1)
                {
                    return trimmed;
                }

                last--;
            }

            for (var i = 1; i <= last; i++)
            {
                if (!char.IsDigit(trimmed[i]))
                {
                    return trimmed;
                }
            }

            var rest = trimmed.Substring(close + 1).TrimStart();
            return rest.Length > 0 ? rest : trimmed;
        }

        private static string RemoveTrailingBrackets(string text)
        {
            var result = (text ?? string.Empty).Trim();
            while (result.Length > 0 && IsCloseBracket(result[result.Length - 1]))
            {
                var depth = 0;
                var open = -1;
                for (var i = result.Length - 1; i >= 0; i--)
                {
                    if (IsCloseBracket(result[i]))
                    {
                        depth++;
                    }
                    else if (IsOpenBracket(result[i]))
                    {
                        depth--;
                        if (depth == 0)
                        {
                            open = i;
                            break;
                        }
                    }
                }

                if (open < 0)
                {
                    break;
                }

                var shorter = result.Substring(0, open).Trim(' ', '-', '|', '/', ',', ':');
                if (shorter.Length == 0)
                {
                    break;
                }

                result = shorter;
            }

            return result;
        }

        private static string RemoveTrailingSegments(string text)
        {
            var result = (text ?? string.Empty).Trim();
            while (true)
            {
                var at = result.LastIndexOf(" - ", StringComparison.Ordinal);
                if (at <= 0)
                {
                    break;
                }

                var shorter = result.Substring(0, at).Trim();
                if (shorter.Length == 0)
                {
                    break;
                }

                result = shorter;
            }

            return result;
        }

        /// <summary>The variants the lookup tries, best first: clean, lower case, no punctuation.</summary>
        public static IList<string> Variants(string raw)
        {
            var list = new List<string>(4);
            var clean = Clean(raw);
            if (clean.Length == 0)
            {
                return list;
            }

            Add(list, clean);
            Add(list, clean.ToLowerInvariant());

            var letters = new StringBuilder(clean.Length);
            for (var i = 0; i < clean.Length; i++)
            {
                var ch = clean[i];
                if (char.IsLetterOrDigit(ch))
                {
                    letters.Append(ch);
                }
                else if (letters.Length > 0 && letters[letters.Length - 1] != ' ')
                {
                    letters.Append(' ');
                }
            }

            Add(list, letters.ToString().Trim());
            return list;
        }

        private static void Add(IList<string> list, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            for (var i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.Ordinal))
                {
                    return;
                }
            }

            list.Add(value);
        }

        /// <summary>
        /// The artist without the site tag a player puts on it: "tameimpalaVEVO" becomes
        /// "tameimpala", "Tame Impala - Topic" becomes "Tame Impala".
        /// </summary>
        public static string CleanArtist(string raw)
        {
            return CleanArtistCore(raw, false);
        }

        private static string CleanArtistCore(string raw, bool exactSeparators)
        {
            var text = CleanCore(raw, exactSeparators);
            if (text.Length == 0)
            {
                return text;
            }

            return StripVevoSuffix(text).Trim(' ', '-');
        }

        /// <summary>Letters and digits only, lower case: "Tame Impala" and "tameimpalaVEVO" share "tameimpala".</summary>
        public static string Compact(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                if (char.IsLetterOrDigit(text[i]))
                {
                    sb.Append(char.ToLowerInvariant(text[i]));
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// 1.109.0: the clean artist/title pairs to search, best first. Besides the normal
        /// pair, a title that itself names "Artist - Song" under a channel name (for example
        /// "thesmallaxe5 - Badfinger - Baby blue") adds the embedded pair "Badfinger" /
        /// "Baby blue". The reported artist stays in the cache name and log.
        /// </summary>
        public static List<string[]> LookupPairs(string artist, string title)
        {
            var pairs = new List<string[]>(2);
            string cleanArtist;
            string cleanTitle;
            ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            cleanArtist = CleanArtist(cleanArtist);
            cleanTitle = Clean(cleanTitle);
            pairs.Add(new[] { cleanArtist, cleanTitle });

            var parts = SplitTitleParts(cleanTitle);
            if (parts.Count < 2)
            {
                return pairs;
            }

            var left = Clean(parts[0]);
            var rest = JoinTitle(Clean(parts[1]), parts.Count > 2
                ? string.Join(" - ", parts.GetRange(2, parts.Count - 2).ToArray())
                : string.Empty);
            if (left.Length == 0 || rest.Length == 0)
            {
                return pairs;
            }

            var a = Compact(cleanArtist);
            var l = Compact(left);
            var r = Compact(parts[1]);
            if (a.Length > 0 && l.Length > 0 && (a.Contains(l) || l.Contains(a)))
            {
                return pairs;
            }

            if (a.Length > 0 && r.Length > 0 && (a.Contains(r) || r.Contains(a)))
            {
                // "Song - Artist" already handled by ArtistAndTitle.
                return pairs;
            }

            // A channel name followed by "Artist - Song": the title parts are the real pair.
            AddPair(pairs, left, rest);
            return pairs;
        }

        private static void AddPair(List<string[]> pairs, string artist, string title)
        {
            if (string.IsNullOrEmpty(artist) || string.IsNullOrEmpty(title))
            {
                return;
            }

            for (var i = 0; i < pairs.Count; i++)
            {
                if (string.Equals(pairs[i][0], artist, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(pairs[i][1], title, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            pairs.Add(new[] { artist, title });
        }

        /// <summary>
        /// The artist and the song a media title names, best guess. A browser tab often gives
        /// the title as "Artist - Song" and the artist as "artistVEVO", and a lyric service
        /// finds nothing under either half. The two halves of the title are the better pair.
        /// </summary>
        public static void ArtistAndTitle(string artist, string title, out string outArtist, out string outTitle)
        {
            ArtistAndTitle(artist, title, string.Empty, out outArtist, out outTitle);
        }

        /// <summary>
        /// The same rule with the player or site name when it is known. YouTube titles put
        /// the artist first; Spotify and YouTube Music titles put the song first. The reported
        /// artist decides when it matches one side; otherwise the site decides.
        /// </summary>
        public static void ArtistAndTitle(string artist, string title, string site,
            out string outArtist, out string outTitle)
        {
            ArtistAndTitleCore(artist, title, site, false, out outArtist, out outTitle);
        }

        private static void ArtistAndTitleCore(string artist, string title, string site,
            bool exactSeparators, out string outArtist, out string outTitle)
        {
            outArtist = CleanArtistCore(artist, exactSeparators);
            outTitle = CleanCore(title, exactSeparators);

            var parts = SplitTitleParts(outTitle);
            if (parts.Count < 2)
            {
                return;
            }

            var left = parts[0];
            var right = parts[1];
            var rest = parts.Count > 2 ? string.Join(" - ", parts.GetRange(2, parts.Count - 2).ToArray()) : string.Empty;
            if (left.Length == 0 || right.Length == 0)
            {
                return;
            }

            var a = Compact(left);
            var r = Compact(right);
            var b = Compact(outArtist);
            if (a.Length == 0 || r.Length == 0)
            {
                return;
            }

            var leftMatch = NamePartMatches(b, a);
            var rightMatch = NamePartMatches(b, r);
            var order = SiteOrder(title, site);

            if (leftMatch && !rightMatch)
            {
                // "Artist - Song" with the artist the player reported.
                outArtist = left;
                outTitle = JoinTitle(right, rest);
                return;
            }

            if (rightMatch && !leftMatch)
            {
                // "Song - Artist" from Spotify or YouTube Music.
                outArtist = right;
                outTitle = JoinTitle(left, rest);
                return;
            }

            if (leftMatch && rightMatch)
            {
                outArtist = left;
                outTitle = JoinTitle(right, rest);
                return;
            }

            if (order > 0)
            {
                // A song-first site even when the player gives no artist.
                outArtist = right;
                outTitle = JoinTitle(left, rest);
                return;
            }

            if (b.Length == 0 || order < 0)
            {
                // No artist was reported, or a YouTube title: the first half is the artist.
                outArtist = left;
                outTitle = JoinTitle(right, rest);
            }
        }

        /// <summary>
        /// A part matches the reported artist when it is the same text, or when both are at
        /// least two letters and one contains the other. A one-letter title part such as the
        /// "I" of "I/O" must not match every artist that has that letter.
        /// </summary>
        private static bool NamePartMatches(string artistCompact, string partCompact)
        {
            if (artistCompact.Length == 0 || partCompact.Length == 0)
            {
                return false;
            }

            if (string.Equals(artistCompact, partCompact, StringComparison.Ordinal))
            {
                return true;
            }

            return artistCompact.Length >= 2 && partCompact.Length >= 2 &&
                   (artistCompact.Contains(partCompact) || partCompact.Contains(artistCompact));
        }

        private static List<string> SplitTitleParts(string text)
        {
            var parts = new List<string>(4);
            if (string.IsNullOrEmpty(text))
            {
                return parts;
            }

            var start = 0;
            while (start <= text.Length)
            {
                var at = text.IndexOf(" - ", start, StringComparison.Ordinal);
                if (at < 0)
                {
                    var tail = text.Substring(start).Trim();
                    if (tail.Length > 0)
                    {
                        parts.Add(tail);
                    }

                    break;
                }

                var part = text.Substring(start, at - start).Trim();
                if (part.Length > 0)
                {
                    parts.Add(part);
                }

                start = at + 3;
            }

            return parts;
        }

        private static string JoinTitle(string first, string rest)
        {
            if (string.IsNullOrEmpty(rest))
            {
                return first;
            }

            return first.Length > 0 ? first + " " + rest : rest;
        }

        private static int SiteOrder(string title, string site)
        {
            var text = ((title ?? string.Empty) + " " + (site ?? string.Empty)).ToLowerInvariant();
            if (text.Contains("youtube music") || text.Contains("music.youtube") ||
                text.Contains("spotify") || text.Contains("deezer") || text.Contains("tidal") ||
                text.Contains("apple music") || text.Contains("amazon music"))
            {
                return 1;
            }

            if (text.Contains("youtube") || text.Contains("soundcloud") || text.Contains("bandcamp"))
            {
                return -1;
            }

            return 0;
        }

        /// <summary>A stable key for one song, used for the cache and the lookup map.</summary>
        public static string Key(string artist, string title)
        {
            string cleanArtist;
            string cleanTitle;
            ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            var a = Normalize(Clean(cleanArtist));
            var t = Normalize(Clean(cleanTitle));
            return (a + "|" + t).Trim();
        }

        /// <summary>Normalize a stored Songs.txt or LyricOffsets.txt key to the lookup key form.
        /// Mixed case, odd spacing and an optional length bucket keep the same song key.</summary>
        public static string StoredKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return string.Empty;
            }

            var parts = key.Trim().Split('|');
            if (parts.Length == 1)
            {
                return Normalize(parts[0]);
            }

            if (parts.Length == 2)
            {
                var pair = Normalize(parts[0]) + "|" + Normalize(parts[1]);
                return pair.Trim('|').Length == 0 ? string.Empty : pair;
            }

            if (parts.Length == 3)
            {
                double bucket;
                if (double.TryParse(parts[2].Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out bucket) &&
                    !double.IsNaN(bucket) && !double.IsInfinity(bucket) &&
                    bucket >= OffsetKey.LengthBucketSeconds &&
                    Math.Abs(bucket % OffsetKey.LengthBucketSeconds) < 1e-9)
                {
                    var song = Normalize(parts[0]) + "|" + Normalize(parts[1]);
                    if (song.Trim('|').Length == 0)
                    {
                        return string.Empty;
                    }

                    return song + "|" +
                           bucket.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
                }
            }

            return string.Empty;
        }

        /// <summary>Lower case, letters and digits only, single spaces.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            var space = true;
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (char.IsLetterOrDigit(ch))
                {
                    sb.Append(char.ToLowerInvariant(ch));
                    space = false;
                }
                else if (!space)
                {
                    sb.Append(' ');
                    space = true;
                }
            }

            return sb.ToString().Trim();
        }

        private static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        /// <summary>True when Windows treats this file stem as a reserved device name.</summary>
        public static bool IsReservedDeviceName(string stem)
        {
            var name = (stem ?? string.Empty).Trim(' ', '.');
            var dot = name.IndexOf('.');
            if (dot >= 0)
            {
                name = name.Substring(0, dot).Trim(' ', '.');
            }

            return name.Length > 0 && ReservedNames.Contains(name);
        }

        /// <summary>A short stable hash for a file name fallback or a collision-free suffix.</summary>
        public static string ShortHash(string text)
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

        /// <summary>
        /// A safe file stem for an existing lyric file name. It keeps valid names unchanged,
        /// replaces Windows-forbidden characters, trims trailing dots and spaces, and prefixes
        /// reserved device names. The caller adds a hash when this changes the name.
        /// </summary>
        public static string SafeFileStem(string rawStem, out bool changed)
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

            if (IsReservedDeviceName(stem))
            {
                stem = "_" + stem;
                changed = true;
            }

            return stem;
        }

        /// <summary>A file name that is safe on Windows, without odd characters.</summary>
        public static string FileName(string artist, string title)
        {
            var text = (Clean(artist) + " - " + Clean(title)).Trim(' ', '-');
            if (text.Length == 0)
            {
                text = "song";
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length && sb.Length < 80; i++)
            {
                var ch = text[i];
                if (char.IsSurrogate(ch))
                {
                    // 1.113.0: a lone surrogate from a bad title cannot go into a file name.
                    continue;
                }

                if (ch == '\\' || ch == '/' || ch == ':' || ch == '*' || ch == '?' || ch == '"' ||
                    ch == '<' || ch == '>' || ch == '|' || ch < 32)
                {
                    sb.Append('_');
                    continue;
                }

                sb.Append(ch);
            }

            var stem = sb.ToString().Trim(' ', '.');
            if (stem.Length == 0)
            {
                stem = "song";
            }

            if (IsReservedDeviceName(stem))
            {
                stem = "_" + stem;
            }

            return stem;
        }

        /// <summary>
        /// The cache file stem for one song: the readable "Artist - Song" name, plus a short
        /// hash when the readable name would be ambiguous (reserved name, missing side, lost
        /// punctuation, dot trim or truncation). Two songs whose titles clean to the same key
        /// therefore do not share one cache file or one .emph file.
        /// </summary>
        public static string CacheFileName(string artist, string title)
        {
            string cleanArtist;
            string cleanTitle;
            ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            var stem = FileName(cleanArtist, Clean(cleanTitle));

            string exactArtist;
            string exactTitle;
            ArtistAndTitleCore(artist, title, string.Empty, true, out exactArtist, out exactTitle);
            var faithful = (exactArtist + " - " + exactTitle).Trim(' ', '-');
            var lossy = string.IsNullOrEmpty(exactArtist) || string.IsNullOrEmpty(exactTitle) ||
                        !string.Equals(stem, faithful, StringComparison.Ordinal);
            if (!lossy)
            {
                return stem;
            }

            var hash = ShortHash(exactArtist + "\n" + exactTitle);
            var maxBase = 80 - 1 - hash.Length;
            if (stem.Length > maxBase)
            {
                stem = stem.Substring(0, maxBase).TrimEnd(' ', '.');
            }

            if (stem.Length == 0)
            {
                stem = "song";
            }

            return stem + "_" + hash;
        }
    }
}
