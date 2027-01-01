using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One word of a lyric line, tagged with the line it belongs to.</summary>
    public struct WordToken
    {
        public readonly string Text;
        public readonly int Line;

        /// <summary>Place of the word within its own line, for cue timing.</summary>
        public readonly int WordInLine;

        public WordToken(string text, int line)
        {
            Text = text;
            Line = line;
            WordInLine = 0;
        }

        public WordToken(string text, int line, int wordInLine)
        {
            Text = text;
            Line = line;
            WordInLine = wordInLine;
        }

        public override string ToString()
        {
            return Text ?? string.Empty;
        }
    }

    public static class WordSplitter
    {
        private static readonly char[] Spaces = { ' ', '\t', '\u00A0' };
        public static readonly string[] Empty = new string[0];

        /// <summary>Split a lyric line into words. Punctuation stays on the word.</summary>
        public static string[] Split(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return Empty;
            }

            return text.Split(Spaces, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>Join a range of words with single spaces.</summary>
        public static string Join(IList<string> words, int start, int count)
        {
            if (words == null || count <= 0)
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder();
            for (var i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    sb.Append(' ');
                }

                sb.Append(words[start + i]);
            }

            return sb.ToString();
        }
    }

    /// <summary>A lyric line with a start time, and an end time when the file gives one.</summary>
    public sealed class TimedLine
    {
        public int Index;
        public int SourceOrder;
        public double Start;
        public double End;

        /// <summary>
        /// Song time the line's words have finished being sung, from Lyrical's measured pace.
        /// It is shorter than <see cref="End"/> when the next line is far away.
        /// </summary>
        public double CueEnd;

        /// <summary>Length of the cue span: the words are spread over this, not the gap.</summary>
        public double CueSpan;

        public string Text = string.Empty;
        public string[] Words = WordSplitter.Empty;

        /// <summary>
        /// 1.109.0: exact song time for each word from enhanced LRC tags or a word-synced source.
        /// Null or shorter than Words means the old character-share timing is used. A value
        /// below zero marks a word with no exact time.
        /// </summary>
        public double[] WordTimes;

        /// <summary>
        /// One flag per word: true when the start came from an exact tag or word-synced source,
        /// false when CueTiming.EstimateMissingWordTimes filled it in. Null means the old rule:
        /// every valid WordTimes entry is treated as exact.
        /// </summary>
        public bool[] WordTimesExact;

        /// <summary>True when this word has an exact start time, not an estimated one.</summary>
        public bool IsWordTimeExact(int word)
        {
            if (WordTimes == null || word < 0 || word >= WordTimes.Length)
            {
                return false;
            }

            var time = WordTimes[word];
            if (time < 0.0 || double.IsNaN(time) || double.IsInfinity(time))
            {
                return false;
            }

            return WordTimesExact == null || word >= WordTimesExact.Length || WordTimesExact[word];
        }

        public double Duration
        {
            get { return Math.Max(0.0, End - Start); }
        }

        public override string ToString()
        {
            return Start.ToString("0.00") + " - " + End.ToString("0.00") + "  " + Text;
        }
    }

    /// <summary>A parsed song: header info plus timed lines.</summary>
    public sealed class LyricTrack
    {
        public string Title = string.Empty;
        public string Artist = string.Empty;
        public string Album = string.Empty;
        public string SourcePath = string.Empty;

        /// <summary>The name of the service or folder a cached set came from, for the panel.</summary>
        public string SourceName = string.Empty;

        /// <summary>The record id a cached set came from, for the log.</summary>
        public string SourceId = string.Empty;

        /// <summary>Length of the recording this lyric belongs to, from a [length:] tag. 0 = unknown.</summary>
        public double LengthSeconds;

        public bool HasTimings;

        /// <summary>Used when a file has no timings or a line has no end.</summary>
        public double FallbackLineSeconds = 3.4;

        /// <summary>1.156.16: bad lines that were dropped while loading, for the log.</summary>
        public int SkippedUntimed;
        public int SkippedEmpty;
        public int SkippedBadTime;
        public int SkippedPastEnd;

        /// <summary>1.156.16: long lines cut to MaxLineCharacters while loading.</summary>
        public int ShortenedLines;

        /// <summary>1.156.16: a plain text file or a lyric file with no time stamps.</summary>
        public bool LoadedAsPlain;

        /// <summary>1.156.16: one short line about what the loader dropped or shortened.</summary>
        public string LoadNote = string.Empty;

        public int SkippedLines
        {
            get { return SkippedUntimed + SkippedEmpty + SkippedBadTime + SkippedPastEnd; }
        }

        /// <summary>Emphasis marks for this song, analysed once in Finish and cached here.</summary>
        public EmphasisPlan Emphasis;

        /// <summary>Cap for one lyric line, so a malformed giant line cannot slow the game.</summary>
        public const int MaxLineCharacters = 512;

        /// <summary>Cap for one lyric word, so a malformed giant word cannot slow mesh building.</summary>
        public const int MaxWordCharacters = 64;

        /// <summary>1.161.84: the clear mark after placed text that is cut short.</summary>
        public const string CutMark = "...";

        public readonly List<TimedLine> Lines = new List<TimedLine>();

        public int Count
        {
            get { return Lines.Count; }
        }

        public double Duration
        {
            get
            {
                if (Lines.Count == 0)
                {
                    return 0.0;
                }

                return Lines[Lines.Count - 1].End;
            }
        }

        public const string WordTimingLabel = "word timing";
        public const string LineTimingLabel = "line timing";

        /// <summary>True when at least one line has exact per-word start times.</summary>
        public bool HasWordTimings
        {
            get
            {
                for (var i = 0; i < Lines.Count; i++)
                {
                    if (Lines[i].WordTimes != null && Lines[i].WordTimes.Length > 0)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// 1.110.0: the timing the current line uses, for the companion app. A line with
        /// exact word start times shows "word timing"; every other lyric line uses
        /// "line timing". Before the first line, the song summary says if any line has
        /// word timing. An empty track returns an empty string.
        /// </summary>
        public string TimingModeFor(int lineIndex)
        {
            if (Lines.Count == 0)
            {
                return string.Empty;
            }

            if (lineIndex >= 0 && lineIndex < Lines.Count)
            {
                var line = Lines[lineIndex];
                return line.WordTimes != null && line.WordTimes.Length > 0
                    ? WordTimingLabel
                    : LineTimingLabel;
            }

            return HasWordTimings ? WordTimingLabel : LineTimingLabel;
        }

        /// <summary>Sort, drop empty lines, fill words and end times. Safe to call twice.</summary>
        public LyricTrack Finish()
        {
            for (var i = 0; i < Lines.Count; i++)
            {
                Lines[i].SourceOrder = i;
            }

            Lines.Sort(delegate(TimedLine a, TimedLine b)
            {
                var byStart = a.Start.CompareTo(b.Start);
                return byStart != 0 ? byStart : a.SourceOrder.CompareTo(b.SourceOrder);
            });

            var kept = new List<TimedLine>(Lines.Count);
            for (var i = 0; i < Lines.Count; i++)
            {
                var line = Lines[i];
                line.Text = (line.Text ?? string.Empty).Trim();
                if (line.Text.Length > MaxLineCharacters)
                {
                    line.Text = line.Text.Substring(0,
                        SafeCutLength(line.Text, MaxLineCharacters)).TrimEnd();
                    ShortenedLines++;
                }
                if (!LyricLineFilter.HasRealWords(line.Text))
                {
                    continue;
                }

                line.Words = WordSplitter.Split(line.Text);
                for (var w = 0; w < line.Words.Length; w++)
                {
                    line.Words[w] = PlaceableWord(line.Words[w]);
                }
                var rawTimes = line.WordTimes;
                var rawExact = line.WordTimesExact;
                line.WordTimes = AlignWordTimes(rawTimes, line.Words.Length);
                line.WordTimesExact = AlignWordTimesExact(rawExact, rawTimes, line.WordTimes, line.Words.Length);
                kept.Add(line);
            }

            for (var i = 0; i < kept.Count; i++)
            {
                var line = kept[i];
                ClampWordTimes(line, i + 1 < kept.Count ? kept[i + 1].Start : double.PositiveInfinity);
                line.Index = i;
                // 1.161.84: a line without an end tag keeps the parser default End 0. A
                // negative [offset:] can put Start below 0, where End 0 is greater than Start
                // and so would be kept as a real end at song start.
                if (line.End <= line.Start || (line.Start < 0.0 && line.End == 0.0))
                {
                    var next = i + 1 < kept.Count ? kept[i + 1].Start : line.Start + FallbackLineSeconds;
                    // Lyrical gives a line with no gap at least 0.3 s of its own
                    // (`span = max(0.3, ...)`), so two cues that share a time still
                    // both have a small window.
                    line.End = Math.Max(next, line.Start + 0.3);
                }

                // 1.109.0: a word-synced line keeps its own last word inside its life,
                // even when the file gives no line end or the next line is far away.
                var lastWord = LastExactWordTime(line);
                if (lastWord > 0.0 && line.End < lastWord + 0.3)
                {
                    line.End = lastWord + 0.3;
                }
            }

            // 1.148.0: a word-timed line can share one tag across two or more words.
            // Fill the untagged words between real tags before the cue spans are set.
            CueTiming.EstimateMissingWordTimes(kept);
            CueTiming.FillSpans(kept);
            Lines.Clear();
            Lines.AddRange(kept);
            Emphasis = LiftoffLyrics.Core.Emphasis.Analyse(this);
            return this;
        }

        /// <summary>Keep malformed word tags inside this line's own window.</summary>
        private static void ClampWordTimes(TimedLine line, double upper)
        {
            if (line == null || line.WordTimes == null || line.WordTimes.Length == 0)
            {
                return;
            }

            for (var i = 0; i < line.WordTimes.Length; i++)
            {
                var time = line.WordTimes[i];
                if (time < 0.0 || double.IsNaN(time) || double.IsInfinity(time))
                {
                    continue;
                }

                if (time < line.Start)
                {
                    line.WordTimes[i] = line.Start;
                }
                else if (upper > line.Start && time > upper)
                {
                    line.WordTimes[i] = upper;
                }
            }
        }

        /// <summary>
        /// 1.161.84: one word as the left-to-right placed layout can show it whole. The
        /// layout never reverses or mirrors letters, so a word with a right-to-left letter
        /// is cut at its first such letter and marked, instead of being drawn back to front
        /// or left as a silent gap. A word over the character cap keeps its first letters
        /// and the same clear mark, instead of being cut silently.
        /// </summary>
        private static string PlaceableWord(string word)
        {
            if (string.IsNullOrEmpty(word))
            {
                return string.Empty;
            }

            var rtl = FirstRightToLeft(word);
            if (rtl >= 0)
            {
                word = (rtl > 0 ? word.Substring(0, SafeCutLength(word, rtl)) : string.Empty) + CutMark;
            }

            if (word.Length > MaxWordCharacters)
            {
                word = word.Substring(0,
                    SafeCutLength(word, MaxWordCharacters - CutMark.Length)) + CutMark;
            }

            return word;
        }

        /// <summary>Index of the first right-to-left letter in a word, or -1.</summary>
        private static int FirstRightToLeft(string word)
        {
            for (var i = 0; i < word.Length; i++)
            {
                var codePoint = (int)word[i];
                if (char.IsHighSurrogate(word[i]) && i + 1 < word.Length &&
                    char.IsLowSurrogate(word[i + 1]))
                {
                    codePoint = char.ConvertToUtf32(word[i], word[i + 1]);
                }

                if (IsRightToLeft(codePoint))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>True for Hebrew, Arabic and the other right-to-left script blocks.</summary>
        private static bool IsRightToLeft(int codePoint)
        {
            return (codePoint >= 0x0590 && codePoint <= 0x08FF) ||
                   (codePoint >= 0xFB1D && codePoint <= 0xFDFF) ||
                   (codePoint >= 0xFE70 && codePoint <= 0xFEFF) ||
                   (codePoint >= 0x1E900 && codePoint <= 0x1E95F);
        }

        /// <summary>Do not cut between the two halves of a UTF-16 surrogate pair.</summary>
        private static int SafeCutLength(string text, int max)
        {
            var cut = Math.Min(max, text.Length);
            if (cut > 0 && cut < text.Length && char.IsHighSurrogate(text[cut - 1]) &&
                char.IsLowSurrogate(text[cut]))
            {
                cut--;
            }

            return cut;
        }

        private static double[] AlignWordTimes(double[] raw, int words)
        {
            if (raw == null || raw.Length == 0 || words <= 0)
            {
                return null;
            }

            var times = new double[words];
            var any = false;
            var last = 0.0;
            for (var i = 0; i < words; i++)
            {
                var time = i < raw.Length ? raw[i] : -1.0;
                if (time >= 0.0 && !double.IsNaN(time) && !double.IsInfinity(time))
                {
                    if (any && time < last)
                    {
                        time = last;
                    }

                    times[i] = time;
                    last = time;
                    any = true;
                }
                else
                {
                    times[i] = -1.0;
                }
            }

            return any ? times : null;
        }

        private static bool[] AlignWordTimesExact(bool[] rawExact, double[] rawTimes, double[] alignedTimes,
            int words)
        {
            if (rawExact == null || rawTimes == null || alignedTimes == null || words <= 0)
            {
                return null;
            }

            var flags = new bool[words];
            var any = false;
            for (var i = 0; i < words && i < rawExact.Length && i < alignedTimes.Length; i++)
            {
                var exact = rawExact[i] && alignedTimes[i] >= 0.0;
                flags[i] = exact;
                any |= exact;
            }

            return any ? flags : null;
        }

        private static double LastExactWordTime(TimedLine line)
        {
            if (line == null || line.WordTimes == null)
            {
                return -1.0;
            }

            var last = -1.0;
            for (var i = 0; i < line.WordTimes.Length; i++)
            {
                var time = line.WordTimes[i];
                if (time > last)
                {
                    last = time;
                }
            }

            return last;
        }

        /// <summary>Index of the last line that has started at <paramref name="time"/>, or -1.</summary>
        public int IndexAt(double time)
        {
            if (Lines.Count == 0 || time < Lines[0].Start)
            {
                return -1;
            }

            var low = 0;
            var high = Lines.Count - 1;
            var result = -1;
            while (low <= high)
            {
                var mid = (low + high) / 2;
                if (Lines[mid].Start <= time)
                {
                    result = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return result;
        }

        /// <summary>
        /// Index of the first line of the latest start group. Lines that share a timestamp
        /// are one group: the reference puts every cue whose time has passed into `pending`,
        /// so the earlier duplicate must not be skipped when the later one becomes current.
        /// With no duplicate, this is the same as <see cref="IndexAt"/>.
        /// </summary>
        public int IndexAtStartOfGroup(double time)
        {
            var index = IndexAt(time);
            if (index < 0)
            {
                return -1;
            }

            var start = Lines[index].Start;
            while (index > 0 && Lines[index - 1].Start == start)
            {
                index--;
            }

            return index;
        }

        /// <summary>True when the line at <paramref name="index"/> has already ended (instrumental gap).</summary>
        public bool IsGap(int index, double time)
        {
            if (index < 0 || index >= Lines.Count)
            {
                return false;
            }

            // 1.161.84: lines that share a timestamp are one cue group (see
            // IndexAtStartOfGroup). The group has not ended until its last line ends,
            // so the first line's short 0.3 s own window does not cut the group into a gap.
            var start = Lines[index].Start;
            var last = index;
            while (last + 1 < Lines.Count && Lines[last + 1].Start == start)
            {
                last++;
            }

            return time > Lines[last].End;
        }

        /// <summary>
        /// Words of <paramref name="lineCount"/> lines starting at <paramref name="fromLine"/>,
        /// in song order, each tagged with its line index.
        /// </summary>
        public List<WordToken> BuildWindow(int fromLine, int lineCount)
        {
            var tokens = new List<WordToken>(64);
            if (fromLine < 0)
            {
                fromLine = 0;
            }

            var last = Math.Min(Lines.Count, fromLine + Math.Max(1, lineCount));
            for (var i = fromLine; i < last; i++)
            {
                var words = Lines[i].Words;
                for (var w = 0; w < words.Length; w++)
                {
                    tokens.Add(new WordToken(words[w], i, w));
                }
            }

            return tokens;
        }
    }
}
