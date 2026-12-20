using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.156.25 first-run text: one short line for F2 and the control app, the one-time
    /// startup hint, the one-time F1 tap hint and the looked-for lyric file names.
    /// Plain strings only, so the rules can be checked offline.
    /// </summary>
    public static class FirstRunState
    {
        public const string StartupHint =
            "First run: put songs in Music and .lrc lyric files in lyrics (in the LiftoffLyrics plugin folder).";

        public static string TapHint(string key)
        {
            var name = string.IsNullOrEmpty(key) ? "F1" : key.Trim();
            return "Words start with the song. Press " + name + " to tap the beat if words are early or late.";
        }

        public static string StartupLog(string musicFolder, string lyricsFolder)
        {
            return "First run: no songs in " + (musicFolder ?? string.Empty) +
                   " and no lyric files in " + (lyricsFolder ?? string.Empty) +
                   ". Put songs in Music and .lrc files in lyrics.";
        }

        /// <summary>
        /// Short state for the F2 window and the control app. It says what is loaded,
        /// how many songs and lyric files are there, and the one next step.
        /// </summary>
        public static string Build(string style, int songs, int lyricFiles, bool hasSong, bool hasLyrics)
        {
            var styleName = string.IsNullOrEmpty(style) ? "default" : style.Trim();
            var countSongs = Math.Max(0, songs);
            var countFiles = Math.Max(0, lyricFiles);
            string next;
            if (countSongs == 0 && countFiles == 0)
            {
                next = "put songs in Music and .lrc files in lyrics";
            }
            else if (countSongs == 0)
            {
                next = "put songs in Music";
            }
            else if (countFiles == 0)
            {
                next = "put .lrc files in lyrics";
            }
            else if (!hasSong)
            {
                next = "pick a song with F8";
            }
            else if (!hasLyrics)
            {
                next = "add a .lrc file for this song to lyrics";
            }
            else
            {
                next = "none; words are loaded";
            }

            return "Loaded: " + styleName + " style; songs: " + countSongs +
                   "; lyric files: " + countFiles + "; next: " + next + ".";
        }
    }
}
