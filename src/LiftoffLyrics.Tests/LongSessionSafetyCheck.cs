using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 overnight long-session safety check: many lines over thousands of
    /// frames with the 3D look on, remembered spots saving, spot and song look files
    /// rewritten, the log written and the lyrics folder scanned. It checks flat memory,
    /// a bounded log, bounded data files with no duplicate entries or per-frame rewrites,
    /// and steady frame work per word after many lines.
    /// </summary>
    internal static class LongSessionSafetyCheck
    {
        private const string Artist = "Long Session Artist";
        private const string Map = "Flat Session Map";
        private const int SongCount = 90;
        private const int LinesPerSong = 12;
        private const int FramesPerLine = 20;
        private const int FixedLyrics = SongCount;
        private const int ChurnFiles = 300;

        private static string TitleOf(int song)
        {
            return "Song " + song.ToString("00", CultureInfo.InvariantCulture);
        }

        private static string LineText(int song, int line)
        {
            return "song " + song.ToString("00", CultureInfo.InvariantCulture) +
                   " line " + line.ToString("00", CultureInfo.InvariantCulture) + " words";
        }

        private static LineSpot SampleSpot(int song, int line)
        {
            return new LineSpot
            {
                Kind = "wall",
                Name = "long session wall",
                SurfaceType = SurfaceType.Wall,
                ColliderId = 6 + song,
                LineKey = TitleClean.Normalize(LineText(song, line)),
                Text = LineText(song, line),
                SurfacePoint = new Vec3((line % 8) * 0.3 - 0.9, 1.8 + (line % 4) * 0.15, 8.0 + (song % 5) * 0.1),
                Point = new Vec3((line % 8) * 0.3 - 0.9, 1.8 + (line % 4) * 0.15, 7.98 + (song % 5) * 0.1),
                Normal = new Vec3(0, 0, -1),
                Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0),
                CapHeight = 0.35,
                RowHeight = 0.40,
                LinePitch = 1.15,
                FreeWidth = 2.0,
                FreeHeight = 1.0,
                Width = 1.10,
                Height = 0.55
            };
        }

        private static void WriteFixedLyrics(string folder)
        {
            for (var i = 0; i < FixedLyrics; i++)
            {
                var title = TitleOf(i);
                File.WriteAllText(Path.Combine(folder, Artist + " - " + title + ".lrc"),
                    "[00:01.00]" + title + " line one\r\n" +
                    "[00:04.00]" + title + " line two\r\n" +
                    "[00:07.00]" + title + " line three\r\n");
            }

            File.WriteAllText(Path.Combine(folder, "long session notes.txt"),
                "A plain text lyric file that the library also lists.\r\n");
            File.WriteAllText(Path.Combine(folder, "Artist - Song 00.emph.txt"),
                "Human-readable emphasis export; not a lyric file.\r\n");
        }

        private static long HeapBytes()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            return GC.GetTotalMemory(true);
        }

        private static string Sha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                var hash = sha.ComputeHash(stream);
                var sb = new StringBuilder(hash.Length * 2);
                for (var i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }

                return sb.ToString();
            }
        }

        private static int PrivateInt(object target, string fieldName)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
            {
                return -1;
            }

            var value = field.GetValue(target);
            if (value == null)
            {
                return -1;
            }

            var count = value.GetType().GetProperty("Count", BindingFlags.Instance | BindingFlags.Public);
            return count != null ? Convert.ToInt32(count.GetValue(value, null), CultureInfo.InvariantCulture) : -1;
        }

        public static void Run()
        {
            Program.Section("1.161.16 overnight long-session safety: flat memory, bounded files and steady word work");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.161.16 long-session safety check");
            report.AppendLine("Session: " + SongCount + " songs x " + LinesPerSong + " lines x " +
                              FramesPerLine + " frames = " + (SongCount * LinesPerSong * FramesPerLine) +
                              " frames, 3D Neon look, spots and song look memory on, log on, folder scans");
            try
            {
                RunSession(report);
            }
            catch (Exception exception)
            {
                Program.Check(false, "long session completed without throwing (" + exception.GetType().Name + ": " +
                                     exception.Message + ")");
            }

            ThreeDLookWorkCheck(report);

            Directory.CreateDirectory("testout");
            var reportPath = Path.Combine("testout", "long-session-1.161.16.txt");
            File.WriteAllText(reportPath, report.ToString());
            Program.Note("wrote " + reportPath);
        }

        private static void RunSession(StringBuilder report)
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-long-session-" + Guid.NewGuid().ToString("N"));
            var lyricsFolder = Path.Combine(root, "lyrics");
            var pluginFolder = Path.Combine(root, "plugin");
            Directory.CreateDirectory(lyricsFolder);
            Directory.CreateDirectory(Path.Combine(pluginFolder, "logs"));
            try
            {
                WriteFixedLyrics(lyricsFolder);

                var library = new LyricLibrary(lyricsFolder);
                library.Refresh();
                var scanCount = 0;
                var scanDuplicates = 0;
                var matchMisses = 0;

                var log = new RotatingLogFile(Path.Combine(pluginFolder, "logs", "LiftoffLyrics.log"),
                    RotatingLogFile.DefaultMaxBytes);
                var spotLoads = 0;
                var spotSaves = 0;
                var spotLogs = 0;
                var lookLoads = 0;
                var lookSaves = 0;
                var lookLogs = 0;
                var frames = 0;
                var steadyFrameWrites = 0;
                var sameSpotRejected = 0;
                var sameLookRejected = 0;
                var notesPlaced = 0;

                var spot = new SpotMemory(pluginFolder,
                    delegate(string line)
                    {
                        spotLogs++;
                        log.QueueWrite("Info: " + line);
                    },
                    delegate(string path)
                    {
                        spotLoads++;
                        return SpotCache.Load(path);
                    },
                    delegate(string path, SpotCache snapshot)
                    {
                        spotSaves++;
                        SpotCache.SaveBackground(path, snapshot);
                    });
                var look = new SongLookMemory(pluginFolder,
                    delegate(string line)
                    {
                        lookLogs++;
                        log.QueueWrite("Info: " + line);
                    },
                    delegate(string path)
                    {
                        lookLoads++;
                        return SongLookStore.Load(path);
                    },
                    delegate(string path, SongLookStore snapshot)
                    {
                        lookSaves++;
                        SongLookStore.SaveBackground(path, snapshot);
                    });

                var heapAtCap = 0L;
                var heapAfterMany = 0L;
                var expectedLookSaves = 0;

                for (var song = 0; song < SongCount; song++)
                {
                    var title = TitleOf(song);
                    library.Refresh();
                    scanCount++;
                    scanDuplicates += DuplicateCount(library.Files);
                    var match = library.FindSong(Artist, title);
                    if (!match.Found)
                    {
                        matchMisses++;
                    }

                    spot.Update(title, Artist, Map, true);
                    look.Update(title, Artist, true);

                    var scale = 0.32 + (song % 6) * 0.01;
                    var distance = 90.0 + (song % 8) * 4.0;
                    look.NoteScaleChanged(scale);
                    look.NoteDistanceChanged(distance);
                    expectedLookSaves += 2;
                    if (song % 5 == 0)
                    {
                        look.NotePresetChanged("Large");
                        expectedLookSaves++;
                        if (!look.NotePresetChanged("Large"))
                        {
                            sameLookRejected++;
                        }
                    }
                    else
                    {
                        if (!look.NoteScaleChanged(scale) && !look.NoteDistanceChanged(distance))
                        {
                            sameLookRejected++;
                        }
                    }

                    // Real hand changes already saved before the frames. A steady
                    // frame must not write either data file again.
                    var savesBeforeFrames = spotSaves + lookSaves;
                    for (var line = 0; line < LinesPerSong; line++)
                    {
                        var text = LineText(song, line);
                        var sample = SampleSpot(song, line);
                        if (spot.NoteLinePlaced(line, text, sample))
                        {
                            notesPlaced++;
                        }

                        for (var f = 0; f < FramesPerLine; f++)
                        {
                            spot.Update(title, Artist, Map, true);
                            look.Update(title, Artist, true);
                            if (f == FramesPerLine / 2 && !spot.NoteLinePlaced(line, text, sample))
                            {
                                sameSpotRejected++;
                            }

                            frames++;
                        }
                    }

                    steadyFrameWrites += (spotSaves + lookSaves) - savesBeforeFrames;
                    if (song % 4 == 0)
                    {
                        log.QueueWrite("Info: line group done in " + title + " | " +
                                       "lyric folder " + library.Files.Count + " files");
                    }

                    if (song == 59 || song == SongCount - 1)
                    {
                        BackgroundFileWriter.Flush(10000);
                        log.Flush(10000);
                        var heap = HeapBytes();
                        if (song == 59)
                        {
                            heapAtCap = heap;
                        }
                        else
                        {
                            heapAfterMany = heap;
                        }
                    }
                }

                BackgroundFileWriter.Flush(10000);
                var logFlush = log.Flush(10000);
                var logAtCheckpoint = log.PathName;
                var logBytesCheckpoint = File.Exists(logAtCheckpoint) ? new FileInfo(logAtCheckpoint).Length : 0;

                spot.Shutdown();
                look.Shutdown();
                BackgroundFileWriter.Flush(10000);

                // Reload the data files from disk and prove the reloaded memory is quiet.
                var spotPath = SpotCache.FilePath(pluginFolder);
                var lookPath = SongLookStore.FilePath(pluginFolder);
                var spotLoaded = SpotCache.Load(spotPath);
                var lookLoaded = SongLookStore.Load(lookPath);
                var lastKey = TitleClean.StoredKey(TitleClean.Key(Artist, TitleOf(SongCount - 1)));
                var lastSpotSong = spotLoaded.Get(lastKey);
                var lastLook = lookLoaded.Get(lastKey);

                var idleSpotLoads = 0;
                var idleSpotSaves = 0;
                var idleLookLoads = 0;
                var idleLookSaves = 0;
                var idleLogs = 0;
                var idleSpot = new SpotMemory(pluginFolder,
                    delegate(string line) { idleLogs++; },
                    delegate(string path)
                    {
                        idleSpotLoads++;
                        return SpotCache.Load(path);
                    },
                    delegate(string path, SpotCache snapshot)
                    {
                        idleSpotSaves++;
                    });
                var idleLook = new SongLookMemory(pluginFolder,
                    delegate(string line) { idleLogs++; },
                    delegate(string path)
                    {
                        idleLookLoads++;
                        return SongLookStore.Load(path);
                    },
                    delegate(string path, SongLookStore snapshot)
                    {
                        idleLookSaves++;
                    });
                idleSpot.Update(TitleOf(SongCount - 1), Artist, Map, true);
                idleLook.Update(TitleOf(SongCount - 1), Artist, true);
                var spotHashBefore = File.Exists(spotPath) ? Sha256(spotPath) : string.Empty;
                var lookHashBefore = File.Exists(lookPath) ? Sha256(lookPath) : string.Empty;
                for (var i = 0; i < 5000; i++)
                {
                    idleSpot.Update(TitleOf(SongCount - 1), Artist, Map, true);
                    idleLook.Update(TitleOf(SongCount - 1), Artist, true);
                }

                var spotHashAfter = File.Exists(spotPath) ? Sha256(spotPath) : string.Empty;
                var lookHashAfter = File.Exists(lookPath) ? Sha256(lookPath) : string.Empty;
                LineSpot savedLast;
                var savedSpotRead = idleSpot.TryGetSavedSpot(LinesPerSong - 1, LineText(SongCount - 1, LinesPerSong - 1), out savedLast);
                var idleRecalled = savedSpotRead && idleLook.HasSavedLook &&
                                   idleLook.Current != null && idleLook.Current.HasScale &&
                                   Math.Abs(idleLook.Current.Scale - 0.37) < 0.001;

                // Spot file: 60 songs at most, no duplicate song headers or duplicate line entries.
                var spotText = File.ReadAllText(spotPath);
                var spotSongHeaders = 0;
                var spotEntries = 0;
                var spotDuplicateHeaders = 0;
                var spotDuplicateLines = 0;
                var spotHeaderKeys = new HashSet<string>(StringComparer.Ordinal);
                foreach (var raw in spotText.Replace("\r\n", "\n").Split('\n'))
                {
                    if (raw.StartsWith("song\t", StringComparison.Ordinal))
                    {
                        var parts = raw.Split('\t');
                        spotSongHeaders++;
                        if (parts.Length > 1 && !spotHeaderKeys.Add(parts[1]))
                        {
                            spotDuplicateHeaders++;
                        }
                    }
                    else if (raw.StartsWith("spot\t", StringComparison.Ordinal))
                    {
                        var parts = raw.Split('\t');
                        if (parts.Length > 2)
                        {
                            spotEntries++;
                        }
                    }
                }

                // The first field plus line number is not a unique key across songs, so
                // check duplicates per song by splitting the file into song blocks too.
                var duplicateSpotLinesPerSong = CountDuplicateSpotLines(spotText);
                spotDuplicateLines += duplicateSpotLinesPerSong;

                var lookText = File.ReadAllText(lookPath);
                var lookLines = 0;
                var lookHeaderKeys = new HashSet<string>(StringComparer.Ordinal);
                var lookDuplicateKeys = 0;
                foreach (var raw in lookText.Replace("\r\n", "\n").Split('\n'))
                {
                    if (raw.StartsWith("look\t", StringComparison.Ordinal))
                    {
                        var parts = raw.Split('\t');
                        lookLines++;
                        if (parts.Length > 1 && !lookHeaderKeys.Add(parts[1]))
                        {
                            lookDuplicateKeys++;
                        }
                    }
                }

                var maxSpotBytes = SpotCache.MaxSongs * SpotCache.MaxSpotsPerSong * 260 + 4096;
                var maxLookBytes = SongLookStore.MaxSongs * 200 + 4096;
                var spotSize = new FileInfo(spotPath).Length;
                var lookSize = new FileInfo(lookPath).Length;
                var spotFileOk = spotLoaded.Count == SpotCache.MaxSongs &&
                                 spotSongHeaders == SpotCache.MaxSongs &&
                                 spotDuplicateHeaders == 0 && spotDuplicateLines == 0 &&
                                 spotEntries == SpotCache.MaxSongs * LinesPerSong &&
                                 spotSize <= maxSpotBytes &&
                                 lastSpotSong != null && lastSpotSong.Lines.Count == LinesPerSong;
                Program.Check(spotFileOk,
                    "spot file stays bounded over " + SongCount + " songs: " + spotLoaded.Count +
                    " songs (cap " + SpotCache.MaxSongs + "), " + spotEntries + " line spots, no duplicate song or line entries, " +
                    spotSize + " bytes (limit " + maxSpotBytes + "), and the newest song keeps all " + LinesPerSong + " spots");

                var lookFileOk = lookLoaded.Count == SongLookStore.MaxSongs &&
                                 lookLines == SongLookStore.MaxSongs && lookDuplicateKeys == 0 &&
                                 lookSize <= maxLookBytes &&
                                 lastLook != null && lastLook.HasScale &&
                                 Math.Abs(lastLook.Scale - 0.37) < 0.001 &&
                                 lastLook.HasDistance && Math.Abs(lastLook.Distance - 94.0) < 0.001;
                Program.Check(lookFileOk,
                    "song look file stays bounded over " + SongCount + " songs: " + lookLoaded.Count +
                    " songs (cap " + SongLookStore.MaxSongs + "), no duplicate keys, " + lookSize +
                    " bytes (limit " + maxLookBytes + "), and the newest hand-set scale and distance are kept");

                var writeOk = spotLoads == 1 && lookLoads == 1 &&
                              spotLogs == SongCount && lookLogs == SongCount &&
                              spotSaves == SongCount && lookSaves == expectedLookSaves &&
                              notesPlaced == SongCount * LinesPerSong &&
                              sameSpotRejected > 0 && sameLookRejected == SongCount &&
                              steadyFrameWrites == 0 &&
                              idleSpotLoads == 1 && idleLookLoads == 1 && idleLogs == 2 &&
                              idleSpotSaves == 0 && idleLookSaves == 0 &&
                              spotHashBefore.Length > 0 && spotHashBefore == spotHashAfter &&
                              lookHashBefore.Length > 0 && lookHashBefore == lookHashAfter && idleRecalled;
                Program.Check(writeOk,
                    "data files are not rewritten every frame: " + frames + " frames with both memories on made " +
                    steadyFrameWrites + " file saves; spots saved once per song change and shutdown (" + spotSaves +
                    "), look saved only on hand changes (" + lookSaves + "), repeated same values wrote nothing, and 5000 idle frames left both files byte-identical");

                var heapDelta = heapAfterMany - heapAtCap;
                Program.Check(heapAfterMany > 0 && heapAtCap > 0 && heapDelta <= 1024 * 1024,
                    "memory stays flat after the data caps are reached: managed heap after GC " + heapAtCap +
                    " -> " + heapAfterMany + " bytes (delta " + heapDelta + ", limit 1048576)");

                // Log: flood enough lines to force rotations; both current and old stay capped.
                var floodLine = "Info: long session filler | " + new string('x', 120) + " | end";
                for (var i = 0; i < 3000; i++)
                {
                    log.QueueWrite(floodLine + " " + i.ToString(CultureInfo.InvariantCulture));
                }

                var floodOne = log.Flush(15000);
                var currentOne = File.Exists(log.PathName) ? new FileInfo(log.PathName).Length : 0;
                var oldOne = File.Exists(log.OldPathName) ? new FileInfo(log.OldPathName).Length : 0;
                for (var i = 0; i < 3000; i++)
                {
                    log.QueueWrite(floodLine + " b" + i.ToString(CultureInfo.InvariantCulture));
                }

                var floodTwo = log.Flush(15000);
                var currentTwo = File.Exists(log.PathName) ? new FileInfo(log.PathName).Length : 0;
                var oldTwo = File.Exists(log.OldPathName) ? new FileInfo(log.OldPathName).Length : 0;
                var logOk = logFlush && floodOne && floodTwo &&
                            logBytesCheckpoint > 0 && logBytesCheckpoint <= log.MaxBytes &&
                            File.Exists(log.PathName) && File.Exists(log.OldPathName) &&
                            currentOne <= log.MaxBytes && oldOne <= log.MaxBytes &&
                            currentTwo <= log.MaxBytes && oldTwo <= log.MaxBytes &&
                            currentTwo + oldTwo <= log.MaxBytes * 2;
                Program.Check(logOk,
                    "log stays bounded with two copies: checkpoint " + logBytesCheckpoint + " bytes, after floods current " +
                    currentTwo + " and old " + oldTwo + " bytes (each cap " + log.MaxBytes + ", both cap " +
                    (log.MaxBytes * 2) + ") and all queued lines flushed");

                // Lyrics folder: repeated scans keep one clean list and find the right file.
                var repeatOk = true;
                var firstList = new List<string>(library.Files);
                for (var i = 0; i < 120; i++)
                {
                    library.Refresh();
                    scanCount++;
                    if (library.Files.Count != FixedLyrics + 1 || DuplicateCount(library.Files) != 0)
                    {
                        repeatOk = false;
                        break;
                    }
                }

                Program.Check(scanDuplicates == 0 && matchMisses == 0 && repeatOk &&
                              firstList.Count == FixedLyrics + 1 &&
                              library.FindSong(Artist, TitleOf(0)).Found,
                    "lyrics folder scans stay clean: " + scanCount + " scans kept " + (FixedLyrics + 1) +
                    " listed files with no duplicate entries, every song matched its lyric file, and 120 unchanged rescans kept the same list (dups=" +
                    scanDuplicates + ", misses=" + matchMisses + ", repeat=" + repeatOk + ", first=" + firstList.Count +
                    ", now=" + library.Files.Count + ")");

                // Churn: files come and go in the lyrics folder over a long session. The
                // per-file stamp cache must not keep deleted paths forever.
                for (var batch = 0; batch < ChurnFiles / 10; batch++)
                {
                    var batchPaths = new List<string>();
                    for (var i = 0; i < 10; i++)
                    {
                        var index = batch * 10 + i;
                        var path = Path.Combine(lyricsFolder, "Churn " + index.ToString("000", CultureInfo.InvariantCulture) + ".lrc");
                        File.WriteAllText(path, "[00:01.00]churn " + index.ToString(CultureInfo.InvariantCulture) + " one\r\n");
                        batchPaths.Add(path);
                    }

                    library.Refresh();
                    for (var i = 0; i < batchPaths.Count; i++)
                    {
                        File.Delete(batchPaths[i]);
                    }

                    library.Refresh();
                }

                library.Refresh();
                var missStampCount = PrivateInt(library, "_missStamps");
                var liveLrcCount = FixedLyrics;
                Program.Check(missStampCount >= 0 && missStampCount <= liveLrcCount,
                    "lyrics folder churn leaves no stale stamp entries: " + missStampCount +
                    " stamp entries after " + ChurnFiles + " added and removed .lrc files and " +
                    liveLrcCount + " live .lrc files remain (limit " + liveLrcCount + ")");

                report.AppendLine("Songs: " + SongCount + " (" + SongCount * LinesPerSong + " lines, " + frames + " frames)");
                report.AppendLine("Spot file: " + spotLoaded.Count + " songs, " + spotEntries + " spots, " + spotSize + " bytes");
                report.AppendLine("Song look file: " + lookLoaded.Count + " songs, " + lookSize + " bytes");
                report.AppendLine("Spot saves: " + spotSaves + ", look saves: " + lookSaves + ", steady frame writes: " + steadyFrameWrites);
                report.AppendLine("Heap after cap: " + heapAtCap + " -> after many: " + heapAfterMany + " (delta " + heapDelta + ")");
                report.AppendLine("Log: current " + currentTwo + " bytes, old " + oldTwo + " bytes (cap " + log.MaxBytes + " each)");
                report.AppendLine("Lyrics stamp entries after " + ChurnFiles + " churn files: " + missStampCount);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(root))
                    {
                        Directory.Delete(root, true);
                    }
                }
                catch (Exception)
                {
                    // A temp cleanup failure must not fail the checks.
                }
            }
        }

        private static int DuplicateCount(IList<string> items)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var duplicates = 0;
            for (var i = 0; i < items.Count; i++)
            {
                if (!seen.Add(items[i]))
                {
                    duplicates++;
                }
            }

            return duplicates;
        }

        private static int CountDuplicateSpotLines(string text)
        {
            var duplicates = 0;
            var current = string.Empty;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (raw.StartsWith("song\t", StringComparison.Ordinal))
                {
                    var parts = raw.Split('\t');
                    current = parts.Length > 1 ? parts[1] : string.Empty;
                    seen.Clear();
                }
                else if (raw.StartsWith("spot\t", StringComparison.Ordinal) && current.Length > 0)
                {
                    var parts = raw.Split('\t');
                    if (parts.Length > 2 && !seen.Add(parts[1] + "\t" + parts[2]))
                    {
                        duplicates++;
                    }
                }
            }

            return duplicates;
        }

        private static void ThreeDLookWorkCheck(StringBuilder report)
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("the real font is not present; 3D long-session frame work check skipped");
                return;
            }

            var result = SongSoak.RunLongSong(font);
            var steady = result != null && result.Clean && result.TimingOk &&
                         result.Phrases == 300 && result.PhrasesPlaced == 300 &&
                         result.Skipped == 0 && result.Duplicates == 0 &&
                         result.LineCount == 100 && result.Frames > 30000 &&
                         result.After.Live == 0 && result.After.Fading == 0 &&
                         result.After.Taken == 0 && result.After.Patches == 0 &&
                         result.After.HudBoxes == 0 && result.After.HudItems == 0 &&
                         result.After.Docked == 0 && result.After.Timers == 0 &&
                         result.MaxCached <= SongSoak.MaxCachedLimit &&
                         result.MaxLiveAtOnce <= SongSoak.MaxPatchesLimit;
            Program.Check(steady,
                "3D look frame work stays steady over a long song: 100 lines, 300 phrases, " +
                result.Frames + " frames at 90 fps with Neon signs, all placed once, first quarter mean " +
                result.FirstQuarterMeanMs.ToString("0.0000", CultureInfo.InvariantCulture) +
                " ms and last quarter mean " + result.LastQuarterMeanMs.ToString("0.0000", CultureInfo.InvariantCulture) +
                " ms (no slowdown, active lists back to zero)");
            report.AppendLine("3D long song: " + result.Frames + " frames, " + result.PhrasesPlaced +
                              " / 300 phrases, first/last quarter " +
                              result.FirstQuarterMeanMs.ToString("0.0000", CultureInfo.InvariantCulture) + " / " +
                              result.LastQuarterMeanMs.ToString("0.0000", CultureInfo.InvariantCulture) +
                              " ms, peak cached " + result.MaxCached + ", after " + result.After.Describe());
            Program.Note("3D long song: " + result.PhrasesPlaced + " / 300 phrases, " + result.Frames +
                         " frames, first/last quarter mean " +
                         result.FirstQuarterMeanMs.ToString("0.0000", CultureInfo.InvariantCulture) + " / " +
                         result.LastQuarterMeanMs.ToString("0.0000", CultureInfo.InvariantCulture) + " ms");
        }
    }
}
