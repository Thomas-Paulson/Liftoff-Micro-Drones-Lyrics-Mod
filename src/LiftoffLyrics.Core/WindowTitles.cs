using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Reads the title of the window that is playing music, when the Windows media session
    /// gives no song. A browser tab says "Artist - Song - YouTube"; VLC says
    /// "Artist - Song - VLC media player". Only visible windows of known browsers and players
    /// are read, so a document or a chat window is never taken for a song.
    /// </summary>
    public static class WindowTitles
    {
        // 1.120.0: very long browser tabs are shortened instead of skipped.
        private const int MaxTitle = 2048;

        private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr window, StringBuilder text, int count);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        /// <summary>True when this machine can read window titles.</summary>
        public static bool Available
        {
            get { return Environment.OSVersion.Platform == PlatformID.Win32NT; }
        }

        /// <summary>
        /// The best song a browser or player window names, or a reading with no title.
        /// Never throws: a window that closes while it is read is skipped.
        /// </summary>
        public static SourceReading Read(double unixNow)
        {
            var reading = SourceReading.None(unixNow);
            if (!Available)
            {
                return reading;
            }

            var foreground = GetForegroundWindow();
            var best = SourceReading.None(unixNow);
            var bestScore = -1;
            var names = new Dictionary<uint, string>(8);

            try
            {
                EnumWindows(delegate(IntPtr window, IntPtr parameter)
                {
                    try
                    {
                        if (!IsWindowVisible(window))
                        {
                            return true;
                        }

                        var length = GetWindowTextLength(window);
                        if (length < 2)
                        {
                            return true;
                        }

                        var text = new StringBuilder(Math.Min(length, MaxTitle) + 1);
                        if (GetWindowText(window, text, text.Capacity) <= 0)
                        {
                            return true;
                        }

                        uint processId;
                        GetWindowThreadProcessId(window, out processId);
                        if (processId == 0)
                        {
                            return true;
                        }

                        string processName;
                        if (!names.TryGetValue(processId, out processName))
                        {
                            processName = ProcessName(processId);
                            names[processId] = processName;
                        }

                        if (processName.Length == 0)
                        {
                            return true;
                        }

                        string artist;
                        string title;
                        var site = string.Empty;
                        var score = -1;
                        var playing = false;
                        var windowTitle = text.ToString();
                        if (BrowserTitle.BrowserName(processName).Length > 0 &&
                            BrowserTitle.TryParse(windowTitle, out artist, out title, out site))
                        {
                            // A music site is a better sign than a player window.
                            playing = BrowserTitle.IsPlayingTitle(windowTitle, site);
                            score = Score(true, playing, window == foreground);
                        }
                        else if (PlayerTitle.TryParse(windowTitle, processName, out artist, out title))
                        {
                            playing = PlayerTitle.IsPlayingTitle(windowTitle);
                            score = Score(false, playing, window == foreground);
                        }

                        if (score <= bestScore)
                        {
                            return true;
                        }

                        bestScore = score;
                        best = new SourceReading
                        {
                            Route = SourceRoute.BrowserTitle,
                            Title = title,
                            Artist = artist,
                            Album = string.Empty,
                            App = SourceReading.AppName(processName),
                            SourceLabel = MediaSourceLabel.ForSession(SourceReading.AppName(processName), title, artist, site),
                            Position = -1.0,
                            Duration = 0.0,
                            // 1.125.0: a playing window always wins over a paused one, even in the background.
                            Playing = playing,
                            UpdatedUnix = unixNow
                        };
                    }
                    catch (Exception)
                    {
                        // A window that closes between two calls is normal.
                    }

                    return true;
                }, IntPtr.Zero);
            }
            catch (Exception)
            {
                return reading;
            }

            return best;
        }

        /// <summary>
        /// 1.128.0: score a parsed window title. Playing wins over paused, and a foreground
        /// playing player wins over a playing browser in the background. Site type is only
        /// a small tie-breaker.
        /// </summary>
        public static int Score(bool browserSite, bool playing, bool foreground)
        {
            return (playing ? 200 : 0) + (foreground ? 60 : 0) + (browserSite ? 10 : 0);
        }

        /// <summary>
        /// The music site of a browser window whose tab title matches this song, or an
        /// empty string when no visible window matches. It never guesses a site from the
        /// song name alone.
        /// </summary>
        public static string SiteFor(string app, string title, string artist)
        {
            if (!Available || string.IsNullOrEmpty(app) || string.IsNullOrEmpty(title))
            {
                return string.Empty;
            }

            var wantedApp = SourceReading.AppName(app);
            var wantedKey = TitleClean.Key(artist, title);
            var wantedTitle = TitleClean.Compact(TitleClean.Clean(title));
            var site = string.Empty;
            try
            {
                EnumWindows(delegate(IntPtr window, IntPtr parameter)
                {
                    try
                    {
                        if (!IsWindowVisible(window))
                        {
                            return true;
                        }

                        var length = GetWindowTextLength(window);
                        if (length < 2)
                        {
                            return true;
                        }

                        var text = new StringBuilder(Math.Min(length, MaxTitle) + 1);
                        if (GetWindowText(window, text, text.Capacity) <= 0)
                        {
                            return true;
                        }

                        uint processId;
                        GetWindowThreadProcessId(window, out processId);
                        if (processId == 0)
                        {
                            return true;
                        }

                        var processName = ProcessName(processId);
                        if (BrowserTitle.BrowserName(processName).Length == 0 ||
                            !string.Equals(SourceReading.AppName(processName), wantedApp, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }

                        string parsedArtist;
                        string parsedTitle;
                        string parsedSite;
                        if (!BrowserTitle.TryParse(text.ToString(), out parsedArtist, out parsedTitle, out parsedSite))
                        {
                            return true;
                        }

                        var key = TitleClean.Key(parsedArtist, parsedTitle);
                        var match = wantedKey.Length > 0 && key.Length > 0 &&
                                    string.Equals(key, wantedKey, StringComparison.Ordinal);
                        if (!match && wantedTitle.Length > 0)
                        {
                            match = string.Equals(TitleClean.Compact(TitleClean.Clean(parsedTitle)), wantedTitle,
                                StringComparison.Ordinal);
                        }

                        if (!match)
                        {
                            return true;
                        }

                        site = parsedSite;
                        return false;
                    }
                    catch (Exception)
                    {
                        // A window that closes between two calls is normal.
                        return true;
                    }
                }, IntPtr.Zero);
            }
            catch (Exception)
            {
                return string.Empty;
            }

            return site;
        }

        private static string ProcessName(uint processId)
        {
            try
            {
                using (var process = Process.GetProcessById((int)processId))
                {
                    return process.ProcessName ?? string.Empty;
                }
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }

    /// <summary>
    /// Reads the window title of a desktop music player: VLC, foobar2000, Winamp, MusicBee,
    /// AIMP, iTunes, MediaMonkey or the Spotify app. The media session covers most of these;
    /// this is the fallback for a player that does not report to Windows.
    /// </summary>
    public static class PlayerTitle
    {
        private static readonly string[] Suffixes =
        {
            " - vlc media player", " - foobar2000", " - winamp", " - musicbee", " - aimp",
            " - itunes", " - mediamonkey", " - spotify", " | spotify", " - amazon music",
            " - deezer", " - tidal", " - groove music", " - media player"
        };

        private static readonly string[] Players =
        {
            "vlc", "foobar2000", "winamp", "musicbee", "aimp", "itunes", "mediamonkey", "spotify",
            "wmplayer", "music.ui", "groove", "deezer", "tidal", "amazon music"
        };

        /// <summary>True when the process is a known desktop music player.</summary>
        public static bool IsPlayer(string processName)
        {
            if (string.IsNullOrEmpty(processName))
            {
                return false;
            }

            var name = processName.ToLowerInvariant();
            if (name.EndsWith(".exe", StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - 4);
            }

            for (var i = 0; i < Players.Length; i++)
            {
                if (name == Players[i] || name.IndexOf(Players[i], StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when a player window title has no pause or stop mark.</summary>
        public static bool IsPlayingTitle(string windowTitle)
        {
            return !string.IsNullOrEmpty(windowTitle) && !BrowserTitle.HasPauseOrStopMark(windowTitle);
        }

        /// <summary>The song and artist a player window names. False for any other window.</summary>
        public static bool TryParse(string windowTitle, string processName, out string artist, out string title)
        {
            artist = string.Empty;
            title = string.Empty;
            if (string.IsNullOrEmpty(windowTitle) || !IsPlayer(processName))
            {
                return false;
            }

            var text = windowTitle.Trim();
            for (var i = 0; i < Suffixes.Length; i++)
            {
                var at = text.IndexOf(Suffixes[i], StringComparison.OrdinalIgnoreCase);
                if (at >= 0)
                {
                    text = text.Substring(0, at);
                }
            }

            text = BrowserTitle.StripZeroWidth(text);
            text = BrowserTitle.StripMarks(BrowserTitle.StripTitleCounter(text)).Trim(' ', '-', '|', ':', ',', '.');
            if (text.Length == 0)
            {
                return false;
            }

            // Spotify puts the song first; VLC and the others put the artist first.
            var name = (processName ?? string.Empty).ToLowerInvariant();
            var songFirst = name.IndexOf("spotify", StringComparison.Ordinal) >= 0;
            var parts = BrowserTitle.SplitDashes(text, songFirst);
            if (parts.Count == 0)
            {
                return false;
            }

            if (parts.Count == 1)
            {
                title = TitleClean.Clean(parts[0]);
                if (IsPlayerLabel(title, processName))
                {
                    title = string.Empty;
                    return false;
                }

                return title.Length > 0;
            }

            if (songFirst)
            {
                title = TitleClean.Clean(parts[0]);
                artist = TitleClean.CleanArtist(parts[1]);
            }
            else
            {
                artist = TitleClean.CleanArtist(parts[0]);
                title = TitleClean.Clean(parts[1]);
            }

            return title.Length > 0;
        }

        /// <summary>
        /// True for an idle window that only names the player itself: "Spotify", "foobar2000".
        /// An open player with no song must not start a lookup.
        /// </summary>
        private static bool IsPlayerLabel(string title, string processName)
        {
            var text = TitleClean.Compact(TitleClean.Clean(title));
            if (text.Length == 0)
            {
                return true;
            }

            var process = TitleClean.Compact(processName ?? string.Empty);
            if (process.EndsWith("exe", StringComparison.Ordinal))
            {
                process = process.Substring(0, process.Length - 3);
            }

            if (process.Length > 0 && text == process)
            {
                return true;
            }

            switch (text)
            {
                case "spotify":
                case "vlc":
                case "vlcmediaplayer":
                case "foobar2000":
                case "winamp":
                case "musicbee":
                case "aimp":
                case "itunes":
                case "mediamonkey":
                case "groove":
                case "groovemusic":
                case "windowsmediaplayer":
                    return true;
                default:
                    return false;
            }
        }
    }
}
