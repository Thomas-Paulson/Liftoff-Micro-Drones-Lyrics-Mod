using System;
using System.Collections.Generic;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>One word box inside a phrase row. Left and Right are metres from the phrase's left edge.</summary>
    public sealed class PhraseWordBox
    {
        public string Text = string.Empty;
        public double Left;
        public double Right;
        public double Width;
        public double Bottom;
        public double Top;
        public double CentreX;
        public double CapHeight;
    }

    /// <summary>
    /// One cue phrase laid out on one surface or one air panel: one row, one cap size,
    /// one baseline, left to right, with a small word gap that never exceeds the line gap.
    /// </summary>
    public sealed class PhraseLayout
    {
        public int Count;
        public string Text = string.Empty;
        public PhraseWordBox[] Words = new PhraseWordBox[0];
        public double Width;
        public double CapHeight;
        public double RowHeight;
        public double Height;
        public double Gap;
        public double MaxGap = PhrasePlacement.MaxWordGapMetres;

        public bool OneRow
        {
            get
            {
                for (var i = 0; i < Words.Length; i++)
                {
                    if (Math.Abs(Words[i].Bottom) > 1e-6 || Math.Abs(Words[i].Top - CapHeight) > 1e-6)
                    {
                        return false;
                    }
                }

                return Words.Length > 0;
            }
        }

        public bool SameHeightAndSize
        {
            get
            {
                for (var i = 0; i < Words.Length; i++)
                {
                    if (Math.Abs(Words[i].CapHeight - CapHeight) > 1e-6 ||
                        Math.Abs((Words[i].Top - Words[i].Bottom) - CapHeight) > 1e-6)
                    {
                        return false;
                    }
                }

                return Words.Length > 0;
            }
        }

        public bool LeftToRight
        {
            get
            {
                for (var i = 1; i < Words.Length; i++)
                {
                    if (Words[i].Left <= Words[i - 1].Left - 1e-9 ||
                        Words[i].Left < Words[i - 1].Right - 1e-6)
                    {
                        return false;
                    }
                }

                return Words.Length > 0;
            }
        }

        public double MaxPairGap
        {
            get
            {
                var max = 0.0;
                for (var i = 1; i < Words.Length; i++)
                {
                    var gap = Words[i].Left - Words[i - 1].Right;
                    if (gap > max)
                    {
                        max = gap;
                    }
                }

                return max;
            }
        }

        public bool GapWithinLineGap
        {
            get
            {
                return Count <= 1 || (Gap > 1e-9 && MaxPairGap <= MaxGap + 1e-6);
            }
        }
    }

    /// <summary>
    /// 1.82.0 phrase rules: the cue words (up to the configured cue size) are placed as one
    /// row on one surface or one air panel. The phrase is measured and decided before any
    /// word of it appears.
    /// </summary>
    public static class PhrasePlacement
    {
        /// <summary>Most words in one placed phrase (default cue size 3).</summary>
        public const int MaxWords = 3;

        /// <summary>Word gap must never exceed the existing 0.5 m line gap.</summary>
        public const double MaxWordGapMetres = SurfaceGuard.BetweenWordsGapMetres;

        public static bool IsPhrase(string text)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf(' ') >= 0;
        }

        /// <summary>Number of words in the cue that starts at the queue cursor (1 to the configured size).</summary>
        public static int CueCount(IList<WordToken> tokens, int cursor, LyricTrack track, CueRules rules)
        {
            if (tokens == null || cursor < 0 || cursor >= tokens.Count)
            {
                return 0;
            }

            var count = 1;
            var sheet = CueSheet.Build(tokens, cursor, tokens.Count - cursor, track, rules);
            if (sheet.Count > 0 && sheet.Bounds[0] > 0)
            {
                count = sheet.Bounds[0];
            }

            // 1.125.0: honour Words per cue up to 6. The old fixed cap of 3 made 4 to 6
            // in the settings window do nothing on the wall.
            var limit = rules.MaxWords > 0 ? Math.Min(6, rules.MaxWords) : MaxWords;
            if (count > limit)
            {
                count = limit;
            }

            if (count > tokens.Count - cursor)
            {
                count = tokens.Count - cursor;
            }

            var line = tokens[cursor].Line;
            while (count > 1 && tokens[cursor + count - 1].Line != line)
            {
                count--;
            }

            return count < 1 ? 1 : count;
        }

        /// <summary>The cue words joined by one space, on one row.</summary>
        public static string Text(IList<WordToken> tokens, int cursor, int count)
        {
            if (tokens == null || cursor < 0 || cursor >= tokens.Count || count <= 0)
            {
                return string.Empty;
            }

            var builder = new StringBuilder(32);
            var line = tokens[cursor].Line;
            var take = Math.Min(count, tokens.Count - cursor);
            var added = 0;
            for (var i = 0; i < take; i++)
            {
                var token = tokens[cursor + i];
                if (token.Line != line)
                {
                    break;
                }

                var text = token.Text ?? string.Empty;
                if (text.Length == 0)
                {
                    break;
                }

                if (added > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(text);
                added++;
            }

            return builder.ToString();
        }

        /// <summary>Build the one-row page for a cue phrase. Row width is set when the hit is chosen.</summary>
        public static TextPage Page(IList<WordToken> tokens, int cursor, int count)
        {
            var page = new TextPage
            {
                FirstWord = cursor,
                WordCount = count,
                FirstLine = cursor >= 0 && tokens != null && cursor < tokens.Count ? tokens[cursor].Line : -1,
                LastLine = cursor >= 0 && tokens != null && cursor < tokens.Count ? tokens[cursor].Line : -1
            };
            var text = Text(tokens, cursor, count);
            if (text.Length == 0)
            {
                page.WordCount = 0;
                return page;
            }

            page.Rows.Add(text);
            page.RowWords.Add(count);
            page.RowWidths.Add(0.0);
            return page;
        }

        /// <summary>Gap between two word boxes in a phrase row: the font space plus tracking on both sides.</summary>
        public static double WordGap(IWordMeasure measure, double capHeight)
        {
            if (measure == null)
            {
                return 0.0;
            }

            var space = Math.Max(0.0, measure.SpaceWidth);
            var tracking = LetterRow.Tracking(capHeight);
            return space + tracking * 2.0;
        }

        public static bool GapAllowed(IWordMeasure measure, double capHeight)
        {
            return WordGap(measure, capHeight) <= MaxWordGapMetres + 1e-6;
        }

        /// <summary>Lay the phrase words out left to right on one row, all at the same cap height.</summary>
        public static PhraseLayout Layout(IList<WordToken> tokens, int cursor, int count,
            IWordMeasure measure, double capHeight, double rowHeight)
        {
            var layout = new PhraseLayout();
            if (tokens == null || measure == null || cursor < 0 || cursor >= tokens.Count ||
                count <= 0 || capHeight <= 0.0)
            {
                return layout;
            }

            var line = tokens[cursor].Line;
            var cap = capHeight;
            var row = rowHeight > 0.001 ? rowHeight : cap * 1.15;
            var gap = WordGap(measure, cap);
            var boxes = new List<PhraseWordBox>(MaxWords);
            var x = 0.0;
            var builder = new StringBuilder(32);
            for (var i = 0; i < count && cursor + i < tokens.Count; i++)
            {
                var token = tokens[cursor + i];
                if (token.Line != line)
                {
                    break;
                }

                var text = token.Text ?? string.Empty;
                if (text.Length == 0)
                {
                    break;
                }

                var wordWidth = measure.Measure(text);
                if (wordWidth <= 0.001 || double.IsNaN(wordWidth))
                {
                    break;
                }

                if (boxes.Count > 0)
                {
                    builder.Append(' ');
                    x += gap;
                }

                var box = new PhraseWordBox
                {
                    Text = text,
                    Left = x,
                    Width = wordWidth,
                    Right = x + wordWidth,
                    CentreX = x + wordWidth * 0.5,
                    Bottom = 0.0,
                    Top = cap,
                    CapHeight = cap
                };
                boxes.Add(box);
                builder.Append(text);
                x = box.Right;
            }

            layout.Count = boxes.Count;
            layout.Text = builder.ToString();
            layout.Words = boxes.ToArray();
            layout.Width = boxes.Count > 0 ? boxes[boxes.Count - 1].Right : 0.0;
            layout.CapHeight = cap;
            layout.RowHeight = row;
            layout.Height = Math.Max(row, cap * 1.25);
            layout.Gap = gap;
            layout.MaxGap = MaxWordGapMetres;
            return layout;
        }

        /// <summary>True when the whole phrase fits the chosen hit's width and height.</summary>
        public static bool Fits(SurfaceHitData hit, PhraseLayout layout)
        {
            return hit.WordValid && layout != null && layout.Count > 0 &&
                   layout.Width <= hit.Width + 1e-6 && layout.Height <= hit.Height + 1e-6;
        }
    }
}
