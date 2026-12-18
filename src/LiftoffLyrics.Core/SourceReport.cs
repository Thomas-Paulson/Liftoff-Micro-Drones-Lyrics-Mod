using System;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// One line that says what the mod would see: the player, the route, the song, the
    /// position and whether it is live, the lyric file and its fit. SourceCheck prints this
    /// once a second, so the proof is the same text the panel and the log use.
    /// </summary>
    public static class SourceReport
    {
        public static string Line(SourceReading reading, string lyricFile, string fit)
        {
            var app = !string.IsNullOrEmpty(reading.SourceLabel)
                ? reading.SourceLabel.Trim()
                : MediaSourceLabel.ForApp(reading.App);
            if (app.Length == 0)
            {
                app = "none";
            }

            var title = string.IsNullOrEmpty(reading.Title) ? "-" : reading.Title;
            var artist = string.IsNullOrEmpty(reading.Artist) ? "-" : reading.Artist;
            var position = reading.HasPosition
                ? reading.Position.ToString("0.0", CultureInfo.InvariantCulture) + " s (live)"
                : "none (own clock)";
            var lyric = string.IsNullOrEmpty(lyricFile) ? "none" : lyricFile;
            var fitText = string.IsNullOrEmpty(fit) ? "no fit yet" : fit;

            return "app=" + app +
                   " | route=" + SourceReading.RouteName(reading.Route) +
                   " | title=" + title +
                   " | artist=" + artist +
                   " | position=" + position +
                   " | lyric=" + lyric +
                   " | fit=" + fitText;
        }

        /// <summary>The short line the Numpad 5 panel shows.</summary>
        public static string PanelLine(string app, SourceRoute route, bool positionLive, bool manual)
        {
            var name = route == SourceRoute.LocalFile
                ? MediaSourceLabel.LocalFile
                : MediaSourceLabel.ForApp(app);
            if (name.Length == 0)
            {
                name = route == SourceRoute.BrowserTitle ? "a window" : "no player";
            }

            var position = manual && (route == SourceRoute.Manual || route == SourceRoute.None)
                ? "manual start at 0:00"
                : (positionLive ? "position live" : "position on our own clock");
            if (route == SourceRoute.LocalFile)
            {
                return name + ", " + position;
            }

            return name + ", " + SourceReading.RouteName(route) + ", " + position;
        }
    }
}
