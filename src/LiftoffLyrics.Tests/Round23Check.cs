using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.135.0 round 23 bug hunt 10 fixes. One offline check for each finding:
    /// dangling separators after noise removal, Edge headline profile names,
    /// song-first dots before label-like artist names, and StartNow above the
    /// 600 s offset limit followed by a nudge.
    /// </summary>
    internal static class Round23Check
    {
        public static void Run()
        {
            Program.Section("round 23 bug hunt 10 fixes (1.135.0)");
            CheckDanglingSeparatorsCleaned();
            CheckEdgeProfilesAndHeadlines();
            CheckSongFirstDotsWithLabelArtists();
            CheckStartNowAboveLimitThenNudge();
        }

        private static void CheckDanglingSeparatorsCleaned()
        {
            string artist;
            string title;
            string site;
            var official = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky \u2022 Official Video - YouTube",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var lyrics = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky \u2022 Lyrics - YouTube",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var audio = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky \u2022 Official Audio - YouTube",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var middleDot = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky \u00b7 Official Video - YouTube",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var forms = TitleClean.SearchTitles("Get Lucky \u2022 Official Video");
            var searchClean = forms.Count > 0 && forms[0] == "Get Lucky";
            var realBullet = BrowserTitle.TryParse(
                "Beyonc\u00e9 \u2022 Live - YouTube",
                out artist, out title, out site) &&
                title == "Beyonc\u00e9 \u2022 Live" && artist == string.Empty && site == "youtube";
            var realBand = BrowserTitle.TryParse(
                "AC\u2022DC - Back in Black - YouTube",
                out artist, out title, out site) &&
                artist == "AC\u2022DC" && title == "Back in Black" && site == "youtube";
            var realLabel = BrowserTitle.TryParse(
                "Daft Punk \u2013 Get Lucky \u2022 Live - YouTube",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky \u2022 Live" && site == "youtube";
            var ok = official && lyrics && audio && middleDot && searchClean &&
                     realBullet && realBand && realLabel &&
                     TitleClean.Clean("Get Lucky \u2022 Official Video") == "Get Lucky" &&
                     TitleClean.Clean("Get Lucky \u00b7 Lyrics") == "Get Lucky" &&
                     TitleClean.Clean("\u2022 Get Lucky \u2022") == "Get Lucky" &&
                     TitleClean.Clean("\u00b7 Get Lucky \u00b7") == "Get Lucky" &&
                     TitleClean.Clean("Get Lucky -") == "Get Lucky" &&
                     TitleClean.Clean("Beyonc\u00e9 \u2022 Live") == "Beyonc\u00e9 \u2022 Live";
            Program.Check(ok,
                "M1: a dangling bullet, middle dot or dash after removed noise is cleaned from both ends, while a bullet or middle dot inside a real name or label stays");
        }

        private static void CheckEdgeProfilesAndHeadlines()
        {
            string artist;
            string title;
            string site;
            var headline = !BrowserTitle.TryParse(
                "The Story - YouTube - Today's News - Microsoft Edge",
                out artist, out title, out site) &&
                !BrowserTitle.LooksLikeMusicTab("The Story - YouTube - Today's News - Microsoft Edge");
            var usNews = !BrowserTitle.TryParse(
                "News - Spotify - U.S. News - Microsoft Edge",
                out artist, out title, out site) &&
                !BrowserTitle.LooksLikeMusicTab("News - Spotify - U.S. News - Microsoft Edge");
            var oldLower = !BrowserTitle.TryParse(
                "The Story - YouTube - Today's news - Microsoft Edge",
                out artist, out title, out site) &&
                !BrowserTitle.TryParse(
                "News - Spotify - U.S. update - Microsoft Edge",
                out artist, out title, out site);
            var oldBracket = !BrowserTitle.TryParse(
                "Report - YouTube - (Update) - Microsoft Edge",
                out artist, out title, out site);
            var johnSmith = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - John A. Smith - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var mrThomas = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Mr. Thomas - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var laptop = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Thomas's Work Laptop - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var profile = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Thomas's profile - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var bracketWork = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - [Work] - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var ok = headline && usNews && oldLower && oldBracket && johnSmith && mrThomas &&
                     laptop && profile && bracketWork;
            Program.Check(ok,
                "M2: a capitalized headline such as Today's News is rejected, real period names such as John A. Smith and Mr. Thomas and a 3-word apostrophe name such as Thomas's Work Laptop are accepted, and earlier lowercase and bracket rejections still hold");
        }

        private static void CheckSongFirstDotsWithLabelArtists()
        {
            string artist;
            string title;
            string site;
            var hige = BrowserTitle.TryParse(
                "Pretender \u00b7 Official Hige Dandism | Spotify",
                out artist, out title, out site) &&
                artist == "Official Hige Dandism" && title == "Pretender" && site == "spotify";
            var live = BrowserTitle.TryParse(
                "Overcome \u00b7 Live | Spotify",
                out artist, out title, out site) &&
                artist == "Live" && title == "Overcome" && site == "spotify";
            var lyrics = BrowserTitle.TryParse(
                "Song \u00b7 Lyrics Born | Spotify",
                out artist, out title, out site) &&
                artist == "Lyrics Born" && title == "Song" && site == "spotify";
            var audio = BrowserTitle.TryParse(
                "Song \u00b7 Audio Adrenaline | Spotify",
                out artist, out title, out site) &&
                artist == "Audio Adrenaline" && title == "Song" && site == "spotify";
            var liveBand = BrowserTitle.TryParse(
                "Song \u00b7 Live Band | Spotify",
                out artist, out title, out site) &&
                artist == "Live Band" && title == "Song" && site == "spotify";
            var beyonce = BrowserTitle.TryParse(
                "Beyonc\u00e9 \u2022 Live | Spotify",
                out artist, out title, out site) &&
                title == "Beyonc\u00e9 \u2022 Live" && artist == string.Empty && site == "spotify";
            var liveAt = BrowserTitle.TryParse(
                "Song \u00b7 Live at Wembley | Spotify",
                out artist, out title, out site) &&
                title == "Song \u00b7 Live at Wembley" && artist == string.Empty && site == "spotify";
            var officialVideo = BrowserTitle.TryParse(
                "Song \u2022 Official Video | Spotify",
                out artist, out title, out site) &&
                title == "Song" && artist == string.Empty && site == "spotify";
            var normal = BrowserTitle.TryParse(
                "Get Lucky \u00b7 Daft Punk | Spotify",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "spotify";
            var artistFirst = BrowserTitle.TryParse(
                "Beyonc\u00e9 \u00b7 Live - YouTube",
                out artist, out title, out site) &&
                title == "Beyonc\u00e9 \u00b7 Live" && artist == string.Empty && site == "youtube";
            var ok = hige && live && lyrics && audio && liveBand && beyonce && liveAt &&
                     officialVideo && normal && artistFirst;
            Program.Check(ok,
                "M3: song-first Spotify titles still split when the artist starts with Official, Live, Lyrics or Audio, while labels such as Live at Wembley or Official Video stay with the song");
        }

        private static void CheckStartNowAboveLimitThenNudge()
        {
            var store = new CountingNudges();
            var lrc = LyricFormat.Parse(
                "[00:00.00]line one starts here\n[00:10.00]line two follows\n", "mix.lrc", 3.4);
            var conductor = new LyricConductor
            {
                Nudges = store,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            var snapshot = new NowPlayingSnapshot
            {
                Title = "Long Mix", Artist = "DJ", Playing = true, Position = 720.0,
                Duration = 900.0, HasPosition = true, UpdatedUnix = 1000.0
            };
            conductor.Poll(snapshot, 1000.0, 0.0, 0.016);
            conductor.StartNow();
            var startOk = Math.Abs(conductor.Clock.Offset - 720.0) < 0.001 &&
                          Math.Abs(conductor.Time) < 0.001 && store.Sets == 0;
            var clamped = conductor.Nudge(0.1);
            var plusOk = !clamped &&
                         Math.Abs(conductor.Clock.Offset - 720.1) < 0.001 &&
                         Math.Abs(conductor.Time + 0.1) < 0.001 &&
                         store.Sets == 0 && Math.Abs(store.Get("DJ", "Long Mix")) < 0.001;
            conductor.Nudge(-0.2);
            var minusOk = Math.Abs(conductor.Clock.Offset - 719.9) < 0.001 &&
                          Math.Abs(conductor.Time - 0.1) < 0.001 && store.Sets == 0;

            var normalStore = new CountingNudges();
            var normal = new LyricConductor
            {
                Nudges = normalStore,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            normal.Poll(new NowPlayingSnapshot
            {
                Title = "Normal Song", Artist = "Band", Playing = true, Position = 1.0,
                Duration = 200.0, HasPosition = true, UpdatedUnix = 2000.0
            }, 2000.0, 0.0, 0.016);
            var limited = normal.Nudge(700.0);
            var normalOk = limited &&
                           Math.Abs(normal.Clock.Offset - 600.0) < 0.001 &&
                           normalStore.Sets == 1 && Math.Abs(normalStore.Get("Band", "Normal Song") - 600.0) < 0.001;
            Program.Check(startOk && plusOk && minusOk && normalOk,
                "M4: StartNow past 600 s leaves a temporary offset above the limit, one nudge moves by the step without clamping to 600 s, jumping the words or saving, and a normal offset still clamps and saves at 600 s");
        }

        private sealed class CountingNudges : INudgeStore
        {
            private readonly Dictionary<string, double> _values =
                new Dictionary<string, double>(StringComparer.Ordinal);

            public int Sets;

            public double Get(string artist, string title)
            {
                double value;
                return _values.TryGetValue(TitleClean.Key(artist, title), out value) ? value : 0.0;
            }

            public void Set(string artist, string title, double seconds)
            {
                Sets++;
                _values[TitleClean.Key(artist, title)] = seconds;
            }

            public void Clear(string artist, string title)
            {
                _values.Remove(TitleClean.Key(artist, title));
            }
        }
    }
}
