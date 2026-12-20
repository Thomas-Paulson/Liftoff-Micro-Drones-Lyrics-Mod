using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>Width of a word on the text mesh, in metres.</summary>
    public interface IWordMeasure
    {
        double Measure(string word);

        double SpaceWidth { get; }
    }

    /// <summary>
    /// 1.156.21: optional exact width of a full row, spaces and tracking included. A real
    /// font row can be slightly wider than separate word widths plus SpaceWidth because
    /// the mesh adds tracking after every space too; the fitter uses this so a wrapped row
    /// never runs past its box.
    /// </summary>
    public interface IRowMeasure
    {
        double RowWidth(string row);
    }

    /// <summary>Simple character-count measure. Used by the tests and as a fallback.</summary>
    public sealed class FixedWidthMeasure : IWordMeasure
    {
        private readonly double _perCharacter;
        private readonly double _space;

        public FixedWidthMeasure(double perCharacter, double spaceWidth)
        {
            _perCharacter = perCharacter;
            _space = spaceWidth;
        }

        public double SpaceWidth
        {
            get { return _space; }
        }

        public double Measure(string word)
        {
            return string.IsNullOrEmpty(word) ? 0.0 : word.Length * _perCharacter;
        }
    }

    /// <summary>
    /// One measure at another size: a word measured at the base height, times the size factor
    /// of the surface it will stand on. The words on a far wall are bigger, so they are also
    /// wider, and the fitter must read the same size the painter will draw.
    /// </summary>
    public sealed class ScaledWordMeasure : IWordMeasure, IRowMeasure
    {
        private IWordMeasure _inner;
        private double _factor;

        public ScaledWordMeasure(IWordMeasure inner, double factor)
        {
            Set(inner, factor);
        }

        /// <summary>1.95.0: reuse one scaled measure for repeated scoring at a changing cap size.</summary>
        internal void Set(IWordMeasure inner, double factor)
        {
            _inner = inner;
            _factor = factor > 0.0 && !double.IsNaN(factor) ? factor : 1.0;
        }

        public double SpaceWidth
        {
            get { return _inner == null ? 0.0 : _inner.SpaceWidth * _factor; }
        }

        public double Measure(string word)
        {
            return _inner == null ? 0.0 : _inner.Measure(word) * _factor;
        }

        public double RowWidth(string row)
        {
            if (_inner == null)
            {
                return 0.0;
            }

            var exact = _inner as IRowMeasure;
            if (exact != null)
            {
                return exact.RowWidth(row) * _factor;
            }

            if (string.IsNullOrEmpty(row))
            {
                return 0.0;
            }

            var parts = row.Split(' ');
            var width = 0.0;
            for (var i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                {
                    width += _inner.SpaceWidth * _factor;
                }

                width += _inner.Measure(parts[i]) * _factor;
            }

            return width;
        }
    }

    /// <summary>Room on one surface, in metres.</summary>
    public struct SurfaceCapacity
    {
        public double Width;
        public double Height;
        public double RowHeight;
        public int MaxRows;

        public SurfaceCapacity(double width, double height, double rowHeight, int maxRows)
        {
            Width = width;
            Height = height;
            RowHeight = rowHeight;
            MaxRows = maxRows;
        }

        public int RowLimit
        {
            get
            {
                if (RowHeight <= 0.0)
                {
                    return Math.Max(1, MaxRows);
                }

                // The epsilon stops 0.3 m / 0.1 m from becoming 2 rows through rounding.
                var byHeight = (int)Math.Floor(Height / RowHeight + 1e-6);
                return Math.Max(1, Math.Min(Math.Max(1, MaxRows), byHeight));
            }
        }
    }

    /// <summary>A block of words that fitted on one surface.</summary>
    public sealed class TextPage
    {
        public int FirstWord;
        public int WordCount;
        public int FirstLine;
        public int LastLine;
        public List<string> Rows = new List<string>();

        /// <summary>Words on each row, so a phrase can be shown row by row as cues land.</summary>
        public List<int> RowWords = new List<int>();

        /// <summary>Width of each row in metres, for the on-screen overlap test.</summary>
        public List<double> RowWidths = new List<double>();

        public bool IsEmpty
        {
            get { return WordCount <= 0 || Rows.Count == 0; }
        }

        public string AllText
        {
            get { return string.Join(" ", Rows.ToArray()); }
        }

        public override string ToString()
        {
            return "words " + FirstWord + "+" + WordCount + " rows=" + Rows.Count + " [" +
                   string.Join(" | ", Rows.ToArray()) + "]";
        }
    }

    /// <summary>
    /// Greedy word fitting onto one surface: fill a row, then the next row, until the
    /// surface runs out of width or rows. A lyric line always starts a new row.
    /// </summary>
    public static class SurfaceFitter
    {
        public static TextPage Fit(IList<WordToken> words, int start, SurfaceCapacity capacity, IWordMeasure measure)
        {
            return Fit(words, start, capacity, measure, 1.0);
        }

        public static TextPage Fit(IList<WordToken> words, int start, SurfaceCapacity capacity,
            IWordMeasure measure, double tolerance)
        {
            var page = new TextPage { FirstWord = start, FirstLine = -1, LastLine = -1 };
            if (words == null || measure == null || start < 0 || start >= words.Count ||
                capacity.Width <= 0.0 || capacity.RowHeight <= 0.0)
            {
                return page;
            }

            var rowLimit = capacity.RowLimit;
            var width = capacity.Width * (tolerance <= 0.0 ? 1.0 : tolerance);
            var space = Math.Max(0.0, measure.SpaceWidth);
            var rowMeasure = measure as IRowMeasure;
            var rows = new List<string>(rowLimit);
            var rowWords = new List<int>(rowLimit);
            var rowWidths = new List<double>(rowLimit);
            var row = new List<string>(4);
            var rowWidth = 0.0;
            var line = words[start].Line;
            var firstLine = line;
            var i = start;

            while (i < words.Count && rows.Count < rowLimit)
            {
                var token = words[i];

                // One page is one sung line. A page that ran into the next line put those
                // words up early, and took them down again at the line change: that is what
                // made the words move and repeat in the level.
                if (token.Line != firstLine)
                {
                    break;
                }

                if (token.Line != line && row.Count > 0)
                {
                    rows.Add(WordSplitter.Join(row, 0, row.Count));
                    rowWords.Add(row.Count);
                    rowWidths.Add(rowWidth);
                    row.Clear();
                    rowWidth = 0.0;
                    line = token.Line;
                    if (rows.Count >= rowLimit)
                    {
                        break;
                    }
                }

                line = token.Line;
                var wordWidth = measure.Measure(token.Text);
                var rowWidthWithWord = row.Count == 0
                    ? wordWidth
                    : rowWidth + space + wordWidth;
                if (rowMeasure != null)
                {
                    rowWidthWithWord = row.Count == 0
                        ? rowMeasure.RowWidth(token.Text)
                        : rowMeasure.RowWidth(WordSplitter.Join(row, 0, row.Count) + " " + token.Text);
                }

                if (row.Count > 0 && rowWidthWithWord > width)
                {
                    rows.Add(WordSplitter.Join(row, 0, row.Count));
                    rowWords.Add(row.Count);
                    rowWidths.Add(rowWidth);
                    row.Clear();
                    rowWidth = 0.0;
                    if (rows.Count >= rowLimit)
                    {
                        break;
                    }

                    // Same word again on the next row; it is not consumed yet.
                    continue;
                }

                row.Add(token.Text);
                rowWidth = rowWidthWithWord;
                i++;
            }

            if (row.Count > 0 && rows.Count < rowLimit)
            {
                rows.Add(WordSplitter.Join(row, 0, row.Count));
                rowWords.Add(row.Count);
                rowWidths.Add(rowWidth);
            }

            page.Rows = rows;
            page.RowWords = rowWords;
            page.RowWidths = rowWidths;
            page.WordCount = Math.Max(0, i - start);
            page.FirstLine = words[start].Line;
            page.LastLine = words[Math.Max(start, i - 1)].Line;
            return page;
        }

        /// <summary>Fill surface after surface, in song order, until the words or the surfaces run out.</summary>
        public static List<TextPage> Plan(IList<WordToken> words, IList<SurfaceCapacity> surfaces, IWordMeasure measure)
        {
            var pages = new List<TextPage>();
            if (words == null || surfaces == null || measure == null || words.Count == 0)
            {
                return pages;
            }

            var cursor = 0;
            for (var s = 0; s < surfaces.Count; s++)
            {
                if (cursor >= words.Count)
                {
                    break;
                }

                var page = Fit(words, cursor, surfaces[s], measure);
                if (page.WordCount <= 0)
                {
                    break;
                }

                pages.Add(page);
                cursor += page.WordCount;
            }

            return pages;
        }
    }
}
