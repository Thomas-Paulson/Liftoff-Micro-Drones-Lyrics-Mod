using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Where a song's name and time came from. The order here is the order they are tried.</summary>
    public enum SourceRoute
    {
        /// <summary>Nothing is playing, or no route found a song.</summary>
        None = 0,

        /// <summary>The Windows media session: Spotify, Chrome, Edge, Firefox, YouTube Music, VLC.</summary>
        MediaSession = 1,

        /// <summary>A browser window title, when the media session gives no song.</summary>
        BrowserTitle = 2,

        /// <summary>The song file in the Music folder, played by the mod itself.</summary>
        LocalFile = 3,

        /// <summary>He pressed the start key: the song starts at 0:00 now.</summary>
        Manual = 4
    }

    /// <summary>One reading of "what is playing", from one route, at one moment.</summary>
    public struct SourceReading
    {
        public SourceRoute Route;
        public string Title;
        public string Artist;
        public string Album;

        /// <summary>The app that plays it: "Spotify.exe", "chrome.exe", "VLC".</summary>
        public string App;

        /// <summary>Short player label: "Spotify", "YouTube (Chrome)", "YouTube Music", "Local file".</summary>
        public string SourceLabel;

        /// <summary>Seconds into the song, or -1 when the player does not say.</summary>
        public double Position;

        /// <summary>Length of the song in seconds, or 0 when it is not known.</summary>
        public double Duration;

        public bool Playing;

        /// <summary>Wall clock (Unix seconds) of this reading.</summary>
        public double UpdatedUnix;

        /// <summary>True when the player gave a position with this reading.</summary>
        public bool HasPosition
        {
            get { return Position >= 0.0; }
        }

        public bool HasTitle
        {
            get { return !string.IsNullOrEmpty(Title); }
        }

        public static SourceReading None(double unixNow)
        {
            var reading = new SourceReading();
            reading.Route = SourceRoute.None;
            reading.Title = string.Empty;
            reading.Artist = string.Empty;
            reading.Album = string.Empty;
            reading.App = string.Empty;
            reading.SourceLabel = string.Empty;
            reading.Position = -1.0;
            reading.UpdatedUnix = unixNow;
            return reading;
        }

        /// <summary>Short name of the route, for the log, the panel and SourceCheck.</summary>
        public static string RouteName(SourceRoute route)
        {
            switch (route)
            {
                case SourceRoute.MediaSession:
                    return "Windows media session";
                case SourceRoute.BrowserTitle:
                    return "browser or player window title";
                case SourceRoute.LocalFile:
                    return "local file";
                case SourceRoute.Manual:
                    return "manual keys";
                default:
                    return "none";
            }
        }

        /// <summary>The app name without its ".exe" and its package path.</summary>
        public static string AppName(string app)
        {
            if (string.IsNullOrEmpty(app))
            {
                return string.Empty;
            }

            var text = app.Trim();
            var slash = text.LastIndexOfAny(new[] { '\\', '/' });
            if (slash >= 0 && slash + 1 < text.Length)
            {
                text = text.Substring(slash + 1);
            }

            if (text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                text = text.Substring(0, text.Length - 4);
            }

            return text;
        }
    }

    /// <summary>
    /// Reads a browser window title into a song and an artist. A playing YouTube tab says
    /// "▶ Artist - Song - YouTube" and a paused one has no play mark; a YouTube Music tab says
    /// "Song - Artist - YouTube Music", and a Spotify tab says "Artist - Song | Spotify".
    /// The site name, the play marks and the site's own words are removed first.
    /// </summary>
    public static class BrowserTitle
    {
        /// <summary>Site names that end a browser tab title, longest first.</summary>
        private static readonly string[] Sites =
        {
            "youtube music", "music.youtube", "youtube", "soundcloud", "deezer", "tidal", "spotify web",
            "spotify", "bandcamp", "pandora", "amazon music", "apple music", "iheartradio", "mixcloud",
            "audiomack", "vimeo", "dailymotion", "twitch", "netflix"
        };

        /// <summary>
        /// 1.133.0: only play, pause and stop glyphs are removed as marks. Dash and
        /// bullet separators stay, so SplitDashes can split the artist from the song.
        /// </summary>
        private static readonly string[] Marks =
        {
            "\u25b6", "\u25b8", "\u25ba", "\u25b7", "\u23f8", "\u23f9", "\u23ef", "\u23f5", "\u23f4", "\u23f1",
            "\u2161", "\u275a", "\u258c", "\u258b"
        };

        private static readonly string[] BrowserSuffixes =
        {
            "google chrome", "microsoft edge", "mozilla firefox", "opera gx", "chrome", "msedge",
            "edge", "firefox", "brave", "opera", "vivaldi", "chromium", "librewolf", "waterfox", "arc", "zen"
        };

        /// <summary>True when the title looks like a browser tab of a music site.</summary>
        public static bool LooksLikeMusicTab(string title)
        {
            string site;
            string before;
            if (string.IsNullOrEmpty(title) || !TryFindSiteSuffix(title, out site, out before))
            {
                return false;
            }

            var trimmed = (before ?? string.Empty).Trim(' ', '-', '|', ':', ',', '.', '\u00b7', '\u2022',
                '\u2013', '\u2014', '\u2015');
            return trimmed.Length > 0;
        }

        /// <summary>
        /// 1.128.0: find a site name only as a delimited suffix before an optional browser
        /// suffix, such as " - YouTube" or " | Spotify - Google Chrome". A site word in a
        /// news or article title is not a music tab.
        /// </summary>
        private static bool TryFindSiteSuffix(string text, out string found, out string before)
        {
            found = string.Empty;
            before = string.Empty;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            text = StripZeroWidth(text);
            for (var i = 0; i < Sites.Length; i++)
            {
                var site = Sites[i];
                var pos = 0;
                while (pos <= text.Length - site.Length)
                {
                    var at = text.IndexOf(site, pos, StringComparison.OrdinalIgnoreCase);
                    if (at < 0)
                    {
                        break;
                    }

                    if (IsValidSitePlacement(text, at, site.Length))
                    {
                        found = site;
                        before = text.Substring(0, at);
                        return true;
                    }

                    pos = at + 1;
                }
            }

            return false;
        }

        private static bool IsValidSitePlacement(string text, int at, int length)
        {
            var before = text.Substring(0, at).TrimEnd();
            if (before.Length == 0 || !IsTitleDelimiter(before[before.Length - 1]))
            {
                return false;
            }

            var tail = text.Substring(at + length).Trim();
            if (tail.Length == 0)
            {
                return true;
            }

            if (tail.StartsWith(".com", StringComparison.OrdinalIgnoreCase))
            {
                tail = tail.Substring(4).TrimStart();
            }

            if (tail.Length == 0)
            {
                return true;
            }

            tail = StripEdgeTabCount(tail);
            if (tail.Length == 0)
            {
                return true;
            }

            if (!IsTitleDelimiter(tail[0]))
            {
                return false;
            }

            var browser = tail.Substring(1).Trim();
            return IsBrowserSuffix(browser);
        }

        /// <summary>
        /// 1.132.0: Edge adds " and 1 more page" or " and 16 more pages" to the window
        /// title when the window has more than one tab. Remove that tab-count segment
        /// so the browser suffix after it is still checked.
        /// </summary>
        private static string StripEdgeTabCount(string tail)
        {
            if (string.IsNullOrEmpty(tail) ||
                !tail.StartsWith("and ", StringComparison.OrdinalIgnoreCase))
            {
                return tail;
            }

            var rest = tail.Substring(4);
            var digits = 0;
            while (digits < rest.Length && char.IsDigit(rest[digits]))
            {
                digits++;
            }

            if (digits == 0 || digits > 3)
            {
                return tail;
            }

            rest = rest.Substring(digits);
            const string pageWord = " more page";
            if (!rest.StartsWith(pageWord, StringComparison.OrdinalIgnoreCase))
            {
                return tail;
            }

            rest = rest.Substring(pageWord.Length);
            if (rest.StartsWith("s", StringComparison.OrdinalIgnoreCase))
            {
                rest = rest.Substring(1);
            }

            if (rest.Length > 0 && !char.IsWhiteSpace(rest[0]) && !IsTitleDelimiter(rest[0]))
            {
                return tail;
            }

            return rest.Trim();
        }

        /// <summary>
        /// 1.130.0: accept a real browser suffix with profile or private-window
        /// decoration, such as "Google Chrome - Work", "Mozilla Firefox Private
        /// Browsing", "Microsoft Edge (InPrivate)" or "Profile 1 - Microsoft Edge".
        /// </summary>
        private static bool IsBrowserSuffix(string browser)
        {
            if (string.IsNullOrEmpty(browser))
            {
                return false;
            }

            var text = browser.Trim();
            for (var i = 0; i < BrowserSuffixes.Length; i++)
            {
                var token = BrowserSuffixes[i];
                var pos = 0;
                while (pos <= text.Length - token.Length)
                {
                    var at = text.IndexOf(token, pos, StringComparison.OrdinalIgnoreCase);
                    if (at < 0)
                    {
                        break;
                    }

                    var end = at + token.Length;
                    var beforeOk = at == 0 || IsBrowserBoundaryBefore(text[at - 1]);
                    var afterOk = end >= text.Length || IsBrowserBoundaryAfter(text[end]);
                    if (beforeOk && afterOk)
                    {
                        var before = text.Substring(0, at).Trim();
                        var after = text.Substring(end).Trim();
                        if (before.Length == 0 || IsProfilePrefix(before))
                        {
                            if (after.Length == 0 || IsBrowserDecoration(after))
                            {
                                return true;
                            }
                        }
                    }

                    pos = at + 1;
                }
            }

            return false;
        }

        private static bool IsBrowserBoundaryBefore(char ch)
        {
            return char.IsWhiteSpace(ch) || IsTitleDelimiter(ch) || ch == '(' || ch == '[';
        }

        private static bool IsBrowserBoundaryAfter(char ch)
        {
            return char.IsWhiteSpace(ch) || IsTitleDelimiter(ch) || ch == ')' || ch == ']' || ch == '(';
        }

        private static bool IsProfilePrefix(string before)
        {
            var trimmed = before.TrimEnd(' ', '-', '|', ':', ',', '.',
                '\u00b7', '\u2022', '\u2013', '\u2014', '\u2015');
            if (trimmed.Length == 0)
            {
                return false;
            }

            var lower = trimmed.ToLowerInvariant();
            if (lower == "work" || lower == "personal" || lower == "guest" || lower == "school" ||
                lower == "inprivate")
            {
                return true;
            }

            for (var k = 0; k < 2; k++)
            {
                var head = k == 0 ? "profile " : "person ";
                if (lower.StartsWith(head, StringComparison.Ordinal))
                {
                    var digits = trimmed.Substring(head.Length).Trim();
                    if (digits.Length > 0)
                    {
                        var allDigits = true;
                        for (var i = 0; i < digits.Length; i++)
                        {
                            if (!char.IsDigit(digits[i]))
                            {
                                allDigits = false;
                                break;
                            }
                        }

                        if (allDigits)
                        {
                            return true;
                        }
                    }
                }
            }

            return IsPlainName(trimmed);
        }

        private static bool IsBrowserDecoration(string after)
        {
            var trimmed = after.TrimStart(' ', '-', '|', ':', ',', '.',
                '\u00b7', '\u2022', '\u2013', '\u2014', '\u2015');
            if (trimmed.Length == 0)
            {
                return false;
            }

            if (trimmed.StartsWith("(InPrivate)", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("InPrivate", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("(Incognito)", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("(Private Browsing)", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("Private Browsing", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return IsPlainName(trimmed);
        }

        /// <summary>
        /// 1.134.0: a profile name, before or after the browser, can be a short real name
        /// such as "Thomas's profile", "Thomas (Work)", "Work-Main" or "Thomas & Work".
        /// A spaced hyphen, a pipe, long dashes, whole-bracket labels and headline-like
        /// punctuation still fail, so a news or article title cannot pass as a profile.
        /// </summary>
        private static bool IsPlainName(string trimmed)
        {
            if (trimmed.Length == 0 || trimmed.Length > 64)
            {
                return false;
            }

            if (trimmed[0] == '(' && trimmed[trimmed.Length - 1] == ')')
            {
                return false;
            }

            var hasPunctuation = false;
            var hasApostrophe = false;
            var hasPeriod = false;
            for (var i = 0; i < trimmed.Length; i++)
            {
                var ch = trimmed[i];
                if (ch == '|' || ch == '\u2013' || ch == '\u2014' || ch == '\u2015')
                {
                    return false;
                }

                if (ch == '-' && ((i > 0 && trimmed[i - 1] == ' ') ||
                                  (i + 1 < trimmed.Length && trimmed[i + 1] == ' ')))
                {
                    return false;
                }

                if (!char.IsLetterOrDigit(ch) && ch != ' ' && ch != '_' && ch != '\'' && ch != '\u2019' &&
                    ch != '.' && ch != '(' && ch != ')' && ch != '-' && ch != '&' && ch != '+' &&
                    ch != ',' && ch != ':' && ch != '[' && ch != ']')
                {
                    return false;
                }

                if (ch == '\'' || ch == '\u2019')
                {
                    hasApostrophe = true;
                    hasPunctuation = true;
                }
                else if (ch == '.')
                {
                    hasPeriod = true;
                    hasPunctuation = true;
                }
                else if (ch == '(' || ch == ')' || ch == '[' || ch == ']' || ch == '-' ||
                         ch == '&' || ch == '+' || ch == ',' || ch == ':')
                {
                    hasPunctuation = true;
                }
            }

            var words = trimmed.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (hasPeriod && words.Length > 1)
            {
                // 1.135.0: real names such as "John A. Smith" and "Mr. Thomas" keep
                // capitals after the first word; lower head lines such as "U.S. update"
                // and news phrases do not.
                for (var w = 1; w < words.Length; w++)
                {
                    if (!char.IsLetter(words[w][0]) || !char.IsUpper(words[w][0]) || IsHeadlineWord(words[w]))
                    {
                        return false;
                    }
                }
            }

            if (hasApostrophe && words.Length > 1)
            {
                var lower = trimmed.ToLowerInvariant();
                if (!lower.EndsWith(" profile", StringComparison.Ordinal))
                {
                    // 1.135.0: reject a headline such as "Today's News" or a long
                    // punctuation phrase, but accept a real 2 or 3 word name such as
                    // "Thomas's Work Laptop" when every later word starts with a capital.
                    if (words.Length > 3)
                    {
                        return false;
                    }

                    for (var w = 1; w < words.Length; w++)
                    {
                        if (!char.IsLetter(words[w][0]) || !char.IsUpper(words[w][0]) || IsHeadlineWord(words[w]))
                        {
                            return false;
                        }
                    }
                }
            }

            if (hasPunctuation && words.Length > 3)
            {
                return false;
            }

            return true;
        }

        private static bool IsHeadlineWord(string word)
        {
            var cleaned = (word ?? string.Empty).Trim('.', ',', ':', ';', '!', '?', '(', ')', '[', ']');
            return cleaned.Equals("news", StringComparison.OrdinalIgnoreCase) ||
                   cleaned.Equals("headlines", StringComparison.OrdinalIgnoreCase) ||
                   cleaned.Equals("update", StringComparison.OrdinalIgnoreCase) ||
                   cleaned.Equals("weather", StringComparison.OrdinalIgnoreCase) ||
                   cleaned.Equals("sports", StringComparison.OrdinalIgnoreCase) ||
                   cleaned.Equals("traffic", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTitleDelimiter(char ch)
        {
            return ch == '-' || ch == '\u2013' || ch == '\u2014' || ch == '\u2015' || ch == '|' ||
                   ch == '\u2022' || ch == '\u00b7';
        }

        /// <summary>
        /// The song and artist a browser tab names. False when the title is not a music tab.
        /// <paramref name="artistFirst"/> is true for YouTube, where the channel comes first.
        /// </summary>
        public static bool TryParse(string windowTitle, out string artist, out string title, out string site)
        {
            artist = string.Empty;
            title = string.Empty;
            site = string.Empty;

            if (string.IsNullOrEmpty(windowTitle))
            {
                return false;
            }

            string found;
            string before;
            if (!TryFindSiteSuffix(windowTitle, out found, out before))
            {
                return false;
            }

            var text = before;
            site = found;
            text = StripZeroWidth(text);
            text = StripTitleCounter(text);
            text = StripMarks(text);
            text = text.Trim(' ', '-', '|', ':', ',', '.', '\u00b7', '\u2022');

            // "Song - Artist - YouTube Music": the site puts the song first.
            var songFirst = found == "youtube music" || found == "music.youtube" ||
                            found == "spotify" || found == "spotify web" || found == "deezer" ||
                            found == "tidal" || found == "apple music" || found == "amazon music";

            var parts = SplitDashes(text, songFirst);
            if (parts.Count == 0)
            {
                return false;
            }

            if (parts.Count == 1)
            {
                title = TitleClean.Clean(parts[0]);
                return title.Length > 0;
            }

            if (songFirst)
            {
                title = TitleClean.Clean(parts[0]);
                artist = TitleClean.CleanArtist(parts[1]);

                // "Song - Artist - Radio Edit - YouTube Music": the later parts are part of
                // the song name, except the channel suffix.
                for (var p = 2; p < parts.Count; p++)
                {
                    if (IsChannel(parts[p]))
                    {
                        continue;
                    }

                    var extra = TitleClean.Clean(parts[p]);
                    if (extra.Length > 0)
                    {
                        title = title.Length > 0 ? title + " " + extra : extra;
                    }
                }
            }
            else
            {
                artist = TitleClean.CleanArtist(parts[0]);
                var rest = new StringBuilder(parts.Count * 8);
                for (var p = 1; p < parts.Count; p++)
                {
                    if (IsChannel(parts[p]))
                    {
                        continue;
                    }

                    if (rest.Length > 0)
                    {
                        rest.Append(' ');
                    }

                    rest.Append(parts[p]);
                }

                title = TitleClean.Clean(rest.ToString());
            }

            if (title.Length == 0)
            {
                return false;
            }

            // "Artist - Song" where the first part is really the song: the media session
            // names the artist, so a part that repeats it is the artist.
            return true;
        }

        private static readonly string[] PauseMarks =
        {
            "\u23f8", "\u23f9", "\u23ef", "\u2161", "\u275a\u275a", "\u258c\u258c", "\u258b\u258b"
        };

        private static readonly string[] PlayMarks =
        {
            "\u25b6", "\u25b8", "\u25ba", "\u25b7"
        };

        /// <summary>
        /// 1.133.0: a tab-state mark is at the start of the title, after any leading
        /// spaces and an optional "(n)" or "(99+)" counter of any length, with or without
        /// a space after it. A glyph inside the song name is not a play-state mark.
        /// </summary>
        private static bool StartsWithStateMark(string windowTitle, string[] marks)
        {
            if (string.IsNullOrEmpty(windowTitle) || marks == null)
            {
                return false;
            }

            var text = windowTitle.TrimStart();
            while (text.Length > 1 && text[0] == '(')
            {
                var close = text.IndexOf(')');
                if (close <= 1 || !IsCounterNumber(text, 1, close))
                {
                    break;
                }

                text = text.Substring(close + 1).TrimStart();
            }

            for (var i = 0; i < marks.Length; i++)
            {
                if (text.StartsWith(marks[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 1.134.0: a leading "(n)" or "(99+)" is removed only when it is clearly a tab
        /// counter: followed by a state mark, with no space after it, or ending in '+'. A
        /// mark before the counter and an Edge multi-tab tail are not enough, so real names
        /// such as "(99) Problems", "(100) Years" and "(24) Hours" keep their prefix.
        /// </summary>
        public static string StripTitleCounter(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var trimmed = text.TrimStart();
            if (trimmed.Length < 3)
            {
                return trimmed;
            }

            var prefix = string.Empty;
            var pos = 0;
            string mark;
            if (TryStateMarkAt(trimmed, 0, out mark))
            {
                prefix = mark;
                pos = mark.Length;
                while (pos < trimmed.Length && char.IsWhiteSpace(trimmed[pos]))
                {
                    pos++;
                }
            }

            if (pos >= trimmed.Length || trimmed[pos] != '(')
            {
                return trimmed;
            }

            var close = trimmed.IndexOf(')', pos);
            if (close <= pos + 1 || !IsCounterNumber(trimmed, pos + 1, close))
            {
                return trimmed;
            }

            var after = close + 1;
            var hadSpace = after < trimmed.Length && char.IsWhiteSpace(trimmed[after]);
            var next = after;
            while (next < trimmed.Length && char.IsWhiteSpace(trimmed[next]))
            {
                next++;
            }

            var followedByMark = TryStateMarkAt(trimmed, next, out mark);
            var plusCounter = trimmed[close - 1] == '+';
            var clear = !hadSpace || followedByMark || plusCounter;
            if (!clear)
            {
                return trimmed;
            }

            var rest = trimmed.Substring(after).TrimStart();
            if (prefix.Length > 0)
            {
                return rest.Length > 0 ? prefix + " " + rest : prefix;
            }

            return rest;
        }

        private static bool IsCounterNumber(string text, int start, int end)
        {
            if (start < 0 || end > text.Length || end <= start)
            {
                return false;
            }

            var last = end - 1;
            if (text[last] == '+')
            {
                if (last == start)
                {
                    return false;
                }

                last--;
            }

            for (var i = start; i <= last; i++)
            {
                if (!char.IsDigit(text[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryStateMarkAt(string text, int index, out string mark)
        {
            mark = string.Empty;
            if (string.IsNullOrEmpty(text) || index < 0 || index >= text.Length)
            {
                return false;
            }

            for (var i = 0; i < PauseMarks.Length; i++)
            {
                if (MatchesAt(text, index, PauseMarks[i]))
                {
                    mark = PauseMarks[i];
                    return true;
                }
            }

            for (var i = 0; i < PlayMarks.Length; i++)
            {
                if (MatchesAt(text, index, PlayMarks[i]))
                {
                    mark = PlayMarks[i];
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesAt(string text, int index, string value)
        {
            return index + value.Length <= text.Length &&
                   string.CompareOrdinal(text, index, value, 0, value.Length) == 0;
        }

        /// <summary>
        /// 1.131.0: remove zero-width characters that browsers put in window titles,
        /// such as the zero-width space in Edge's "Microsoft\u200b Edge".
        /// </summary>
        public static string StripZeroWidth(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var found = false;
            for (var i = 0; i < text.Length; i++)
            {
                if (IsZeroWidth(text[i]))
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return text;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                if (!IsZeroWidth(text[i]))
                {
                    sb.Append(text[i]);
                }
            }

            return sb.ToString();
        }

        private static bool IsZeroWidth(char ch)
        {
            return ch == '\u200b' || ch == '\u200c' || ch == '\u200d' || ch == '\ufeff';
        }

        /// <summary>True when a title starts with a pause or stop mark.</summary>
        public static bool HasPauseOrStopMark(string windowTitle)
        {
            return StartsWithStateMark(windowTitle, PauseMarks);
        }

        /// <summary>True when a title starts with a play mark, such as the leading triangle on YouTube.</summary>
        public static bool HasPlayMark(string windowTitle)
        {
            return StartsWithStateMark(windowTitle, PlayMarks);
        }

        /// <summary>
        /// 1.128.0: real music tabs (YouTube Music, Spotify, Chrome, Edge, Firefox) and
        /// player windows do not always carry a play mark, so only a pause or stop mark
        /// counts as not playing. Regular YouTube is the exception: YouTube removes its
        /// leading play triangle when the video is paused, so a regular YouTube tab needs
        /// that play mark. Media session playback state still wins when it exists.
        /// </summary>
        public static bool IsPlayingTitle(string windowTitle, string site)
        {
            if (string.IsNullOrEmpty(windowTitle) || HasPauseOrStopMark(windowTitle))
            {
                return false;
            }

            if (string.Equals((site ?? string.Empty).Trim(), "youtube", StringComparison.OrdinalIgnoreCase))
            {
                return HasPlayMark(windowTitle);
            }

            return true;
        }

        /// <summary>Playing check when the site is not known. Regular YouTube needs its site-aware check.</summary>
        public static bool IsPlayingTitle(string windowTitle)
        {
            return IsPlayingTitle(windowTitle, string.Empty);
        }

        /// <summary>Remove the play marks and the site's own words from a tab title.</summary>
        public static string StripMarks(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                var mark = false;
                for (var m = 0; m < Marks.Length; m++)
                {
                    if (ch == Marks[m][0])
                    {
                        mark = true;
                        break;
                    }
                }

                if (mark)
                {
                    sb.Append(' ');
                    continue;
                }

                sb.Append(ch);
            }

            var result = sb.ToString();

            // "YouTube" and "Music" alone at the end are the site, not the song.
            var words = new[] { " - youtube", " - youtube music", " | youtube", " | youtube music",
                " - spotify", " | spotify", " - soundcloud", " | soundcloud", " - deezer", " | deezer" };
            for (var i = 0; i < words.Length; i++)
            {
                var at = result.IndexOf(words[i], StringComparison.OrdinalIgnoreCase);
                if (at >= 0)
                {
                    result = result.Substring(0, at);
                }
            }

            return result;
        }

        private static readonly string[] DotLabels =
        {
            "live", "remix", "version", "edit", "acoustic", "instrumental", "karaoke", "cover",
            "demo", "remaster", "remastered", "extended", "radio", "mix", "session", "unplugged",
            "official", "audio", "video", "lyrics", "slowed", "reverb", "sped up"
        };

        private static readonly string[] DotLabelTails =
        {
            "version", "mix", "edit", "remaster", "remastered", "video", "audio", "lyric", "lyrics",
            "visualizer", "visualiser", "music", "session", "acoustic", "instrumental", "karaoke",
            "cover", "demo", "extended", "radio", "unplugged", "reverb", "slowed", "sped up",
            "hd", "hq", "4k", "8k"
        };

        private static bool StartsWithDotLabel(string text, char dot)
        {
            var lower = (text ?? string.Empty).Trim().ToLowerInvariant();
            var pipe = lower.IndexOf('|');
            if (pipe >= 0)
            {
                lower = lower.Substring(0, pipe).Trim();
            }

            for (var i = 0; i < DotLabels.Length; i++)
            {
                var label = DotLabels[i];
                if (lower == label)
                {
                    // 1.135.0: a middle dot before the exact word "Live" is the band
                    // Live (Song . Live), while a bullet or a longer phrase such as
                    // "Live at Wembley" stays a label on the song.
                    if (label == "live" && dot == '\u00b7')
                    {
                        return false;
                    }

                    return true;
                }

                if (!lower.StartsWith(label + " ", StringComparison.Ordinal))
                {
                    continue;
                }

                var rest = lower.Substring(label.Length + 1).TrimStart();
                if (label == "live" &&
                    (rest == "at" || rest == "from" || rest == "in" ||
                     rest.StartsWith("at ", StringComparison.Ordinal) ||
                     rest.StartsWith("from ", StringComparison.Ordinal) ||
                     rest.StartsWith("in ", StringComparison.Ordinal)))
                {
                    return true;
                }

                // Only a real label phrase such as "Official Video", "Live Version"
                // or "Radio Edit" counts; an artist name such as "Official Hige
                // Dandism" or "Live Band" must still split.
                for (var t = 0; t < DotLabelTails.Length; t++)
                {
                    if (rest == DotLabelTails[t] ||
                        rest.StartsWith(DotLabelTails[t] + " ", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// The parts of a tab title, split on the dashes a site uses. A dash inside a name
        /// (Jay-Z, AC-DC) is not a divider: only a dash with a space on one side is.
        /// 1.134.0: middle dots and bullets only split for song-first sites, when spaced,
        /// and not before a label such as "Live" or "Remix".
        /// </summary>
        public static List<string> SplitDashes(string text)
        {
            return SplitDashes(text, false);
        }

        public static List<string> SplitDashes(string text, bool splitDots)
        {
            var parts = new List<string>(4);
            if (string.IsNullOrEmpty(text))
            {
                return parts;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                var dash = ch == '-' || ch == '\u2013' || ch == '\u2014' || ch == '\u2015' || ch == '\u2212';
                var spaced = dash && ((i > 0 && text[i - 1] == ' ') || (i + 1 < text.Length && text[i + 1] == ' '));
                var dot = ch == '\u00b7' || ch == '\u2022';
                var splitDot = false;
                if (dot && splitDots)
                {
                    var dotSpaced = (i > 0 && text[i - 1] == ' ') ||
                                   (i + 1 < text.Length && text[i + 1] == ' ');
                    splitDot = dotSpaced && i + 1 < text.Length &&
                               !StartsWithDotLabel(text.Substring(i + 1), ch);
                }

                if (ch == '|' || splitDot || spaced)
                {
                    var part = sb.ToString().Trim();
                    if (part.Length > 0)
                    {
                        parts.Add(part);
                    }

                    sb.Length = 0;
                    continue;
                }

                sb.Append(ch);
            }

            var last = sb.ToString().Trim();
            if (last.Length > 0)
            {
                parts.Add(last);
            }

            return parts;
        }

        /// <summary>True for a YouTube channel suffix: "Topic" or "VEVO" on its own.</summary>
        private static bool IsChannel(string part)
        {
            var text = (part ?? string.Empty).Trim().TrimEnd('.');
            return text.Equals("Topic", StringComparison.OrdinalIgnoreCase) ||
                   text.Equals("VEVO", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The name of the browser a window belongs to, from its process name. Empty when the
        /// process is not a browser.
        /// </summary>
        public static string BrowserName(string processName)
        {
            if (string.IsNullOrEmpty(processName))
            {
                return string.Empty;
            }

            var name = processName.ToLowerInvariant();
            if (name.EndsWith(".exe", StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - 4);
            }

            switch (name)
            {
                case "chrome":
                case "msedge":
                case "firefox":
                case "brave":
                case "opera":
                case "opera gx":
                case "vivaldi":
                case "chromium":
                case "librewolf":
                case "waterfox":
                case "arc":
                case "zen":
                    return name;
                default:
                    return string.Empty;
            }
        }
    }
}
