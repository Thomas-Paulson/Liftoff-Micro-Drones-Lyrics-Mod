using System;
using System.Collections.Generic;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>How a lyric line is cut into cues: a few words, a short string.</summary>
    public struct CueRules
    {
        /// <summary>Most words in one cue. Three is the reference's number.</summary>
        public int MaxWords;

        /// <summary>Most characters in one cue, spaces counted.</summary>
        public int MaxChars;

        /// <summary>1.146.0: true to keep groups of MaxWords even when a line has exact
        /// per-word times. Tricks mode uses this so its words go up in threes and still
        /// light each word at its own time.</summary>
        public bool GroupWordTimedLines;

        /// <summary>True when an emphasised word gets its own cue so its colour and size stay on
        /// that word alone. False keeps the old grouping when emphasis is switched off.</summary>
        public bool Emphasis;

        public static CueRules Defaults()
        {
            var rules = new CueRules();
            rules.MaxWords = 3;
            rules.MaxChars = 15;
            rules.Emphasis = true;
            return rules;
        }

        /// <summary>1.123.0: cue rules from the player settings, kept in the configured range.</summary>
        public static CueRules For(int maxWords, int maxChars)
        {
            var rules = new CueRules();
            rules.MaxWords = Math.Max(1, Math.Min(6, maxWords));
            rules.MaxChars = Math.Max(6, Math.Min(40, maxChars));
            rules.Emphasis = true;
            return rules;
        }

        /// <summary>1.146.0: Tricks mode groups words in threes for the air, or one at line
        /// end. The character cap does not cut a three-word group into two words; the air
        /// panel shrinks the letters to fit the whole group instead.</summary>
        public static CueRules Tricks()
        {
            var rules = Defaults();
            rules.MaxChars = int.MaxValue;
            rules.GroupWordTimedLines = true;
            return rules;
        }
    }

    /// <summary>
    /// When each cue of a lyric line lands. A cue never crosses a line. A line with no word
    /// times spreads its words by syllable weight, so a cue lands near the moment its words
    /// are sung; a line with word times uses them exactly.
    /// </summary>
    public sealed class CueSheet
    {
        /// <summary>Cumulative word count after each cue, in the page's own numbering.</summary>
        public readonly List<int> Bounds = new List<int>();

        /// <summary>Song time when each cue may land.</summary>
        public readonly List<double> Times = new List<double>();

        /// <summary>Words covered by the whole sheet.</summary>
        public int WordCount;

        private static readonly string[] NoShortenedWords = new string[0];
        private List<string> _shortenedWords;

        /// <summary>Single words that stay whole because they are longer than the character limit.</summary>
        public IList<string> ShortenedWords
        {
            get { return _shortenedWords != null ? (IList<string>)_shortenedWords : NoShortenedWords; }
        }

        public int Count
        {
            get { return Bounds.Count; }
        }

        public bool IsEmpty
        {
            get { return Bounds.Count == 0; }
        }

        /// <summary>
        /// Cut <paramref name="count"/> words from <paramref name="start"/> into cues, and
        /// time each one. Words of different lines never share a cue.
        /// </summary>
        public static CueSheet Build(IList<WordToken> words, int start, int count, LyricTrack track,
            CueRules rules)
        {
            var sheet = new CueSheet();
            if (words == null || start < 0 || count <= 0 || start >= words.Count)
            {
                return sheet;
            }

            var last = Math.Min(words.Count, start + count);
            var maxWords = Math.Max(1, rules.MaxWords);
            var maxChars = Math.Max(1, rules.MaxChars);
            var i = start;
            while (i < last)
            {
                var line = words[i].Line;
                var cueStart = i;
                var chars = 0;
                // 1.142.0: a line with exact per-word start times is placed one word per cue,
                // so every word appears at its own time and word timing wins over cue grouping.
                // 1.146.0: Tricks mode keeps its groups of 3 and still highlights each word
                // at its own exact time, so GroupWordTimedLines skips the one-word split.
                var lineWords = !rules.GroupWordTimedLines && HasExactWordTimes(track, line) ? 1 : maxWords;
                // An emphasised word is placed alone so its colour and taller letters never
                // spill onto its neighbours. Switched-off emphasis keeps the old grouping.
                var startMark = rules.Emphasis
                    ? Emphasis.For(track).At(line, words[i].WordInLine)
                    : default(EmphasisMark);
                if (startMark.IsEmphasised)
                {
                    lineWords = 1;
                }

                // 1.125.0: the character cap always applies. A cue keeps at least one word,
                // so a long single word is never dropped or left empty.
                while (i < last && words[i].Line == line && i - cueStart < lineWords)
                {
                    if (i > cueStart && rules.Emphasis &&
                        Emphasis.For(track).At(line, words[i].WordInLine).IsEmphasised)
                    {
                        break;
                    }

                    var text = words[i].Text ?? string.Empty;
                    var added = text.Length + (i > cueStart ? 1 : 0);
                    if (i > cueStart && chars + added > maxChars)
                    {
                        break;
                    }

                    if (i == cueStart && text.Length > maxChars)
                    {
                        if (sheet._shortenedWords == null)
                        {
                            sheet._shortenedWords = new List<string>(1);
                        }

                        sheet._shortenedWords.Add(text);
                    }

                    chars += added;
                    i++;
                }

                sheet.Bounds.Add(i - start);
                sheet.Times.Add(TimeFor(words, cueStart, track));
                sheet.WordCount = i - start;
            }

            return sheet;
        }

        /// <summary>Song time when this word is sung. The line's time is shared by characters.</summary>
        public static double WordTime(IList<WordToken> words, int index, LyricTrack track)
        {
            return TimeFor(words, index, track);
        }

        /// <summary>True when the line has exact per-word start times from the lyric file or source.</summary>
        public static bool HasExactWordTimes(LyricTrack track, int line)
        {
            if (track == null || line < 0 || line >= track.Count)
            {
                return false;
            }

            var timed = track.Lines[line];
            return timed != null && timed.WordTimes != null && timed.WordTimes.Length > 0 &&
                   !CueTiming.IsFlatWordTiming(timed);
        }

        /// <summary>Share of the line before this word, applied to the line's cue span.</summary>
        private static double TimeFor(IList<WordToken> words, int index, LyricTrack track)
        {
            if (track == null || index < 0 || index >= words.Count)
            {
                return 0.0;
            }

            var line = words[index].Line;
            if (line < 0 || line >= track.Count)
            {
                return 0.0;
            }

            return CueTiming.WordTime(track.Lines[line], words[index].WordInLine);
        }

        /// <summary>How many words of the sheet may show at this song time.</summary>
        public int RevealedAt(double songTime)
        {
            var revealed = 0;
            for (var i = 0; i < Bounds.Count; i++)
            {
                if (Times[i] > songTime)
                {
                    break;
                }

                revealed = Bounds[i];
            }

            return revealed;
        }

        /// <summary>How many cues may show at this song time.</summary>
        public int CuesAt(double songTime)
        {
            var cues = 0;
            for (var i = 0; i < Times.Count; i++)
            {
                if (Times[i] > songTime)
                {
                    break;
                }

                cues++;
            }

            return cues;
        }
    }

    /// <summary>
    /// Lyrical's own cue pace and span (lyrics.lua `pace_of`, `M.cues`). The words of a
    /// line are spread over a span that follows the song's measured pace, not the gap to
    /// the next line: a long instrumental gap does not stretch the words over it.
    /// </summary>
    public static class CueTiming
    {
        /// <summary>Default seconds per letter when there are too few short gaps to measure.</summary>
        public const double DefaultPace = 0.085;

        /// <summary>How much room one word takes: its letters plus the space the cutter leaves.</summary>
        public static double Weight(string text)
        {
            return Cells(text) + 1.5;
        }

        /// <summary>
        /// 1.156.22: spoken weight of one word. A Latin word counts vowel groups (a, e, i,
        /// o, u); a wide character counts as its own syllable; a word with no vowel still
        /// counts one syllable. Two words with the same syllable count get the same time.
        /// </summary>
        public static int Syllables(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            var syllables = 0;
            var inRun = false;
            var any = false;
            for (var i = 0; i < text.Length; i++)
            {
                var cp = (int)text[i];
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    cp = char.ConvertToUtf32(text[i], text[i + 1]);
                    i++;
                }

                var letter = cp < 128
                    ? (cp >= 'a' && cp <= 'z') || (cp >= 'A' && cp <= 'Z') || (cp >= '0' && cp <= '9')
                    : char.IsLetterOrDigit((char)cp);
                if (!letter && cp != '\'')
                {
                    inRun = false;
                    continue;
                }

                any = true;
                if (Wide(cp))
                {
                    syllables++;
                    inRun = false;
                    continue;
                }

                var vowel = IsVowel(cp) || (cp >= '0' && cp <= '9');
                if (vowel && !inRun)
                {
                    syllables++;
                    inRun = true;
                }
                else if (!vowel)
                {
                    inRun = false;
                }
            }

            return any && syllables < 1 ? 1 : syllables;
        }

        private static bool IsVowel(int cp)
        {
            if (cp >= 'A' && cp <= 'Z')
            {
                cp += 'a' - 'A';
            }

            return cp == 'a' || cp == 'e' || cp == 'i' || cp == 'o' || cp == 'u';
        }

        /// <summary>Syllable share weight for spreading words inside one line or word group.</summary>
        public static double SyllableWeight(string text)
        {
            return Syllables(text);
        }

        /// <summary>Letters a text takes, with a wide character counted as two.</summary>
        public static int Cells(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            var count = 0;
            for (var i = 0; i < text.Length; i++)
            {
                var cp = (int)text[i];
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    cp = char.ConvertToUtf32(text[i], text[i + 1]);
                    i++;
                }

                count += Wide(cp) ? 2 : 1;
            }

            return count;
        }

        private static bool Wide(int cp)
        {
            return (cp >= 0x1100 && cp <= 0x115F) || (cp >= 0x2E80 && cp <= 0xA4CF) ||
                   (cp >= 0xAC00 && cp <= 0xD7A3) || (cp >= 0xF900 && cp <= 0xFAFF) ||
                   (cp >= 0xFE30 && cp <= 0xFE4F) || (cp >= 0xFF00 && cp <= 0xFF60) ||
                   (cp >= 0xFFE0 && cp <= 0xFFE6);
        }

        /// <summary>The song's pace: the median of the lines followed within six seconds.</summary>
        public static double Pace(IList<TimedLine> lines)
        {
            var paces = new List<double>();
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (i + 1 >= lines.Count)
                {
                    break;
                }

                var gap = lines[i + 1].Start - line.Start;
                var total = 0.0;
                for (var w = 0; w < line.Words.Length; w++)
                {
                    total += Weight(line.Words[w]);
                }

                if (gap >= 1.0 && gap <= 6.0 && total >= 4.0)
                {
                    paces.Add(gap * 0.9 / total);
                }
            }

            if (paces.Count < 5)
            {
                return DefaultPace;
            }

            paces.Sort();
            return Math.Min(0.25, Math.Max(0.06, paces[paces.Count / 2]));
        }

        /// <summary>
        /// 1.148.0: enhanced LRC can put one tag before two or more words, for example
        /// &lt;00:20.11&gt;you were. The words after the first one have no tag of their
        /// own. Fill each such gap from its leading tag, spread by word weight, and stop
        /// before the next real tag or the line end. Lines without word tags are untouched.
        /// </summary>
        public static void EstimateMissingWordTimes(IList<TimedLine> lines)
        {
            if (lines == null)
            {
                return;
            }

            var pace = Pace(lines);
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line == null || line.WordTimes == null || line.WordTimes.Length == 0)
                {
                    continue;
                }

                var lineEnd = line.End;
                if (i + 1 < lines.Count && lines[i + 1].Start > line.Start)
                {
                    lineEnd = Math.Min(lineEnd, lines[i + 1].Start);
                }

                FillMissingWordTimes(line, pace, lineEnd);
            }
        }

        private static void FillMissingWordTimes(TimedLine line, double pace, double lineEnd)
        {
            var times = line.WordTimes;
            var words = line.Words;
            if (times == null || times.Length == 0 || words == null)
            {
                return;
            }

            var count = Math.Min(times.Length, words.Length);
            var anyMissing = false;
            for (var i = 0; i < count; i++)
            {
                if (!IsExactTime(times[i]))
                {
                    anyMissing = true;
                    break;
                }
            }

            if (!anyMissing)
            {
                return;
            }

            var exact = new bool[times.Length];
            for (var i = 0; i < times.Length; i++)
            {
                exact[i] = IsExactTime(times[i]);
            }

            line.WordTimesExact = exact;
            var index = 0;
            while (index < count)
            {
                if (IsExactTime(times[index]))
                {
                    var groupStart = index;
                    var start = times[groupStart];
                    var end = groupStart + 1;
                    while (end < count && !IsExactTime(times[end]))
                    {
                        end++;
                    }

                    if (end > groupStart + 1)
                    {
                        var bound = end < count ? times[end] : lineEnd;
                        FillWordGroup(words, times, exact, count, groupStart, end, start, bound, pace);
                    }

                    index = end;
                }
                else
                {
                    var groupStart = index;
                    var end = groupStart;
                    while (end < count && !IsExactTime(times[end]))
                    {
                        end++;
                    }

                    var bound = end < count ? times[end] : lineEnd;
                    FillWordGroup(words, times, exact, count, groupStart, end, line.Start, bound, pace);
                    index = end;
                }
            }
        }

        private static void FillWordGroup(string[] words, double[] times, int count,
            int groupStart, int groupEnd, double start, double bound, double pace)
        {
            FillWordGroup(words, times, null, count, groupStart, groupEnd, start, bound, pace);
        }

        private static void FillWordGroup(string[] words, double[] times, bool[] exact, int count,
            int groupStart, int groupEnd, double start, double bound, double pace)
        {
            if (groupEnd <= groupStart || !IsExactTime(start))
            {
                return;
            }

            var total = 0.0;
            var sound = 0.0;
            for (var i = groupStart; i < groupEnd && i < count; i++)
            {
                total += Weight(words[i]);
                sound += SyllableWeight(words[i]);
            }

            if (total <= 0.0 || sound <= 0.0)
            {
                return;
            }

            var available = bound > start ? bound - start : 0.0;
            var duration = total * pace;
            if (duration > available)
            {
                duration = available;
            }

            if (duration < 0.0 || double.IsNaN(duration) || double.IsInfinity(duration))
            {
                duration = 0.0;
            }

            var before = 0.0;
            for (var i = groupStart; i < groupEnd && i < count; i++)
            {
                if (!IsExactTime(times[i]))
                {
                    times[i] = start + duration * (before / sound);
                    if (exact != null && i < exact.Length)
                    {
                        exact[i] = false;
                    }
                }

                before += SyllableWeight(words[i]);
            }
        }

        private static bool IsExactTime(double value)
        {
            return value >= 0.0 && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>Set each line's cue span and cue end from the measured pace.</summary>
        public static void FillSpans(IList<TimedLine> lines)
        {
            if (lines == null)
            {
                return;
            }

            var pace = Pace(lines);
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                var gap = i + 1 < lines.Count ? lines[i + 1].Start - line.Start : 4.0;
                var total = 0.0;
                for (var w = 0; w < line.Words.Length; w++)
                {
                    total += Weight(line.Words[w]);
                }

                // A short gap must not stretch the cue span past the next line start,
                // or a line-timed line's last group would be due after that line is gone.
                var cap = gap > 0.0 ? gap * 0.92 : 0.3;
                line.CueSpan = total <= 0.0
                    ? 0.0
                    : Math.Min(cap, Math.Max(0.3, total * pace + 0.3));

                // 1.109.0: exact word times own the span when the line has them.
                if (line.WordTimes != null)
                {
                    var last = -1.0;
                    for (var w = 0; w < line.WordTimes.Length; w++)
                    {
                        if (line.WordTimes[w] > last)
                        {
                            last = line.WordTimes[w];
                        }
                    }

                    if (last >= line.Start)
                    {
                        var need = last - line.Start + 0.3;
                        if (need > line.CueSpan)
                        {
                            var available = i + 1 < lines.Count
                                ? lines[i + 1].Start - line.Start
                                : Math.Max(0.3, line.End - line.Start);
                            if (available > 0.0 && need > available)
                            {
                                need = available;
                            }

                            line.CueSpan = Math.Max(line.CueSpan, need);
                        }
                    }
                }

                line.CueEnd = line.Start + line.CueSpan;
            }
        }

        /// <summary>Song time when one word is sung, by the same weights as the cue span.</summary>
        public static double WordTime(TimedLine line, int wordInLine)
        {
            if (line == null || line.Words.Length == 0)
            {
                return 0.0;
            }

            // 1.109.0: an exact per-word time wins. A word without one keeps the old
            // character-share timing, so songs without word timing work as before.
            // If every word carries the same time, that is line timing in word-timed
            // form: spread the words over the line instead of lighting the whole line at once.
            if (line.WordTimes != null && wordInLine >= 0 && wordInLine < line.WordTimes.Length &&
                !IsFlatWordTiming(line))
            {
                var exact = line.WordTimes[wordInLine];
                if (IsExactTime(exact))
                {
                    return exact;
                }

                return EstimateWordTime(line, wordInLine);
            }

            var total = 0.0;
            for (var w = 0; w < line.Words.Length; w++)
            {
                total += SyllableWeight(line.Words[w]);
            }

            var before = 0.0;
            for (var w = 0; w < wordInLine && w < line.Words.Length; w++)
            {
                before += SyllableWeight(line.Words[w]);
            }

            var span = line.CueSpan > 0.0 ? line.CueSpan : line.Duration;
            var share = total <= 0.0 ? 0.0 : Math.Min(1.0, before / total);
            return line.Start + Math.Max(0.0, span) * share;
        }

        /// <summary>True when a multi-word line has exact times but all of them are equal.</summary>
        public static bool IsFlatWordTiming(TimedLine line)
        {
            if (line == null || line.WordTimes == null || line.WordTimes.Length <= 1)
            {
                return false;
            }

            var first = line.WordTimes[0];
            if (!IsExactTime(first))
            {
                return false;
            }

            for (var i = 1; i < line.WordTimes.Length; i++)
            {
                if (!IsExactTime(line.WordTimes[i]) || Math.Abs(line.WordTimes[i] - first) > 1e-9)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// 1.148.0: fallback for a word-timed line that was not filled by Finish. Keep
        /// the estimate between its leading tag and the next real tag or the line end.
        /// </summary>
        private static double EstimateWordTime(TimedLine line, int wordInLine)
        {
            var times = line.WordTimes;
            var words = line.Words;
            if (times == null || words == null)
            {
                return line.Start;
            }

            var count = Math.Min(times.Length, words.Length);
            if (wordInLine < 0 || wordInLine >= count)
            {
                return line.Start;
            }

            var anchor = wordInLine - 1;
            while (anchor >= 0 && !IsExactTime(times[anchor]))
            {
                anchor--;
            }

            var groupStart = anchor >= 0 ? anchor : 0;
            var start = anchor >= 0 ? times[anchor] : line.Start;
            var next = wordInLine + 1;
            while (next < count && !IsExactTime(times[next]))
            {
                next++;
            }

            var groupEnd = next < count ? next : count;
            var bound = next < count ? times[next] : line.End;
            var total = 0.0;
            var all = 0.0;
            var sound = 0.0;
            for (var i = 0; i < count; i++)
            {
                var weight = Weight(words[i]);
                all += weight;
                if (i >= groupStart && i < groupEnd)
                {
                    total += weight;
                    sound += SyllableWeight(words[i]);
                }
            }

            if (total <= 0.0 || all <= 0.0 || sound <= 0.0)
            {
                return start;
            }

            var pace = line.CueSpan > 0.0 ? line.CueSpan / all : DefaultPace;
            var available = bound > start ? bound - start : 0.0;
            var duration = total * pace;
            if (duration > available)
            {
                duration = available;
            }

            if (duration < 0.0 || double.IsNaN(duration) || double.IsInfinity(duration))
            {
                duration = 0.0;
            }

            var before = 0.0;
            for (var i = groupStart; i < wordInLine && i < count; i++)
            {
                before += SyllableWeight(words[i]);
            }

            return start + duration * (before / sound);
        }
    }

    /// <summary>
    /// The words of one surface plus the cue times, so a phrase can be shown as it builds:
    /// whole rows first, then the words of the cue that just landed.
    /// </summary>
    public sealed class PhrasePlan
    {
        public string[] Words = WordSplitter.Empty;
        public int[] RowWords = new int[0];
        public CueSheet Cues = new CueSheet();

        /// <summary>Song time of each word in the phrase, so each word lights as it is sung.</summary>
        public double[] WordTimes = new double[0];

        /// <summary>Emphasis mark for each word in this phrase, or a default mark.</summary>
        public EmphasisMark[] Marks = new EmphasisMark[0];

        public int TotalWords;
        public int FirstWord;

        /// <summary>Index of the first word within its own lyric line, independent of the queue window.</summary>
        public int FirstWordInLine;
        public int FirstLine = -1;
        public int LastLine = -1;

        // 1.95.0: the hot path asks for the same phrase text again and again. Keep the last
        // built prefix and the full text so no StringBuilder or string is built per scan.
        private string _cachedFullText;
        private int _cachedTextWords = -1;
        private string _cachedText;
        private int _cachedChars = -1;
        private string _cachedCharsText;

        // 1.161.5: character start of each word, built once with the phrase. The frame
        // reveal and bright-word lookups read it instead of walking the word list each frame.
        private int[] _wordStarts = new int[0];

        /// <summary>Song time when the last line of this phrase ends.</summary>
        public double EndTime;

        public bool IsEmpty
        {
            get { return TotalWords <= 0 || Cues.IsEmpty; }
        }

        /// <summary>
        /// Characters of the first <paramref name="words"/> words, including the spaces after
        /// them. A bright layer built from this prefix keeps every letter where the base has it.
        /// </summary>
        public static int VisibleCharsForWords(string text, int words)
        {
            if (string.IsNullOrEmpty(text) || words <= 0)
            {
                return 0;
            }

            var seen = 0;
            var inWord = false;
            for (var i = 0; i < text.Length; i++)
            {
                var separator = char.IsWhiteSpace(text[i]);
                if (!separator && !inWord)
                {
                    seen++;
                    inWord = true;
                    if (seen > words)
                    {
                        return i;
                    }
                }
                else if (separator)
                {
                    inWord = false;
                }
            }

            return text.Length;
        }

        /// <summary>Build the phrase of one page taken from the word window.</summary>
        public static PhrasePlan Build(IList<WordToken> tokens, TextPage page, LyricTrack track, CueRules rules)
        {
            var plan = new PhrasePlan();
            if (tokens == null || page == null || page.WordCount <= 0 || page.FirstWord < 0 ||
                page.FirstWord + page.WordCount > tokens.Count)
            {
                return plan;
            }

            var words = new string[page.WordCount];
            for (var i = 0; i < words.Length; i++)
            {
                words[i] = tokens[page.FirstWord + i].Text;
            }

            var rows = new int[page.Rows.Count];
            for (var r = 0; r < rows.Length; r++)
            {
                rows[r] = r < page.RowWords.Count ? page.RowWords[r] : 0;
            }

            plan.Words = words;
            plan.RowWords = rows;
            plan.TotalWords = words.Length;
            plan.FirstWord = page.FirstWord;
            plan.FirstWordInLine = tokens[page.FirstWord].WordInLine;
            plan.Cues = CueSheet.Build(tokens, page.FirstWord, page.WordCount, track, rules);
            plan.WordTimes = new double[words.Length];
            plan.Marks = new EmphasisMark[words.Length];
            plan._wordStarts = new int[words.Length];
            var emphasis = Emphasis.For(track);
            var charStart = 0;
            for (var i = 0; i < words.Length; i++)
            {
                var token = tokens[page.FirstWord + i];
                plan.WordTimes[i] = CueSheet.WordTime(tokens, page.FirstWord + i, track);
                plan.Marks[i] = emphasis.At(token.Line, token.WordInLine);
                plan._wordStarts[i] = charStart;
                charStart += (words[i] == null ? 0 : words[i].Length) + 1;
            }
            plan.FirstLine = page.FirstLine;
            plan.LastLine = page.LastLine;
            if (track != null && page.LastLine >= 0 && page.LastLine < track.Count)
            {
                var last = track.Lines[page.LastLine];
                plan.EndTime = last.CueEnd > last.Start ? last.CueEnd : last.End;
            }

            return plan;
        }

        public int RevealedAt(double songTime)
        {
            return Cues.RevealedAt(songTime);
        }

        /// <summary>
        /// How lit each word is at this song time: 0 for a word not reached yet, 1 once its
        /// attack is over. This is the reference mod's word-by-word highlight.
        /// </summary>
        public float[] LitAt(double songTime)
        {
            var lit = new float[TotalWords];
            FillLit(songTime, lit);
            return lit;
        }

        /// <summary>Fill a reused array, so the per-frame highlight makes no garbage.</summary>
        public void FillLit(double songTime, float[] into)
        {
            if (into == null)
            {
                return;
            }

            var count = Math.Min(into.Length, TotalWords);
            for (var i = 0; i < count; i++)
            {
                into[i] = i < WordTimes.Length ? WordHighlight.Weight(songTime - WordTimes[i]) : 0f;
            }

            for (var i = count; i < into.Length; i++)
            {
                into[i] = 0f;
            }
        }

        /// <summary>Words whose start time has passed. Times rise, so this is a prefix.</summary>
        public int LitWordCount(double songTime)
        {
            var count = 0;
            while (count < WordTimes.Length && WordTimes[count] <= songTime)
            {
                count++;
            }

            return count;
        }

        /// <summary>Words whose 0.08 s rise is over. These are the words on the bright layer.</summary>
        public int FullyLitWordCount(double songTime)
        {
            var count = 0;
            while (count < WordTimes.Length &&
                   WordTimes[count] + WordHighlight.AttackSeconds <= songTime)
            {
                count++;
            }

            return count;
        }

        /// <summary>
        /// Characters of the whole phrase that the write has reached. The piece is written
        /// left to right over the quality preset's write time, then every word stands dim.
        /// </summary>
        public int WriteCharsAt(double songTime, double writeSeconds)
        {
            var total = CharsBefore(TotalWords);
            if (total <= 0)
            {
                return 0;
            }

            var start = Cues.Count > 0 ? Cues.Times[0] : 0.0;
            if (songTime <= start || writeSeconds <= 0.0)
            {
                return songTime <= start ? 0 : total;
            }

            var t = (songTime - start) / writeSeconds;
            if (t >= 1.0 - 1e-9)
            {
                return total;
            }

            var chars = (int)Math.Floor(total * t);
            return chars < 0 ? 0 : (chars > total ? total : chars);
        }

        /// <summary>
        /// The visible text with one alpha tag per word, so the painted style shows the same
        /// lit and dim split as the signs. Layout is unchanged: TMP tags take no space.
        /// </summary>
        public static string Markup(string text, float[] weights, double dim)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(text.Length + 48);
            var word = 0;
            var i = 0;
            while (i < text.Length)
            {
                var c = text[i];
                if (c == '\n')
                {
                    builder.Append('\n');
                    i++;
                    continue;
                }

                if (c == ' ')
                {
                    builder.Append(' ');
                    i++;
                    continue;
                }

                var start = i;
                while (i < text.Length && text[i] != ' ' && text[i] != '\n')
                {
                    i++;
                }

                var weight = weights != null && word < weights.Length ? weights[word] : 1f;
                var alpha = (int)Math.Round(WordHighlight.PaintedAlpha(weight, dim) * 255.0);
                if (alpha < 0)
                {
                    alpha = 0;
                }
                else if (alpha > 255)
                {
                    alpha = 255;
                }

                builder.Append("<alpha=#");
                builder.Append(alpha.ToString("X2"));
                builder.Append('>');
                builder.Append(text, start, i - start);
                word++;
            }

            builder.Append("<alpha=#FF>");
            return builder.ToString();
        }

        /// <summary>Characters in the first <paramref name="words"/> words, with their spaces.</summary>
        private int CharsBefore(int words)
        {
            var count = Math.Max(0, Math.Min(words, TotalWords));
            if (count <= 0)
            {
                return 0;
            }

            if (_wordStarts != null && _wordStarts.Length >= count &&
                _wordStarts.Length == TotalWords)
            {
                return _wordStarts[count - 1] +
                       (Words[count - 1] == null ? 0 : Words[count - 1].Length);
            }

            var chars = count - 1;
            for (var i = 0; i < count; i++)
            {
                chars += Words[i] == null ? 0 : Words[i].Length;
            }

            return chars;
        }

        /// <summary>
        /// How many characters of the phrase are written at this song time. A cue is written
        /// over <paramref name="writeSeconds"/>, left to right, so the words come on like paint
        /// rather than all at once: that is the reference mod's default appearance.
        /// </summary>
        public int ShownAt(double songTime, double writeSeconds)
        {
            if (Cues.Count == 0)
            {
                return 0;
            }

            var before = 0;
            for (var i = 0; i < Cues.Count; i++)
            {
                var bound = CharsBefore(Cues.Bounds[i]);
                var cueChars = Math.Max(0, bound - before);
                if (Cues.Times[i] > songTime)
                {
                    return before;
                }

                var span = writeSeconds > 0.0 ? writeSeconds : 0.0;
                var fraction = span <= 0.0 ? 1.0 : (songTime - Cues.Times[i]) / span;
                if (fraction >= 1.0)
                {
                    before = bound;
                    continue;
                }

                var part = fraction <= 0.0 ? 0 : (int)Math.Floor(cueChars * fraction + 1e-9);
                if (part < 0)
                {
                    part = 0;
                }

                return before + Math.Min(part, cueChars);
            }

            return before;
        }

        /// <summary>
        /// Characters of the phrase written at this song time, one letter every
        /// <paramref name="letterSeconds"/>. A cue starts with its first letter at its own
        /// time; this is the reference's write-on, kept to the user's 0.12 s step.
        /// </summary>
        public int ShownCharsAt(double songTime, double letterSeconds)
        {
            if (Cues.Count == 0)
            {
                return 0;
            }

            var before = 0;
            for (var i = 0; i < Cues.Count; i++)
            {
                var bound = CharsBefore(Cues.Bounds[i]);
                var cueChars = Math.Max(0, bound - before);
                if (Cues.Times[i] > songTime)
                {
                    return before;
                }

                if (cueChars <= 0)
                {
                    before = bound;
                    continue;
                }

                if (letterSeconds <= 0.0)
                {
                    before = bound;
                    continue;
                }

                // `before` ends at the previous cue's last character. The next character
                // is the separator, so the new cue's first letter starts one place later.
                var start = before + (i == 0 ? 0 : 1);
                var elapsed = songTime - Cues.Times[i];
                var count = elapsed <= 0.0
                    ? 1
                    : 1 + (int)Math.Floor(elapsed / letterSeconds + 1e-9);
                if (count >= cueChars)
                {
                    before = bound;
                    continue;
                }

                return start + Math.Max(0, count);
            }

            return before;
        }

        /// <summary>
        /// Characters of the bright layer that are lit at this song time. The count moves one
        /// letter at a time inside the word being sung, not one whole word at a time.
        /// </summary>
        public int BrightCharsAt(double songTime, double letterSeconds)
        {
            var chars = 0;
            var cachedStarts = _wordStarts != null && _wordStarts.Length == TotalWords;
            for (var i = 0; i < TotalWords && i < Words.Length; i++)
            {
                var start = i == 0 ? 0 : (cachedStarts ? _wordStarts[i] : CharsBefore(i) + 1);
                var letters = Words[i] == null ? 0 : Words[i].Length;
                if (i >= WordTimes.Length || songTime < WordTimes[i])
                {
                    return chars;
                }

                if (letters <= 0)
                {
                    chars = start;
                    continue;
                }

                var count = letterSeconds <= 0.0
                    ? letters
                    : 1 + (int)Math.Floor(Math.Max(0.0, songTime - WordTimes[i]) / letterSeconds + 1e-9);
                if (count >= letters)
                {
                    chars = start + letters;
                    continue;
                }

                return start + Math.Max(0, count);
            }

            return chars;
        }

        /// <summary>
        /// The word being sung at this time: the latest word whose start has passed, while
        /// its own time lasts (until the next word starts, or the phrase ends). -1 before the
        /// line starts. Used for the 1.60.0 current-word brightness.
        /// </summary>
        public int CurrentWordAt(double songTime)
        {
            var current = -1;
            for (var i = 0; i < TotalWords && i < WordTimes.Length; i++)
            {
                if (songTime < WordTimes[i])
                {
                    break;
                }

                current = i;
            }

            if (current < 0)
            {
                return -1;
            }

            var next = current + 1 < TotalWords && current + 1 < WordTimes.Length
                ? WordTimes[current + 1]
                : double.MaxValue;
            return songTime < next ? current : -1;
        }

        /// <summary>Start character and length of one word in the full phrase text.</summary>
        public void WordCharRange(int wordIndex, out int start, out int length)
        {
            start = 0;
            length = 0;
            if (wordIndex < 0 || wordIndex >= TotalWords || wordIndex >= Words.Length || Words[wordIndex] == null)
            {
                return;
            }

            // The phrase text places one separator between words (a space, or a newline between rows).
            if (_wordStarts != null && _wordStarts.Length == TotalWords)
            {
                start = _wordStarts[wordIndex];
            }
            else
            {
                start = 0;
                for (var i = 0; i < wordIndex && i < Words.Length; i++)
                {
                    start += Words[i] == null ? 0 : Words[i].Length;
                    if (i > 0 || wordIndex > 0)
                    {
                        start += 1;
                    }
                }
            }

            length = Words[wordIndex].Length;
        }

        /// <summary>Character range of the current word at this time, or (0, 0) when none is current.</summary>
        public void CurrentWordCharsAt(double songTime, out int start, out int count)
        {
            var word = CurrentWordAt(songTime);
            if (word < 0)
            {
                start = 0;
                count = 0;
                return;
            }

            WordCharRange(word, out start, out count);
        }

        /// <summary>The phrase as it looks with this many characters written.</summary>
        public string TextAtChars(int chars)
        {
            var left = chars;
            if (left <= 0 || Words.Length == 0)
            {
                return string.Empty;
            }

            var totalChars = CharsBefore(TotalWords);
            if (left >= totalChars)
            {
                return TextAt(TotalWords);
            }

            var requested = chars;
            if (_cachedChars == requested && _cachedCharsText != null)
            {
                return _cachedCharsText;
            }

            var builder = new StringBuilder(Math.Min(left, 96));
            var word = 0;
            for (var r = 0; r < RowWords.Length && left > 0; r++)
            {
                if (r > 0)
                {
                    // The row break takes the place of the space between the rows.
                    if (left <= 1)
                    {
                        break;
                    }

                    builder.Append('\n');
                    left--;
                }

                var take = Math.Min(RowWords[r], Words.Length - word);
                for (var w = 0; w < take && left > 0; w++)
                {
                    if (w > 0)
                    {
                        if (left <= 1)
                        {
                            left = 0;
                            break;
                        }

                        builder.Append(' ');
                        left--;
                    }

                    var text = Words[word + w] ?? string.Empty;
                    var n = Math.Min(text.Length, left);
                    if (n > 0)
                    {
                        builder.Append(text, 0, n);
                    }

                    left -= n;
                    if (n < text.Length)
                    {
                        break;
                    }
                }

                word += take;
            }

            var built = builder.ToString();
            _cachedChars = requested;
            _cachedCharsText = built;
            return built;
        }

        /// <summary>The phrase as it looks, written over time.</summary>
        public string TextAtTime(double songTime, double writeSeconds)
        {
            return TextAtChars(ShownAt(songTime, writeSeconds));
        }

        /// <summary>
        /// The full phrase with the characters after <paramref name="chars"/> blanked. The
        /// length and rows stay the same, so the bright object lands on the dim one.
        /// </summary>
        public string MaskAtChars(int chars)
        {
            var full = TextAt(TotalWords);
            if (string.IsNullOrEmpty(full))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(full.Length);
            for (var i = 0; i < full.Length; i++)
            {
                var c = full[i];
                if (i < chars || c == '\n')
                {
                    builder.Append(c);
                }
                else
                {
                    builder.Append(' ');
                }
            }

            return builder.ToString();
        }

        /// <summary>
        /// The full phrase for a TMP bright layer up to <paramref name="chars"/>; hidden
        /// characters are transparent, so the layout can never move.
        /// </summary>
        public string BrightMarkupChars(int chars)
        {
            var full = TextAt(TotalWords);
            if (string.IsNullOrEmpty(full))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(full.Length + 32);
            for (var i = 0; i < full.Length; i++)
            {
                var c = full[i];
                if (c == '\n')
                {
                    builder.Append('\n');
                    continue;
                }

                if (i < chars)
                {
                    builder.Append(c);
                }
                else
                {
                    builder.Append("<alpha=#00>");
                    builder.Append(c);
                    builder.Append("<alpha=#FF>");
                }
            }

            return builder.ToString();
        }

        /// <summary>Rows in a piece of text. Always at least one.</summary>
        public static int RowsOf(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 1;
            }

            var rows = 1;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    rows++;
                }
            }

            return rows;
        }

        /// <summary>Width of the widest row of a piece of text, in metres.</summary>
        public static double WidthOf(string text, IWordMeasure measure)
        {
            if (string.IsNullOrEmpty(text) || measure == null)
            {
                return 0.0;
            }

            var space = Math.Max(0.0, measure.SpaceWidth);
            var widest = 0.0;
            var start = 0;
            for (var i = 0; i <= text.Length; i++)
            {
                if (i < text.Length && text[i] != '\n')
                {
                    continue;
                }

                var width = 0.0;
                var first = true;
                var wordStart = start;
                for (var c = start; c <= i; c++)
                {
                    if (c < i && text[c] != ' ')
                    {
                        continue;
                    }

                    if (c > wordStart)
                    {
                        width += (first ? 0.0 : space) + measure.Measure(text.Substring(wordStart, c - wordStart));
                        first = false;
                    }

                    wordStart = c + 1;
                }

                widest = Math.Max(widest, width);
                start = i + 1;
            }

            return widest;
        }

        /// <summary>Rows the revealed words need. Always at least one.</summary>
        public int RowsAt(int revealed)
        {
            var left = Clamp(revealed);
            var rows = 0;
            for (var r = 0; r < RowWords.Length && left > 0; r++)
            {
                rows++;
                left -= RowWords[r];
            }

            return Math.Max(1, rows);
        }

        /// <summary>The phrase as it looks with <paramref name="revealed"/> words up.</summary>
        public string TextAt(int revealed)
        {
            // Nothing is sung yet: the block stands empty until its first cue, so the wall is
            // ready a moment before the words are due and no word shows early.
            var shown = Clamp(revealed);
            if (shown <= 0)
            {
                return string.Empty;
            }

            if (shown >= TotalWords && _cachedFullText != null)
            {
                return _cachedFullText;
            }

            if (_cachedTextWords == shown && _cachedText != null)
            {
                return _cachedText;
            }

            var builder = new StringBuilder(64);
            var word = 0;
            var left = shown;
            for (var r = 0; r < RowWords.Length && left > 0; r++)
            {
                var take = Math.Min(RowWords[r], left);
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }

                for (var w = 0; w < take; w++)
                {
                    if (w > 0)
                    {
                        builder.Append(' ');
                    }

                    builder.Append(Words[word + w]);
                }

                word += RowWords[r];
                left -= take;
            }

            var built = builder.Length > 0 ? builder.ToString() : (Words.Length > 0 ? Words[0] : string.Empty);
            if (shown >= TotalWords)
            {
                _cachedFullText = built;
            }

            _cachedTextWords = shown;
            _cachedText = built;
            return built;
        }

        /// <summary>
        /// The full phrase with the words after <paramref name="words"/> replaced by spaces.
        /// The length, rows and line widths stay the same, so a bright text object centred
        /// over the dim base lands exactly on the words it keeps.
        /// </summary>
        public string MaskAt(int words)
        {
            if (Words.Length == 0 || RowWords.Length == 0)
            {
                return string.Empty;
            }

            var shown = Clamp(words);
            var builder = new StringBuilder(64);
            var word = 0;
            for (var r = 0; r < RowWords.Length && word < Words.Length; r++)
            {
                if (r > 0)
                {
                    builder.Append('\n');
                }

                var count = Math.Min(RowWords[r], Words.Length - word);
                for (var w = 0; w < count; w++)
                {
                    if (w > 0)
                    {
                        builder.Append(' ');
                    }

                    var text = Words[word + w] ?? string.Empty;
                    if (word + w < shown)
                    {
                        builder.Append(text);
                    }
                    else
                    {
                        builder.Append(' ', text.Length);
                    }
                }

                word += count;
            }

            return builder.ToString();
        }

        /// <summary>
        /// The full phrase for a TMP bright layer: unsung words are made transparent with
        /// alpha tags. Tags take no width, so the bright text lands exactly on the base.
        /// </summary>
        public string BrightMarkup(int words)
        {
            if (Words.Length == 0 || RowWords.Length == 0)
            {
                return string.Empty;
            }

            var shown = Clamp(words);
            var builder = new StringBuilder(96);
            var word = 0;
            for (var r = 0; r < RowWords.Length && word < Words.Length; r++)
            {
                if (r > 0)
                {
                    builder.Append('\n');
                }

                var count = Math.Min(RowWords[r], Words.Length - word);
                for (var w = 0; w < count; w++)
                {
                    if (w > 0)
                    {
                        builder.Append(' ');
                    }

                    var text = Words[word + w] ?? string.Empty;
                    if (word + w < shown)
                    {
                        builder.Append(text);
                    }
                    else
                    {
                        builder.Append("<alpha=#00>");
                        builder.Append(text);
                        builder.Append("<alpha=#FF>");
                    }
                }

                word += count;
            }

            return builder.ToString();
        }

        /// <summary>Width of the revealed part in metres: the widest row of it.</summary>
        public double WidthAt(int revealed, IWordMeasure measure)
        {
            if (measure == null || Words.Length == 0)
            {
                return 0.0;
            }

            var space = Math.Max(0.0, measure.SpaceWidth);
            var best = 0.0;
            var word = 0;
            var left = Clamp(revealed);
            for (var r = 0; r < RowWords.Length && left > 0; r++)
            {
                var take = Math.Min(RowWords[r], left);
                var width = 0.0;
                for (var w = 0; w < take; w++)
                {
                    width += (w > 0 ? space : 0.0) + measure.Measure(Words[word + w]);
                }

                best = Math.Max(best, width);
                word += RowWords[r];
                left -= take;
            }

            return best > 0.0 ? best : measure.Measure(Words[0]);
        }

        private int Clamp(int revealed)
        {
            if (revealed < 0)
            {
                return 0;
            }

            return revealed > TotalWords ? TotalWords : revealed;
        }
    }

    /// <summary>
    /// One gate built from cues: each cue takes the next column row, left column first.
    /// A cue never crosses a line and never shares a row with another cue. A cue wider
    /// than one row is split across more rows in lyric order so it never stalls the gate.
    /// </summary>
    public sealed class CueGatePlan
    {
        public int FirstWord;
        public int WordCount;
        public int FirstLine = -1;
        public int LastLine = -1;
        public int CuesUsed;
        public readonly List<string> CueText = new List<string>();
        public readonly List<bool> CueRight = new List<bool>();
        public readonly List<double> CueTimes = new List<double>();
        public readonly List<double> WordTimes = new List<double>();
        public readonly List<bool> WordRight = new List<bool>();
        public int LeftRows;
        public int RightRows;

        public int Count
        {
            get { return CueText.Count; }
        }

        public bool IsEmpty
        {
            get { return CueText.Count == 0; }
        }

        /// <summary>
        /// Take cues from <paramref name="sheet"/> starting at <paramref name="cueStart"/>, as
        /// many as the columns hold. A wide cue is split into word groups across rows in
        /// lyric order; a single word wider than a column gets its own row. If a cue cannot
        /// finish on this gate, the next gate continues it without dropping any word.
        /// </summary>
        public static CueGatePlan Fit(IList<WordToken> words, int start, GateLayout layout, IWordMeasure measure,
            CueSheet sheet, int cueStart, LyricTrack track = null)
        {
            var plan = new CueGatePlan { FirstWord = start, FirstLine = -1, LastLine = -1 };
            if (words == null || sheet == null || measure == null || start < 0 || start >= words.Count ||
                cueStart < 0 || cueStart >= sheet.Count)
            {
                return plan;
            }

            var rowWidth = Math.Max(0.05, layout.ColumnWidth);
            var maxRows = Math.Max(1, layout.MaxRows);
            var previous = cueStart > 0 ? sheet.Bounds[cueStart - 1] : 0;
            for (var cue = cueStart; cue < sheet.Count; cue++)
            {
                var cueEnd = sheet.Bounds[cue];
                if (cueEnd <= previous)
                {
                    previous = cueEnd;
                    continue;
                }

                var from = start + plan.WordCount;
                if (from < previous)
                {
                    from = previous;
                }

                while (from < cueEnd)
                {
                    var leftFull = plan.LeftRows >= maxRows;
                    var rightFull = plan.RightRows >= maxRows;
                    if (leftFull && rightFull)
                    {
                        break;
                    }

                    // 1.130.0: fill the left column top to bottom first, then the right
                    // column, so rows read in lyric order for any rows-per-column setting.
                    var right = leftFull;
                    var take = 0;
                    for (var next = from + 1; next <= cueEnd; next++)
                    {
                        var candidate = Join(words, from, next - from);
                        if (take > 0 && measure.Measure(candidate) > rowWidth)
                        {
                            break;
                        }

                        take = next - from;
                    }

                    if (take <= 0)
                    {
                        take = 1;
                    }

                    var text = Join(words, from, take);
                    plan.CueText.Add(text);
                    plan.CueRight.Add(right);
                    plan.CueTimes.Add(sheet.Times[cue]);
                    for (var w = 0; w < take; w++)
                    {
                        var index = from + w;
                        plan.WordTimes.Add(CueSheet.WordTime(words, index, track));
                        plan.WordRight.Add(right);
                    }

                    if (right)
                    {
                        plan.RightRows++;
                    }
                    else
                    {
                        plan.LeftRows++;
                    }

                    if (plan.FirstLine < 0)
                    {
                        plan.FirstLine = words[from].Line;
                    }

                    plan.LastLine = words[from + take - 1].Line;
                    plan.WordCount += take;
                    from += take;
                }

                if (from < cueEnd)
                {
                    break;
                }

                plan.CuesUsed++;
                previous = cueEnd;
            }

            return plan;
        }

        /// <summary>How many cues may show at this song time.</summary>
        public int RevealedAt(double songTime)
        {
            var cues = 0;
            for (var i = 0; i < CueTimes.Count; i++)
            {
                if (CueTimes[i] > songTime)
                {
                    break;
                }

                cues++;
            }

            return cues;
        }

        /// <summary>Left column with <paramref name="cues"/> cues up; one cue per row.</summary>
        public string LeftText(int cues)
        {
            return Column(false, cues);
        }

        public string RightText(int cues)
        {
            return Column(true, cues);
        }

        /// <summary>How many rows of a column are up, for keeping the top row still.</summary>
        public int Rows(int cues, bool right)
        {
            var shown = 0;
            for (var i = 0; i < CueText.Count && i < cues; i++)
            {
                if (CueRight[i] == right)
                {
                    shown++;
                }
            }

            return shown;
        }

        /// <summary>Words of this column that are due. The bright sign keeps only these.</summary>
        public int WordsAt(int cues, bool right)
        {
            var words = 0;
            for (var i = 0; i < CueText.Count && i < cues; i++)
            {
                if (CueRight[i] != right)
                {
                    continue;
                }

                var text = CueText[i] ?? string.Empty;
                var inCue = 1;
                for (var c = 0; c < text.Length; c++)
                {
                    if (text[c] == ' ')
                    {
                        inCue++;
                    }
                }

                words += inCue;
            }

            return words;
        }

        /// <summary>Words of this column whose 0.08 s rise is over.</summary>
        public int FullyLitWords(double songTime, bool right)
        {
            var count = 0;
            for (var i = 0; i < WordTimes.Count; i++)
            {
                if (WordRight[i] != right)
                {
                    continue;
                }

                if (WordTimes[i] + WordHighlight.AttackSeconds <= songTime)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>This column with words after the first <paramref name="words"/> blanked.</summary>
        public string LeftWordMask(int words)
        {
            return WordMask(words, false);
        }

        public string RightWordMask(int words)
        {
            return WordMask(words, true);
        }

        public string LeftBrightMarkup(int words)
        {
            return WordMarkup(words, false);
        }

        public string RightBrightMarkup(int words)
        {
            return WordMarkup(words, true);
        }

        private string WordMarkup(int words, bool right)
        {
            var builder = new StringBuilder(96);
            var shown = 0;
            var first = true;
            for (var i = 0; i < CueText.Count; i++)
            {
                if (CueRight[i] != right)
                {
                    continue;
                }

                if (!first)
                {
                    builder.Append('\n');
                }

                first = false;
                var parts = (CueText[i] ?? string.Empty).Split(' ');
                for (var p = 0; p < parts.Length; p++)
                {
                    if (p > 0)
                    {
                        builder.Append(' ');
                    }

                    if (shown < words)
                    {
                        builder.Append(parts[p]);
                    }
                    else
                    {
                        builder.Append("<alpha=#00>");
                        builder.Append(parts[p]);
                        builder.Append("<alpha=#FF>");
                    }

                    shown++;
                }
            }

            return builder.ToString();
        }

        private string WordMask(int words, bool right)
        {
            var builder = new StringBuilder(48);
            var shown = 0;
            var first = true;
            for (var i = 0; i < CueText.Count; i++)
            {
                if (CueRight[i] != right)
                {
                    continue;
                }

                if (!first)
                {
                    builder.Append('\n');
                }

                first = false;
                var parts = (CueText[i] ?? string.Empty).Split(' ');
                for (var p = 0; p < parts.Length; p++)
                {
                    if (p > 0)
                    {
                        builder.Append(' ');
                    }

                    if (shown < words)
                    {
                        builder.Append(parts[p]);
                    }
                    else
                    {
                        builder.Append(' ', parts[p].Length);
                    }

                    shown++;
                }
            }

            return builder.ToString();
        }

        /// <summary>The whole column with the unsung cue rows replaced by spaces.</summary>
        public string LeftMask(int cues)
        {
            return MaskColumn(false, cues);
        }

        public string RightMask(int cues)
        {
            return MaskColumn(true, cues);
        }

        private string MaskColumn(bool right, int cues)
        {
            var builder = new StringBuilder(48);
            for (var i = 0; i < CueText.Count; i++)
            {
                if (CueRight[i] != right)
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }

                var text = CueText[i] ?? string.Empty;
                if (i < cues)
                {
                    builder.Append(text);
                }
                else
                {
                    builder.Append(' ', text.Length);
                }
            }

            return builder.ToString();
        }

        private string Column(bool right, int cues)
        {
            var builder = new StringBuilder(48);
            for (var i = 0; i < CueText.Count && i < cues; i++)
            {
                if (CueRight[i] != right)
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }

                builder.Append(CueText[i]);
            }

            return builder.ToString();
        }

        private static string Join(IList<WordToken> words, int start, int count)
        {
            var builder = new StringBuilder(24);
            for (var i = 0; i < count && start + i < words.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(words[start + i].Text);
            }

            return builder.ToString();
        }
    }
}
