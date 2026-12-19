using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// One lyric record that could be used: where it came from, whose song it is, how long the
    /// recording it belongs to is, and its text. A record with no length cannot be checked
    /// against the track that is playing.
    /// </summary>
    public struct LyricCandidate
    {
        /// <summary>The record's own id, for the log: "lrclib #123456" or the file name.</summary>
        public string Id;

        public string Artist;
        public string Title;

        /// <summary>Length of the recording this record belongs to, in seconds. 0 = unknown.</summary>
        public double Duration;

        /// <summary>True when the record has time stamps on its lines.</summary>
        public bool Timed;

        /// <summary>Number of lyric lines, when it is known.</summary>
        public int Lines;

        public string Text;
        public string Source;
    }

    /// <summary>How a record's own length compares with the track that is playing.</summary>
    public enum LyricFit
    {
        /// <summary>Both lengths are known and within three seconds.</summary>
        Fit,

        /// <summary>Both lengths are known and further apart than three seconds.</summary>
        WrongLength,

        /// <summary>One side does not give a length, so the fit cannot be proved.</summary>
        UnknownLength
    }

    /// <summary>What the choice found, and why the other records were not used.</summary>
    public sealed class LyricPickResult
    {
        public bool Found;
        public LyricCandidate Record;
        public string Reason = "no record";
        public int RejectedByName;
        public int RejectedByLength;
        public int RejectedEmpty;
        public double TrackDuration;

        /// <summary>The one line the panel shows when nothing fits the track.</summary>
        public string Why()
        {
            return "no match for this track (track " + Math.Round(Math.Max(0.0, TrackDuration)).ToString("0") +
                   " s)";
        }
    }

    /// <summary>
    /// Picks the lyric record that belongs to the track that is playing: the artist and the
    /// title must agree after cleaning, and the record's own length must be within three
    /// seconds of the track's length. A record of the right name but the wrong length is a
    /// different recording, so it is never used. Two records that both fit: the one with
    /// time stamps wins, then the one closest in length.
    /// </summary>
    public static class LyricPick
    {
        /// <summary>How far a record's length may be from the track's length, in seconds.</summary>
        public const double ToleranceSeconds = 3.0;

        /// <summary>True when the two names are the same song, after cleaning.</summary>
        public static bool NamesMatch(string candidateArtist, string candidateTitle, string artist, string title)
        {
            var ct = TitleClean.Compact(TitleClean.Clean(candidateTitle));
            var t = TitleClean.Compact(TitleClean.Clean(title));
            if (ct.Length == 0 || t.Length == 0)
            {
                return false;
            }

            // 1.118.0: a short title inside a different longer title ("Hello" in "Hello Goodbye")
            // is refused. Only exact titles or label/artist extras are accepted. Both sides
            // are cleaned first, so "(Remastered 2011)" and "(Radio Edit)" are labels, not
            // part of the song name.
            if (!NameMatch.TitleAgrees(TitleClean.Clean(candidateTitle), artist, TitleClean.Clean(title)))
            {
                return false;
            }

            var ca = TitleClean.Compact(TitleClean.CleanArtist(candidateArtist));
            var a = TitleClean.Compact(TitleClean.CleanArtist(artist));
            if (ca.Length == 0 || a.Length == 0)
            {
                // One side does not name an artist: the title alone has to decide.
                return true;
            }

            return ca == a || ca.Contains(a) || a.Contains(ca);
        }

        /// <summary>True when the record is from a recording of the same length as the track.</summary>
        public static bool LengthMatches(double recordDuration, double trackDuration)
        {
            if (trackDuration <= 1.0 || recordDuration <= 1.0)
            {
                return false;
            }

            return Math.Abs(recordDuration - trackDuration) <= ToleranceSeconds;
        }

        /// <summary>The same rule, with a reason the panel can show.</summary>
        public static LyricFit Fit(double recordDuration, double trackDuration)
        {
            if (trackDuration <= 1.0 || recordDuration <= 1.0)
            {
                return LyricFit.UnknownLength;
            }

            return Math.Abs(recordDuration - trackDuration) <= ToleranceSeconds
                ? LyricFit.Fit
                : LyricFit.WrongLength;
        }

        public static LyricPickResult Choose(IList<LyricCandidate> records, double trackDuration, string artist,
            string title)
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

                if (!NamesMatch(record.Artist, record.Title, artist, title))
                {
                    result.RejectedByName++;
                    continue;
                }

                // A browser title names no track length: then the name decides, and the
                // three-second rule comes back as soon as a player reports a length.
                if (trackKnown && !LengthMatches(record.Duration, trackDuration))
                {
                    result.RejectedByLength++;
                    continue;
                }

                var score = (record.Timed ? 100.0 : 0.0) -
                            (trackKnown ? Math.Abs(record.Duration - trackDuration) : 0.0);
                if (record.Lines > 0)
                {
                    score += 1.0;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            if (best < 0)
            {
                result.Reason = "no match";
                return result;
            }

            result.Found = true;
            result.Record = records[best];
            result.Reason = "match";
            return result;
        }

        /// <summary>The header we write above a cached lyric, so its length can be checked later.</summary>
        public static string Header(LyricCandidate record)
        {
            return Header(record, 0.0);
        }

        /// <summary>
        /// The same header, plus the track length this set was first found for. That length
        /// is what makes a second run decide without the network.
        /// </summary>
        public static string Header(LyricCandidate record, double trackDuration)
        {
            var total = (int)Math.Round(Math.Max(0.0, record.Duration));
            var minutes = total / 60;
            var seconds = total % 60;
            var header = "[ti:" + Clean(record.Title) + "]\n" +
                         "[ar:" + Clean(record.Artist) + "]\n" +
                         "[length:" + minutes.ToString("00") + ":" + seconds.ToString("00") + "]\n" +
                         "[ll-id:" + Clean(record.Id) + "]\n";
            if (!string.IsNullOrEmpty(record.Source))
            {
                header += "[ll-source:" + Clean(record.Source) + "]\n";
            }

            if (trackDuration > 1.0)
            {
                header += "[ll-track:" + Math.Round(trackDuration).ToString("0") + "]\n";
            }

            return header;
        }

        private static string Clean(string value)
        {
            return (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        /// <summary>
        /// The length of a parsed lyric from its metadata, or from the end of its last line when
        /// the file carries no length tag. 0 means the length cannot be told at all.
        /// </summary>
        public static double RecordedLength(LyricTrack track)
        {
            if (track == null)
            {
                return 0.0;
            }

            if (track.LengthSeconds > 1.0)
            {
                return track.LengthSeconds;
            }

            if (track.Lines.Count > 0)
            {
                var last = track.Lines[track.Lines.Count - 1];
                return last.Start > 1.0 ? last.Start : 0.0;
            }

            return 0.0;
        }

        /// <summary>
        /// The length the file itself states, or 0. The last line's start is not a length:
        /// a three-minute song often has its last line at 3:00, and treating that as the
        /// recording length would reject a good file.
        /// </summary>
        public static double KnownLength(LyricTrack track)
        {
            return track != null && track.LengthSeconds > 1.0 ? track.LengthSeconds : 0.0;
        }

        /// <summary>
        /// A candidate for a lyric file on disk. A cached lookup hit keeps the source and id
        /// written in its header; a plain user file is named as his own lyrics folder.
        /// </summary>
        public static LyricCandidate FileCandidate(string artist, string title, string path, LyricTrack track)
        {
            var cachedSource = !string.IsNullOrEmpty(track.SourceName) || !string.IsNullOrEmpty(track.SourceId);
            return new LyricCandidate
            {
                Id = !string.IsNullOrEmpty(track.SourceId) ? track.SourceId : System.IO.Path.GetFileName(path),
                Artist = string.IsNullOrEmpty(track.Artist) ? artist : track.Artist,
                Title = string.IsNullOrEmpty(track.Title) ? title : track.Title,
                Duration = KnownLength(track),
                Timed = track.HasTimings,
                Lines = track.Count,
                Source = !string.IsNullOrEmpty(track.SourceName) ? track.SourceName
                    : (cachedSource ? "lrclib.net" : "your Lyrics folder")
            };
        }
    }
}
