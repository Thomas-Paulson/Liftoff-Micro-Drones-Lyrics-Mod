using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Builds the snapshot for a song file played by the mod. The position is the real
    /// AudioSource time, and the rate follows the same 1.67.0 rule as every other source.
    /// </summary>
    public static class LocalPlayback
    {
        public const string SourceName = "Liftoff Lyrics local music";

        public static NowPlayingSnapshot Snapshot(string trackName, double position, double duration,
            bool playing, double rate, double unixNow)
        {
            // 1.161.59: one name rule for the song list and the played song. A leading
            // track number ("01 - ") is not part of the artist, so "01 - Daft Punk - Get
            // Lucky" keeps both real names.
            string title;
            string artist;
            SongName.Split(trackName, out title, out artist);

            if (double.IsNaN(position) || double.IsInfinity(position) || position < 0.0)
            {
                position = 0.0;
            }

            if (double.IsNaN(duration) || double.IsInfinity(duration) || duration < 0.0)
            {
                duration = 0.0;
            }

            if (duration > 0.0 && position > duration)
            {
                position = duration;
            }

            // 1.161.59: a local song that has stopped at its own end is finished. Report
            // no song and no position, so the companion app clears its "Song:" line and
            // playback time instead of keeping the last song's name and length.
            if (!playing && duration > 0.0 && position >= duration - 0.05)
            {
                return new NowPlayingSnapshot { UpdatedUnix = unixNow };
            }

            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = artist,
                Album = string.Empty,
                Source = SourceName,
                SourceLabel = MediaSourceLabel.LocalFile,
                Position = position,
                Duration = duration,
                PlaybackRate = NormalizeRate(rate),
                Playing = playing,
                HasPosition = true,
                UpdatedUnix = unixNow
            };
        }

        /// <summary>Same rule as 1.67.0: a missing or bad rate is 1x.</summary>
        public static double NormalizeRate(double rate)
        {
            if (double.IsNaN(rate) || double.IsInfinity(rate) || rate < 0.05 || rate > 8.0)
            {
                return 1.0;
            }

            return rate;
        }
    }
}
