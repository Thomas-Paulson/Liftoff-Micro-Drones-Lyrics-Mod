using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.89 round 54: a very large song list in the F2 song list and a list that changes
    /// while the app runs. One fault is proved: the saved scroll row was thrown away when the
    /// list opened. The last picked song sits at the top of the recent rows, so the saved
    /// scroll row was far off the selected row; Restore, SetCatalog and SetRecents called
    /// EnsureVisible, which pulled the scroll back to row 0. The list now keeps the saved
    /// scroll row and still keeps the chosen song selected.
    /// </summary>
    internal static class RoundFiftyFourSongListCheck
    {
        public static void Run()
        {
            Program.Section("round 54 large song list and changing player (1.161.89)");

            var songs = MakeLibrary(320);

            // 1. Open with 320 songs and a selected song high in the list.
            var picker = new SongPickerState();
            var openWatch = Stopwatch.StartNew();
            picker.OpenPicker();
            picker.SetCatalog(songs);
            picker.Restore(songs[250].Path, 240);
            openWatch.Stop();
            Program.Check(picker.SelectedSong != null && picker.SelectedSong.Path == songs[250].Path &&
                          picker.ScrollRow >= 238 && picker.ScrollRow <= 242 &&
                          openWatch.Elapsed.TotalMilliseconds < 50.0,
                "opening 320 songs keeps the remembered song selected, keeps the scroll row and does not freeze (open took " +
                openWatch.Elapsed.TotalMilliseconds.ToString("0.000", CultureInfo.InvariantCulture) + " ms)");

            // Scroll without picking, close, reopen with the same list.
            picker.Move(-5);
            picker.Tick(1.0);
            picker.Close();
            var afterScroll = picker.SelectedSong;
            picker.OpenPicker();
            picker.SetCatalog(MakeLibrary(320));
            Program.Check(afterScroll != null && picker.SelectedSong != null &&
                          picker.SelectedSong.Path == afterScroll.Path &&
                          picker.ScrollRow >= 238 && picker.ScrollRow <= 242,
                "reopening the list keeps the selected song and does not jump to the top (scroll row " +
                picker.ScrollRow.ToString(CultureInfo.InvariantCulture) + ")");

            // Cold start: the last picked song is the first recent row, the list was left scrolled.
            var recents = new List<string>
            {
                songs[10].Path, songs[20].Path, songs[30].Path, songs[40].Path, songs[50].Path
            };
            var cold = new SongPickerState();
            cold.OpenPicker();
            cold.SetCatalog(songs);
            cold.SetRecents(recents);
            cold.Restore(songs[10].Path, 240);
            Program.Check(cold.SelectedSong != null && cold.SelectedSong.Path == songs[10].Path &&
                          cold.ScrollRow >= 238 && cold.ScrollRow <= 242,
                "a cold start with recent songs keeps the chosen song selected and the saved scroll row (scroll row " +
                cold.ScrollRow.ToString(CultureInfo.InvariantCulture) + ")");

            cold.Close();
            cold.OpenPicker();
            cold.SetCatalog(MakeLibrary(320));
            Program.Check(cold.SelectedSong != null && cold.SelectedSong.Path == songs[10].Path &&
                          cold.ScrollRow >= 238 && cold.ScrollRow <= 242,
                "reopening after that cold start keeps the chosen song selected and the scroll row (scroll row " +
                cold.ScrollRow.ToString(CultureInfo.InvariantCulture) + ")");

            // The saved scroll row that a restore of a missing song used to leave at the top.
            var fresh = new SongPickerState();
            fresh.OpenPicker();
            fresh.SetCatalog(songs);
            fresh.Restore(songs[3].Path, 999999);
            Program.Check(fresh.SelectedSong != null && fresh.SelectedSong.Path == songs[3].Path &&
                          fresh.ScrollRow == 0,
                "a nonsense saved scroll row still falls back to the top and keeps the highlight in view");

            // 2. The same song title twice in different folders.
            var dupA = new SongInfo
            {
                Path = "/music/a/Artist - Song.ogg",
                FileName = "Artist - Song.ogg",
                Title = "Song",
                Artist = "Artist",
                LengthSeconds = 30.0
            };
            var dupB = new SongInfo
            {
                Path = "/music/b/Artist - Song.ogg",
                FileName = "Artist - Song.ogg",
                Title = "Song",
                Artist = "Artist",
                LengthSeconds = 30.0
            };
            var dup = new SongPickerState();
            dup.OpenPicker();
            dup.SetCatalog(new List<SongInfo> { dupA, dupB });
            dup.Restore(dupB.Path, 0);
            var sameKey = SongName.SongKey(dupA) == SongName.SongKey(dupB) &&
                          LocalPlayback.Snapshot("Artist - Song", 1.0, 30.0, true, 1.0, 1.0).Title ==
                          LocalPlayback.Snapshot("Artist - Song", 1.0, 30.0, true, 1.0, 1.0).Title;
            var labelled = SongPickerFormat.RowLabel(dup.SelectedSong, true, false, false).StartsWith("> Song", StringComparison.Ordinal);
            Program.Check(dup.SelectedSong != null && dup.SelectedSong.Path == dupB.Path && sameKey && labelled,
                "with the same title twice the picked duplicate shows the right entry and shares one lyric key");
            dup.Move(-1);
            dup.RememberPlayed(dupA.Path);
            Program.Check(dup.SelectedSong != null && dup.SelectedSong.Path == dupA.Path &&
                          dup.RecentPaths[0] == dupA.Path,
                "the recent list and the selection follow the picked duplicate by its full path");

            // 3. Add and remove songs while the app runs.
            var playingPath = songs[100].Path;
            var selectedPath = songs[250].Path;
            var refresh = new SongPickerState();
            refresh.OpenPicker();
            refresh.SetCatalog(songs);
            refresh.Restore(selectedPath, 200);
            refresh.MarkPlaying(playingPath);
            var beforeSelected = refresh.SelectedSong.Path;
            var beforeScroll = refresh.ScrollRow;
            var changedList = new List<SongInfo>(songs);
            changedList.RemoveAt(5);
            changedList.Add(new SongInfo
            {
                Path = "/music/new/Artist - New.ogg",
                FileName = "Artist - New.ogg",
                Title = "New",
                Artist = "Artist",
                LengthSeconds = 42.0
            });
            refresh.SetCatalog(changedList);
            Program.Check(refresh.SelectedSong != null && refresh.SelectedSong.Path == beforeSelected &&
                          refresh.IsPlaying(playingPath) && refresh.ScrollRow == beforeScroll,
                "a song added and one removed keeps the selected song, the scroll row and the playing mark");

            // 4. Remove the playing song while it plays.
            var withoutPlaying = new List<SongInfo>(songs);
            withoutPlaying.RemoveAll(s => s.Path == playingPath);
            refresh.SetCatalog(withoutPlaying);
            Program.Check(refresh.IsPlaying(playingPath) &&
                          refresh.SelectedSong != null && refresh.SelectedSong.Path != playingPath,
                "removing the playing song keeps its playing mark and leaves a valid selected row");

            var musicSource = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "LocalMusic.cs"));
            var rescanStart = musicSource.IndexOf("private void ApplyPendingRescan()", StringComparison.Ordinal);
            var rescanEnd = rescanStart >= 0
                ? musicSource.IndexOf("public void SelectPlaylist", rescanStart, StringComparison.Ordinal)
                : -1;
            var rescan = rescanStart >= 0 && rescanEnd > rescanStart
                ? musicSource.Substring(rescanStart, rescanEnd - rescanStart)
                : string.Empty;
            var runtimeSource = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var stepStart = runtimeSource.IndexOf("private void StepSongPicker()", StringComparison.Ordinal);
            var stepEnd = stepStart >= 0
                ? runtimeSource.IndexOf("private static double SongFrameSeconds()", stepStart, StringComparison.Ordinal)
                : -1;
            var step = stepStart >= 0 && stepEnd > stepStart
                ? runtimeSource.Substring(stepStart, stepEnd - stepStart)
                : string.Empty;
            Program.Check(rescan.Contains("var keepPath = _currentPath;") &&
                          !rescan.Contains("_source.Stop") && !rescan.Contains("Destroy(") &&
                          !rescan.Contains("_currentPath = string.Empty") && !rescan.Contains("LoadPath(") &&
                          step.Contains("_songPicker.SetCatalog(songs);") &&
                          !step.Contains("ResetWordsForNewSong") && !step.Contains("_music.SelectFile"),
                "a rescan keeps the loaded clip and current path, so the current words run to the end; a catalog refresh never clears the current lyric file");

            // 5. Empty player.
            var empty = new SongPickerState();
            empty.OpenPicker();
            empty.SetCatalog(new List<SongInfo>());
            empty.Restore(playingPath, 20);
            Program.Check(empty.VisibleCount == 0 && empty.Total == 0 && empty.Selected == -1 &&
                          empty.SelectedSong == null && empty.ScrollRow == 0 && empty.MaxScroll == 0f &&
                          SongPickerFormat.EmptyLine(string.Empty) == "No songs in the song folder.",
                "an empty player shows an empty list with no crash");
            empty.SetCatalog(songs);
            Program.Check(empty.VisibleCount == songs.Count && empty.Selected >= 0,
                "a later full list fills the picker again");
        }

        private static List<SongInfo> MakeLibrary(int count)
        {
            var songs = new List<SongInfo>(count);
            for (var i = 0; i < count; i++)
            {
                var title = "Track " + (i + 1).ToString("000", CultureInfo.InvariantCulture);
                var artist = "Band " + (i % 40).ToString(CultureInfo.InvariantCulture);
                songs.Add(new SongInfo
                {
                    Path = "/music/" + artist + " - " + title + ".ogg",
                    FileName = artist + " - " + title + ".ogg",
                    Title = title,
                    Artist = artist,
                    LengthSeconds = 60.0 + (i % 180)
                });
            }

            return songs;
        }
    }
}
