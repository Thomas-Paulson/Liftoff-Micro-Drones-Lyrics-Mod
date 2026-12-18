using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The mod's own brake. When any entry point throws, the words switch off for the song
    /// that is playing, one line goes to the log and the report, and the game keeps running.
    /// The next song starts clean. This is not the same as the per-part guard: that stops one
    /// broken part, while safe mode stops every word path for the bad song.
    /// </summary>
    public sealed class LyricsSafeMode
    {
        /// <summary>True while the words are off after a fault.</summary>
        public bool On { get; private set; }

        /// <summary>The part that failed, for the panel and the report.</summary>
        public string Part { get; private set; } = string.Empty;

        /// <summary>The short reason, without a line break.</summary>
        public string Message { get; private set; } = string.Empty;

        /// <summary>The song the fault belongs to. Empty before a song is known.</summary>
        public string SongKey { get; private set; } = string.Empty;

        /// <summary>How many faults were seen. Only the first one for a song is shown.</summary>
        public int Faults { get; private set; }

        /// <summary>
        /// Enter safe mode for this song. False means it was already on for the same song,
        /// so no second line is written and the panel does not change.
        /// </summary>
        public bool Enter(string songKey, string part, string message)
        {
            Faults++;
            songKey = songKey ?? string.Empty;
            if (On && string.Equals(SongKey, songKey, StringComparison.Ordinal))
            {
                return false;
            }

            On = true;
            SongKey = songKey;
            Part = string.IsNullOrEmpty(part) ? "unknown part" : part;
            Message = OneLine(message);
            return true;
        }

        /// <summary>
        /// A new song starts. Safe mode goes off when the song key changed, so the next song
        /// gets its own chance. True means it was reset now.
        /// </summary>
        public bool ResetForSong(string songKey)
        {
            songKey = songKey ?? string.Empty;
            if (!On || string.Equals(SongKey, songKey, StringComparison.Ordinal))
            {
                return false;
            }

            On = false;
            SongKey = string.Empty;
            Part = string.Empty;
            Message = string.Empty;
            return true;
        }

        /// <summary>One clear line for the corner panel.</summary>
        public string PanelLine(string retryKey)
        {
            if (!On)
            {
                return string.Empty;
            }

            var reason = string.IsNullOrEmpty(Part) ? Message : Part + ": " + Message;
            return "SAFE MODE: words off for this song (" + Clip(reason, 70) +
                   "). Next song tries again. Press " + (retryKey ?? "Numpad 5") + " for the panel.";
        }

        private static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "unknown fault";
            }

            return text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private static string Clip(string text, int most)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= most)
            {
                return text ?? string.Empty;
            }

            return text.Substring(0, most).TrimEnd() + "...";
        }
    }
}
