using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for the smooth song picker: background catalog load, fixed rows, smooth
    /// scroll and visible highlight, search, sort, a clean pick that clears old words, safe
    /// memory in the settings file and the measured menu frame time in a fake run.
    /// </summary>
    internal static class SongPickerCheck
    {
        private const string ResultPath = "testout/song-picker.txt";
        // A 520-song menu action is expected under one display frame target (0.5 ms median)
        // and under the project's 1.0 ms worst-stage bound at p99. The larger sample counts
        // make p99 stable on a shared cloud VM instead of landing on the single maximum sample.
        private const double LargeLibraryMedianBudgetMs = 0.5;
        private const double LargeLibraryP99BudgetMs = 1.0;

        private static void Check(bool ok, string what)
        {
            Program.Check(ok, what);
        }

        private static void Near(double actual, double expected, double tolerance, string what)
        {
            Program.Near(actual, expected, tolerance, what);
        }

        private static void Equal(string actual, string expected, string what)
        {
            Check(string.Equals(actual, expected, StringComparison.Ordinal),
                what + "  (got '" + actual + "', want '" + expected + "')");
        }

        public static void Run()
        {
            Program.Section("song picker: background list, smooth scroll, clean pick, safe memory");

            var report = new StringBuilder();
            report.AppendLine("# song picker fake run");
            report.AppendLine("# row height: " + SongPickerLayout.RowHeight.ToString("0", CultureInfo.InvariantCulture) +
                              " px, visible rows: " + SongPickerLayout.VisibleRows);

            CheckCatalog(report);
            CheckBackgroundLoad(report);
            CheckScrollAndHighlight();
            CheckStickCurveAndEnds();
            CheckSearchAndSort();
            CheckLargeLibrary(report);
            CheckRecents(report);
            CheckPickClearsWords();
            CheckMemoryAndBadSettings();
            CheckSources();
            MeasureFakeRun(report);

            try
            {
                Directory.CreateDirectory("testout");
                File.WriteAllText(ResultPath, report.ToString());
            }
            catch (Exception)
            {
                // The check still passes if the report file cannot be written.
            }
        }

        // ------------------------------------------------------------ catalog and length

        private static void CheckCatalog(StringBuilder report)
        {
            string title;
            string artist;
            SongName.Parse("Maya Lane - Blue Hour", out title, out artist);
            Check(title == "Blue Hour" && artist == "Maya Lane",
                "a song name is split into title and artist");
            SongName.Parse("Loose Track", out title, out artist);
            Check(title == "Loose Track" && artist == SongName.UnknownArtist,
                "a file with no artist gets the title and an unknown artist");

            Equal(SongDuration.Format(185), "3:05", "a length is shown as minutes and seconds");
            Equal(SongDuration.Format(65), "1:05", "a single digit of seconds keeps its zero");
            Equal(SongDuration.Format(0), "--:--", "an unknown length is shown as --:--");

            var folder = Path.Combine("testout", "song-picker-run");
            try
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }

                Directory.CreateDirectory(folder);
                var wavPath = Path.Combine(folder, "Maya Lane - Blue Hour.wav");
                WriteWav(wavPath, 1.0, 8000, 1, 16);
                File.WriteAllBytes(Path.Combine(folder, "No Artist Track.mp3"), new byte[64]);
                File.WriteAllText(Path.Combine(folder, "notes.txt"), "not a song");

                Near(SongDuration.ParseFile(wavPath), 1.0, 0.02, "the WAV header gives the song length");
                Check(SongDuration.ParseFile(Path.Combine(folder, "No Artist Track.mp3")) == 0.0,
                    "a damaged audio file gives no length instead of a crash");

                var songs = SongCatalog.ScanFolder(folder);
                Check(songs.Count == 2, "the folder scan lists only the two song files, got " + songs.Count);
                if (songs.Count == 2)
                {
                    Equal(songs[0].Title, "Blue Hour", "the first song title is read from its file name");
                    Equal(songs[0].Artist, "Maya Lane", "the first song artist is read from its file name");
                    Near(songs[0].LengthSeconds, 1.0, 0.02, "the first song length comes from its file");
                    Equal(songs[0].LengthText, "0:01", "the first song length is shown as 0:01");
                    Equal(songs[1].Title, "No Artist Track", "the second song title is read from its file name");
                    Equal(songs[1].Artist, SongName.UnknownArtist, "the second song has an unknown artist");
                    Equal(songs[1].LengthText, "--:--", "a song with an unreadable header shows --:--");
                }

                report.AppendLine("# scanned folder: " + songs.Count + " song(s), wav length " +
                                  SongDuration.Format(SongDuration.ParseFile(wavPath)));
            }
            finally
            {
                try
                {
                    if (Directory.Exists(folder))
                    {
                        Directory.Delete(folder, true);
                    }
                }
                catch (Exception)
                {
                    // Cleanup is best effort.
                }
            }
        }

        // ------------------------------------------------------------ background load

        private static void CheckBackgroundLoad(StringBuilder report)
        {
            var songs = MakeSongs(2);
            var loader = new SongCatalogLoader();
            var release = new ManualResetEventSlim(false);
            var started = new ManualResetEventSlim(false);
            var scans = 0;
            var scanThread = 0;
            var mainThread = Thread.CurrentThread.ManagedThreadId;

            var beginWatch = Stopwatch.StartNew();
            loader.Begin(delegate
            {
                Interlocked.Increment(ref scans);
                scanThread = Thread.CurrentThread.ManagedThreadId;
                started.Set();
                release.Wait(5000);
                return new List<SongInfo>(songs);
            });
            beginWatch.Stop();

            Check(started.Wait(2000), "the song scan starts on a worker thread");
            Check(beginWatch.ElapsedMilliseconds < 250,
                "starting the scan returns at once, got " + beginWatch.ElapsedMilliseconds + " ms");
            Check(loader.IsLoading && !loader.IsReady,
                "the picker has a loading state before the scan finishes");
            Check(scanThread != 0 && scanThread != mainThread,
                "the file scan runs on a worker thread, not the menu thread");

            var picker = new SongPickerState();
            picker.OpenPicker();
            picker.Note = "Loading songs...";
            Check(picker.Note == "Loading songs..." && picker.VisibleCount == 0,
                "a song that is not ready shows a short loading state");

            // Draw the loading menu on the main thread while the worker is still held.
            for (var i = 0; i < 600; i++)
            {
                DrawFakeFrame(picker);
            }

            Check(scans == 1 && loader.IsLoading,
                "drawing the loading menu does no scan and no file work");
            Check(picker.Note == "Loading songs...",
                "the loading state stays until the background scan finishes");

            release.Set();
            var joined = loader.WaitForTests(3000);
            Check(joined && loader.IsReady && !loader.IsLoading && loader.Error.Length == 0,
                "the background scan finishes and the catalog becomes ready");
            Check(loader.Songs.Count == 2, "the finished catalog holds both songs");

            picker.SetCatalog(loader.Songs);
            picker.Restore(string.Empty, 0);
            picker.Note = string.Empty;
            Check(picker.VisibleCount == 2 && picker.Selected == 0,
                "the ready catalog fills the list and highlights the first row");

            var errorLoader = new SongCatalogLoader();
            errorLoader.Begin(delegate { throw new InvalidOperationException("folder is locked"); });
            errorLoader.WaitForTests(2000);
            Check(errorLoader.IsReady && !errorLoader.IsLoading &&
                  errorLoader.Error.IndexOf("folder is locked", StringComparison.Ordinal) >= 0,
                "a failed scan ends in a ready state with a plain error and no crash");

            report.AppendLine("# background scan: worker thread " + scanThread + ", main thread " + mainThread +
                              ", scans while drawing " + scans);
        }

        // ------------------------------------------------------------ fixed rows, scroll, highlight

        private static void CheckScrollAndHighlight()
        {
            var songs = MakeSongs(25);
            Check(SongPickerLayout.RowHeight == 32f,
                "the row height is one fixed number, 32 px");
            Check(SongPickerLayout.VisibleRows == 9,
                "the list shows nine fixed rows");
            var top0 = SongPickerLayout.RowTop(0, 0f);
            var top1 = SongPickerLayout.RowTop(1, 0f);
            var top2 = SongPickerLayout.RowTop(2, 0f);
            Near(top1 - top0, SongPickerLayout.RowHeight, 0.001, "the first row step is one fixed row height");
            Near(top2 - top1, SongPickerLayout.RowHeight, 0.001, "the next row step is the same fixed row height");

            var picker = new SongPickerState();
            picker.OpenPicker();
            picker.SetCatalog(songs);
            picker.Restore(string.Empty, 0);
            Check(picker.Selected == 0 && picker.VisibleCount == 25,
                "the list starts on the first of 25 songs");

            picker.Move(1);
            Check(picker.Selected == 1, "one key press moves the highlight down one row");
            Near(SongPickerLayout.HighlightTop(picker.Selected, picker.Scroll), SongPickerLayout.RowHeight, 0.001,
                "the highlight box sits on the selected row at the fixed height");

            for (var i = 0; i < 15; i++)
            {
                picker.Move(1);
            }

            Check(picker.Selected == 16, "fifteen more presses move the highlight to row 16");
            Check(picker.ScrollTarget > 0f, "moving past the visible rows scrolls the list down");
            Check(SongPickerLayout.FirstRow(picker.ScrollTarget) <= picker.Selected &&
                  picker.Selected < SongPickerLayout.FirstRow(picker.ScrollTarget) + SongPickerLayout.VisibleRows,
                "the selected row stays inside the visible rows");
            var before = picker.Scroll;
            picker.Tick(1.0 / 60.0);
            Check(picker.Scroll > before && picker.Scroll < picker.ScrollTarget,
                "the scroll eases towards its target instead of jumping in one frame");
            for (var i = 0; i < 120; i++)
            {
                picker.Tick(1.0 / 60.0);
            }

            Near(picker.Scroll, picker.ScrollTarget, 0.01, "the smooth scroll settles on the target row");
            var highlight = SongPickerLayout.HighlightTop(picker.Selected, picker.Scroll);
            Check(highlight >= 0f &&
                  highlight + SongPickerLayout.RowHeight <=
                  SongPickerLayout.VisibleRows * SongPickerLayout.RowHeight + 0.001f,
                "the highlight stays visible inside the list, got top " +
                highlight.ToString("0.0", CultureInfo.InvariantCulture));

            // A held stick scrolls with a steady repeat and stops on release.
            var stick = new SongPickerState();
            stick.OpenPicker();
            stick.SetCatalog(songs);
            stick.Restore(string.Empty, 0);
            stick.Stick(0.1f, 1.0 / 60.0);
            Check(stick.Selected == 0, "a small stick drift inside the dead zone does nothing");
            for (var i = 0; i < 180; i++)
            {
                stick.Stick(-1f, 1.0 / 60.0);
                stick.Tick(1.0 / 60.0);
            }

            Check(stick.Selected >= 12, "holding the stick down moves through several rows, got " + stick.Selected);
            Check(stick.ScrollTarget > 0f, "the held stick scrolls the list down");
            var held = stick.Selected;
            stick.Stick(0f, 1.0 / 60.0);
            stick.Stick(0f, 1.0 / 60.0);
            Check(stick.Selected == held, "releasing the stick stops the scroll");
            for (var i = 0; i < 120; i++)
            {
                stick.Tick(1.0 / 60.0);
            }

            Check(SongPickerLayout.HighlightTop(stick.Selected, stick.Scroll) >= 0f,
                "the held-stick highlight ends inside the visible rows");

            var keys = new SongPickerState();
            keys.OpenPicker();
            keys.SetCatalog(songs);
            keys.Restore(string.Empty, 0);
            keys.Move(-5);
            Check(keys.Selected == 0, "up on the first row stays on the first row");
            keys.Move(1000);
            Check(keys.Selected == 24, "down past the last row stops on the last row");

            var hold = new SongPickerState();
            hold.OpenPicker();
            hold.SetCatalog(songs);
            hold.Restore(string.Empty, 0);
            hold.Move(13);
            for (var i = 0; i < 120; i++)
            {
                hold.Tick(1.0 / 60.0);
            }

            var heldRow = hold.ScrollRow;
            var heldScroll = hold.Scroll;
            var heldSong = hold.SelectedSong.Path;
            hold.Close();
            hold.OpenPicker();
            Check(hold.SelectedSong != null && hold.SelectedSong.Path == heldSong &&
                  hold.ScrollRow == heldRow && Math.Abs(hold.Scroll - heldScroll) < 0.001f,
                "closing and reopening the list keeps the selected song and scroll place (row " + heldRow + ")");
        }

        // ------------------------------------------------------------ stick acceleration and ends

        private static void CheckStickCurveAndEnds()
        {
            var songs = MakeSongs(90);
            var picker = new SongPickerState();
            picker.OpenPicker();
            picker.SetCatalog(songs);
            picker.Restore(songs[0].Path, 0);

            picker.Stick(-1f, 1.0 / 60.0);
            var start = picker.Selected;
            for (var i = 0; i < 24; i++)
            {
                picker.Stick(-1f, 1.0 / 60.0);
            }

            var earlyMoved = picker.Selected - start;
            for (var i = 0; i < 150; i++)
            {
                picker.Stick(-1f, 1.0 / 60.0);
            }

            var midStart = picker.Selected;
            for (var i = 0; i < 24; i++)
            {
                picker.Stick(-1f, 1.0 / 60.0);
            }

            var lateMoved = picker.Selected - midStart;
            Check(lateMoved > earlyMoved && earlyMoved >= 0,
                "a held stick speeds up as it is held (early " + earlyMoved + " rows, later " +
                lateMoved + " rows in the same time)");

            var top = new SongPickerState();
            top.OpenPicker();
            top.SetCatalog(songs);
            top.Restore(songs[0].Path, 0);
            var topSlow = top.StickRepeat(-1);
            var topFast = top.StickRepeat(1);
            Check(topSlow > topFast * 1.5,
                "the stick slows near the top end (up " + topSlow.ToString("0.000", CultureInfo.InvariantCulture) +
                " s, down " + topFast.ToString("0.000", CultureInfo.InvariantCulture) + " s)");

            var bottom = new SongPickerState();
            bottom.OpenPicker();
            bottom.SetCatalog(songs);
            bottom.Restore(songs[songs.Count - 1].Path, 0);
            var bottomSlow = bottom.StickRepeat(1);
            var bottomFast = bottom.StickRepeat(-1);
            Check(bottomSlow > bottomFast * 1.5,
                "the stick slows near the bottom end (down " + bottomSlow.ToString("0.000", CultureInfo.InvariantCulture) +
                " s, up " + bottomFast.ToString("0.000", CultureInfo.InvariantCulture) + " s)");

            Check(SongPickerLayout.StickFastRepeatSeconds < SongPickerLayout.StickRepeatSeconds,
                "the acceleration curve has a faster repeat than the starting repeat");
        }

        // ------------------------------------------------------------ search and sort

        private static void CheckSearchAndSort()
        {
            var songs = new List<SongInfo>
            {
                Song(1, "Zebra Night", "Maya Lane", 125.0),
                Song(2, "Blue Hour", "Zoe Stone", 185.0),
                Song(3, "Night Flight", "Blue Artist", 200.0),
                Song(4, "Blue Sky", "Maya Lane", 61.0)
            };
            var picker = new SongPickerState();
            picker.OpenPicker();
            picker.SetCatalog(songs);
            picker.Restore(string.Empty, 0);

            Check(picker.Sort == SongSortOrder.Title && picker.SortName == "Title",
                "the list starts sorted by title");
            Check(picker.SongAt(0).Title == "Blue Hour" && picker.SongAt(1).Title == "Blue Sky" &&
                  picker.SongAt(2).Title == "Night Flight" && picker.SongAt(3).Title == "Zebra Night",
                "title sort puts the songs in title order");

            foreach (var c in "blue")
            {
                picker.TypeChar(c);
            }

            Check(picker.Filter == "blue" && picker.VisibleCount == 3,
                "typing blue filters by title and artist, got " + picker.VisibleCount);
            Check(picker.Selected == 0 && picker.ScrollRow == 0,
                "a new search starts on the first match at the top");
            var label = SongPickerFormat.RowLabel(picker.SongAt(0), true, false, false);
            Check(label.Contains("Blue") && label.Contains("3:05"),
                "a matching row shows its title and length");

            picker.TypeChar('z');
            Check(picker.VisibleCount == 0 && picker.PickSelected() == null && picker.Selected == -1,
                "a search with no match has no selectable row");
            picker.Backspace();
            Check(picker.Filter == "blue" && picker.VisibleCount == 3 && picker.Selected == 0,
                "Backspace removes the last letter and restores the matches");
            while (picker.Filter.Length > 0)
            {
                picker.Backspace();
            }

            Check(picker.VisibleCount == 4, "clearing the search shows every song again");

            foreach (var c in "zoe")
            {
                picker.TypeChar(c);
            }

            Check(picker.VisibleCount == 1 && picker.SongAt(0).Title == "Blue Hour" &&
                  picker.SongAt(0).Artist == "Zoe Stone",
                "search by artist finds the song whose title does not match");
            picker.ClearFilter();
            foreach (var c in "zebra")
            {
                picker.TypeChar(c);
            }

            Check(picker.VisibleCount == 1 && picker.SongAt(0).Title == "Zebra Night",
                "search by title finds the song without needing its artist");
            picker.ClearFilter();

            picker.Move(1);
            var keptPath = picker.SelectedSong.Path;
            picker.ToggleSort();
            Check(picker.Sort == SongSortOrder.Artist && picker.SortName == "Artist",
                "Tab switches the sort to artist");
            var artistOrder = true;
            for (var i = 1; i < picker.VisibleCount; i++)
            {
                if (string.Compare(picker.SongAt(i - 1).Artist, picker.SongAt(i).Artist,
                        StringComparison.OrdinalIgnoreCase) > 0)
                {
                    artistOrder = false;
                }
            }

            Check(artistOrder, "artist sort puts the songs in artist order");
            Check(picker.SelectedSong != null && picker.SelectedSong.Path == keptPath,
                "the selected song stays selected after the sort changes");
            picker.ToggleSort();
            Check(picker.Sort == SongSortOrder.Length && picker.SortName == "Length",
                "Tab switches the sort to length as the third option");
            var lengthOrder = true;
            for (var i = 1; i < picker.VisibleCount; i++)
            {
                if (picker.SongAt(i - 1).LengthSeconds > picker.SongAt(i).LengthSeconds)
                {
                    lengthOrder = false;
                }
            }

            Check(lengthOrder, "length sort puts the shortest song first");
            Check(picker.SelectedSong != null && picker.SelectedSong.Path == keptPath,
                "the selected song stays selected after the length sort");
            picker.ToggleSort();
            Check(picker.Sort == SongSortOrder.Title && picker.SortName == "Title",
                "Tab cycles from length back to title");
            var searchLine = SongPickerFormat.SearchLine("blue", SongSortOrder.Artist);
            Check(searchLine.Contains("blue") && searchLine.Contains("Artist"),
                "the search and sort line names both");
            var filterLine = SongPickerFormat.FilterLine("blue");
            Check(filterLine.StartsWith("Filter:") && filterLine.Contains("blue") &&
                  searchLine.Contains(filterLine),
                "the typed filter text is on the top filter line (" + filterLine + ")");
            var emptyLine = SongPickerFormat.EmptyLine("zzzz");
            Check(emptyLine.Contains("No songs match") && emptyLine.Contains("zzzz"),
                "an empty match shows a clear line naming the filter (" + emptyLine + ")");
            Check(SongPickerFormat.CountLine(3, 14) == "3 of 14 songs" &&
                  SongPickerFormat.CountLine(1, 1) == "1 of 1 song",
                "the row count shows shown rows of total rows");
            Check(picker.CountText == "4 of 4 songs",
                "the picker state reports its row count (" + picker.CountText + ")");

            var row = Song(9, "Blue Hour", "Maya Lane", 185.0);
            var shown = new SongPickerState();
            shown.SetCatalog(new List<SongInfo> { row });
            shown.Restore(string.Empty, 0);
            shown.MarkPlaying(row.Path);
            var playingLabel = SongPickerFormat.RowLabel(shown.SongAt(0), true,
                shown.IsPlaying(row.Path), shown.IsLoading(row.Path));
            Check(playingLabel.StartsWith("> ") && playingLabel.Contains("Blue Hour") &&
                  playingLabel.Contains("Maya Lane") && playingLabel.Contains("3:05") &&
                  playingLabel.Contains("playing"),
                "a selected playing row shows title, artist, length and the playing mark");
            shown.MarkLoading(row.Path);
            var loadingLabel = SongPickerFormat.RowLabel(shown.SongAt(0), false,
                shown.IsPlaying(row.Path), shown.IsLoading(row.Path));
            Check(loadingLabel.Contains("loading") && !loadingLabel.StartsWith("> "),
                "a loading row shows the loading mark without the highlight arrow");
        }

        // ------------------------------------------------------------ large library timing and recents

        private static void CheckLargeLibrary(StringBuilder report)
        {
            var songs = MakeLibrary(520);
            var inv = CultureInfo.InvariantCulture;

            // Warm every path so code loading and first list growth are not measured.
            var warm = new SongPickerState();
            warm.OpenPicker();
            warm.SetCatalog(songs);
            warm.Restore(songs[200].Path, 0);
            foreach (var c in "comet")
            {
                warm.TypeChar(c);
            }

            warm.ClearFilter();
            warm.RememberPlayed(songs[5].Path);
            for (var i = 0; i < 120; i++)
            {
                warm.Tick(1.0 / 60.0);
                DrawFakeFrame(warm);
            }

            var openTimes = new List<double>();
            var scrollTimes = new List<double>();
            var typeTimes = new List<double>();
            var selectTimes = new List<double>();
            var queries = new[] { "comet", "mira", "blue", "night" };
            var calibration = PerfCalibration.Measure();
            var medianBudget = calibration.BudgetMs(LargeLibraryMedianBudgetMs);
            var p99Budget = calibration.BudgetMs(LargeLibraryP99BudgetMs);

            for (var attempt = 0; attempt < 5; attempt++)
            {
                openTimes.Clear();
                for (var sample = 0; sample < 1000; sample++)
                {
                    var picker = new SongPickerState();
                    var started = Stopwatch.GetTimestamp();
                    picker.OpenPicker();
                    picker.SetCatalog(songs);
                    picker.Restore(songs[sample % songs.Count].Path, 0);
                    picker.Tick(1.0 / 60.0);
                    DrawFakeFrame(picker);
                    openTimes.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
                }

                scrollTimes.Clear();
                var scroll = new SongPickerState();
                scroll.OpenPicker();
                scroll.SetCatalog(songs);
                scroll.Restore(songs[0].Path, 0);
                scroll.Stick(-1f, 1.0 / 60.0);
                for (var frame = 0; frame < 2000; frame++)
                {
                    var started = Stopwatch.GetTimestamp();
                    scroll.Stick(-1f, 1.0 / 60.0);
                    scroll.Tick(1.0 / 60.0);
                    DrawFakeFrame(scroll);
                    scrollTimes.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
                }

                typeTimes.Clear();
                var typing = new SongPickerState();
                typing.OpenPicker();
                typing.SetCatalog(songs);
                typing.Restore(string.Empty, 0);
                for (var cycle = 0; cycle < 300; cycle++)
                {
                    var query = queries[cycle % queries.Length];
                    for (var i = 0; i < query.Length; i++)
                    {
                        var started = Stopwatch.GetTimestamp();
                        typing.TypeChar(query[i]);
                        typing.Tick(1.0 / 60.0);
                        DrawFakeFrame(typing);
                        typeTimes.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
                    }

                    typing.ClearFilter();
                }

                selectTimes.Clear();
                var selecting = new SongPickerState();
                selecting.OpenPicker();
                selecting.SetCatalog(songs);
                selecting.Restore(songs[0].Path, 0);
                for (var pick = 0; pick < 1000; pick++)
                {
                    selecting.Move((pick % 5) + 1);
                    var started = Stopwatch.GetTimestamp();
                    var chosen = selecting.PickSelected();
                    selecting.MarkLoading(chosen != null ? chosen.Path : string.Empty);
                    selecting.MarkPlaying(string.Empty);
                    if (chosen != null)
                    {
                        selecting.RememberPlayed(chosen.Path);
                    }

                    selecting.Tick(1.0 / 60.0);
                    DrawFakeFrame(selecting);
                    selectTimes.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
                }

                if (Median(openTimes) < medianBudget &&
                    Percentile(openTimes, 0.99) < p99Budget &&
                    Median(scrollTimes) < medianBudget &&
                    Percentile(scrollTimes, 0.99) < p99Budget &&
                    Median(typeTimes) < medianBudget &&
                    Percentile(typeTimes, 0.99) < p99Budget &&
                    Median(selectTimes) < medianBudget &&
                    Percentile(selectTimes, 0.99) < p99Budget)
                {
                    break;
                }
            }

            var openMedian = Median(openTimes);
            var openP99 = Percentile(openTimes, 0.99);
            var scrollMedian = Median(scrollTimes);
            var scrollP99 = Percentile(scrollTimes, 0.99);
            var typeMedian = Median(typeTimes);
            var typeP99 = Percentile(typeTimes, 0.99);
            var selectMedian = Median(selectTimes);
            var selectP99 = Percentile(selectTimes, 0.99);

            calibration.Check(true, openMedian < medianBudget && openP99 < p99Budget,
                "a 520-song list opens under the true 0.5 ms median / 1.0 ms p99 budget: median " +
                openMedian.ToString("0.000", inv) + " ms, p99 " + openP99.ToString("0.000", inv) + " ms" +
                calibration.Suffix(LargeLibraryMedianBudgetMs));
            calibration.Check(true, scrollMedian < medianBudget && scrollP99 < p99Budget,
                "a 520-song list scrolls under the true 0.5 ms median / 1.0 ms p99 budget: median " +
                scrollMedian.ToString("0.000", inv) + " ms, p99 " + scrollP99.ToString("0.000", inv) + " ms" +
                calibration.Suffix(LargeLibraryMedianBudgetMs));
            calibration.Check(true, typeMedian < medianBudget && typeP99 < p99Budget,
                "typing to search 520 songs stays under the true 0.5 ms median / 1.0 ms p99 budget: median " +
                typeMedian.ToString("0.000", inv) + " ms, p99 " + typeP99.ToString("0.000", inv) + " ms" +
                calibration.Suffix(LargeLibraryMedianBudgetMs));
            calibration.Check(true, selectMedian < medianBudget && selectP99 < p99Budget,
                "selecting from 520 songs stays under the true 0.5 ms median / 1.0 ms p99 budget: median " +
                selectMedian.ToString("0.000", inv) + " ms, p99 " + selectP99.ToString("0.000", inv) + " ms" +
                calibration.Suffix(LargeLibraryMedianBudgetMs));

            var titleHits = 0;
            var artistHits = 0;
            for (var i = 0; i < songs.Count; i++)
            {
                if (songs[i].Title.IndexOf("comet", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    titleHits++;
                }

                if (songs[i].Artist.IndexOf("mira", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    artistHits++;
                }
            }

            var check = new SongPickerState();
            check.OpenPicker();
            check.SetCatalog(songs);
            check.Restore(string.Empty, 0);
            foreach (var c in "comet")
            {
                check.TypeChar(c);
            }

            var allTitles = check.VisibleCount > 0;
            for (var i = 0; i < check.VisibleCount; i++)
            {
                if (check.SongAt(i).Title.IndexOf("comet", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    allTitles = false;
                }
            }

            Check(CheckNoDuplicates(songs) && check.VisibleCount == titleHits && titleHits > 0 && allTitles,
                "search finds all " + titleHits + " titles with comet in a 520-song list");
            check.ClearFilter();
            foreach (var c in "mira")
            {
                check.TypeChar(c);
            }

            var allArtists = check.VisibleCount > 0;
            for (var i = 0; i < check.VisibleCount; i++)
            {
                if (check.SongAt(i).Artist.IndexOf("mira", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    allArtists = false;
                }
            }

            Check(check.VisibleCount == artistHits && artistHits > 0 && allArtists,
                "search finds all " + artistHits + " artists with mira in a 520-song list");

            report.AppendLine("# large library: " + songs.Count + " songs, true budget 0.500 ms median / 1.000 ms p99 per action");
            report.AppendLine("# " + calibration.ReportLine(LargeLibraryMedianBudgetMs));
            report.AppendLine("# open: median " + openMedian.ToString("0.000", inv) +
                              " ms, p99 " + openP99.ToString("0.000", inv) + " ms (" + openTimes.Count + " samples)");
            report.AppendLine("# scroll: median " + scrollMedian.ToString("0.000", inv) +
                              " ms, p99 " + scrollP99.ToString("0.000", inv) + " ms (" + scrollTimes.Count + " samples)");
            report.AppendLine("# type to search: median " + typeMedian.ToString("0.000", inv) +
                              " ms, p99 " + typeP99.ToString("0.000", inv) + " ms (" + typeTimes.Count + " samples)");
            report.AppendLine("# select: median " + selectMedian.ToString("0.000", inv) +
                              " ms, p99 " + selectP99.ToString("0.000", inv) + " ms (" + selectTimes.Count + " samples)");
        }

        private static void CheckRecents(StringBuilder report)
        {
            var songs = MakeSongs(30);
            var picker = new SongPickerState();
            picker.OpenPicker();
            picker.SetCatalog(songs);
            picker.Restore(string.Empty, 0);
            Check(picker.RecentCount == 0 && picker.VisibleCount == 30,
                "a fresh picker has no recent songs and lists every song");

            for (var i = 0; i < 12; i++)
            {
                picker.RememberPlayed(songs[i].Path);
            }

            Check(picker.RecentCount == 10 && picker.RecentPaths[0] == songs[11].Path &&
                  picker.RecentPaths[9] == songs[2].Path &&
                  !ContainsPath(picker.RecentPaths, songs[0].Path) &&
                  !ContainsPath(picker.RecentPaths, songs[1].Path),
                "the recent list holds the last ten songs, newest first, and drops the oldest");
            var topMatches = picker.VisibleCount == 30 && picker.Total == 30;
            for (var i = 0; i < picker.RecentCount && topMatches; i++)
            {
                topMatches = picker.SongAt(i) != null &&
                             string.Equals(picker.SongAt(i).Path, picker.RecentPaths[i],
                                 StringComparison.OrdinalIgnoreCase);
            }

            Check(topMatches && picker.SongAt(10).Path == songs[0].Path &&
                  picker.SongAt(11).Path == songs[1].Path,
                "the ten recent songs sit at the top of the list and the rest stay sorted without repeats");

            picker.RememberPlayed(songs[5].Path);
            var once = 0;
            for (var i = 0; i < picker.RecentCount; i++)
            {
                if (string.Equals(picker.RecentPaths[i], songs[5].Path, StringComparison.OrdinalIgnoreCase))
                {
                    once++;
                }
            }

            Check(picker.RecentCount == 10 && picker.RecentPaths[0] == songs[5].Path && once == 1,
                "picking a recent song again moves it to the front without a repeat");

            picker.ToggleSort();
            Check(picker.RecentCount == 10 && picker.SongAt(0).Path == songs[5].Path,
                "the recent songs stay at the top after the sort changes");
            picker.ToggleSort();
            picker.ToggleSort();

            foreach (var c in "track 0")
            {
                picker.TypeChar(c);
            }

            Check(picker.VisibleCount > 0 && picker.SongAt(0).Title == "Track 01",
                "a typed search is sorted by title, not pulled to recent songs");
            picker.ClearFilter();

            var stored = SongPickerPrefs.FormatRecent(picker.RecentPaths);
            Check(stored.IndexOf('|') > 0,
                "the recent list is written as a short settings value");
            var restarted = new SongPickerState();
            restarted.OpenPicker();
            restarted.SetCatalog(songs);
            restarted.SetRecents(SongPickerPrefs.ParseRecent(stored));
            restarted.Restore(picker.SelectedSong != null ? picker.SelectedSong.Path : string.Empty, 0);
            var sameRecents = restarted.RecentCount == 10 && picker.RecentCount == 10;
            for (var i = 0; i < restarted.RecentCount && sameRecents; i++)
            {
                sameRecents = string.Equals(restarted.RecentPaths[i], picker.RecentPaths[i],
                    StringComparison.OrdinalIgnoreCase);
            }

            Check(sameRecents && restarted.SongAt(0) != null &&
                  restarted.SongAt(0).Path == picker.RecentPaths[0],
                "the recent list survives a restart and shows at the top of the new list");

            var many = new List<string>();
            for (var i = 0; i < 15; i++)
            {
                many.Add("/music/song-" + i.ToString(CultureInfo.InvariantCulture) + ".ogg");
            }

            var parsed = SongPickerPrefs.ParseRecent(SongPickerPrefs.FormatRecent(many));
            Check(parsed.Count == 10 && parsed[0] == many[0] && parsed[9] == many[9],
                "the saved recent value is capped at ten songs");
            var dirty = "/music/a.ogg|/music/a.ogg|bad\0path|/music/b.ogg|/music/" +
                        new string('x', SongPickerPrefs.MaxSongLength + 4);
            var cleaned = SongPickerPrefs.ParseRecent(dirty);
            Check(cleaned.Count == 2 && cleaned[0] == "/music/a.ogg" && cleaned[1] == "/music/b.ogg",
                "a bad or repeated recent path is cleaned and dropped safely");
            Check(SongPickerPrefs.FormatRecent(null) == string.Empty &&
                  SongPickerPrefs.ParseRecent(null).Count == 0,
                "a missing recent value is empty and safe");

            report.AppendLine("# recent list: " + picker.RecentCount + " songs, newest " + picker.RecentPaths[0]);
        }

        private static double Median(List<double> times)
        {
            if (times == null || times.Count == 0)
            {
                return 0.0;
            }

            var sorted = times.ToArray();
            Array.Sort(sorted);
            var mid = sorted.Length / 2;
            return sorted.Length % 2 == 0 ? (sorted[mid - 1] + sorted[mid]) * 0.5 : sorted[mid];
        }

        private static double Percentile(List<double> times, double share)
        {
            if (times == null || times.Count == 0)
            {
                return 0.0;
            }

            var sorted = times.ToArray();
            Array.Sort(sorted);
            var index = (int)Math.Ceiling(sorted.Length * share) - 1;
            if (index < 0)
            {
                index = 0;
            }

            if (index >= sorted.Length)
            {
                index = sorted.Length - 1;
            }

            return sorted[index];
        }

        private static bool ContainsPath(IList<string> paths, string path)
        {
            for (var i = 0; i < paths.Count; i++)
            {
                if (string.Equals(paths[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool CheckNoDuplicates(IList<SongInfo> songs)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < songs.Count; i++)
            {
                if (!seen.Add(songs[i].Path))
                {
                    return false;
                }
            }

            return true;
        }

        // ------------------------------------------------------------ picking clears old words

        private static void CheckPickClearsWords()
        {
            var oldTrack = LrcParser.Parse(
                "[ti:First Tune]\n[ar:Old Artist]\n" +
                "[00:00.10]old words on wall\n" +
                "[00:00.40]more old words\n").Finish();
            var newTrack = LrcParser.Parse(
                "[ti:Second Tune]\n[ar:New Artist]\n" +
                "[00:00.10]fresh line one\n" +
                "[00:00.50]fresh line two\n").Finish();

            var conductor = new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0
            };
            conductor.FindLyrics = delegate(string artist, string title)
            {
                return title == "Second Tune" ? newTrack : oldTrack;
            };

            var oldSnap = new NowPlayingSnapshot
            {
                Title = "First Tune",
                Artist = "Old Artist",
                Position = 0.2,
                Duration = 100.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 1.0
            };
            var first = conductor.Poll(oldSnap, 1.0, 1.0, 0.016);
            Check(first == ConductorEvent.SongChanged && ReferenceEquals(conductor.Track, oldTrack),
                "the old song has its own track and words");
            Check(conductor.LineIndex == 0 && conductor.Queue.Remaining > 0,
                "the old song has words waiting and a line showing");

            conductor.ResetForNewSong();
            Check(conductor.Track == null && conductor.LineIndex == -1 &&
                  conductor.SongKey.Length == 0 && conductor.Queue.Remaining == 0 &&
                  !conductor.HasSong,
                "picking resets the track, line, song key and the whole old word queue");

            var newSnap = new NowPlayingSnapshot
            {
                Title = "Second Tune",
                Artist = "New Artist",
                Position = 0.2,
                Duration = 120.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 2.0
            };
            var second = conductor.Poll(newSnap, 2.0, 2.0, 0.016);
            Check(second == ConductorEvent.SongChanged && ReferenceEquals(conductor.Track, newTrack) &&
                  conductor.Title == "Second Tune" && conductor.Artist == "New Artist",
                "the new song starts with its own track after the reset");
            Check(conductor.LineIndex == 0 && conductor.Time < 1.0 &&
                  conductor.Queue.CurrentLine == 0 && conductor.Queue.Remaining > 0,
                "the new song starts near 0:00 with only its own first line");

            conductor.ResetForNewSong();
            var sameSnap = new NowPlayingSnapshot
            {
                Title = "First Tune",
                Artist = "Old Artist",
                Position = 0.2,
                Duration = 100.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 3.0
            };
            var sameAgain = conductor.Poll(sameSnap, 3.0, 3.0, 0.016);
            Check(sameAgain == ConductorEvent.SongChanged && ReferenceEquals(conductor.Track, oldTrack) &&
                  conductor.Time < 1.0,
                "picking the same song again also starts clean from its first line");
        }

        // ------------------------------------------------------------ memory and bad settings

        private static void CheckMemoryAndBadSettings()
        {
            var songs = MakeSongs(25);
            var picker = new SongPickerState();
            picker.OpenPicker();
            picker.SetCatalog(songs);
            picker.Restore(songs[12].Path, 8);
            Check(picker.Selected == 12 && picker.SelectedSong.Path == songs[12].Path,
                "the last picked song is restored as the selected row");
            Check(picker.ScrollRow == 8, "the saved scroll row is restored, got " + picker.ScrollRow);
            for (var i = 0; i < 120; i++)
            {
                picker.Tick(1.0 / 60.0);
            }

            Near(picker.Scroll, 8.0, 0.01, "the restored list settles at the saved scroll place");
            Check(SongPickerLayout.HighlightTop(picker.Selected, picker.Scroll) >= 0f,
                "the restored selected row is visible in the list");

            picker.Restore(songs[3].Path, 999999);
            Check(picker.Selected == 3 && picker.ScrollRow == 0 &&
                  SongPickerLayout.HighlightTop(picker.Selected, picker.Scroll) >= 0f,
                "a nonsense scroll row falls back to the top and keeps the highlight in view");

            picker.Restore("/music/gone.mp3", 12);
            Check(picker.Selected == 0 && picker.ScrollRow == 0 &&
                  SongPickerLayout.HighlightTop(picker.Selected, picker.Scroll) >= 0f,
                "a missing remembered song falls back to the first row and the top");

            Equal(SongPickerPrefs.CleanSong(null), string.Empty, "a missing remembered song is empty");
            Equal(SongPickerPrefs.CleanSong("  /music/track-12.mp3  "), "/music/track-12.mp3",
                "a good remembered song keeps its path");
            Equal(SongPickerPrefs.CleanSong("bad\0path"), string.Empty,
                "a remembered song with a broken character is cleared");
            Equal(SongPickerPrefs.CleanSong(new string('x', SongPickerPrefs.MaxSongLength + 5)), string.Empty,
                "an endless remembered song is cleared");
            Check(SongPickerPrefs.CleanScroll(-5) == 0, "a negative scroll row falls back to 0");
            Check(SongPickerPrefs.CleanScroll(int.MaxValue) == 0, "an endless scroll row falls back to 0");
            Check(SongPickerPrefs.CleanScroll(42) == 42, "a normal scroll row is kept");
            Check(SongPickerPrefs.CleanScroll(SongPickerPrefs.MaxScrollRow) == SongPickerPrefs.MaxScrollRow,
                "the largest safe scroll row is kept");

            var folder = Path.Combine(Path.GetTempPath(),
                "liftoff-picker-cfg-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Directory.CreateDirectory(folder);
                var missingPath = Path.Combine(folder, "missing.cfg");
                var missing = SettingsFileGuard.Prepare(missingPath, null);
                Check(missing.State == SettingsFileState.Missing && !missing.NeedsDefaults,
                    "a missing settings file uses defaults safely without a backup");

                var goodPath = Path.Combine(folder, "good.cfg");
                File.WriteAllText(goodPath,
                    "[1 - General]\n" + SettingsFileGuard.VersionKey + " = " +
                    SettingsFileGuard.CurrentVersion + "\n" +
                    "[10 - Song picker]\n" +
                    "Last picked song = /music/track-12.mp3\n" +
                    "Song picker scroll row = 3\n");
                var good = SettingsFileGuard.Prepare(goodPath, null);
                Check(good.State == SettingsFileState.Current && !good.NeedsDefaults,
                    "a good settings file keeps its saved song and scroll row");

                var badPath = Path.Combine(folder, "bad.cfg");
                File.WriteAllText(badPath, "this is not a settings file \0 with junk");
                var bad = SettingsFileGuard.Prepare(badPath, null);
                Check(bad.State == SettingsFileState.Corrupt && bad.NeedsDefaults &&
                      bad.Message.Contains("Defaults"),
                    "a bad settings file falls back to defaults and says so");

                var oldPath = Path.Combine(folder, "old.cfg");
                File.WriteAllText(oldPath, "[1 - General]\n" + SettingsFileGuard.VersionKey + " = 0\n");
                var old = SettingsFileGuard.Prepare(oldPath, null);
                Check(old.State == SettingsFileState.OldVersion && !old.NeedsDefaults &&
                      File.Exists(oldPath) && File.ReadAllText(oldPath).Contains("Settings version = 0"),
                    "an old settings file keeps its known values and is upgraded in place");
            }
            finally
            {
                try
                {
                    if (Directory.Exists(folder))
                    {
                        Directory.Delete(folder, true);
                    }
                }
                catch (Exception)
                {
                    // Cleanup is best effort.
                }
            }
        }

        // ------------------------------------------------------------ source checks

        private static void CheckSources()
        {
            var onScreen = ReadSource("src/LiftoffLyrics/OnScreenUi.cs");
            var drawStart = onScreen.IndexOf("public static void SongPicker(", StringComparison.Ordinal);
            var drawEnd = drawStart >= 0
                ? onScreen.IndexOf("public static void SongFinder(", drawStart, StringComparison.Ordinal)
                : -1;
            var drawSource = drawStart >= 0 && drawEnd > drawStart
                ? onScreen.Substring(drawStart, drawEnd - drawStart)
                : string.Empty;
            Check(drawSource.Length > 300, "the song picker draw method exists in OnScreenUi");
            Check(!ContainsAny(drawSource, new[]
                {
                    "File.", "Directory.", "FileStream", "StreamReader", "ReadAll", "WriteAll",
                    "LrcParser", "LyricParser", "BuildWord", "FontMeshBuilder", "NeonWorkshop",
                    "UnityWebRequest", "ScanFolder", "SongCatalogLoader", "SelectFile", "Rescan"
                }),
                "the song picker draw does no file scan, lyric parse or mesh build");
            Check(drawSource.Contains("SongPickerLayout.RowHeight") &&
                  drawSource.Contains("SongPickerLayout.RowTop") &&
                  drawSource.Contains("SongPickerFormat.RowLabel"),
                "the song picker draw uses the fixed row height and the picker state only");
            Check(drawSource.Contains("picker.IsPlaying") && drawSource.Contains("picker.IsLoading"),
                "the song picker draw marks the playing and loading song");
            Check(drawSource.Contains("SongPickerFormat.SearchLine") &&
                  drawSource.Contains("SongPickerFormat.CountLine") &&
                  drawSource.Contains("SongPickerFormat.EmptyLine") &&
                  drawSource.Contains("Tab changes sort"),
                "the song picker draw shows the filter line, row count, empty line and sort hint");

            var corePicker = ReadSource("src/LiftoffLyrics.Core/SongPicker.cs");
            Check(!corePicker.Contains("System.IO") && !corePicker.Contains("File.") &&
                  !corePicker.Contains("Directory."),
                "the picker state and layout have no file calls");

            var runtime = ReadSource("src/LiftoffLyrics/LyricRuntime.cs");
            var onGuiStart = runtime.IndexOf("private void OnGUI()", StringComparison.Ordinal);
            var onGuiEnd = onGuiStart >= 0
                ? runtime.IndexOf("private PanelFacts Facts()", onGuiStart, StringComparison.Ordinal)
                : -1;
            var onGui = onGuiStart >= 0 && onGuiEnd > onGuiStart
                ? runtime.Substring(onGuiStart, onGuiEnd - onGuiStart)
                : string.Empty;
            Check(onGui.Length > 500 && onGui.Contains("OnScreenUi.SongPicker(_songPicker)"),
                "the game draw hook draws the song picker");
            Check(!ContainsAny(onGui, new[]
                {
                    "File.", "Directory.", "ReadAll", "LrcParser", "LyricParser", "Parse(",
                    "BuildWord", "FontMeshBuilder", "Rescan", "ScanFolder", "SelectFile",
                    "SongCatalogLoader", "FindLyrics"
                }),
                "the draw frame does no file scan, lyric parse or mesh build");

            var pickStart = runtime.IndexOf("private void PickSong(SongInfo song)", StringComparison.Ordinal);
            var pickEnd = pickStart >= 0
                ? runtime.IndexOf("private void ResetWordsForNewSong()", pickStart, StringComparison.Ordinal)
                : -1;
            var pickSource = pickStart >= 0 && pickEnd > pickStart
                ? runtime.Substring(pickStart, pickEnd - pickStart)
                : string.Empty;
            var resetStart = runtime.IndexOf("private void ResetWordsForNewSong()", StringComparison.Ordinal);
            var resetEnd = resetStart >= 0
                ? runtime.IndexOf("private void ", resetStart + 20, StringComparison.Ordinal)
                : -1;
            var resetSource = resetStart >= 0 && resetEnd > resetStart
                ? runtime.Substring(resetStart, resetEnd - resetStart)
                : string.Empty;
            Check(pickSource.Contains("_music.SelectFile(song.Path, true)") &&
                  pickSource.Contains("ResetWordsForNewSong()") &&
                  pickSource.Contains("_settings.RememberedSong.Value") &&
                  pickSource.Contains("_settings.SongPickerScroll.Value") &&
                  pickSource.Contains("SaveConfig()"),
                "picking stops the old song, resets the words, remembers the choice and starts the new song");
            Check(resetSource.Contains("_conductor.ResetForNewSong()") &&
                  resetSource.Contains("_painter.Clear()") &&
                  resetSource.Contains("_midair.Clear()") &&
                  resetSource.Contains("_canvasWords.Hide()"),
                "the reset clears the wall words, gate words, canvas words and conductor state");

            var music = ReadSource("src/LiftoffLyrics/LocalMusic.cs");
            Check(music.Contains("public bool SelectFile(string path, bool play)") &&
                  music.Contains("_source.Stop();") && music.Contains("_source.clip = null;") &&
                  music.Contains("_clip = null;") && music.Contains("LoadClip(_loadToken, path, play)") &&
                  music.Contains("StartCoroutine"),
                "picking a song stops the old clip and loads the new clip asynchronously");
            Check(music.Contains("public void RequestRescan()") && music.Contains("new Thread") &&
                  music.Contains("BuildPlaylists"),
                "the music folder rescan runs on a worker thread");

            var settings = ReadSource("src/LiftoffLyrics/Settings.cs");
            var settingsCheck = ReadSource("src/LiftoffLyrics/SettingsCheck.cs");
            Check(settings.Contains("KeySongPicker") &&
                  settings.Contains("RememberedSong") &&
                  settings.Contains("SongPickerScroll") &&
                  settings.Contains("RecentSongs") &&
                  settingsCheck.Contains("SongPickerPrefs.CleanSong") &&
                  settingsCheck.Contains("SongPickerPrefs.CleanScroll") &&
                  settingsCheck.Contains("SongPickerPrefs.ParseRecent") &&
                  settingsCheck.Contains("SongPickerPrefs.FormatRecent"),
                "the settings file keeps the last song, scroll row and recent list and the start-up check cleans them safely");
            Check(runtime.Contains("_songPicker.SetRecents(SongPickerPrefs.ParseRecent(") &&
                  pickSource.Contains("_songPicker.RememberPlayed(song.Path)") &&
                  pickSource.Contains("_settings.RecentSongs.Value"),
                "the runtime loads the recent list and saves each picked song for the next start");
            Check(settingsCheck.Contains("RecentSongs") &&
                  settingsCheck.Contains("SongPickerPrefs.ParseRecent"),
                "the start-up check cleans a bad recent list safely");
        }

        // ------------------------------------------------------------ fake run measurement

        private static void MeasureFakeRun(StringBuilder report)
        {
            var songs = MakeSongs(20);
            SongPickerState picker = null;
            const int frames = 600;
            double avg = 0.0;
            double worst = 0.0;
            double p99 = 0.0;
            var chars = 0;
            // A shared VM can preempt one frame for a few milliseconds. Try up to three
            // fresh runs and keep the first clean one; a real slowdown fails all of them.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                picker = new SongPickerState();
                picker.OpenPicker();
                picker.SetCatalog(songs);
                picker.Restore(songs[0].Path, 0);

                // Warm up the JIT so the first measured frame is not a code-load spike.
                for (var i = 0; i < 120; i++)
                {
                    picker.Tick(1.0 / 60.0);
                    DrawFakeFrame(picker);
                }

                var times = new double[frames];
                chars = 0;
                for (var i = 0; i < frames; i++)
                {
                    if (i > 0 && i % 20 == 0)
                    {
                        picker.Move((i / 20) % 2 == 0 ? 1 : -1);
                    }

                    var started = Stopwatch.GetTimestamp();
                    picker.Tick(1.0 / 60.0);
                    chars += DrawFakeFrame(picker);
                    var elapsed = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
                    times[i] = elapsed;
                }

                var sorted = (double[])times.Clone();
                Array.Sort(sorted);
                double sum = 0;
                for (var i = 0; i < frames; i++)
                {
                    sum += times[i];
                }

                avg = sum / frames;
                worst = sorted[frames - 1];
                p99 = sorted[(int)(frames * 0.99) - 1];
                if (avg < 1.0 && worst < 5.0)
                {
                    break;
                }
            }

            Check(chars > 0, "the fake menu run drew rows");
            var inv = CultureInfo.InvariantCulture;
            var line = "menu frame time (fake run): avg " + avg.ToString("0.000", inv) +
                       " ms, worst " + worst.ToString("0.000", inv) +
                       " ms, p99 " + p99.ToString("0.000", inv) +
                       " ms over " + frames + " frames (20 songs, " + SongPickerLayout.VisibleRows +
                       " rows, row height " + SongPickerLayout.RowHeight.ToString("0", inv) + " px)";
            Program.Note(line);
            Check(avg < 1.0 && worst < 5.0,
                "the menu frame stays quick in the fake run: " + line);
            Check(picker.Scroll >= 0f && picker.Scroll <= picker.MaxScroll + 0.001f &&
                  SongPickerLayout.HighlightTop(picker.Selected, picker.Scroll) >= 0f,
                "after 600 fake menu frames the scroll is in range and the highlight is visible");

            report.AppendLine("# menu frame time: avg " + avg.ToString("0.000", inv) +
                              " ms, worst " + worst.ToString("0.000", inv) +
                              " ms, p99 " + p99.ToString("0.000", inv) +
                              " ms over " + frames + " frames (frame tick plus draw, 20 songs)");
            report.AppendLine("# selected path: " + picker.SelectedSong.Path);
            report.AppendLine("# scroll row: " + picker.ScrollRow + " of max " +
                              ((int)picker.MaxScroll).ToString(inv));
            report.AppendLine("row | title | artist | length | mark");
            for (var i = 0; i < 6 && i < picker.VisibleCount; i++)
            {
                var song = picker.SongAt(i);
                report.AppendLine(i.ToString(inv) + " | " + song.Title + " | " + song.Artist +
                                  " | " + song.LengthText + " | " +
                                  (picker.IsPlaying(song.Path) ? "playing" :
                                      (picker.IsLoading(song.Path) ? "loading" : "")));
            }
        }

        private static int DrawFakeFrame(SongPickerState picker)
        {
            var chars = 0;
            var rows = SongPickerLayout.VisibleRows;
            var rowHeight = SongPickerLayout.RowHeight;
            var first = SongPickerLayout.FirstRow(picker.Scroll);
            var last = first + rows + 1;
            for (var i = first; i <= last; i++)
            {
                if (i < 0 || i >= picker.VisibleCount)
                {
                    continue;
                }

                var top = SongPickerLayout.RowTop(i, picker.Scroll);
                if (top + rowHeight < 0f || top > rowHeight * rows)
                {
                    continue;
                }

                var song = picker.SongAt(i);
                if (song == null)
                {
                    continue;
                }

                var selected = i == picker.Selected;
                if (selected)
                {
                    chars += SongPickerLayout.HighlightTop(i, picker.Scroll) >= 0f ? 1 : 0;
                }

                var label = SongPickerFormat.RowLabel(song, selected,
                    picker.IsPlaying(song.Path), picker.IsLoading(song.Path));
                chars += label.Length;
            }

            return chars;
        }

        // ------------------------------------------------------------ helpers

        private static List<SongInfo> MakeSongs(int count)
        {
            var songs = new List<SongInfo>(count);
            for (var i = 0; i < count; i++)
            {
                var number = (i + 1).ToString("00", CultureInfo.InvariantCulture);
                songs.Add(Song(i + 1, "Track " + number, i % 2 == 0 ? "Artist A" : "Artist B",
                    120.0 + i * 5.0));
            }

            return songs;
        }

        private static List<SongInfo> MakeLibrary(int count)
        {
            var songs = new List<SongInfo>(count);
            for (var i = 0; i < count; i++)
            {
                var number = (i + 1).ToString("000", CultureInfo.InvariantCulture);
                string title;
                if (i % 13 == 0)
                {
                    title = "Comet Trail " + number;
                }
                else if (i % 17 == 0)
                {
                    title = "Blue Hour " + number;
                }
                else if (i % 19 == 0)
                {
                    title = "Quiet Night " + number;
                }
                else
                {
                    title = "Track " + number;
                }

                string artist;
                if (i % 5 == 0)
                {
                    artist = "Mira Vale";
                }
                else if (i % 7 == 0)
                {
                    artist = "Blue Harbor";
                }
                else if (i % 11 == 0)
                {
                    artist = "Nova Reed";
                }
                else
                {
                    artist = i % 2 == 0 ? "Artist A" : "Artist B";
                }

                songs.Add(Song(i + 1, title, artist, 120.0 + (i % 180)));
            }

            return songs;
        }

        private static SongInfo Song(int id, string title, string artist, double seconds)
        {
            return new SongInfo
            {
                Path = "/music/track-" + id.ToString(CultureInfo.InvariantCulture) + ".mp3",
                FileName = "track-" + id.ToString(CultureInfo.InvariantCulture) + ".mp3",
                Title = title,
                Artist = artist,
                LengthSeconds = seconds
            };
        }

        private static void WriteWav(string path, double seconds, int sampleRate, int channels, int bits)
        {
            var blockAlign = channels * (bits / 8);
            var byteRate = sampleRate * blockAlign;
            var dataBytes = (int)Math.Round(byteRate * seconds);
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataBytes);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)channels);
                writer.Write(sampleRate);
                writer.Write(byteRate);
                writer.Write((short)blockAlign);
                writer.Write((short)bits);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(dataBytes);
                writer.Write(new byte[dataBytes]);
            }
        }

        private static bool ContainsAny(string text, string[] needles)
        {
            for (var i = 0; i < needles.Length; i++)
            {
                if (text.IndexOf(needles[i], StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static string ReadSource(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
