using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// One tube path of one glyph: the centre line the glass follows, in glyph units
    /// (x = 0..width, y = 0..1 of the capital letter height).
    /// </summary>
    public sealed class NeonStroke
    {
        public Vec3[] Points;
        public double Length;

        public static NeonStroke From(List<Vec3> points)
        {
            var stroke = new NeonStroke { Points = points.ToArray() };
            var length = 0.0;
            for (var i = 1; i < stroke.Points.Length; i++)
            {
                length += (stroke.Points[i] - stroke.Points[i - 1]).Length;
            }

            stroke.Length = length;
            return stroke;
        }
    }

    /// <summary>One letter as a neon shop would bend it: a small number of tube paths.</summary>
    public sealed class NeonGlyph
    {
        public char Code;
        public double Width;
        public NeonStroke[] Strokes;

        public double TubeLength
        {
            get
            {
                var sum = 0.0;
                for (var i = 0; i < Strokes.Length; i++)
                {
                    sum += Strokes[i].Length;
                }

                return sum;
            }
        }
    }

    /// <summary>
    /// The stroke table, read from a small data file so shapes can be added later without a
    /// code change. Unknown characters are reported, never guessed.
    /// </summary>
    public sealed class NeonGlyphSet
    {
        /// <summary>Gap between glyphs, as a fraction of the cap height.</summary>
        public const double DefaultTracking = 0.18;

        /// <summary>Width of a word gap, as a fraction of the cap height.</summary>
        public const double DefaultSpace = 0.30;

        /// <summary>Subdivision of one curve command. Six segments reads as a smooth bend.</summary>
        private const int CurveSegments = 6;

        private readonly Dictionary<char, NeonGlyph> _glyphs = new Dictionary<char, NeonGlyph>(96);
        private readonly List<char> _order = new List<char>(96);
        private readonly List<string> _problems = new List<string>();

        public double SpaceWidth = DefaultSpace;
        public double Tracking = DefaultTracking;
        public string Source = string.Empty;

        public int Count
        {
            get { return _glyphs.Count; }
        }

        public IList<char> Codes
        {
            get { return _order; }
        }

        /// <summary>Lines the parser could not use, one short text each. Empty for a good file.</summary>
        public IList<string> Problems
        {
            get { return _problems; }
        }

        public bool TryGet(char code, out NeonGlyph glyph)
        {
            return _glyphs.TryGetValue(code, out glyph);
        }

        /// <summary>Advance in glyph units: the glyph's own width plus the tracking gap.</summary>
        public double Advance(char code)
        {
            if (code == ' ')
            {
                return SpaceWidth + Tracking;
            }

            NeonGlyph glyph;
            return _glyphs.TryGetValue(code, out glyph) ? glyph.Width + Tracking : SpaceWidth * 0.6;
        }

        /// <summary>
        /// Width of a whole word in glyph units (cap heights). The same number the surface
        /// fitter uses, so a neon word never grows past the wall it was fitted to.
        /// </summary>
        public double MeasureText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0.0;
            }

            var width = 0.0;
            for (var i = 0; i < text.Length; i++)
            {
                var length = CharacterLength(text, i);
                if (length == 2)
                {
                    // One emoji or other surrogate pair is one unknown gap, not two.
                    width += SpaceWidth * 0.6;
                    i++;
                    continue;
                }

                var code = char.ToUpperInvariant(text[i]);
                if (code == '\n' || code == '\r')
                {
                    continue;
                }

                width += Advance(code);
            }

            // No gap after the last letter.
            return Math.Max(0.0, width - Tracking);
        }

        /// <summary>Every character the table has no glyph for, once each. Empty means all known.</summary>
        public string MissingCharacters(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var missing = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < text.Length; i++)
            {
                var length = CharacterLength(text, i);
                if (length == 2)
                {
                    var pair = text.Substring(i, 2);
                    if (seen.Add(pair))
                    {
                        missing.Add(pair);
                    }

                    i++;
                    continue;
                }

                var code = char.ToUpperInvariant(text[i]);
                if (code == ' ' || code == '\n' || code == '\r' || code == '\t')
                {
                    continue;
                }

                if (!_glyphs.ContainsKey(code) && seen.Add(code.ToString()))
                {
                    missing.Add(code.ToString());
                }
            }

            return string.Concat(missing.ToArray());
        }

        /// <summary>Length of one text element: two for a valid surrogate pair, otherwise one.</summary>
        public static int CharacterLength(string text, int index)
        {
            if (text == null || index < 0 || index >= text.Length)
            {
                return 1;
            }

            return char.IsHighSurrogate(text[index]) && index + 1 < text.Length &&
                   char.IsLowSurrogate(text[index + 1]) ? 2 : 1;
        }

        public static NeonGlyphSet Load(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return null;
            }

            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception)
            {
                return null;
            }

            var set = Parse(text);
            set.Source = path;
            return set.Count > 0 ? set : null;
        }

        /// <summary>
        /// Read the stroke table. One glyph per line:
        /// <code>
        /// A 0.66 : M 0.02 0 L 0.33 1 L 0.64 0 ; M 0.14 0.36 L 0.52 0.36
        /// SPACE 0.30
        /// </code>
        /// A stroke is a list of M (move), L (straight) and C (curve, two control points).
        /// Lines that start with # are notes, and blank lines are skipped.
        /// </summary>
        public static NeonGlyphSet Parse(string text)
        {
            var set = new NeonGlyphSet();
            if (string.IsNullOrEmpty(text))
            {
                return set;
            }

            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                var line = lines[lineIndex].Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                // The last colon starts the strokes: a glyph whose own code is ':' works too.
                var split = line.LastIndexOf(':');
                string header;
                string body;
                if (split < 0)
                {
                    header = line;
                    body = string.Empty;
                }
                else
                {
                    header = line.Substring(0, split).Trim();
                    body = line.Substring(split + 1).Trim();
                }

                var head = header.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (head.Length < 2)
                {
                    set._problems.Add("line " + (lineIndex + 1) + ": no width");
                    continue;
                }

                double width;
                if (!double.TryParse(head[1], NumberStyles.Float, CultureInfo.InvariantCulture, out width) ||
                    double.IsNaN(width) || double.IsInfinity(width) || width < 0.0 || width > 1000.0)
                {
                    set._problems.Add("line " + (lineIndex + 1) + ": width is not a usable number");
                    continue;
                }

                if (string.Equals(head[0], "SPACE", StringComparison.OrdinalIgnoreCase))
                {
                    set.SpaceWidth = Math.Max(0.05, width);
                    continue;
                }

                if (string.Equals(head[0], "TRACKING", StringComparison.OrdinalIgnoreCase))
                {
                    set.Tracking = Math.Max(0.0, width);
                    continue;
                }

                if (head[0].Length != 1)
                {
                    set._problems.Add("line " + (lineIndex + 1) + ": code must be one character");
                    continue;
                }

                var problemsBefore = set._problems.Count;
                var strokes = ParseStrokes(body, set, lineIndex + 1);
                if (strokes.Count == 0)
                {
                    // One message per line: a stroke that failed already said why.
                    if (set._problems.Count == problemsBefore)
                    {
                        set._problems.Add("line " + (lineIndex + 1) + ": no strokes");
                    }

                    continue;
                }

                var code = char.ToUpperInvariant(head[0][0]);
                var glyph = new NeonGlyph
                {
                    Code = code,
                    Width = Math.Max(0.02, width),
                    Strokes = strokes.ToArray()
                };

                if (!set._glyphs.ContainsKey(code))
                {
                    set._order.Add(code);
                }

                set._glyphs[code] = glyph;
            }

            return set;
        }

        private static List<NeonStroke> ParseStrokes(string body, NeonGlyphSet set, int lineNumber)
        {
            var strokes = new List<NeonStroke>(3);
            if (body.Length == 0)
            {
                return strokes;
            }

            var chunks = body.Split(';');
            for (var s = 0; s < chunks.Length; s++)
            {
                var tokens = chunks[s].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length == 0)
                {
                    continue;
                }

                var points = new List<Vec3>(16);
                var i = 0;
                var bad = false;
                while (i < tokens.Length && !bad)
                {
                    var command = tokens[i].ToUpperInvariant();
                    i++;
                    if (command == "M" || command == "L")
                    {
                        double x, y;
                        if (i + 1 >= tokens.Length || !TryNumber(tokens, i, out x) || !TryNumber(tokens, i + 1, out y))
                        {
                            bad = true;
                            break;
                        }

                        i += 2;
                        points.Add(new Vec3(x, y, 0.0));
                    }
                    else if (command == "C")
                    {
                        double x1, y1, x2, y2, x, y;
                        if (i + 5 >= tokens.Length ||
                            !TryNumber(tokens, i, out x1) || !TryNumber(tokens, i + 1, out y1) ||
                            !TryNumber(tokens, i + 2, out x2) || !TryNumber(tokens, i + 3, out y2) ||
                            !TryNumber(tokens, i + 4, out x) || !TryNumber(tokens, i + 5, out y))
                        {
                            bad = true;
                            break;
                        }

                        i += 6;

                        // A curve needs a point to start from.
                        var from = points.Count > 0 ? points[points.Count - 1] : new Vec3(0, 0, 0);
                        for (var step = 1; step <= CurveSegments; step++)
                        {
                            var t = (double)step / CurveSegments;
                            var u = 1.0 - t;
                            var px = u * u * u * from.X + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x;
                            var py = u * u * u * from.Y + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y;
                            points.Add(new Vec3(px, py, 0.0));
                        }
                    }
                    else
                    {
                        bad = true;
                    }
                }

                if (bad)
                {
                    set.Problems.Add("line " + lineNumber + ": stroke " + (s + 1) + " has a bad command");
                    continue;
                }

                if (points.Count >= 2)
                {
                    strokes.Add(NeonStroke.From(points));
                }
            }

            return strokes;
        }

        private static bool TryNumber(string[] tokens, int index, out double value)
        {
            return double.TryParse(tokens[index], NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   !double.IsNaN(value) && !double.IsInfinity(value) && Math.Abs(value) <= 10000.0;
        }
    }

    /// <summary>
    /// Word width as the neon table sees it, in metres. Used instead of the text measure when
    /// the words are tubes, so the surface fitter leaves room for the real sign.
    /// </summary>
    public sealed class NeonMeasure : IWordMeasure, IRowMeasure
    {
        private readonly NeonGlyphSet _set;
        private readonly double _capHeight;

        public NeonMeasure(NeonGlyphSet set, double capHeight)
        {
            _set = set;
            _capHeight = Math.Max(0.001, capHeight);
        }

        public double SpaceWidth
        {
            get { return _set.SpaceWidth * _capHeight; }
        }

        public double Measure(string word)
        {
            return string.IsNullOrEmpty(word) ? 0.0 : _set.MeasureText(word) * _capHeight;
        }

        public double RowWidth(string row)
        {
            return Measure(row);
        }
    }
}
