using System;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.70 check for the track length shown in the on-screen song picker.
    /// SongDuration.Format rounded the seconds with Math.Round(seconds), which uses
    /// banker's rounding (to the even number). A length of 2.5 s showed "0:02", 60.5 s
    /// showed "1:00" and 0.5 s showed "0:00", half a second short at the boundary.
    /// </summary>
    internal static class RoundNineteenSongLengthCheck
    {
        public static void Run()
        {
            Program.Section("Song picker length rounds a half second up (1.161.70)");
            Program.Check(SongDuration.Format(2.5) == "0:03",
                "a 2.5 s track shows 0:03 (got '" + SongDuration.Format(2.5) + "')");
            Program.Check(SongDuration.Format(60.5) == "1:01",
                "a 60.5 s track shows 1:01 (got '" + SongDuration.Format(60.5) + "')");
            Program.Check(SongDuration.Format(90.5) == "1:31",
                "a 90.5 s track shows 1:31 (got '" + SongDuration.Format(90.5) + "')");
            Program.Check(SongDuration.Format(0.5) == "0:01",
                "a 0.5 s track shows 0:01 (got '" + SongDuration.Format(0.5) + "')");
            Program.Check(SongDuration.Format(3600.5) == "1:00:01",
                "a 3600.5 s track shows 1:00:01 (got '" + SongDuration.Format(3600.5) + "')");

            // The ordinary lengths and the unknown length must not change.
            Program.Check(SongDuration.Format(185) == "3:05" && SongDuration.Format(65) == "1:05" &&
                          SongDuration.Format(3599.5) == "1:00:00" && SongDuration.Format(0) == "--:--" &&
                          SongDuration.Format(0.04) == "--:--",
                "whole-second lengths, 3599.5 s and an unknown length stay as before");
        }
    }
}
