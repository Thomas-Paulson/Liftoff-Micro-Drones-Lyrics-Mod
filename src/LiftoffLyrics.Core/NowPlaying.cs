using System;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// What the Windows media session says is playing. The helper script writes this to
    /// "nowplaying.txt"; the plugin reads it and keeps the time moving with its own clock.
    /// </summary>
    public struct NowPlayingSnapshot
    {
        public string Title;
        public string Artist;
        public string Album;
        public string Source;

        /// <summary>Short player label from the watcher, such as "Spotify" or "Chrome".</summary>
        public string SourceLabel;

        public double Position;
        public double Duration;
        public bool Playing;

        /// <summary>Explicit player state. Unknown falls back to Playing/Paused.</summary>
        public MediaPlaybackState PlaybackState;

        /// <summary>Playback speed from the player. Zero or out of range means 1x.</summary>
        public double PlaybackRate;

        /// <summary>True when the player gave a position. A browser title gives none.</summary>
        public bool HasPosition;

        public double UpdatedUnix;

        public bool HasTitle
        {
            get { return !string.IsNullOrEmpty(Title); }
        }

        public MediaPlaybackState EffectivePlaybackState
        {
            get { return MediaPlayback.Resolve(Playing, PlaybackState); }
        }

        public bool IsFresh(double nowUnix, double maxAgeSeconds)
        {
            return UpdatedUnix > 0.0 && (nowUnix - UpdatedUnix) <= maxAgeSeconds;
        }

        /// <summary>Position in the song now, keeping it moving while the track plays.</summary>
        public double PositionAt(double nowUnix)
        {
            if (!Playing || UpdatedUnix <= 0.0)
            {
                return Position;
            }

            var elapsed = nowUnix - UpdatedUnix;
            if (elapsed <= 0.0)
            {
                return Position;
            }

            // Keep moving for the whole song. A 30 s cap froze the place on long videos and
            // made the lyrics jump back to the old update and loop. Use the player's rate
            // so a faster or slower video keeps its place between reports.
            var rate = PlaybackRate;
            if (double.IsNaN(rate) || rate < 0.05 || rate > 8.0)
            {
                rate = 1.0;
            }

            var position = Position + elapsed * rate;
            if (position < 0.0)
            {
                position = 0.0;
            }

            if (Duration > 0.0 && position > Duration)
            {
                position = Duration;
            }

            return position;
        }
    }

    /// <summary>Read and write the small "key=value" file the media watcher produces.</summary>
    public static class NowPlayingFile
    {
        public const string FileName = "nowplaying.txt";

        /// <summary>
        /// 1.156.45: the first line names the watcher version that wrote the file. An old
        /// or unknown watcher file is ignored instead of trusted.
        /// </summary>
        public const string WatcherMarkerPrefix = "# liftofflyrics-watcher=";

        public static string CurrentWatcherMarker
        {
            get { return WatcherMarkerPrefix + ControlProtocol.AppVersion; }
        }

        public static bool HasCurrentWatcherMarker(string content)
        {
            if (string.IsNullOrEmpty(content))
            {
                return false;
            }

            var firstLine = content;
            var end = content.IndexOfAny(new[] { '\r', '\n' });
            if (end >= 0)
            {
                firstLine = content.Substring(0, end);
            }

            return string.Equals(firstLine.Trim(), CurrentWatcherMarker, StringComparison.Ordinal);
        }

        public static NowPlayingSnapshot Parse(string content)
        {
            var snapshot = new NowPlayingSnapshot();
            if (string.IsNullOrEmpty(content))
            {
                return snapshot;
            }

            var positionSeen = false;
            var positionValid = false;
            var hasPositionKey = false;
            var hasPosition = false;
            var stateSeen = false;
            var lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                var equals = line.IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }

                var key = line.Substring(0, equals).Trim().ToLowerInvariant();
                var value = line.Substring(equals + 1).Trim();
                switch (key)
                {
                    case "title":
                        snapshot.Title = value;
                        break;
                    case "artist":
                        snapshot.Artist = value;
                        break;
                    case "album":
                        snapshot.Album = value;
                        break;
                    case "source":
                    case "app":
                        snapshot.Source = value;
                        break;
                    case "source_label":
                        snapshot.SourceLabel = value;
                        break;
                    case "position":
                        double positionValue;
                        positionValid = TryToDouble(value, out positionValue);
                        snapshot.Position = positionValid ? positionValue : 0.0;
                        positionSeen = true;
                        break;
                    case "rate":
                    case "playbackrate":
                        snapshot.PlaybackRate = ToDouble(value);
                        break;
                    case "duration":
                        snapshot.Duration = ToDouble(value);
                        break;
                    case "playing":
                        snapshot.Playing = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
                        break;
                    case "state":
                    case "playbackstate":
                        snapshot.PlaybackState = MediaPlayback.FromName(value);
                        stateSeen = true;
                        break;
                    case "hasposition":
                        hasPositionKey = true;
                        hasPosition = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
                        break;
                    case "updated":
                        snapshot.UpdatedUnix = ToDouble(value);
                        break;
                }
            }

            // An older file has no hasposition line: a position line then means a real one.
            // A missing, non-numeric or non-finite position (NaN, Infinity) is not a real one.
            snapshot.HasPosition = hasPositionKey
                ? hasPosition && (!positionSeen || positionValid)
                : positionSeen && positionValid;
            if (stateSeen && snapshot.PlaybackState != MediaPlaybackState.Unknown)
            {
                snapshot.Playing = snapshot.PlaybackState == MediaPlaybackState.Playing;
            }
            else
            {
                snapshot.PlaybackState = MediaPlayback.Resolve(snapshot.Playing, MediaPlaybackState.Unknown);
            }

            return snapshot;
        }

        public static string Format(NowPlayingSnapshot snapshot)
        {
            var culture = CultureInfo.InvariantCulture;
            return CurrentWatcherMarker + "\n" +
                   "title=" + snapshot.Title + "\n" +
                   "artist=" + snapshot.Artist + "\n" +
                   "album=" + snapshot.Album + "\n" +
                   "source=" + snapshot.Source + "\n" +
                   "source_label=" + (snapshot.SourceLabel ?? string.Empty) + "\n" +
                   "position=" + snapshot.Position.ToString("0.000", culture) + "\n" +
                   "duration=" + snapshot.Duration.ToString("0.000", culture) + "\n" +
                   "rate=" + (snapshot.PlaybackRate > 0.0 ? snapshot.PlaybackRate : 1.0)
                       .ToString("0.###", culture) + "\n" +
                   "playing=" + (snapshot.Playing ? "1" : "0") + "\n" +
                   "state=" + MediaPlayback.Name(snapshot.EffectivePlaybackState) + "\n" +
                   "hasposition=" + (snapshot.HasPosition ? "1" : "0") + "\n" +
                   "updated=" + snapshot.UpdatedUnix.ToString("0.000", culture) + "\n";
        }

        private static double ToDouble(string value)
        {
            double parsed;
            return TryToDouble(value, out parsed) ? parsed : 0.0;
        }

        private static bool TryToDouble(string value, out double parsed)
        {
            parsed = 0.0;
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            var text = value.Trim();
            // Accept a comma decimal from an older watcher or a translated tool when there is no dot.
            if (text.IndexOf(',') >= 0 && text.IndexOf('.') < 0)
            {
                text = text.Replace(',', '.');
            }

            double number;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
            {
                return false;
            }

            if (double.IsNaN(number) || double.IsInfinity(number))
            {
                return false;
            }

            parsed = number;
            return true;
        }
    }

    /// <summary>
    /// Picks the media snapshot the words should follow. The watcher script's fresh
    /// playback position wins over the direct read for the same song, because a browser
    /// can name the song without giving a usable position through the in-process read.
    /// Priority by what holds the audio: playing beats paused, and paused beats stopped.
    /// A paused or ad-only background tab must not replace a playing song's words.
    /// </summary>
    public static class MediaPick
    {
        /// <summary>The watcher writes twice a second; a position this fresh is usable.</summary>
        public const double PositionFreshSeconds = 3.0;

        /// <summary>A title this fresh still names the song, even while paused.</summary>
        public const double TitleFreshSeconds = 10.0;

        /// <summary>True when two snapshots clean to the same artist and title.</summary>
        public static bool SameSong(NowPlayingSnapshot a, NowPlayingSnapshot b)
        {
            if (!a.HasTitle || !b.HasTitle)
            {
                return false;
            }

            var ka = TitleClean.Key(a.Artist, a.Title);
            var kb = TitleClean.Key(b.Artist, b.Title);
            return ka.Length > 0 && string.Equals(ka, kb, StringComparison.Ordinal);
        }

        /// <summary>True when the snapshot names a real song, not an advert or placeholder.</summary>
        public static bool HasRealTitle(NowPlayingSnapshot snapshot)
        {
            if (!snapshot.HasTitle)
            {
                return false;
            }

            string cleanArtist;
            string cleanTitle;
            TitleClean.ArtistAndTitle(snapshot.Artist, snapshot.Title, snapshot.SourceLabel ?? string.Empty,
                out cleanArtist, out cleanTitle);
            return cleanTitle.Length > 0 && !LyricConductor.IsPlaceholder(cleanTitle);
        }

        /// <summary>Direct read, watcher file, wall clock: choose one snapshot.</summary>
        public static NowPlayingSnapshot Choose(NowPlayingSnapshot direct, NowPlayingSnapshot script,
            double unixNow, out bool usedScript)
        {
            return Choose(direct, script, unixNow, new NowPlayingSnapshot(), out usedScript);
        }

        /// <summary>
        /// The same choice with the song already in use. When two readers report a
        /// different playing song, the reader that still has the current song wins, so two
        /// open players cannot swap the words back and forth. A paused or stopped background
        /// title never beats a playing source, and an ad-only title never replaces a song.
        /// </summary>
        public static NowPlayingSnapshot Choose(NowPlayingSnapshot direct, NowPlayingSnapshot script,
            double unixNow, NowPlayingSnapshot current, out bool usedScript)
        {
            usedScript = false;
            var directReal = HasRealTitle(direct);
            var scriptReal = HasRealTitle(script);
            var directState = MediaPlayback.Resolve(direct.Playing, direct.PlaybackState);
            var scriptState = MediaPlayback.Resolve(script.Playing, script.PlaybackState);
            var currentReal = HasRealTitle(current);
            var currentState = MediaPlayback.Resolve(current.Playing, current.PlaybackState);
            var scriptTitleFresh = script.HasTitle && script.IsFresh(unixNow, TitleFreshSeconds);
            var scriptPositionFresh = script.HasPosition && scriptState == MediaPlaybackState.Playing &&
                                      script.IsFresh(unixNow, PositionFreshSeconds);

            if (!directReal)
            {
                if (scriptReal && scriptTitleFresh)
                {
                    // A paused/stopped background tab must not clear the words of the
                    // playing source while it is still the current song.
                    if (scriptState != MediaPlaybackState.Playing && currentReal &&
                        currentState == MediaPlaybackState.Playing && !SameSong(script, current))
                    {
                        return current;
                    }

                    usedScript = true;
                    return script;
                }

                if (direct.HasTitle)
                {
                    return direct;
                }

                if (scriptTitleFresh)
                {
                    usedScript = true;
                    return script;
                }

                return new NowPlayingSnapshot();
            }

            var same = SameSong(direct, script);
            if (scriptReal && scriptTitleFresh && scriptPositionFresh &&
                (same || !direct.HasPosition || directState != MediaPlaybackState.Playing))
            {
                usedScript = true;
                return script;
            }

            if (scriptReal && scriptTitleFresh)
            {
                if (scriptState > directState)
                {
                    usedScript = true;
                    return script;
                }

                if (scriptState == directState)
                {
                    if (!same && currentReal && SameSong(script, current) && !SameSong(direct, current))
                    {
                        usedScript = true;
                        return script;
                    }

                    return direct;
                }
            }

            return direct;
        }
    }

    /// <summary>Unix time helper so the core stays free of Unity.</summary>
    public static class UnixTime
    {
        public static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static double Now()
        {
            return (DateTime.UtcNow - Epoch).TotalSeconds;
        }

        public static double From(DateTime time)
        {
            return (time.ToUniversalTime() - Epoch).TotalSeconds;
        }
    }
}
