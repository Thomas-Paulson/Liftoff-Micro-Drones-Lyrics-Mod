using System;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.73 check for the companion window when a local song ends. LocalPlayback.Snapshot
    /// always returned the track title and HasPosition = true, even when the local song had
    /// stopped at its own end. The conductor clears its track on the end, but
    /// LyricRuntime.BuildControlStatus falls back to snapshot.HasTitle for status.Song and to
    /// snapshot.HasPosition for the playback time, so the window kept the finished song's
    /// name and "3:20 / 3:20" until another song started. An ended local song now reports an
    /// empty snapshot; a paused song and a playing song keep their title and position.
    /// </summary>
    internal static class RoundEighteenLocalEndedSnapshotCheck
    {
        public static void Run()
        {
            Program.Section("A finished local song leaves the companion window (1.161.73)");
            var ended = LocalPlayback.Snapshot("Artist - Title", 200.0, 200.0, false, 1.0, 1000.0);
            Program.Check(!ended.HasTitle && string.IsNullOrEmpty(ended.Title) && !ended.HasPosition &&
                          !ended.Playing,
                "a local song stopped at its end reports no song and no position (title '" +
                ended.Title + "', hasPosition " + ended.HasPosition + ")");

            var justPast = LocalPlayback.Snapshot("Artist - Title", 200.02, 200.0, false, 1.0, 1000.0);
            Program.Check(!justPast.HasTitle && !justPast.HasPosition,
                "a local song just past its end reports no song (title '" + justPast.Title + "')");

            var paused = LocalPlayback.Snapshot("Artist - Title", 120.0, 200.0, false, 1.0, 1000.0);
            Program.Check(paused.HasTitle && paused.Title == "Title" && paused.Artist == "Artist" &&
                          paused.HasPosition && Math.Abs(paused.Position - 120.0) < 0.001 &&
                          Math.Abs(paused.Duration - 200.0) < 0.001,
                "a paused song in the middle keeps its name and position (title '" + paused.Title + "')");

            var playing = LocalPlayback.Snapshot("Artist - Title", 199.9, 200.0, true, 1.0, 1000.0);
            Program.Check(playing.HasTitle && playing.Playing && playing.HasPosition,
                "a song still playing near its end keeps its name and position");

            var unknownLength = LocalPlayback.Snapshot("Artist - Title", 0.0, 0.0, false, 1.0, 1000.0);
            Program.Check(unknownLength.HasTitle, "a paused song with no known length keeps its name");
        }
    }
}
