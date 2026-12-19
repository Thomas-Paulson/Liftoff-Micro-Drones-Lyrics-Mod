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
