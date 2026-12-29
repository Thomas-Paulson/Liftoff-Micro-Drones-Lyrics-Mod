using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.79 checks for the on-screen line newest-word colour. OsdView.BuildLine made its
    /// word tokens with the two-argument WordToken constructor, which stores WordInLine = 0.
    /// Every word then got the time of word 0, so CurrentWordAt jumped to the last word of
    /// the line as soon as the line started: the last (older) word kept the most-recent
    /// colour and the real newest word never got it.
    /// </summary>
    internal static class OsdRecentWordCheck
    {
        public static void Run()
        {
            Program.Section("on-screen line newest-word colour (1.161.79)");

            var track = LyricFormat.Parse(
                "[00:10.00]we can burn brighter\n[00:14.00]next line\n", "recent.lrc", 3.4).Finish();
            var line = track.Lines[0];
            var osd = Read("src", "LiftoffLyrics", "OsdView.cs");
            var indexed = osd.Contains("new WordToken(line.Words[i], line.Index, i)");
            var oldForm = osd.Contains("new WordToken(line.Words[i], line.Index));");

            // Build the tokens the same way OsdView.BuildLine builds them right now.
            var tokens = new List<WordToken>(line.Words.Length);
            for (var i = 0; i < line.Words.Length; i++)
            {
                tokens.Add(indexed
                    ? new WordToken(line.Words[i], line.Index, i)
                    : new WordToken(line.Words[i], line.Index));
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
            var count = line.Words.Length;
            var times = new double[count];
            for (var i = 0; i < count; i++)
            {
                times[i] = CueTiming.WordTime(line, i);
            }

            // 1. The newest word: at each word's time the current word is that word, and its
            //    bright range is that word's own letters.
            var newestOk = indexed && !oldForm && phrase.TotalWords == count;
            var detail = string.Empty;
            for (var i = 0; i < count && newestOk; i++)
            {
                var at = i + 1 < count ? (times[i] + times[i + 1]) * 0.5 : times[i] + 0.001;
                int start, length;
                phrase.CurrentWordCharsAt(at, out start, out length);
                var own = phrase.CurrentWordAt(at) == i && start >= 0 && length > 0 &&
                          start + length <= text.Length &&
                          string.Equals(text.Substring(start, length), line.Words[i], StringComparison.Ordinal);
                if (!own)
                {
                    newestOk = false;
                    detail = " word " + i + " at " + at.ToString("0.000", CultureInfo.InvariantCulture) +
                             " gave word " + phrase.CurrentWordAt(at);
                }
            }

            Program.Check(newestOk,
                "on-screen line: at each word's own time that word is the current word and takes the most-recent colour" +
                detail);

            // 2. An older word: when the next word arrives, the current word moves to it and
            //    the older word's letters are no longer the bright range.
            int start0, length0, start1, length1;
            var mid0 = (times[0] + times[1]) * 0.5;
            var mid1 = (times[1] + times[2]) * 0.5;
            phrase.CurrentWordCharsAt(mid0, out start0, out length0);
            phrase.CurrentWordCharsAt(mid1, out start1, out length1);
            var moved = phrase.CurrentWordAt(mid0) == 0 && phrase.CurrentWordAt(mid1) == 1 &&
                        length0 > 0 && length1 > 0 && start1 >= start0 + length0 &&
                        string.Equals(text.Substring(start1, length1), line.Words[1], StringComparison.Ordinal);
            Program.Check(moved,
                "on-screen line: when the next word arrives the older word is no longer the current word and drops the most-recent colour");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path)
                ? File.ReadAllText(path).Replace("\r\n", "\n")
                : string.Empty;
        }
    }
}
