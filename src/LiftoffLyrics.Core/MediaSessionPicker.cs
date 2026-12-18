using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>What the player is doing with the audio. Higher value wins.</summary>
    public enum MediaPlaybackState
    {
        Unknown = 0,
        Stopped = 1,
        Paused = 2,
        Playing = 3
    }

    /// <summary>
    /// Shared playback priority rules. The source that holds the audio wins:
    /// playing beats paused, and paused beats stopped. Older files with no state
    /// line treat "playing=0" as paused so the words are held, not dropped.
    /// </summary>
    public static class MediaPlayback
    {
        public static MediaPlaybackState Resolve(bool playing, MediaPlaybackState state)
        {
            if (state != MediaPlaybackState.Unknown)
            {
                return state;
            }

            return playing ? MediaPlaybackState.Playing : MediaPlaybackState.Paused;
        }

        /// <summary>Rank with room for the song/session tie-breaks between states.</summary>
        public static int Rank(MediaPlaybackState state)
        {
            switch (state)
            {
                case MediaPlaybackState.Playing:
                    return 3000;
                case MediaPlaybackState.Paused:
                    return 2000;
                default:
                    return 1000;
            }
        }

        public static MediaPlaybackState FromName(string value)
        {
            var text = (value ?? string.Empty).Trim();
            if (string.Equals(text, "playing", StringComparison.OrdinalIgnoreCase))
            {
                return MediaPlaybackState.Playing;
            }

            if (string.Equals(text, "paused", StringComparison.OrdinalIgnoreCase))
            {
                return MediaPlaybackState.Paused;
            }

            if (string.Equals(text, "stopped", StringComparison.OrdinalIgnoreCase))
            {
                return MediaPlaybackState.Stopped;
            }

            return MediaPlaybackState.Unknown;
        }

        public static string Name(MediaPlaybackState state)
        {
            switch (state)
            {
                case MediaPlaybackState.Playing:
                    return "playing";
                case MediaPlaybackState.Paused:
                    return "paused";
                case MediaPlaybackState.Stopped:
                    return "stopped";
                default:
                    return "unknown";
            }
        }

        /// <summary>Windows.Media.Control playback status values.</summary>
        public static MediaPlaybackState FromWinRt(int status)
        {
            switch (status)
            {
                case 4:
                    return MediaPlaybackState.Playing;
                case 5:
                    return MediaPlaybackState.Paused;
                case 2:
                    return MediaPlaybackState.Stopped;
                default:
                    return MediaPlaybackState.Unknown;
            }
        }

        /// <summary>True for a site name, advert or loading placeholder with no song.</summary>
        public static bool IsPlaceholderTitle(string title)
        {
            if (string.IsNullOrEmpty(title))
            {
                return true;
            }

            var text = title.Trim();
            if (text.Length == 0)
            {
                return true;
            }

            if (IsPlaceholderWord(text))
            {
                return true;
            }

            var cut = LastSiteCut(text);
            if (cut > 0)
            {
                var before = text.Substring(0, cut).Trim();
                if (IsPlaceholderWord(before))
                {
                    return true;
                }
            }

            return false;
        }

        private static int LastSiteCut(string text)
        {
            var cut = text.LastIndexOf(" - ", StringComparison.Ordinal);
            if (cut < 0)
            {
                cut = text.LastIndexOf(" | ", StringComparison.Ordinal);
            }

            if (cut < 0)
            {
                return -1;
            }

            var tail = text.Substring(cut + 3).Trim();
            if (IsSiteName(tail))
            {
                return cut;
            }

            return -1;
        }

        private static bool IsSiteName(string text)
        {
            string[] sites =
            {
                "youtube", "youtube music", "spotify", "soundcloud", "deezer", "tidal",
                "bandcamp", "pandora", "amazon music", "apple music"
            };
            for (var i = 0; i < sites.Length; i++)
            {
                if (string.Equals(text, sites[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsPlaceholderWord(string text)
        {
            string[] words =
            {
                "unknown", "unknown title", "no title", "advertisement", "ad", "ads", "advert",
                "spotify", "spotify free", "spotify premium", "youtube", "youtube music",
                "music", "loading", "connecting", "new tab", "google chrome", "chrome",
                "edge", "firefox"
            };
            for (var i = 0; i < words.Length; i++)
            {
                if (string.Equals(text, words[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>One Windows media session, as much as the picker needs to know.</summary>
    public struct MediaSessionCandidate
    {
        public string Id;
        public string Title;
        public string Artist;
        public bool Playing;

        /// <summary>Explicit player state. Unknown falls back to Playing/Paused.</summary>
        public MediaPlaybackState PlaybackState;

        public bool HasTitle
        {
            get { return !string.IsNullOrEmpty(Title); }
        }

        public bool HasRealTitle
        {
            get { return HasTitle && !MediaPlayback.IsPlaceholderTitle(Title); }
        }

        public string SongKey
        {
            get { return HasTitle ? TitleClean.Key(Artist, Title) : string.Empty; }
        }
    }

    /// <summary>
    /// Picks the Windows media session to follow when more than one player reports.
    /// Priority by what holds the audio: playing beats paused, paused beats stopped.
    /// When two sessions have the same state, a real song title beats an advert or
    /// site placeholder, then the one already used for the current song wins, then
    /// the last session used. This keeps two open players from swapping the song
    /// back and forth.
    /// </summary>
    public sealed class MediaSessionPicker
    {
        private struct CachedSongKey
        {
            public string Artist;
            public string Title;
            public string Key;
        }

        private readonly CachedSongKey[] _keyCache = new CachedSongKey[16];
        private int _keyCount;

        public string LastSessionId { get; private set; }
        public string LastSongKey { get; private set; }

        public MediaSessionPicker()
        {
            LastSessionId = string.Empty;
            LastSongKey = string.Empty;
        }

        /// <summary>The index of the chosen candidate, or -1 when the list is empty.</summary>
        public int Choose(IList<MediaSessionCandidate> candidates)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return -1;
            }

            var best = -1;
            var bestRank = -1;
            var chosenKey = string.Empty;
            var chosenReal = false;
            for (var i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                var key = SongKeyFor(candidate);
                var sameSong = key.Length > 0 && LastSongKey.Length > 0 &&
                               string.Equals(key, LastSongKey, StringComparison.Ordinal);
                var sameSession = LastSessionId.Length > 0 &&
                                  string.Equals(candidate.Id ?? string.Empty, LastSessionId, StringComparison.Ordinal);
                var realTitle = candidate.HasRealTitle;

                var rank = MediaPlayback.Rank(MediaPlayback.Resolve(candidate.Playing, candidate.PlaybackState));
                if (sameSong)
                {
                    rank += 100;
                }

                if (sameSession)
                {
                    rank += 10;
                }

                if (realTitle)
                {
                    rank += 1;
                }

                if (rank > bestRank)
                {
                    bestRank = rank;
                    best = i;
                    chosenKey = key;
                    chosenReal = realTitle;
                }
            }

            var chosen = candidates[best];
            if (!string.IsNullOrEmpty(chosen.Id))
            {
                LastSessionId = chosen.Id;
            }

            if (chosenReal && chosenKey.Length > 0)
            {
                LastSongKey = chosenKey;
            }

            return best;
        }

        /// <summary>
        /// The song key for one candidate, cached by artist and title. 1.78.0: the media
        /// thread calls Choose twice a second with the same sessions, so the cleaning work
        /// runs once per song instead of once per poll. The key is the same as
        /// MediaSessionCandidate.SongKey.
        /// </summary>
        private string SongKeyFor(MediaSessionCandidate candidate)
        {
            if (!candidate.HasTitle)
            {
                return string.Empty;
            }

            var artist = candidate.Artist ?? string.Empty;
            var title = candidate.Title ?? string.Empty;
            for (var i = 0; i < _keyCount; i++)
            {
                var cached = _keyCache[i];
                if (string.Equals(cached.Title, title, StringComparison.Ordinal) &&
                    string.Equals(cached.Artist, artist, StringComparison.Ordinal))
                {
                    return cached.Key;
                }
            }

            var key = TitleClean.Key(artist, title);
            if (_keyCount >= _keyCache.Length)
            {
                _keyCount = 0;
            }

            _keyCache[_keyCount++] = new CachedSongKey
            {
                Artist = artist,
                Title = title,
                Key = key
            };
            return key;
        }
    }
}
