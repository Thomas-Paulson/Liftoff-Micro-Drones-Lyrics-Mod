using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// How well two song names agree, from 0 (nothing alike) to 1 (the same words). Used only
    /// for the last lookup tier, after the exact name and the title alone found nothing. The
    /// three-second length rule still applies, so a fuzzy name with the wrong length is never
    /// used.
    /// </summary>
    public static class LyricMatch
    {
        /// <summary>The least score a fuzzy name needs. Below this the words are not used.</summary>
        public const double FuzzyThreshold = 0.62;

        /// <summary>How alike two names are, 0 to 1.</summary>
        public static double NameScore(string candidateArtist, string candidateTitle, string artist, string title)
        {
            var ct = TitleClean.Normalize(TitleClean.Clean(candidateTitle));
            var t = TitleClean.Normalize(TitleClean.Clean(title));
            if (ct.Length == 0 || t.Length == 0)
            {
                return 0.0;
            }

            // 1.121.0: containment alone is not enough for the fuzzy tier either. "Hello"
            // must not match "Hello Goodbye" when the extra words are a different title.
            if ((ct.IndexOf(t, StringComparison.Ordinal) >= 0 ||
                 t.IndexOf(ct, StringComparison.Ordinal) >= 0) &&
                !NameMatch.TitleAgrees(candidateTitle, artist, title))
            {
                return 0.0;
            }

            var titleScore = Similarity(ct, t);
            var ca = TitleClean.Normalize(TitleClean.CleanArtist(candidateArtist));
            var a = TitleClean.Normalize(TitleClean.CleanArtist(artist));
            if (ca.Length == 0 || a.Length == 0)
            {
                // One side names no artist: the title carries the match.
                return titleScore;
            }

            var artistScore = Similarity(ca, a);
            return titleScore * 0.75 + artistScore * 0.25;
        }

        /// <summary>
        /// 1.156.25: how close a local lyric file name is to the playing song, used only to
        /// list the closest names when no file matched. It never makes a match.
        /// </summary>
        public static double ClosestScore(string candidateTitle, string artist, string title)
        {
            var file = TitleClean.Normalize(TitleClean.Clean(candidateTitle));
            var track = TitleClean.Normalize(TitleClean.Clean(title));
            if (file.Length == 0 || track.Length == 0)
            {
                return 0.0;
            }

            var score = Similarity(file, track);
            var a = TitleClean.Normalize(TitleClean.CleanArtist(artist));
            if (a.Length > 0 && file.IndexOf(a, StringComparison.Ordinal) >= 0)
            {
                score += 0.2;
            }

            return score;
        }

        /// <summary>True when the names are close enough for the fuzzy tier.</summary>
        public static bool FuzzyNamesMatch(string candidateArtist, string candidateTitle, string artist, string title)
        {
            return NameScore(candidateArtist, candidateTitle, artist, title) >= FuzzyThreshold &&
                   ArtistsAgree(candidateArtist, artist);
        }

        /// <summary>
        /// A different singer is a different recording, even when the title is the same:
        /// "Hello" by Adele is not "Hello" by Lionel Richie. One side with no artist passes.
        /// </summary>
        private static bool ArtistsAgree(string candidateArtist, string artist)
        {
            var ca = TitleClean.Normalize(TitleClean.CleanArtist(candidateArtist));
            var a = TitleClean.Normalize(TitleClean.CleanArtist(artist));
            if (ca.Length == 0 || a.Length == 0)
            {
                return true;
            }

            return Similarity(ca, a) >= 0.35;
        }

        /// <summary>
        /// The fuzzy choice: the closest name that also fits the track length within three
        /// seconds. A timed set wins over a plain one, then the closest length.
        /// </summary>
        public static LyricPickResult ChooseFuzzy(IList<LyricCandidate> records, double trackDuration,
            string artist, string title)
        {
            var result = new LyricPickResult { TrackDuration = trackDuration };
            if (records == null || records.Count == 0)
            {
                result.Reason = "no record";
                return result;
            }

            var best = -1;
            var bestScore = double.MinValue;
            var trackKnown = trackDuration > 1.0;
            for (var i = 0; i < records.Count; i++)
            {
                var record = records[i];
                if (string.IsNullOrEmpty(record.Text))
                {
                    result.RejectedEmpty++;
                    continue;
                }

                var name = NameScore(record.Artist, record.Title, artist, title);
                if (name < FuzzyThreshold || !ArtistsAgree(record.Artist, artist))
                {
                    result.RejectedByName++;
                    continue;
                }

                // With no track length (a browser title), the names decide; the 3 s rule
                // applies again as soon as a player reports a length.
                if (trackKnown && !LyricPick.LengthMatches(record.Duration, trackDuration))
                {
                    result.RejectedByLength++;
                    continue;
                }

                var score = name * 50.0 + (record.Timed ? 20.0 : 0.0) -
                            (trackKnown ? Math.Abs(record.Duration - trackDuration) : 0.0);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            if (best < 0)
            {
                result.Reason = "no fuzzy match";
                return result;
            }

            result.Found = true;
            result.Record = records[best];
            result.Reason = "fuzzy match";
            return result;
        }

        /// <summary>
        /// Word overlap plus a character score. "Pumped Up Kicks (Radio Edit)" and
        /// "Pumped Up Kicks" share every word; "Pumped Up Kicks" and "Pumped Up Kicks Live"
        /// share most of them.
        /// </summary>
        private static double Similarity(string left, string right)
        {
            if (left == right)
            {
                return 1.0;
            }

            if (left.Length == 0 || right.Length == 0)
            {
                return 0.0;
            }

            if (left.IndexOf(right, StringComparison.Ordinal) >= 0 ||
                right.IndexOf(left, StringComparison.Ordinal) >= 0)
            {
                return 0.9;
            }

            var a = left.Split(' ');
            var b = right.Split(' ');
            var shared = 0;
            for (var i = 0; i < a.Length; i++)
            {
                for (var j = 0; j < b.Length; j++)
                {
                    if (string.Equals(a[i], b[j], StringComparison.Ordinal))
                    {
                        shared++;
                        break;
                    }
                }
            }

            var words = shared / (double)Math.Max(a.Length, b.Length);
            var letters = CharacterScore(left, right);
            return Math.Max(words, letters * 0.8);
        }

        /// <summary>Dice score on character pairs: a typo still scores high.</summary>
        private static double CharacterScore(string left, string right)
        {
            if (left.Length < 2 || right.Length < 2)
            {
                return 0.0;
            }

            var pairs = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < left.Length - 1; i++)
            {
                var pair = left.Substring(i, 2);
                int count;
                pairs.TryGetValue(pair, out count);
                pairs[pair] = count + 1;
            }

            var hits = 0;
            for (var i = 0; i < right.Length - 1; i++)
            {
                var pair = right.Substring(i, 2);
                int count;
                if (!pairs.TryGetValue(pair, out count) || count <= 0)
                {
                    continue;
                }

                pairs[pair] = count - 1;
                hits++;
            }

            return 2.0 * hits / (left.Length - 1 + right.Length - 1);
        }
    }
}
