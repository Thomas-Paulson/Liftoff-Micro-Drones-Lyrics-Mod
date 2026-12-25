using System;
using System.Collections.Generic;
using System.Globalization;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.52 checks for the on-screen line bright range on a line split by punctuation.
    /// CueTiming.Syllables returned 0 for a word with no letter, such as "..." or ",".
    /// CueTiming.WordTime spreads a line-only line by syllable weight, so the punctuation
    /// word and the next word got the same time. CurrentWordAt then skipped the punctuation
    /// word and moved the bright range to the next word too early.
    /// </summary>
    internal static class OsdPunctuationWordCheck
    {
        public static void Run()
        {
            Program.Section("on-screen line bright range with a punctuation word (1.161.52)");

            var track = LyricFormat.Parse(
                "[00:10.00]oh ... yeah, come on!\n[00:14.00]next line here\n", "punct.lrc", 3.4).Finish();
            var line = track.Lines[0];

            // 1. Every word of the line starts later than the word before it, including the
            //    standalone punctuation word, so no word shares the next word's time.
            var risingOk = line.Words.Length == 5 && line.Words[1] == "...";
            var detail = string.Empty;
            for (var w = 1; w < line.Words.Length && risingOk; w++)
            {
                var before = CueTiming.WordTime(line, w - 1);
                var at = CueTiming.WordTime(line, w);
                if (!(at > before + 1e-6))
                {
                    risingOk = false;
                    detail = " word " + w + " '" + line.Words[w] + "' at " +
                             at.ToString("0.000", CultureInfo.InvariantCulture) + " s does not come after word " +
                             (w - 1) + " at " + before.ToString("0.000", CultureInfo.InvariantCulture) + " s";
                }
            }

            Program.Check(risingOk,
                "a line with a standalone punctuation word gives every word its own later start time" + detail);

            // 2. The on-screen line: at each word's own time that word is the current word and
            //    its bright range is its own letters, the punctuation word included.
            var tokens = new List<WordToken>(line.Words.Length);
            for (var i = 0; i < line.Words.Length; i++)
            {
                tokens.Add(new WordToken(line.Words[i], line.Index, i));
            }

            var page = new TextPage
            {
                FirstWord = 0,
                WordCount = tokens.Count,
                FirstLine = line.Index,
                LastLine = line.Index
            };
            page.Rows.Add(string.Join(" ", line.Words));
            page.RowWords.Add(tokens.Count);
            page.RowWidths.Add(1.0);
            var rules = new CueRules { MaxWords = 1, MaxChars = CueRules.Defaults().MaxChars };
            var phrase = PhrasePlan.Build(tokens, page, track, rules);
            var text = phrase.TextAt(phrase.TotalWords);
            var brightOk = phrase.TotalWords == line.Words.Length;
            detail = string.Empty;
            for (var i = 0; i < line.Words.Length && brightOk; i++)
            {
                var t = phrase.WordTimes[i];
                var next = i + 1 < phrase.TotalWords ? phrase.WordTimes[i + 1] : t + 0.4;
                var at = next > t + 1e-6 ? (t + next) * 0.5 : t + 0.001;
                int start, length;
                phrase.CurrentWordCharsAt(at, out start, out length);
                var own = phrase.CurrentWordAt(at) == i && length > 0 && start + length <= text.Length &&
                          string.Equals(text.Substring(start, length), line.Words[i], StringComparison.Ordinal);
                if (!own)
                {
                    brightOk = false;
                    detail = " word " + i + " '" + line.Words[i] + "' at " +
                             at.ToString("0.000", CultureInfo.InvariantCulture) + " s gave word " +
                             phrase.CurrentWordAt(at) + " range (" + start + "," + length + ")";
                }
            }

            Program.Check(brightOk,
                "on-screen line: at each word's own time, the word and its bright letters are the current word, the punctuation word too" + detail);
        }
    }
}
