using System;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.116.0: keys and the quiet length hint for per-recording offsets. A recording key is
    /// the cleaned artist and title plus the audio length rounded to a 5 s bucket. The old
    /// song-only key is still read as a fallback, so existing LyricOffsets.txt lines keep
    /// working. The length hint never changes timing; it only tells the companion app that
    /// the audio and lyric file lengths differ.
    /// </summary>
    public static class OffsetKey
    {
        public const double LengthBucketSeconds = 5.0;
        public const double MinLengthSeconds = 1.0;
        public const double LengthHintSeconds = 3.0;
        public const string LengthHint = "Length differs; align if line one is off.";

        /// <summary>True when the player or local file gave a usable recording length.</summary>
        public static bool HasLength(double audioLength)
        {
            return !double.IsNaN(audioLength) && !double.IsInfinity(audioLength) &&
                   audioLength > MinLengthSeconds;
        }

        /// <summary>The cleaned artist and title key, the same as earlier releases.</summary>
        public static string Song(string artist, string title)
        {
            return TitleClean.Key(artist, title);
        }

        /// <summary>Nearest 5 s length bucket, or 0 when the length is unknown.</summary>
        public static double LengthBucket(double audioLength)
        {
            if (!HasLength(audioLength))
            {
                return 0.0;
            }

            var bucket = Math.Round(audioLength / LengthBucketSeconds, MidpointRounding.AwayFromZero) *
                         LengthBucketSeconds;
            return bucket < LengthBucketSeconds ? LengthBucketSeconds : bucket;
        }

        /// <summary>
        /// A readable recording key: song key plus the length bucket, for example
        /// <c>artist|title|240</c>. With no usable length the old song key is returned.
        /// </summary>
        public static string Recording(string artist, string title, double audioLength)
        {
            var song = Song(artist, title);
            if (song.Length == 0)
            {
                return string.Empty;
            }

            var bucket = LengthBucket(audioLength);
            if (bucket <= 0.0)
            {
                return song;
            }

            return song + "|" + bucket.ToString("0", CultureInfo.InvariantCulture);
        }

        /// <summary>True when a key is a recording key with a length bucket on the end.</summary>
        public static bool IsRecordingKey(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            var last = key.LastIndexOf('|');
            if (last <= 0 || last >= key.Length - 1)
            {
                return false;
            }

            double value;
            return double.TryParse(key.Substring(last + 1), NumberStyles.Float,
                       CultureInfo.InvariantCulture, out value) &&
                   value >= LengthBucketSeconds && Math.Abs(value % LengthBucketSeconds) < 1e-9;
        }

        /// <summary>
        /// Length of the lyric file: its [length:] tag when it has one, else the end of its
        /// last timed line. Plain untimed text and empty tracks give 0, so no hint is shown.
        /// </summary>
        public static double LyricLength(LyricTrack track)
        {
            if (track == null || !track.HasTimings || track.Lines == null || track.Lines.Count == 0)
            {
                return 0.0;
            }

            if (!double.IsNaN(track.LengthSeconds) && !double.IsInfinity(track.LengthSeconds) &&
                track.LengthSeconds > MinLengthSeconds)
            {
                return track.LengthSeconds;
            }

            var end = track.Duration;
            return !double.IsNaN(end) && !double.IsInfinity(end) && end > MinLengthSeconds ? end : 0.0;
        }

        /// <summary>
        /// True when both lengths are known and differ by more than 3 s. This is only a hint;
        /// it never computes or applies an offset.
        /// </summary>
        public static bool NeedsAlignHint(double audioLength, LyricTrack track, out double difference)
        {
            difference = 0.0;
            if (!HasLength(audioLength))
            {
                return false;
            }

            var lyric = LyricLength(track);
            if (lyric <= MinLengthSeconds)
            {
                return false;
            }

            difference = Math.Abs(audioLength - lyric);
            return difference > LengthHintSeconds + 1e-9;
        }
    }
}
