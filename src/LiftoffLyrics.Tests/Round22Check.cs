using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.134.0 round 22 bug hunt 9 fixes. One offline check for each finding:
    /// real numbered names after a mark or Edge tail, clear plus counters and the
    /// lookup fallback for plain counters, middle dots inside names, headline-like
    /// profile segments, and extra profile punctuation.
    /// </summary>
    internal static class Round22Check
    {
        public static void Run()
        {
            Program.Section("round 22 bug hunt 9 fixes (1.134.0)");
            CheckNumberedNamesAfterMarkOrEdge();
            CheckPlainCountersAndLookupFallback();
            CheckMiddleDotsStayInNames();
            CheckHeadlineProfilesRejected();
            CheckExtraProfilePunctuation();
        }

        private static void CheckNumberedNamesAfterMarkOrEdge()
        {
            string artist;
            string title;
            string site;
            var edgeProblems = BrowserTitle.TryParse(
                "(99) Problems - YouTube and 1 more page - Personal - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == string.Empty && title == "(99) Problems" && site == "youtube";
            var edgeHours = BrowserTitle.TryParse(
                "(24) Hours - YouTube and 2 more pages - Personal - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == string.Empty && title == "(24) Hours" && site == "youtube";
            var edgeBand = BrowserTitle.TryParse(
                "(100) Band - Song - YouTube and 1 more page - Personal - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "(100) Band" && title == "Song" && site == "youtube";
            var edgeMusic = BrowserTitle.TryParse(
                "(100) Years - Artist - YouTube Music and 2 more pages - Personal - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Artist" && title == "(100) Years" && site == "youtube music";
            var markedYoutube = BrowserTitle.TryParse(
                "\u25b6 (100) Years - Artist - YouTube",
                out artist, out title, out site) &&
                artist == "(100) Years" && title == "Artist" && site == "youtube";
            var markedMusic = BrowserTitle.TryParse(
                "\u23f8 (24) Hours - Artist - YouTube Music",
                out artist, out title, out site) &&
                artist == "Artist" && title == "(24) Hours" && site == "youtube music";
            var markedPlayer = PlayerTitle.TryParse(
                "\u25b6 (100) Years - VLC media player", "vlc",
                out artist, out title) &&
                artist == string.Empty && title == "(100) Years";
            var ok = edgeProblems && edgeHours && edgeBand && edgeMusic && markedYoutube &&
                     markedMusic && markedPlayer &&
                     BrowserTitle.StripTitleCounter("(99) Problems") == "(99) Problems" &&
                     BrowserTitle.StripTitleCounter("(100) Years") == "(100) Years" &&
                     BrowserTitle.StripTitleCounter("(24) Hours") == "(24) Hours" &&
                     BrowserTitle.StripTitleCounter("\u25b6 (100) Years") == "\u25b6 (100) Years" &&
                     BrowserTitle.HasPlayMark("(100) \u25b6 Song - YouTube") &&
                     BrowserTitle.HasPlayMark("\u25b6 (100) Song - YouTube") &&
                     BrowserTitle.HasPauseOrStopMark("(99+) \u23f8 Song | Spotify") &&
                     BrowserTitle.HasPauseOrStopMark("\u23f8 (100) Song | Spotify") &&
                     !BrowserTitle.HasPlayMark("(100) Years - YouTube");
            Program.Check(ok,
                "M1: real numbered names such as (99) Problems, (100) Years and (24) Hours keep their prefix after a mark or in an Edge multi-tab window, and play, pause and stop mark checks still work with a counter before or after them");
        }

        private static void CheckPlainCountersAndLookupFallback()
        {
            string artist;
            string title;
            string site;
            var plusMusic = BrowserTitle.TryParse(
                "(99+) Song - YouTube Music", out artist, out title, out site) &&
                artist == string.Empty && title == "Song" && site == "youtube music";
            var plusSpotify = BrowserTitle.TryParse(
                "(99+) Song | Spotify", out artist, out title, out site) &&
                title == "Song" && site == "spotify";
            var noSpaceThree = BrowserTitle.TryParse(
                "(100)Song - YouTube Music", out artist, out title, out site) &&
                title == "Song" && site == "youtube music";
            var plainThree = BrowserTitle.TryParse(
                "(100) Song - YouTube Music", out artist, out title, out site) &&
                title == "(100) Song" && site == "youtube music";
            var forms = TitleClean.SearchTitles("(100) Song");
            var fullFirst = forms.Count >= 2 && forms[0] == "(100) Song";
            var hasClean = false;
            for (var i = 0; i < forms.Count; i++)
            {
                if (forms[i] == "Song")
                {
                    hasClean = true;
                }
            }

            var realForms = TitleClean.SearchTitles("(99) Problems");
            var realFullFirst = realForms.Count >= 2 && realForms[0] == "(99) Problems";
            var hasRealClean = false;
            for (var i = 0; i < realForms.Count; i++)
            {
                if (realForms[i] == "Problems")
                {
                    hasRealClean = true;
                }
            }

            var ok = plusMusic && plusSpotify && noSpaceThree && plainThree &&
                     BrowserTitle.StripTitleCounter("(99+) Song") == "Song" &&
                     fullFirst && hasClean && realFullFirst && hasRealClean;
            Program.Check(ok,
                "M2: (99+) and an unspaced (100) counter are removed, while a plain (100) Song keeps the real-name title and the lyric lookup tries both the full title and Song without the leading counter");
        }

        private static void CheckMiddleDotsStayInNames()
        {
            string artist;
            string title;
            string site;
            var beyonceYoutube = BrowserTitle.TryParse(
                "Beyonc\u00e9 \u2022 Live - YouTube", out artist, out title, out site) &&
                title == "Beyonc\u00e9 \u2022 Live" && artist == string.Empty && site == "youtube";
            var beyonceSpotify = BrowserTitle.TryParse(
                "Beyonc\u00e9 \u2022 Live | Spotify", out artist, out title, out site) &&
                title == "Beyonc\u00e9 \u2022 Live" && artist == string.Empty && site == "spotify";
            var middleDotName = BrowserTitle.TryParse(
                "Beyonc\u00e9 \u00b7 Live - YouTube", out artist, out title, out site) &&
                title == "Beyonc\u00e9 \u00b7 Live" && artist == string.Empty && site == "youtube";
            var acdc = BrowserTitle.TryParse(
                "AC\u2022DC - Back in Black - YouTube", out artist, out title, out site) &&
                artist == "AC\u2022DC" && title == "Back in Black" && site == "youtube";
            var songFirst = BrowserTitle.TryParse(
                "Get Lucky \u2022 Daft Punk | Spotify", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "spotify";
            var songFirstDot = BrowserTitle.TryParse(
                "Get Lucky \u00b7 Daft Punk | Spotify", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "spotify";
            var hyphens = BrowserTitle.TryParse(
                "T-Pain - Song - YouTube", out artist, out title, out site) &&
                artist == "T-Pain" && title == "Song" && site == "youtube" &&
                BrowserTitle.TryParse("Jay-Z - 99 Problems - YouTube", out artist, out title, out site) &&
                artist == "Jay-Z" && title == "99 Problems" &&
                BrowserTitle.TryParse("Artist - AC-DC - YouTube", out artist, out title, out site) &&
                artist == "Artist" && title == "AC-DC";
            var several = BrowserTitle.TryParse(
                "Daft Punk \u2013 Get Lucky \u2022 Live - YouTube", out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky \u2022 Live" && site == "youtube";
            var playerSpotify = PlayerTitle.TryParse(
                "Get Lucky \u2022 Daft Punk | Spotify", "Spotify",
                out artist, out title) &&
                artist == "Daft Punk" && title == "Get Lucky";
            var playerVlc = PlayerTitle.TryParse(
                "AC\u2022DC - Back in Black - VLC media player", "vlc",
                out artist, out title) &&
                artist == "AC\u2022DC" && title == "Back in Black";
            var ok = beyonceYoutube && beyonceSpotify && middleDotName && acdc && songFirst &&
                     songFirstDot && hyphens && several && playerSpotify && playerVlc;
            Program.Check(ok,
                "M3: middle dots and bullets inside real names stay in the name in artist-first YouTube, VLC and Spotify titles, while spaced Song . Artist forms on song-first sites still split and a separate label such as Live stays with the song");
        }

        private static void CheckHeadlineProfilesRejected()
        {
            string artist;
            string title;
            string site;
            var apostrophe = !BrowserTitle.TryParse(
                "The Story - YouTube - Today's news - Microsoft Edge",
                out artist, out title, out site) &&
                !BrowserTitle.LooksLikeMusicTab("The Story - YouTube - Today's news - Microsoft Edge");
            var period = !BrowserTitle.TryParse(
                "News - Spotify - U.S. update - Microsoft Edge",
                out artist, out title, out site) &&
                !BrowserTitle.LooksLikeMusicTab("News - Spotify - U.S. update - Microsoft Edge");
            var bracket = !BrowserTitle.TryParse(
                "Report - YouTube - (Update) - Microsoft Edge",
                out artist, out title, out site) &&
                !BrowserTitle.LooksLikeMusicTab("Report - YouTube - (Update) - Microsoft Edge");
            var longPunctuation = !BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Today's Work Profile Update News - Microsoft Edge",
                out artist, out title, out site);
            var stillReal = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Thomas's profile - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var ok = apostrophe && period && bracket && longPunctuation && stillReal;
            Program.Check(ok,
                "M4: article-like profile segments with apostrophes, periods, whole-bracket labels or long punctuation are rejected, while a real Thomas's profile title still parses");
        }

        private static void CheckExtraProfilePunctuation()
        {
            string artist;
            string title;
            string site;
            var ampersand = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Thomas & Work - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var comma = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Work, Home - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var colon = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Work: Home - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var plus = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Work + Home - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var square = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Thomas [Work] - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var ok = ampersand && comma && colon && plus && square &&
                     BrowserTitle.LooksLikeMusicTab(
                         "Daft Punk - Get Lucky - YouTube - Thomas & Work - Microsoft\u200b Edge") &&
                     BrowserTitle.IsPlayingTitle(
                         "\u25b6 Daft Punk - Get Lucky - YouTube - Thomas & Work - Microsoft\u200b Edge", "youtube") &&
                     !BrowserTitle.TryParse(
                         "Daft Punk - Get Lucky - YouTube - Work | Home - Microsoft\u200b Edge",
                         out artist, out title, out site) &&
                     !BrowserTitle.TryParse(
                         "Daft Punk - Get Lucky - YouTube - Work - Home - Microsoft\u200b Edge",
                         out artist, out title, out site);
            Program.Check(ok,
                "M5: real Edge profiles with &, +, a comma, a colon or square brackets parse and count as music tabs, while pipes and spaced hyphens are still rejected");
        }
    }
}
