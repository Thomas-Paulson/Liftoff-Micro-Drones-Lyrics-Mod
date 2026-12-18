using System;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.133.0 round 21 bug hunt 8 fixes. One offline check for each finding:
    /// tab counters versus real numbered names and marks, dash/bullet separators
    /// in artist and song titles, and renamed Edge profile names.
    /// </summary>
    internal static class Round21Check
    {
        public static void Run()
        {
            Program.Section("round 21 bug hunt 8 fixes (1.133.0)");
            CheckCounterAndMarks();
            CheckSeparatorsSplitArtistAndSong();
            CheckRenamedEdgeProfiles();
        }

        private static void CheckCounterAndMarks()
        {
            string artist;
            string title;
            string site;
            var realOne = BrowserTitle.TryParse(
                "(1) Song - YouTube Music", out artist, out title, out site) &&
                title == "(1) Song" && artist == string.Empty && site == "youtube music";
            var realTwelve = BrowserTitle.TryParse(
                "(12) Hits - YouTube Music", out artist, out title, out site) &&
                title == "(12) Hits" && artist == string.Empty && site == "youtube music";
            var realArtist = BrowserTitle.TryParse(
                "(1) Band - Song - YouTube", out artist, out title, out site) &&
                artist == "(1) Band" && title == "Song" && site == "youtube";
            var bigCounter = BrowserTitle.TryParse(
                "(100) \u25b6 Daft Punk - Get Lucky - YouTube", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var noSpace = BrowserTitle.TryParse(
                "(1)Daft Punk - Get Lucky - YouTube", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var plusCounter = BrowserTitle.TryParse(
                "(99+) \u23f8 Song | Spotify", out artist, out title, out site) &&
                title == "Song" && site == "spotify";
            var afterMark = BrowserTitle.TryParse(
                "\u25b6 (1) Daft Punk - Get Lucky - YouTube", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var edgeCounter = BrowserTitle.TryParse(
                "(1) Daft Punk - Get Lucky - YouTube and 2 more pages - Personal - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var player = PlayerTitle.TryParse(
                "(100) \u25b6 Daft Punk - Get Lucky - VLC media player", "vlc",
                out artist, out title) &&
                artist == "Daft Punk" && title == "Get Lucky";
            var ok = realOne && realTwelve && realArtist && bigCounter && noSpace && plusCounter &&
                     afterMark && edgeCounter && player &&
                     BrowserTitle.StripTitleCounter("(12) Hits") == "(12) Hits" &&
                     BrowserTitle.StripTitleCounter("(1) Song") == "(1) Song" &&
                     BrowserTitle.StripTitleCounter("(1)Song") == "Song" &&
                     BrowserTitle.StripTitleCounter("(100) \u25b6 Song") == "\u25b6 Song" &&
                     BrowserTitle.StripTitleCounter("\u25b6 (1) Song") == "\u25b6 Song" &&
                     BrowserTitle.HasPlayMark("(100) \u25b6 Song - YouTube") &&
                     BrowserTitle.HasPlayMark("(1)\u25b6 Song - YouTube") &&
                     BrowserTitle.HasPauseOrStopMark("(100) \u23f8 Song | Spotify") &&
                     BrowserTitle.HasPauseOrStopMark("(99+) \u23f9 Song | Spotify") &&
                     BrowserTitle.HasPlayMark("\u25b6 (1) Song - YouTube") &&
                     !BrowserTitle.HasPauseOrStopMark("(100) Song | Spotify") &&
                     BrowserTitle.IsPlayingTitle("(100) \u25b6 Song - YouTube", "youtube") &&
                     !BrowserTitle.IsPlayingTitle("(100) Song - YouTube", "youtube") &&
                     !BrowserTitle.IsPlayingTitle("(100) \u23f8 Song | Spotify", "spotify");
            Program.Check(ok,
                "M1: real names that start with (1) or (12) keep their prefix, clear tab counters of any size with or without a space, before or after a mark, or with an Edge tab tail are removed, and play, pause and stop mark checks work with a counter");
        }

        private static void CheckSeparatorsSplitArtistAndSong()
        {
            string artist;
            string title;
            string site;
            var enDash = BrowserTitle.TryParse(
                "Daft Punk \u2013 Get Lucky - YouTube", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var emDash = BrowserTitle.TryParse(
                "Daft Punk \u2014 Get Lucky - YouTube", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var figureDash = BrowserTitle.TryParse(
                "Daft Punk \u2015 Get Lucky - YouTube", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var minus = BrowserTitle.TryParse(
                "Daft Punk \u2212 Get Lucky - YouTube", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var middleDot = BrowserTitle.TryParse(
                "Get Lucky \u00b7 Daft Punk | Spotify", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "spotify";
            var bullet = BrowserTitle.TryParse(
                "Get Lucky \u2022 Daft Punk | Spotify", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "spotify";
            var bandDash = BrowserTitle.TryParse(
                "Jay-Z - 99 Problems - YouTube", out artist, out title, out site) &&
                artist == "Jay-Z" && title == "99 Problems" && site == "youtube";
            var vlc = PlayerTitle.TryParse(
                "Daft Punk \u2013 Get Lucky - VLC media player", "vlc",
                out artist, out title) &&
                artist == "Daft Punk" && title == "Get Lucky";
            var spotify = PlayerTitle.TryParse(
                "Get Lucky \u2014 Daft Punk | Spotify", "Spotify",
                out artist, out title) &&
                artist == "Daft Punk" && title == "Get Lucky";
            var ok = enDash && emDash && figureDash && minus && middleDot && bullet && bandDash &&
                     vlc && spotify &&
                     BrowserTitle.StripMarks("A \u2013 B \u2014 C \u00b7 D \u2022 E") ==
                     "A \u2013 B \u2014 C \u00b7 D \u2022 E";
            Program.Check(ok,
                "M2: en, em, figure and minus dashes, middle dots and bullets split the artist and song instead of being replaced with spaces, in browser and player titles, while a dash inside a name stays whole");
        }

        private static void CheckRenamedEdgeProfiles()
        {
            string artist;
            string title;
            string site;
            var apostrophe = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Thomas's profile - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var brackets = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Thomas (Work) - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var hyphen = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Work-Main - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var dotted = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - A.B. - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var longName = "Thomas's Work Profile Number One";
            var longProfile = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - " + longName + " - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var decoration = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Google Chrome - Thomas's profile",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var tooLong = new string('a', 65);
            var ok = apostrophe && brackets && hyphen && dotted && longProfile && decoration &&
                     BrowserTitle.LooksLikeMusicTab(
                         "Daft Punk - Get Lucky - YouTube - Thomas's profile - Microsoft\u200b Edge") &&
                     BrowserTitle.IsPlayingTitle(
                         "\u25b6 Daft Punk - Get Lucky - YouTube - Thomas's profile - Microsoft\u200b Edge", "youtube") &&
                     !BrowserTitle.IsPlayingTitle(
                         "Daft Punk - Get Lucky - YouTube - Thomas's profile - Microsoft\u200b Edge", "youtube") &&
                     !BrowserTitle.TryParse(
                         "Song - YouTube - BBC News - The Verge - Google Chrome",
                         out artist, out title, out site) &&
                     !BrowserTitle.TryParse(
                         "Song - YouTube - BBC News | The Verge - Google Chrome",
                         out artist, out title, out site) &&
                     !BrowserTitle.TryParse(
                         "Daft Punk - Get Lucky - YouTube - " + tooLong + " - Microsoft\u200b Edge",
                         out artist, out title, out site) &&
                     !BrowserTitle.LooksLikeMusicTab(
                         "YouTube changes its rules - BBC News - Microsoft Edge - Thomas's profile");
            Program.Check(ok,
                "M3: renamed Edge profiles with an apostrophe, brackets, a period, an unspaced hyphen or a longer name parse and count as music tabs, while article titles with spaced hyphens or pipes and names over 64 characters are still rejected");
        }
    }
}
