using System;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    internal static class BrowserNonMusicPageCheck
    {
        public static void Run()
        {
            Program.Section("browser non-music pages are not songs (1.161.72)");

            string artist;
            string title;
            string site;

            // Non-music pages must not parse as a song, even with a site suffix.
            var settingsRejected = !BrowserTitle.TryParse("Settings - YouTube", out artist, out title, out site);
            var homeRejected = !BrowserTitle.TryParse("Home - YouTube", out artist, out title, out site);
            var subscriptionsRejected = !BrowserTitle.TryParse("Subscriptions - YouTube", out artist, out title, out site);

            // A real song title still parses.
            var realSongOk = BrowserTitle.TryParse("Gorillaz - Feel Good Inc - YouTube", out artist, out title, out site) &&
                             title == "Feel Good Inc" && site == "youtube";

            var ok = settingsRejected && homeRejected && subscriptionsRejected && realSongOk;
            Program.Check(ok,
                "non-music pages rejected (settings=" + settingsRejected + " home=" + homeRejected +
                " subscriptions=" + subscriptionsRejected + "), real song still parses=" + realSongOk);
        }
    }
}