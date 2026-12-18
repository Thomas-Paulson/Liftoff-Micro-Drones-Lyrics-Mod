using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>One candidate spot the scanner found, as plain numbers for the grader.</summary>
    public struct GradeInput
    {
        public Vec3 Point;
        public double Score;
        public double Clear;
        public double Facing;
        public double Distance;
        public double Width;
        public double FreeWidth;
        public double CapHeight;
        public double BaseHeight;
        public bool Valid;
        public bool Overlaps;
        public string Kind;
    }

    /// <summary>One ranked spot for one upcoming word.</summary>
    public struct GradeSpot
    {
        public int Rank;
        public double Score;
        public Vec3 Point;
        public double Distance;
        public bool Fits;
        public bool Overlaps;
        public string Note;
    }

    /// <summary>The ranked list of available spots for one upcoming word.</summary>
    public sealed class WordGrade
    {
        public string Word = string.Empty;
        public int Line = -1;
        public List<GradeSpot> Spots = new List<GradeSpot>(4);
    }

    /// <summary>
    /// Ranks the available positions for the next few words. The scan already scores each
    /// surface hit; this adds how well the word fits the free width, the clear share, the
    /// facing and whether the spot overlaps a word that is already up.
    /// </summary>
    public static class PositionGrader
    {
        public const int DefaultTop = 4;

        public static WordGrade Rank(string word, int line, IWordMeasure measure,
            IList<GradeInput> candidates, int top = DefaultTop)
        {
            var grade = new WordGrade { Word = word ?? string.Empty, Line = line };
            if (candidates == null || candidates.Count == 0)
            {
                return grade;
            }

            var baseWidth = measure != null && !string.IsNullOrEmpty(word) ? measure.Measure(word) : 0.0;
            var ranked = new List<GradeSpot>(candidates.Count);
            for (var i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!c.Valid)
                {
                    continue;
                }

                var wordWidth = baseWidth;
                if (baseWidth > 0.0 && c.BaseHeight > 0.001 && c.CapHeight > 0.001)
                {
                    wordWidth = baseWidth * (c.CapHeight / c.BaseHeight);
                }

                var fits = true;
                var fit = 1.0;
                if (wordWidth > 0.0 && c.FreeWidth > 0.01 && wordWidth > c.FreeWidth + 0.001)
                {
                    fits = false;
                    fit = Math.Max(0.0, c.FreeWidth / wordWidth);
                }

                var score = c.Score + c.Clear * 0.25 + c.Facing * 0.30 + fit * 0.55;
                score -= Math.Min(2.0, Math.Max(0.0, c.Distance) * 0.02);
                if (c.Overlaps)
                {
                    score -= 0.65;
                }

                var note = string.IsNullOrEmpty(c.Kind) ? "surface" : c.Kind;
                note += c.Overlaps ? ", overlap" : (fits ? ", fits" : ", tight");
                ranked.Add(new GradeSpot
                {
                    Score = score,
                    Point = c.Point,
                    Distance = c.Distance,
                    Fits = fits && !c.Overlaps,
                    Overlaps = c.Overlaps,
                    Note = note
                });
            }

            ranked.Sort((a, b) => b.Score.CompareTo(a.Score));
            var take = Math.Min(Math.Max(1, top), ranked.Count);
            for (var i = 0; i < take; i++)
            {
                var spot = ranked[i];
                spot.Rank = i + 1;
                grade.Spots.Add(spot);
            }

            return grade;
        }

        /// <summary>Short lines for the control window and the debug overlay.</summary>
        public static List<string> Lines(IList<WordGrade> grades)
        {
            var lines = new List<string>(16);
            if (grades == null)
            {
                return lines;
            }

            var inv = CultureInfo.InvariantCulture;
            for (var g = 0; g < grades.Count; g++)
            {
                var grade = grades[g];
                if (grade == null)
                {
                    continue;
                }

                if (grade.Spots.Count == 0)
                {
                    lines.Add((g + 1) + ". " + grade.Word + ": no ranked spot");
                    continue;
                }

                for (var i = 0; i < grade.Spots.Count; i++)
                {
                    var s = grade.Spots[i];
                    var prefix = i == 0 ? (g + 1) + ". " + grade.Word + ": " : "     ";
                    lines.Add(prefix + "#" + s.Rank + " score " + s.Score.ToString("0.00", inv) +
                              " at (" + s.Point.X.ToString("0.0", inv) + ", " +
                              s.Point.Y.ToString("0.0", inv) + ", " +
                              s.Point.Z.ToString("0.0", inv) + ") " +
                              s.Distance.ToString("0.0", inv) + " m " + s.Note);
                }
            }

            return lines;
        }
    }

    /// <summary>
    /// Finds a chorus or hook phrase: a run of two to four words next in the queue that
    /// repeats elsewhere in the song, such as "Pumped Up Kicks". Such a phrase is spawned
    /// together as one large word piece in front of the player.
    /// </summary>
    public static class ChorusPhrases
    {
        public const int MinWords = 2;
        public const int MaxWords = 4;
        public const int MinLetters = 8;

        public static int MatchAt(LyricTrack track, IList<WordToken> window, int cursor)
        {
            if (track == null || window == null || cursor < 0 || cursor >= window.Count)
            {
                return 0;
            }

            var first = window[cursor];
            if (first.Line < 0 || first.Line >= track.Count)
            {
                return 0;
            }

            // 1.142.0: a line with exact word timing is placed word by word. Grouping a
            // repeated phrase into one chorus block would hide those exact word times.
            if (CueSheet.HasExactWordTimes(track, first.Line))
            {
                return 0;
            }

            var run = new List<string>(MaxWords);
            var best = 0;
            var index = cursor;
            var letters = 0;
            while (index < window.Count && run.Count < MaxWords && window[index].Line == first.Line)
            {
                var text = Normalize(window[index].Text);
                if (text.Length == 0)
                {
                    break;
                }

                run.Add(text);
                letters += text.Length;
                index++;
                if (run.Count >= MinWords && letters >= MinLetters)
                {
                    if (CountOccurrences(track, run) >= 2 && run.Count > best)
                    {
                        best = run.Count;
                    }
                }
            }

            return best;
        }

        private static int CountOccurrences(LyricTrack track, List<string> phrase)
        {
            var count = 0;
            for (var l = 0; l < track.Count; l++)
            {
                var words = track.Lines[l].Words;
                if (words == null || words.Length < phrase.Count)
                {
                    continue;
                }

                for (var i = 0; i + phrase.Count <= words.Length; i++)
                {
                    var same = true;
                    for (var k = 0; k < phrase.Count; k++)
                    {
                        if (!string.Equals(Normalize(words[i + k]), phrase[k], StringComparison.Ordinal))
                        {
                            same = false;
                            break;
                        }
                    }

                    if (same)
                    {
                        count++;
                        i += phrase.Count - 1;
                    }
                }
            }

            return count;
        }

        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var c = char.ToLowerInvariant(text[i]);
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }
    }
}
