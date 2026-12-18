using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;
using Windows.Media.Control;

namespace LiftoffLyrics.SourceCheck
{
    /// <summary>
    /// The same Windows media session the mod reads, through the .NET Framework WinRT
    /// bridge. This is the live proof that Spotify, Chrome, Edge, Firefox and YouTube Music
    /// expose the playing song and its position on this PC.
    /// </summary>
    internal sealed class WinRtMedia
    {
        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private string _lastSession;

        /// <summary>Why the session could not be read, or empty.</summary>
        public string Problem { get; private set; }

        public bool Open()
        {
            try
            {
                if (_manager == null)
                {
                    _manager = GlobalSystemMediaTransportControlsSessionManager.RequestAsync()
                        .AsTask().GetAwaiter().GetResult();
                }

                Problem = string.Empty;
                return _manager != null;
            }
            catch (Exception exception)
            {
                Problem = exception.GetType().Name + ": " + exception.Message;
                _manager = null;
                return false;
            }
        }

        public SourceReading Read(double unixNow)
        {
            if (!Open())
            {
                return SourceReading.None(unixNow);
            }

            try
            {
                var sessions = _manager.GetSessions();
                var session = Choose(sessions);
                if (session == null)
                {
                    return SourceReading.None(unixNow);
                }

                var playback = session.GetPlaybackInfo();
                var playing = playback != null &&
                              playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

                var timeline = session.GetTimelineProperties();
                var properties = session.TryGetMediaPropertiesAsync().AsTask().GetAwaiter().GetResult();
                var app = session.SourceAppUserModelId ?? string.Empty;

                var position = 0.0;
                var duration = 0.0;
                var hasPosition = false;
                if (timeline != null)
                {
                    position = Math.Max(0.0, timeline.Position.TotalSeconds);
                    duration = Math.Max(0.0, timeline.EndTime.TotalSeconds);
                    var updated = timeline.LastUpdatedTime;
                    hasPosition = updated != DateTimeOffset.MinValue || position > 0.01;
                    if (hasPosition && playing && updated != DateTimeOffset.MinValue)
                    {
                        var elapsed = (DateTimeOffset.UtcNow - updated).TotalSeconds;
                        if (elapsed > 0.0 && elapsed < 30.0)
                        {
                            position += elapsed;
                        }
                    }

                    if (duration > 0.0 && position > duration)
                    {
                        position = duration;
                    }
                }

                var title = properties != null ? (properties.Title ?? string.Empty).Trim() : string.Empty;
                var artist = properties != null ? (properties.Artist ?? string.Empty).Trim() : string.Empty;
                var album = properties != null ? (properties.AlbumTitle ?? string.Empty).Trim() : string.Empty;

                return new SourceReading
                {
                    Route = SourceRoute.MediaSession,
                    Title = title,
                    Artist = artist,
                    Album = album,
                    App = app,
                    Position = hasPosition ? position : -1.0,
                    Duration = duration,
                    Playing = playing,
                    UpdatedUnix = unixNow
                };
            }
            catch (Exception exception)
            {
                Problem = exception.GetType().Name + ": " + exception.Message;
                _manager = null;
                return SourceReading.None(unixNow);
            }
        }

        private GlobalSystemMediaTransportControlsSession Choose(
            IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions)
        {
            if (sessions == null || sessions.Count == 0)
            {
                return null;
            }

            GlobalSystemMediaTransportControlsSession best = null;
            var bestRank = -1;
            var bestRemembered = false;
            for (var i = 0; i < sessions.Count; i++)
            {
                var session = sessions[i];
                var playback = session.GetPlaybackInfo();
                var state = MediaPlaybackState.Stopped;
                if (playback != null)
                {
                    if (playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                    {
                        state = MediaPlaybackState.Playing;
                    }
                    else if (playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)
                    {
                        state = MediaPlaybackState.Paused;
                    }
                }

                var remembered = !string.IsNullOrEmpty(_lastSession) &&
                                 string.Equals(session.SourceAppUserModelId, _lastSession, StringComparison.Ordinal);
                var rank = MediaPlayback.Rank(state) + (remembered ? 10 : 0);
                if (best == null || rank > bestRank)
                {
                    best = session;
                    bestRank = rank;
                    bestRemembered = remembered;
                }
            }

            if (best != null)
            {
                _lastSession = best.SourceAppUserModelId;
            }

            return best;
        }
    }
}
