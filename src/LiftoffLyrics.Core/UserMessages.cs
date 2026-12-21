using System;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Short on-screen messages and the short status line for the desktop app.
    /// The reasons are the ones the runtime and reader already use; no new causes are made up.
    /// One line only, so every message is cleaned of newlines and kept short.
    /// </summary>
    public static class UserMessages
    {
        public const int MaxLength = 160;

        public const string NoLevel = "game not in a level";
        public const string NoSong = "no song playing";
        public const string NoLyrics = "no lyrics found for this song";
        public const string LyricsFileMissing = "no lyric file in the lyrics folder";
        public const string NoReadableLyrics = "no readable lyric file";
        public const string LyricFileDoesNotFit = "no lyric file fits this song";
        public const string LookingUpLyrics = "looking up lyrics";
        public const string LyricLibraryOff = "local lyrics are off";
        public const string OnlineLookupOff = "online lookup is off";
        public const string LookupUnavailable = "online lookup is not available";
        public const string NoSongToLookUp = "no song to look up";
        public const string NoSongsInFolder = "no songs in song folder";
        public const string NoSongToSave = "no song to save";
        public const string OffsetSaveUnavailable = "cannot save the offset yet";
        public const string SaveOffsetFailed = "could not save the offset";
        public const string OffsetLimited = "offset must be between -600.0 and 600.0 s";
        public const string LookupBusy = "lyric lookup is busy; try again shortly";
        public const string AlignNoSong = "no song playing to align";
        public const string AlignNotSaved = "aligned, but could not save the offset";
        public const string AlignTimingOff = "aligned; timing memory is off, so it is not saved";
        public const string TimingMemoryOff = "timing memory is off; the offset is not saved";
        public const string SongsSaveFailed = "could not update Songs.txt; the old tap shift may come back";
        public const string HudTextRemoved = "HUD text removed; words stay in the world";
        public const string NoLedSign = "word style is off";
        public const string PresetsUnavailable = "presets are not available";
        public const string FlatTestUnavailable = "flat view test is not available";
        public const string SelfTestUnavailable = "placement self-test is not available";
        public const string SelfTestFailed = "placement self-test failed";
        public const string PanelUnavailable = "diagnostic panel is not available";
        public const string ControlWindowUnavailable = "control window is not available";
        public const string SongPickerUnavailable = "song picker is not available";
        public const string SettingsMenuUnavailable = "settings menu is not available";
        public const string LinePaletteEmpty = "no line colours are set";
        public const string MediaReaderUnavailable = "media reader is not available";
        public const string GateWordsUnavailable = "gate words are not available";
        public const string WordsUnavailable = "words are not available";
        public const string TapNoCue = "no lyric cue near the tap";
        public const string WatcherCouldNotStart = "media watcher could not start";

        public const string StatusNoSong = "no song";
        public const string StatusLyricsReady = "lyrics ready";

        /// <summary>
        /// 1.156.18: add what the player can do when a message only names the failure.
        /// A message that already says an action stays as it is. Never adds a stack trace.
        /// </summary>
        public static string WithAction(string message)
        {
            // Never put a stack trace in the player window: keep only the first line.
            var firstLine = message ?? string.Empty;
            var newline = firstLine.IndexOfAny(new[] { '\r', '\n' });
            if (newline >= 0)
            {
                firstLine = firstLine.Substring(0, newline);
            }

            var clean = Clean(firstLine, MaxLength);
            if (clean.Length == 0)
            {
                return clean;
            }

            var lower = clean.ToLowerInvariant();
            if (lower.IndexOf(" try again", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" press ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" start a", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" add ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" check ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" turn ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" use ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" restart ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" reload ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" choose ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" wait ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" set ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" tap ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" open ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" close ", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(" pick ", StringComparison.Ordinal) >= 0)
            {
                return clean;
            }

            var action = ActionFor(lower);
            if (action.Length == 0)
            {
                return clean;
            }

            var room = MaxLength - action.Length - 2;
            if (room < 16)
            {
                return clean;
            }

            var head = clean.Length > room ? Clean(clean, room) : clean;
            return Clean(head + ". " + action, MaxLength);
        }

        private static string ActionFor(string lower)
        {
            if (lower.IndexOf("watcher", StringComparison.Ordinal) >= 0)
            {
                return "check MediaWatcher.ps1 is in the plugin folder, then restart the game";
            }

            if (lower.IndexOf("report", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("selftest", StringComparison.Ordinal) >= 0)
            {
                return "check the disk has free space and the file is not locked, then press F10 again";
            }

            if (lower.IndexOf("hud text", StringComparison.Ordinal) >= 0)
            {
                return "use wall or gate words instead";
            }

            if (lower.IndexOf("self-test", StringComparison.Ordinal) >= 0)
            {
                return "press F10 again or check the log";
            }

            if (lower.IndexOf("song picker", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("no song", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("no song playing", StringComparison.Ordinal) >= 0)
            {
                if (lower.IndexOf("lyrics", StringComparison.Ordinal) >= 0)
                {
                    return "press Numpad 6 to pick a lyric file or check the Lyrics folder";
                }

                return "start a song first";
            }

            if (lower.IndexOf("game not in a level", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("flat view", StringComparison.Ordinal) >= 0)
            {
                return "start a level first";
            }

            if (lower.IndexOf("no lyrics", StringComparison.Ordinal) >= 0)
            {
                return "press Numpad 6 to pick a lyric file or check the Lyrics folder";
            }

            if (lower.IndexOf("no lyric file", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("no readable lyric", StringComparison.Ordinal) >= 0)
            {
                if (lower.IndexOf("fits this song", StringComparison.Ordinal) >= 0)
                {
                    return "press Numpad 6 for another file or F3 to align";
                }

                return "press Numpad 6 to pick a lyric file or add one to the Lyrics folder";
            }

            if (lower.IndexOf("local lyrics are off", StringComparison.Ordinal) >= 0)
            {
                return "turn local lyrics on in settings";
            }

            if (lower.IndexOf("online lookup is off", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("online lookup is not available", StringComparison.Ordinal) >= 0)
            {
                return "turn online lookup on in settings or use a local lyric file";
            }

            if (lower.IndexOf("no songs in", StringComparison.Ordinal) >= 0)
            {
                return "add songs or set the song folder in settings";
            }

            if (lower.IndexOf("could not save the offset", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("cannot save the offset", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("could not update songs.txt", StringComparison.Ordinal) >= 0)
            {
                return "check the plugin folder is writable, then try again";
            }

            if (lower.IndexOf("timing memory is off", StringComparison.Ordinal) >= 0)
            {
                return "turn Remember timing per song on in settings";
            }

            if (lower.IndexOf("word style is off", StringComparison.Ordinal) >= 0)
            {
                return "press F6 to choose another word style";
            }

            if (lower.IndexOf("press ") >= 0 || lower.IndexOf("line colours", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("palette", StringComparison.Ordinal) >= 0)
            {
                return "set a line colour in the app or settings";
            }

            if (lower.IndexOf("gate words", StringComparison.Ordinal) >= 0)
            {
                return "use wall words instead";
            }

            if (lower.IndexOf("media reader", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("control window", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("settings menu", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("diagnostic panel", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("presets", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("words are not available", StringComparison.Ordinal) >= 0)
            {
                return "restart the level or the game, then try again";
            }

            if (lower.IndexOf("no lyric cue", StringComparison.Ordinal) >= 0)
            {
                return "tap near the start of a lyric line";
            }

            if (lower.IndexOf("no song to", StringComparison.Ordinal) >= 0)
            {
                return "start a song first";
            }

            return "try again after the next song starts";
        }

        /// <summary>One failed control: "numpad 1: no lyrics found for this song".</summary>
        public static string Control(string key, string reason)
        {
            var cleanKey = Clean(key, 24).ToLowerInvariant();
            var cleanReason = Clean(reason, MaxLength);
            if (cleanKey.Length == 0)
            {
                return cleanReason;
            }

            if (cleanReason.Length == 0)
            {
                return cleanKey;
            }

            return Clean(cleanKey + ": " + cleanReason, MaxLength);
        }

        /// <summary>The media watcher could not start, with the reader's real reason.</summary>
        public static string WatcherFailed(string reason)
        {
            var cleanReason = Clean(reason, 120);
            return cleanReason.Length == 0
                ? WatcherCouldNotStart
                : Clean(WatcherCouldNotStart + ": " + cleanReason, MaxLength);
        }

        /// <summary>1.156.25: the lyrics folder is empty; name the file the mod looked for.</summary>
        public static string NoLyricsFor(string artist, string title)
        {
            var label = SongLabel(artist, title);
            var looked = LyricLibrary.LookedForText(artist, title);
            return label.Length == 0
                ? LyricsFileMissing
                : Clean("no lyrics for '" + label + "'; looked for " + looked + " in lyrics", MaxLength);
        }

        /// <summary>1.156.25: files exist but none matched; list the closest names.</summary>
        public static string NoLyricsMatch(string artist, string title, string closest)
        {
            var label = SongLabel(artist, title);
            if (label.Length == 0)
            {
                return NoLyrics;
            }

            var cleanClosest = Clean(closest, 80);
            if (cleanClosest.Length == 0)
            {
                return NoLyricsFor(artist, title);
            }

            return Clean("no lyrics for '" + label + "'; looked for " +
                         LyricLibrary.LookedForText(artist, title) + "; closest: " + cleanClosest, MaxLength);
        }

        private static string SongLabel(string artist, string title)
        {
            var a = (artist ?? string.Empty).Trim();
            var t = (title ?? string.Empty).Trim();
            if (a.Length > 0 && t.Length > 0)
            {
                return Clean(a + " - " + t, 60);
            }

            return Clean(t.Length > 0 ? t : a, 60);
        }

        /// <summary>The short status line for the desktop app.</summary>
        public static string Status(bool hasSong, bool hasTrack, bool lookingUp, bool libraryOff,
            bool libraryEmpty)
        {
            if (!hasSong)
            {
                return StatusNoSong;
            }

            if (hasTrack)
            {
                return StatusLyricsReady;
            }

            if (lookingUp)
            {
                return LookingUpLyrics;
            }

            if (libraryOff)
            {
                return LyricLibraryOff;
            }

            if (libraryEmpty)
            {
                return LyricsFileMissing;
            }

            return NoLyrics;
        }

        /// <summary>One line, trimmed, with runs of spaces joined, and short.</summary>
        public static string Clean(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(value.Length);
            var space = false;
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (c == '\r' || c == '\n' || c == '\t' || c == ' ')
                {
                    space = sb.Length > 0;
                    continue;
                }

                if (space)
                {
                    sb.Append(' ');
                    space = false;
                }

                sb.Append(c);
            }

            var clean = sb.ToString().Trim();
            var limit = maxLength > 4 ? maxLength : 4;
            if (clean.Length > limit)
            {
                // 1.119.0: never cut between a high and a low surrogate; keep the pair or drop it.
                var cut = limit - 3;
                if (cut > 0 && char.IsHighSurrogate(clean[cut - 1]))
                {
                    cut--;
                }

                clean = clean.Substring(0, cut).TrimEnd() + "...";
            }

            return clean;
        }
    }
}
