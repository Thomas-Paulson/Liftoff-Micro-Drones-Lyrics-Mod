using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.80.0 offline proof for every music source Thomas uses. One song must get
    /// the same clean artist/title, lyric key and per-song offset from a browser
    /// YouTube tab, YouTube Music, Spotify and a local music file. Two open players
    /// must also keep one source across many polls instead of swapping back and forth.
    /// </summary>
    internal static class MusicSourceCheck
    {
        private sealed class SourceCase
        {
            public string Name;
            public string RawArtist;
            public string RawTitle;
            public string Site;
            public string App;
            public bool RawKeyReady;
        }

        public static void Run()
        {
            Program.Section("music sources: one song, one key, one offset");

            const string expectedArtist = "Rick Astley";
            const string expectedTitle = "Never Gonna Give You Up";
            const string expectedKey = "rick astley|never gonna give you up";
            const string expectedFile = "Rick Astley - Never Gonna Give You Up.lrc";
            const string expectedUrl =
                "https://lrclib.net/api/search?track_name=Never%20Gonna%20Give%20You%20Up&artist_name=Rick%20Astley";

            var commonKey = TitleClean.Key(expectedArtist, expectedTitle);
            Program.Check(commonKey == expectedKey, "the common clean song key is '" + expectedKey + "' (got '" + commonKey + "')");

            // Chrome, YouTube: the media session often gives the full video title with
            // the channel as the artist. The browser tab says Artist - Song - YouTube.
            var chromeMedia = new SourceCase
            {
                Name = "Chrome YouTube media session",
                RawArtist = "Rick Astley - Topic",
                RawTitle = "Rick Astley - Never Gonna Give You Up (Official Video) (4K Remaster)",
                Site = "YouTube (Chrome)",
                App = "chrome.exe",
                RawKeyReady = true
            };

            string tabArtist = string.Empty;
            string tabTitle = string.Empty;
            string tabSite = string.Empty;
            var parsedTab = BrowserTitle.TryParse(
                "Rick Astley - Never Gonna Give You Up (Official Video) (4K Remaster) - YouTube - Google Chrome",
                out tabArtist, out tabTitle, out tabSite);
            Program.Check(parsedTab && tabArtist == expectedArtist && tabTitle == expectedTitle &&
                          tabSite == "youtube",
                "the Chrome YouTube tab gives the clean artist and song (got '" + tabArtist + " - " + tabTitle + "')");

            // YouTube Music: the song comes first and the site name follows. A media
            // session can drop the site name, so the source label also says the order.
            var ytMusicMedia = new SourceCase
            {
                Name = "YouTube Music media session",
                RawArtist = expectedArtist,
                RawTitle = expectedTitle + " - " + expectedArtist,
                Site = "YouTube Music",
                App = "chrome.exe",
                RawKeyReady = true
            };
            var ytMusicMediaNoArtist = new SourceCase
            {
                Name = "YouTube Music media session with no artist field",
                RawArtist = string.Empty,
                RawTitle = expectedTitle + " - " + expectedArtist,
                Site = "YouTube Music",
                App = "chrome.exe",
                RawKeyReady = false
            };
            var ytMusicTab = new SourceCase
            {
                Name = "YouTube Music browser tab",
                RawArtist = expectedArtist,
                RawTitle = expectedTitle,
                Site = "YouTube Music",
                App = "chrome.exe",
                RawKeyReady = true
            };

            string ytArtist = string.Empty;
            string ytTitle = string.Empty;
            string ytSite = string.Empty;
            var parsedYtMusic = BrowserTitle.TryParse(
                expectedTitle + " - " + expectedArtist + " - YouTube Music",
                out ytArtist, out ytTitle, out ytSite);
            Program.Check(parsedYtMusic && ytArtist == expectedArtist && ytTitle == expectedTitle &&
                          ytSite == "youtube music",
                "the YouTube Music tab gives the clean artist and song (got '" + ytArtist + " - " + ytTitle + "')");

            // Spotify: the song comes first, then the artist and the site name.
            var spotifyMedia = new SourceCase
            {
                Name = "Spotify media session with site title",
                RawArtist = expectedArtist,
                RawTitle = expectedTitle + " - " + expectedArtist + " | Spotify",
                Site = "Spotify",
                App = "Spotify.exe",
                RawKeyReady = true
            };
            var spotifyMediaNoArtist = new SourceCase
            {
                Name = "Spotify media session with no artist field",
                RawArtist = string.Empty,
                RawTitle = expectedTitle + " - " + expectedArtist + " | Spotify",
                Site = "Spotify",
                App = "Spotify.exe",
                RawKeyReady = true
            };
            var spotifyDesktop = new SourceCase
            {
                Name = "Spotify desktop media session",
                RawArtist = expectedArtist,
                RawTitle = expectedTitle,
                Site = "Spotify",
                App = "Spotify.exe",
                RawKeyReady = true
            };
            var spotifyTab = new SourceCase
            {
                Name = "Spotify browser tab",
                RawArtist = expectedArtist,
                RawTitle = expectedTitle,
                Site = "Spotify",
                App = "chrome.exe",
                RawKeyReady = true
            };

            string spArtist = string.Empty;
            string spTitle = string.Empty;
            string spSite = string.Empty;
            var parsedSpotify = BrowserTitle.TryParse(expectedTitle + " - " + expectedArtist + " | Spotify",
                out spArtist, out spTitle, out spSite);
            Program.Check(parsedSpotify && spArtist == expectedArtist && spTitle == expectedTitle &&
                          spSite == "spotify",
                "the Spotify tab gives the clean artist and song (got '" + spArtist + " - " + spTitle + "')");

            // Local music file: LocalMusic passes the file name without extension.
            var local = LocalPlayback.Snapshot(
                LocalPlaylists.NameOf("Rick Astley - Never Gonna Give You Up.mp3"),
                12.0, 213.0, true, 1.0, 1000.0);
            Program.Check(local.Artist == expectedArtist && local.Title == expectedTitle &&
                          local.SourceLabel == MediaSourceLabel.LocalFile,
                "the local file gives the clean artist and song (got '" + local.Artist + " - " + local.Title + "')");

            var cases = new List<SourceCase>
            {
                chromeMedia,
                new SourceCase { Name = "Chrome YouTube tab", RawArtist = tabArtist, RawTitle = tabTitle,
                    Site = "YouTube (Chrome)", App = "chrome.exe", RawKeyReady = true },
                ytMusicMedia,
                ytMusicMediaNoArtist,
                new SourceCase { Name = "YouTube Music tab", RawArtist = ytArtist, RawTitle = ytTitle,
                    Site = "YouTube Music", App = "chrome.exe", RawKeyReady = true },
                ytMusicTab,
                spotifyMedia,
                spotifyMediaNoArtist,
                new SourceCase { Name = "Spotify tab", RawArtist = spArtist, RawTitle = spTitle,
                    Site = "Spotify", App = "chrome.exe", RawKeyReady = true },
                spotifyDesktop,
                spotifyTab,
                new SourceCase { Name = "Local music file", RawArtist = local.Artist, RawTitle = local.Title,
                    Site = MediaSourceLabel.LocalFile, App = "Liftoff Lyrics local music", RawKeyReady = true }
            };

            var canonicalOk = true;
            var keyOk = true;
            var rawKeyOk = true;
            var searchUrlOk = true;
            var fileOk = true;
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                string artist;
                string title;
                TitleClean.ArtistAndTitle(c.RawArtist, c.RawTitle, c.Site, out artist, out title);
                if (artist != expectedArtist || title != expectedTitle)
                {
                    canonicalOk = false;
                    Program.Note(c.Name + " canonical name: got '" + artist + " - " + title + "'");
                }

                var key = TitleClean.Key(artist, title);
                if (key != expectedKey)
                {
                    keyOk = false;
                    Program.Note(c.Name + " canonical key: got '" + key + "'");
                }

                var url = LrclibApi.SearchUrl("https://lrclib.net", artist, title);
                if (url != expectedUrl)
                {
                    searchUrlOk = false;
                    Program.Note(c.Name + " lookup URL: got '" + url + "'");
                }

                if (LyricCache.FileName(artist, title) != expectedFile)
                {
                    fileOk = false;
                    Program.Note(c.Name + " lyric cache name: got '" + LyricCache.FileName(artist, title) + "'");
                }

                if (c.RawKeyReady)
                {
                    var rawKey = TitleClean.Key(c.RawArtist, c.RawTitle);
                    if (rawKey != expectedKey)
                    {
                        rawKeyOk = false;
                        Program.Note(c.Name + " raw key: got '" + rawKey + "'");
                    }

                    if (LyricCache.FileName(c.RawArtist, c.RawTitle) != expectedFile)
                    {
                        fileOk = false;
                        Program.Note(c.Name + " raw lyric cache name: got '" +
                                     LyricCache.FileName(c.RawArtist, c.RawTitle) + "'");
                    }
                }
            }

            Program.Check(canonicalOk, "every source gives the same clean artist and title");
            Program.Check(keyOk, "every source gives the same clean song key for lookup and offsets");
            Program.Check(rawKeyOk, "a raw media title with its artist gives the same song key");
            Program.Check(searchUrlOk, "every source asks lrclib for the same song title and artist");
            Program.Check(fileOk, "every source names the lyric cache file the same way");

            // The same lyric file is found for the clean names from every source.
            var root = Path.Combine("testout", "music-source-check");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, expectedFile),
                "[00:12.00]Never gonna give you up\n[00:15.00]Never gonna let you down\n");
            var library = new LyricLibrary(root);
            library.Refresh();
            var matched = library.Match(expectedArtist, expectedTitle);
            Program.Check(matched != null && Path.GetFileName(matched) == expectedFile,
                "the lyric file is found for the clean artist and song (got '" +
                (matched == null ? "none" : Path.GetFileName(matched)) + "')");

            // Source labels for the four paths.
            Program.Check(MediaSourceLabel.Resolve("chrome.exe", chromeMedia.RawTitle, chromeMedia.RawArtist,
                              "Chrome", "youtube") == "YouTube (Chrome)" &&
                          MediaSourceLabel.Resolve("chrome.exe", ytMusicMedia.RawTitle, ytMusicMedia.RawArtist,
                              "Chrome", "youtube music") == "YouTube Music" &&
                          MediaSourceLabel.ForApp(spotifyMedia.App) == "Spotify" &&
                          MediaSourceLabel.ForApp(local.Source) == "Local file",
                "the four source paths give the four clear source labels");

            // Offset saved once for the clean key is found by every source and applied once.
            var offsetPath = Path.Combine(root, NudgeFile.FileName);
            var offsets = new NudgeFile(offsetPath);
            offsets.Set(expectedArtist, expectedTitle, 0.4);
            var reopened = new NudgeFile(offsetPath);
            Program.Check(reopened.Count == 1 && Math.Abs(reopened.Get(expectedArtist, expectedTitle) - 0.4) < 1e-9 &&
                          Math.Abs(reopened.Get(chromeMedia.RawArtist, chromeMedia.RawTitle) - 0.4) < 1e-9 &&
                          Math.Abs(reopened.Get(spotifyMedia.RawArtist, spotifyMedia.RawTitle) - 0.4) < 1e-9 &&
                          Math.Abs(reopened.Get(expectedArtist, ytMusicMedia.RawTitle) - 0.4) < 1e-9,
                "the saved offset is read by the clean key and by each source's raw title");

            var offsetOk = true;
            var canonicalLookupOk = true;
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                var conductor = new LyricConductor { Nudges = reopened };
                string lookedArtist = null;
                string lookedTitle = null;
                conductor.FindLyrics = delegate(string artist, string title)
                {
                    lookedArtist = artist;
                    lookedTitle = title;
                    return null;
                };

                var snapshot = new NowPlayingSnapshot
                {
                    Title = c.RawTitle,
                    Artist = c.RawArtist,
                    Source = c.App,
                    SourceLabel = c.Site,
                    Position = 12.0,
                    Duration = 213.0,
                    Playing = true,
                    HasPosition = true,
                    UpdatedUnix = 1000.0
                };
                conductor.Poll(snapshot, 1000.0, 0.0, 1.0 / 60.0);

                if (conductor.SongKey != expectedKey || conductor.Artist != expectedArtist ||
                    conductor.Title != expectedTitle || lookedArtist != expectedArtist ||
                    lookedTitle != expectedTitle)
                {
                    canonicalLookupOk = false;
                    Program.Note(c.Name + " conductor key/name: key='" + conductor.SongKey +
                                 "', name='" + conductor.Artist + " - " + conductor.Title +
                                 "', lookup='" + lookedArtist + " - " + lookedTitle + "'");
                }

                var once = Math.Abs(conductor.Clock.Offset - 0.4) < 1e-9 &&
                           Math.Abs(conductor.Clock.AppliedShift - 0.4) < 1e-9 &&
                           Math.Abs((conductor.Clock.Position - conductor.Time) - 0.4) < 1e-9;
                snapshot.Position = 12.5;
                snapshot.UpdatedUnix = 1000.5;
                conductor.Poll(snapshot, 1000.5, 0.5, 1.0 / 60.0);
                once = once && Math.Abs(conductor.Clock.Offset - 0.4) < 1e-9 &&
                       Math.Abs((conductor.Clock.Position - conductor.Time) - 0.4) < 1e-9;
                if (!once)
                {
                    offsetOk = false;
                    Program.Note(c.Name + " offset: " + conductor.Clock.Offset +
                                 ", time shift " + (conductor.Clock.Position - conductor.Time));
                }
            }

            Program.Check(canonicalLookupOk,
                "every source starts the song with the same clean names and song key");
            Program.Check(offsetOk,
                "every source gets the saved offset once and not again on the next poll");

            // Saving a nudge from the raw YouTube title stores the same clean key.
            var savePath = Path.Combine(root, "save-offset.txt");
            var saveStore = new NudgeFile(savePath);
            var saveConductor = new LyricConductor { Nudges = saveStore };
            var saveSnapshot = new NowPlayingSnapshot
            {
                Title = chromeMedia.RawTitle,
                Artist = chromeMedia.RawArtist,
                Source = chromeMedia.App,
                SourceLabel = chromeMedia.Site,
                Position = 12.0,
                Duration = 213.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 1000.0
            };
            saveConductor.Poll(saveSnapshot, 1000.0, 0.0, 1.0 / 60.0);
            saveConductor.Nudge(0.4);
            var saved = new NudgeFile(savePath);
            Program.Check(saved.Count == 1 &&
                          Math.Abs(saved.Get(expectedArtist, expectedTitle, 213.0) - 0.4) < 1e-9 &&
                          Math.Abs(saved.Get(chromeMedia.RawArtist, chromeMedia.RawTitle, 213.0) - 0.4) < 1e-9,
                "a nudge from a raw YouTube title is saved under the clean recording key");

            // Switching from one player to the other for the same song keeps the key
            // and the offset, and does not start the song or add the offset again.
            var switchConductor = new LyricConductor { Nudges = reopened };
            var chromeSnapshot = new NowPlayingSnapshot
            {
                Title = chromeMedia.RawTitle,
                Artist = chromeMedia.RawArtist,
                Source = chromeMedia.App,
                SourceLabel = chromeMedia.Site,
                Position = 12.0,
                Duration = 213.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 1000.0
            };
            var spotifySnapshot = new NowPlayingSnapshot
            {
                Title = spotifyMedia.RawTitle,
                Artist = spotifyMedia.RawArtist,
                Source = spotifyMedia.App,
                SourceLabel = spotifyMedia.Site,
                Position = 30.0,
                Duration = 213.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 1001.0
            };
            switchConductor.Poll(chromeSnapshot, 1000.0, 0.0, 1.0 / 60.0);
            var switchEvent = switchConductor.Poll(spotifySnapshot, 1001.0, 1.0, 1.0 / 60.0);
            Program.Check(switchConductor.SongKey == expectedKey && switchEvent != ConductorEvent.SongChanged &&
                          Math.Abs(switchConductor.Clock.Offset - 0.4) < 1e-9 &&
                          Math.Abs((switchConductor.Clock.Position - switchConductor.Time) - 0.4) < 1e-9,
                "Chrome to Spotify for the same song keeps one key and applies the offset once");
            var backEvent = switchConductor.Poll(chromeSnapshot, 1002.0, 2.0, 1.0 / 60.0);
            Program.Check(switchConductor.SongKey == expectedKey && backEvent != ConductorEvent.SongChanged &&
                          Math.Abs(switchConductor.Clock.Offset - 0.4) < 1e-9 &&
                          Math.Abs((switchConductor.Clock.Position - switchConductor.Time) - 0.4) < 1e-9,
                "Spotify back to Chrome for the same song keeps one key and applies the offset once");

            // Two players open at once: the picker keeps the first playing player
            // for many polls and does not flip when the list order changes.
            var picker = new MediaSessionPicker();
            var chromeSong = new MediaSessionCandidate
            {
                Id = "chrome.exe",
                Title = chromeMedia.RawTitle,
                Artist = chromeMedia.RawArtist,
                Playing = true
            };
            var spotifySong = new MediaSessionCandidate
            {
                Id = "Spotify.exe",
                Title = spotifyMedia.RawTitle,
                Artist = spotifyMedia.RawArtist,
                Playing = true
            };
            var stablePolls = 0;
            for (var poll = 0; poll < 12; poll++)
            {
                var list = poll % 2 == 0
                    ? new List<MediaSessionCandidate> { chromeSong, spotifySong }
                    : new List<MediaSessionCandidate> { spotifySong, chromeSong };
                var chosen = picker.Choose(list);
                if (chosen >= 0 && list[chosen].Id == "chrome.exe")
                {
                    stablePolls++;
                }
            }

            Program.Check(stablePolls == 12,
                "two playing players keep Chrome chosen for 12 polls (got " + stablePolls + "/12)");

            // Chrome pauses: Spotify takes over, then Chrome resumes. Spotify must stay
            // chosen for several polls, not flip back to Chrome.
            var pausedChrome = chromeSong;
            pausedChrome.Playing = false;
            var switched = picker.Choose(new List<MediaSessionCandidate> { pausedChrome, spotifySong });
            var staySpotify = 0;
            for (var poll = 0; poll < 8; poll++)
            {
                var resumed = chromeSong;
                resumed.Playing = true;
                var list = poll % 2 == 0
                    ? new List<MediaSessionCandidate> { resumed, spotifySong }
                    : new List<MediaSessionCandidate> { spotifySong, resumed };
                var chosen = picker.Choose(list);
                if (chosen >= 0 && list[chosen].Id == "Spotify.exe")
                {
                    staySpotify++;
                }
            }

            Program.Check(switched >= 0 && switched == 1 &&
                          staySpotify == 8,
                "after Chrome pauses and resumes, Spotify stays for 8 polls (got " + staySpotify + "/8)");

            // The direct read and the watcher file can disagree on which player is
            // current. The chosen source must stay put across many polls.
            var directChrome = new NowPlayingSnapshot
            {
                Title = "Daft Punk - Get Lucky (Official Audio)",
                Artist = "Daft Punk - Topic",
                Source = chromeMedia.App,
                SourceLabel = chromeMedia.Site,
                Position = 12.0,
                Duration = 369.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 1000.0
            };
            var scriptSpotify = new NowPlayingSnapshot
            {
                Title = spotifyMedia.RawTitle,
                Artist = spotifyMedia.RawArtist,
                Source = spotifyMedia.App,
                SourceLabel = spotifyMedia.Site,
                Position = 30.0,
                Duration = 213.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 1000.5
            };
            var current = new NowPlayingSnapshot();
            var directStable = 0;
            for (var poll = 0; poll < 10; poll++)
            {
                bool usedScript;
                current = MediaPick.Choose(directChrome, scriptSpotify, 1000.5 + poll * 0.25, current,
                    out usedScript);
                if (!usedScript && current.Source == "chrome.exe")
                {
                    directStable++;
                }
            }

            Program.Check(directStable == 10,
                "the direct read and watcher stay on Chrome for 10 polls (got " + directStable + "/10)");

            var pausedDirect = directChrome;
            pausedDirect.Playing = false;
            pausedDirect.UpdatedUnix = 1002.0;
            var scriptPlaying = scriptSpotify;
            scriptPlaying.UpdatedUnix = 1002.0;
            bool usedPaused;
            current = MediaPick.Choose(pausedDirect, scriptPlaying, 1002.0, new NowPlayingSnapshot(),
                out usedPaused);
            var spotifyStable = usedPaused && current.Source == "Spotify.exe" ? 0 : -1;
            if (spotifyStable == 0)
            {
                for (var poll = 0; poll < 8; poll++)
                {
                    var resumedDirect = directChrome;
                    resumedDirect.UpdatedUnix = 1002.25 + poll * 0.25;
                    var playingScript = scriptSpotify;
                    playingScript.UpdatedUnix = 1002.25 + poll * 0.25;
                    bool used;
                    current = MediaPick.Choose(resumedDirect, playingScript, 1002.25 + poll * 0.25,
                        current, out used);
                    if (used && current.Source == "Spotify.exe")
                    {
                        spotifyStable++;
                    }
                }
            }

            Program.Check(spotifyStable == 8,
                "after the direct player pauses, the watcher player stays for 8 polls (got " + spotifyStable + "/8)");

            Program.Check(MediaPick.SameSong(chromeSongSnapshot(chromeMedia), spotifySongSnapshot(spotifyMedia)),
                "the same song from Chrome and Spotify is one song to the media picker");
        }

        private static NowPlayingSnapshot chromeSongSnapshot(SourceCase c)
        {
            return new NowPlayingSnapshot
            {
                Title = c.RawTitle,
                Artist = c.RawArtist,
                Source = c.App,
                SourceLabel = c.Site,
                Position = 12.0,
                Duration = 213.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 1000.0
            };
        }

        private static NowPlayingSnapshot spotifySongSnapshot(SourceCase c)
        {
            return chromeSongSnapshot(c);
        }
    }
}
