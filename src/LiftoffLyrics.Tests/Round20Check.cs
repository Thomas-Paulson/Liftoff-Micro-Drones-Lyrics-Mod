using System;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.132.0 round 20 bug hunt 7 fixes. One offline check for each finding:
    /// Edge multi-tab and custom profile titles, Chrome Incognito titles, and
    /// real names that start with a number in brackets.
    /// </summary>
    internal static class Round20Check
    {
        public static void Run()
        {
            Program.Section("round 20 bug hunt 7 fixes (1.132.0)");
            CheckEdgeMultiTabAndProfile();
            CheckChromeIncognito();
            CheckNumberedNamesKept();
        }

        private static void CheckEdgeMultiTabAndProfile()
        {
            string artist;
            string title;
            string site;
            var oneMore = BrowserTitle.TryParse(
                "Get Lucky - YouTube and 1 more page - Personal - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == string.Empty && title == "Get Lucky" && site == "youtube";
            var manyMore = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube and 16 more pages - InPrivate - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var musicMany = BrowserTitle.TryParse(
                "Get Lucky - Daft Punk - YouTube Music and 2 more pages - Personal - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube music";
            var customProfile = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Thomas - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var ok = oneMore && manyMore && musicMany && customProfile &&
                     BrowserTitle.LooksLikeMusicTab("Get Lucky - YouTube and 1 more page - Personal - Microsoft\u200b Edge") &&
                     BrowserTitle.LooksLikeMusicTab("Daft Punk - Get Lucky - YouTube and 16 more pages - InPrivate - Microsoft\u200b Edge") &&
                     BrowserTitle.LooksLikeMusicTab("Daft Punk - Get Lucky - YouTube - Thomas - Microsoft\u200b Edge") &&
                     BrowserTitle.IsPlayingTitle("\u25b6 Daft Punk - Get Lucky - YouTube and 16 more pages - Personal - Microsoft\u200b Edge", "youtube") &&
                     !BrowserTitle.IsPlayingTitle("Daft Punk - Get Lucky - YouTube and 16 more pages - Personal - Microsoft\u200b Edge", "youtube") &&
                     BrowserTitle.IsPlayingTitle("\u25b6 Daft Punk - Get Lucky - YouTube - Thomas - Microsoft\u200b Edge", "youtube") &&
                     !BrowserTitle.IsPlayingTitle("Daft Punk - Get Lucky - YouTube - Thomas - Microsoft\u200b Edge", "youtube") &&
                     !BrowserTitle.TryParse("Get Lucky - YouTube and 16 more pages - Random Site",
                         out artist, out title, out site) &&
                     !BrowserTitle.LooksLikeMusicTab("Why Spotify stock fell - The Verge and 3 more pages - Personal - Microsoft\u200b Edge") &&
                     !BrowserTitle.LooksLikeMusicTab("YouTube changes its rules - BBC News and 2 more pages - InPrivate - Microsoft\u200b Edge");
            Program.Check(ok,
                "M1: Edge multi-tab titles (and 1 more page and and 16 more pages) and custom profile names parse to the right artist and song, playing titles count and paused ones do not, and plain non-music tabs are still rejected");
        }

        private static void CheckChromeIncognito()
        {
            string artist;
            string title;
            string site;
            var youtube = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Google Chrome (Incognito)",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var music = BrowserTitle.TryParse(
                "Get Lucky - Daft Punk - YouTube Music - Google Chrome (Incognito)",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube music";
            var spotify = BrowserTitle.TryParse(
                "Get Lucky - Daft Punk | Spotify - Google Chrome (Incognito)",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "spotify";
            var ok = youtube && music && spotify &&
                     BrowserTitle.LooksLikeMusicTab("Daft Punk - Get Lucky - YouTube - Google Chrome (Incognito)") &&
                     BrowserTitle.IsPlayingTitle("\u25b6 Daft Punk - Get Lucky - YouTube - Google Chrome (Incognito)", "youtube") &&
                     !BrowserTitle.IsPlayingTitle("Daft Punk - Get Lucky - YouTube - Google Chrome (Incognito)", "youtube") &&
                     !BrowserTitle.LooksLikeMusicTab("Why Spotify stock fell - The Verge - Google Chrome (Incognito)") &&
                     !BrowserTitle.LooksLikeMusicTab("YouTube changes its rules - BBC News - Google Chrome (Incognito)");
            Program.Check(ok,
                "M2: real Chrome Incognito titles parse to the right artist and song and count as music tabs, playing titles count, paused ones do not, and plain Chrome Incognito tabs are still rejected");
        }

        private static void CheckNumberedNamesKept()
        {
            string artist;
            string title;
            string site;
            var nineteen = BrowserTitle.TryParse(
                "(1999) Song - Artist - YouTube Music",
                out artist, out title, out site) &&
                title == "(1999) Song" && artist == "Artist" && site == "youtube music";
            var days = BrowserTitle.TryParse(
                "(500) Days - The Offspring - YouTube Music",
                out artist, out title, out site) &&
                title == "(500) Days" && artist == "The Offspring" && site == "youtube music";
            var band = BrowserTitle.TryParse(
                "(500) Band - Song - YouTube",
                out artist, out title, out site) &&
                artist == "(500) Band" && title == "Song" && site == "youtube";
            var vlc = PlayerTitle.TryParse(
                "(500) Days - The Offspring - VLC media player", "vlc",
                out artist, out title) &&
                artist == "(500) Days" && title == "The Offspring";
            var counter = BrowserTitle.TryParse(
                "(1) \u25b6 Artist - Song - YouTube",
                out artist, out title, out site) &&
                artist == "Artist" && title == "Song" && site == "youtube";
            var counterTwo = BrowserTitle.TryParse(
                "(12) \u25b6 Song - YouTube Music",
                out artist, out title, out site) &&
                title == "Song" && artist == string.Empty && site == "youtube music";
            var marked = BrowserTitle.TryParse(
                "(1) \u25b6 Daft Punk - Get Lucky - YouTube - Google Chrome",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var player = PlayerTitle.TryParse(
                "(1) \u25b6 Artist - Song - VLC media player", "vlc",
                out artist, out title) &&
                artist == "Artist" && title == "Song";
            var ok = nineteen && days && band && vlc && counter && counterTwo && marked && player &&
                     BrowserTitle.StripTitleCounter("(1999) Song") == "(1999) Song" &&
                     BrowserTitle.StripTitleCounter("(500) Days") == "(500) Days" &&
                     BrowserTitle.StripTitleCounter("(12) Song") == "(12) Song" &&
                     BrowserTitle.StripTitleCounter("(1) Song") == "(1) Song" &&
                     BrowserTitle.StripTitleCounter("(999) Song") == "(999) Song" &&
                     BrowserTitle.HasPlayMark("(1) \u25b6 Song - YouTube") &&
                     BrowserTitle.HasPlayMark("(12) \u25b6 Song - YouTube") &&
                     BrowserTitle.HasPauseOrStopMark("(500) \u23f8 Song - YouTube");
            Program.Check(ok,
                "M3: real names that start with a number in brackets keep their prefix, including short 1-2 digit names, while a clear tab counter before a play or pause mark is still removed and mark checks work with a kept counter of any length");
        }
    }
}
