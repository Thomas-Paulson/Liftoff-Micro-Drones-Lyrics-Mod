using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Short, clear names for the player that supplies the song. The label never invents
    /// a song title: it only names the app or the music site that Windows or the window
    /// title actually reported.
    /// </summary>
    public static class MediaSourceLabel
    {
        public const string LocalFile = "Local file";
        public const string YouTubeMusic = "YouTube Music";

        /// <summary>True for the browsers that can play YouTube or YouTube Music.</summary>
        public static bool IsBrowser(string app)
        {
            var text = (app ?? string.Empty).ToLowerInvariant();
            return text.Contains("chrome") || text.Contains("chromium") ||
                   text.Contains("msedge") || text.Contains("edge") ||
                   text.Contains("firefox") || text.Contains("brave") ||
                   text.Contains("opera") || text.Contains("vivaldi");
        }

        /// <summary>The short player name from an app id, path or process name.</summary>
        public static string ForApp(string app)
        {
            if (string.IsNullOrEmpty(app))
            {
                return string.Empty;
            }

            var text = app.Trim();
            if (text.Length == 0)
            {
                return string.Empty;
            }

            var lower = text.ToLowerInvariant();
            if (lower.Contains("liftoff lyrics local") || lower == "music folder" || lower == "local file")
            {
                return LocalFile;
            }

            if (lower.StartsWith("youtube (", StringComparison.Ordinal) || lower == "youtube music" ||
                lower == "youtube")
            {
                return text;
            }

            if (lower.Contains("spotify"))
            {
                return "Spotify";
            }

            if (lower.Contains("chrome") || lower.Contains("chromium"))
            {
                return "Chrome";
            }

            if (lower.Contains("msedge") || lower.Contains("edge"))
            {
                return "Edge";
            }

            if (lower.Contains("firefox"))
            {
                return "Firefox";
            }

            if (lower.Contains("brave"))
            {
                return "Brave";
            }

            if (lower.Contains("opera"))
            {
                return "Opera";
            }

            if (lower.Contains("vivaldi"))
            {
                return "Vivaldi";
            }

            if (lower.Contains("vlc"))
            {
                return "VLC";
            }

            if (lower.Contains("music.ui") || lower.Contains("groove") ||
                lower.Contains("wmplayer") || lower.Contains("media player"))
            {
                return "Media Player";
            }

            return SourceReading.AppName(text);
        }

        /// <summary>
        /// The short source label for a session. <paramref name="site"/> comes from a
        /// matching browser window title when one is known; an empty site leaves the
        /// browser name alone instead of guessing YouTube.
        /// </summary>
        public static string ForSession(string app, string title, string artist, string site)
        {
            var baseLabel = ForApp(app);
            if (baseLabel.Length == 0)
            {
                return string.Empty;
            }

            if (baseLabel == LocalFile || baseLabel == "Spotify")
            {
                return baseLabel;
            }

            if (!IsBrowser(app))
            {
                return baseLabel;
            }

            var lowerSite = (site ?? string.Empty).Trim().ToLowerInvariant();
            if (lowerSite.Contains("youtube music") || lowerSite.Contains("music.youtube"))
            {
                return YouTubeMusic;
            }

            if (lowerSite.Contains("youtube"))
            {
                return "YouTube (" + baseLabel + ")";
            }

            if (lowerSite.Contains("spotify"))
            {
                return "Spotify";
            }

            return baseLabel;
        }

        /// <summary>
        /// The label for a snapshot. A known site wins; otherwise the app name is used.
        /// A stored label is kept only when the app itself gives no name.
        /// </summary>
        public static string Resolve(string app, string title, string artist, string storedLabel, string site)
        {
            var label = ForSession(app, title, artist, site);
            if (label.Length > 0)
            {
                return label;
            }

            if (!string.IsNullOrEmpty(storedLabel))
            {
                return storedLabel.Trim();
            }

            return ForApp(app);
        }

        /// <summary>A short second line for the control status file and app.</summary>
        public static string ShortDetail(SourceRoute route, bool positionLive, bool manual)
        {
            if (route == SourceRoute.LocalFile)
            {
                return "local file";
            }

            if (route == SourceRoute.Manual || manual)
            {
                return "manual keys";
            }

            if (route == SourceRoute.None)
            {
                return "no player";
            }

            var routeName = route == SourceRoute.BrowserTitle ? "window title" : "media session";
            return routeName + ", " + (positionLive ? "position live" : "own clock");
        }
    }
}
