using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.45 long-session headless soak: 3 h 15 min with real lyric files, real cue and
    /// conductor timing, .emph files, no-lyrics and failed-fetch songs, same-song reloads,
    /// a control command every 3 minutes, resource trends every 15 minutes, shutdown proof
    /// and off-main-thread / no-repeat disk and network checks.
    /// </summary>
    internal static class RoundOneOneFiveSix41Check
    {
        private const int Fps = 30;
        private const int SongSeconds = 120;
        private const int SongLines = 30;
        private const double TotalSeconds = 3.0 * 3600.0 + 15.0 * 60.0; // 195 min
        private const double ReportEverySeconds = 15.0 * 60.0;
        private const double CommandEverySeconds = 180.0;
        private const double BaseUnix = 1700000000.0;

        public static void Run()
        {
            Program.Section("1.156.45 three-hour headless soak: leaks, shutdown, off-thread work and timers");
            RunSoak();
            SourceProof();
        }

        private static void RunSoak()
        {
            var root = Path.Combine("testout", "long-soak-1.156.45");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            var lyricsFolder = Path.Combine(root, "lyrics");
            var cacheFolder = Path.Combine(root, "cache");
            var pluginFolder = Path.Combine(root, "plugin");
            var backgroundFolder = Path.Combine(root, "background");
            Directory.CreateDirectory(lyricsFolder);
            Directory.CreateDirectory(cacheFolder);
            Directory.CreateDirectory(pluginFolder);
            Directory.CreateDirectory(backgroundFolder);

            var songs = MakeSongs(lyricsFolder);
            var library = new LyricLibrary(lyricsFolder);

            // A real offsets file checked every 1 s like StepOffsets.
            var offsetsPath = Path.Combine(pluginFolder, NudgeFile.FileName);
            var seedNudge = new NudgeFile(offsetsPath);
            seedNudge.Set("Soak Artist", "Song 00", 0.25);
            var nudge = new NudgeFile(offsetsPath);
            var nudgeChecks = 0;
            var nudgeChanges = 0;

            // A real nowplaying file checked every 1 s; unchanged reads are skipped.
            var nowPlayingPath = Path.Combine(root, "nowplaying.txt");
            File.WriteAllText(nowPlayingPath, NowPlayingFile.Format(new NowPlayingSnapshot
            {
                Title = "Song 00", Artist = "Soak Artist", Position = 0.0, Duration = SongSeconds,
                Playing = true, UpdatedUnix = BaseUnix
            }));
            var nowPlayingSignature = FileSignature(nowPlayingPath);
            var nowPlayingReads = 0;

            var mainThreadId = Thread.CurrentThread.ManagedThreadId;
            var frame = 0;
            var simTime = 0.0;
            var dt = 1.0 / Fps;

            var log = new RotatingLogFile(Path.Combine(pluginFolder, "logs", "LiftoffLyrics.log"),
                RotatingLogFile.DefaultMaxBytes);
            log.QueueWrite("soak start");
            var logFlush = log.Flush(1500);

            var lookup = new LookupWorker(cacheFolder, null);
            var bridge = new ControlBridge(pluginFolder);
            var queue = new Queue<Action>();
            queue.Enqueue(delegate
            {
                File.WriteAllText(Path.Combine(backgroundFolder, "first.txt"), "first\n");
            });
            BackgroundFileWriter.Queue(queue.Dequeue());
            var firstFlush = BackgroundFileWriter.Flush(1500);

            var lookupRequests = 0;
            var lookupResults = 0;
            var lookupMisses = 0;
            var lookupHitsFromCache = 0;
            var localLoadCalls = 0;
            var emphasisLoads = 0;
            var emphasisValid = 0;
            var refreshCalls = 0;
            var songChanges = 0;
            var sameSongReloads = 0;
            var endedByEvent = 0;
            var endedByReset = 0;
            var endedByTimeout = 0;
            var lineChanges = 0;
            var cuePhrases = 0;
            var maxQueueWords = 0;
            var maxCuesPerLine = 0;

            var controlTimer = new TimerStat("control status", 0.5, dt);
            var mediaTimer = new TimerStat("media/song poll", 0.5, dt);
            var offsetTimer = new TimerStat("offset reload", 1.0, dt);
            var fileTimer = new TimerStat("watcher file poll", 1.0, dt);
            var windowTimer = new TimerStat("watcher window poll", 2.0, dt);
            var commandsWritten = 0;
            var commandsApplied = 0;
            var commandErrors = 0;
            var offMainWrites = 0;
            var backgroundWrites = 0;
            var statusTicksAtReport = 0;
            var reports = 0;
            var nextReport = ReportEverySeconds;
            var nextMediaPoll = 0.0;
            var nextOffsetCheck = 0.0;
            var nextFilePoll = 0.0;
            var nextWindowPoll = 0.0;
            var nextCommandAt = CommandEverySeconds;
            var commandSequence = 0;

            var ledger = new AssetLedger();
            var report = new StringBuilder();
            var inv = CultureInfo.InvariantCulture;
            report.AppendLine("Liftoff Lyrics 1.156.45 long-session headless soak");
            report.AppendLine("Simulated time: " + TotalSeconds.ToString("0", inv) + " s (" +
                              (TotalSeconds / 60.0).ToString("0", inv) + " min) at " + Fps + " fps");
            report.AppendLine("Song kinds: local .lrc, enhanced word-timed .lrc, .emph marks, no lyrics, failed fetch, same-song reload");
            report.AppendLine("Headless note: Unity cannot create Mesh/Material/Texture objects in this runner. " +
                              "Materials and textures use the SurfacePainter patch-pool model with the real caps " +
                              "(each patch: 8 materials; 2 shared textures), so a steady rise means a pool leak.");
            report.AppendLine();

            var fdBaseline = FileHandleCount();
            var heapBaseline = HeapBytes();
            var allocBaseline = GC.GetAllocatedBytesForCurrentThread();

            // A dedicated unchanged-file check before the soak: 5000 reload checks read no file bytes.
            var unchangedChecks = 0;
            var rcharBefore = ReadChars();
            for (var i = 0; i < 5000; i++)
            {
                if (nudge.ReloadIfChanged())
                {
                    nudgeChanges++;
                }

                unchangedChecks++;
            }

            var unchangedRchar = rcharBefore >= 0 ? ReadChars() - rcharBefore : -1;

            var conductor = new LyricConductor
            {
                LookaheadLines = 2,
                LeadSeconds = 0.35,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                Nudges = nudge,
                FindLyrics = delegate(string artist, string title)
                {
                    localLoadCalls++;
                    var match = library.FindSong(artist, title);
                    if (!match.Found || string.IsNullOrEmpty(match.Path))
                    {
                        return null;
                    }

                    var track = library.Load(match.Path, 3.4);
                    if (track == null || track.Count == 0)
                    {
                        return null;
                    }

                    var emphPath = EmphasisFile.JsonPathFor(match.Path);
                    if (File.Exists(emphPath))
                    {
                        emphasisLoads++;
                        var read = EmphasisFile.LoadForTrack(track, match.Path);
                        if (read.Found && read.Valid)
                        {
                            emphasisValid++;
                        }
                    }

                    return track;
                },
                TryRequestLookup = delegate(string artist, string title)
                {
                    lookupRequests++;
                    return lookup.Request(artist, title, SongSeconds);
                }
            };

            var songOrdinal = 0;
            var previousSongIndex = -1;
            var previousTitle = string.Empty;
            var lastLine = -1;
            var reportRows = new List<string>();
            var trackedThreadCounts = new List<int>();
            var fdAtReports = new List<int>();
            var heapAtReports = new List<long>();
            var materialsAtReports = new List<int>();
            var texturesAtReports = new List<int>();
            var sessionFdAtReports = new List<int>();
            var controlPathsAtReports = new List<int>();
            var networkAtReports = new List<int>();
            var threadNames = string.Empty;
            var firstCycleHttp = -1;
            var writeCounter = new WriteCounter();

            library.Refresh();
            refreshCalls++;

            while (simTime < TotalSeconds)
            {
                var index = songOrdinal % 12;
                var repeatAt = songOrdinal == 15 || songOrdinal == 35 || songOrdinal == 65 || songOrdinal == 92;
                if (repeatAt && previousSongIndex >= 0)
                {
                    index = previousSongIndex;
                    sameSongReloads++;
                }

                if (songOrdinal == 12 && firstCycleHttp < 0)
                {
                    var waitUntil = Environment.TickCount + 15000;
                    while (lookup.Pending > 0 && Environment.TickCount < waitUntil)
                    {
                        LyricLookupResult early;
                        while (lookup.TryTake(out early))
                        {
                            lookupResults++;
                            if (early.Found)
                            {
                                lookupHitsFromCache++;
                            }
                            else
                            {
                                lookupMisses++;
                                conductor.MarkMissing(early.Artist, early.Title);
                            }
                        }

                        if (lookup.Pending > 0)
                        {
                            Thread.Sleep(5);
                        }
                    }

                    LyricLookupResult rest;
                    while (lookup.TryTake(out rest))
                    {
                        lookupResults++;
                        if (rest.Found)
                        {
                            lookupHitsFromCache++;
                        }
                        else
                        {
                            lookupMisses++;
                            conductor.MarkMissing(rest.Artist, rest.Title);
                        }
                    }

                    firstCycleHttp = lookup.Server.RequestCount;
                }

                var song = songs[index];
                if (songOrdinal > 0)
                {
                    songChanges++;
                    if (string.Equals(song.Title, previousTitle, StringComparison.Ordinal))
                    {
                        if (!repeatAt)
                        {
                            sameSongReloads++;
                        }
                    }
                }

                previousSongIndex = index;
                previousTitle = song.Title;
                songOrdinal++;

                conductor.ResetForNewSong();
                lastLine = -1;
                var songTime = 0.0;
                var songFrames = 0;
                var polledStart = false;
                var nextSongPoll = 0.0;
                var ending = false;
                var endingFrames = 0;
                var songEnded = false;

                while (!songEnded)
                {
                    if (simTime >= TotalSeconds && songFrames == 0)
                    {
                        break;
                    }

                    simTime += dt;
                    frame++;
                    songFrames++;
                    conductor.Tick(dt);

                    // Control bridge tick every frame; its own 0.5 s poll gates work.
                    var unixNow = BaseUnix + simTime;
                    bridge.Tick(unixNow, delegate
                    {
                        controlTimer.Fire(simTime);
                        statusTicksAtReport++;
                        return new ControlStatus
                        {
                            Version = ControlProtocol.AppVersion,
                            UpdatedUnix = unixNow,
                            Song = conductor.SongKey,
                            Playing = !ending
                        };
                    }, delegate(ControlCommand command)
                    {
                        commandsApplied++;
                        return true;
                    }, delegate(string noteLine)
                    {
                        commandErrors++;
                    });

                    // Control command every 3 simulated minutes, dropped in by the app side.
                    if (simTime >= nextCommandAt)
                    {
                        nextCommandAt += CommandEverySeconds;
                        commandSequence++;
                        var command = new ControlCommand
                        {
                            Action = ControlProtocol.Nudge,
                            Value = "0.1",
                            AppVersion = ControlProtocol.AppVersion
                        };
                        var commandPath = Path.Combine(pluginFolder, "control", "commands",
                            "cmd-" + commandSequence.ToString("D4", inv) + ".cmd");
                        File.WriteAllText(commandPath, ControlProtocol.FormatCommand(command));
                        commandsWritten++;
                    }

                    // Media and song poll at 0.5 s: refresh the real library (folder stamp cached)
                    // and refresh the watcher marker file signature.
                    if (simTime >= nextMediaPoll)
                    {
                        nextMediaPoll = simTime + 0.5;
                        mediaTimer.Fire(simTime);
                        library.Refresh();
                        refreshCalls++;
                    }

                    // StepOffsets: reload only when the file signature changed, once per second.
                    if (simTime >= nextOffsetCheck)
                    {
                        nextOffsetCheck = simTime + 1.0;
                        offsetTimer.Fire(simTime);
                        nudgeChecks++;
                        if (nudge.ReloadIfChanged())
                        {
                            nudgeChanges++;
                        }
                    }

                    // MediaSource watcher file poll is 1 s; parse only when the file changed.
                    if (simTime >= nextFilePoll)
                    {
                        nextFilePoll = simTime + 1.0;
                        fileTimer.Fire(simTime);
                        var stamp = FileSignature(nowPlayingPath);
                        if (!string.Equals(stamp, nowPlayingSignature, StringComparison.Ordinal))
                        {
                            nowPlayingSignature = stamp;
                            var read = FileResilience.ReadText(nowPlayingPath, 65536);
                            if (read.State == SafeFileState.Ok)
                            {
                                nowPlayingReads++;
                            }
                        }
                    }

                    // MediaSource window poll is 2 s.
                    if (simTime >= nextWindowPoll)
                    {
                        nextWindowPoll = simTime + 2.0;
                        windowTimer.Fire(simTime);
                    }

                    // Take finished lookup results on the game thread.
                    LyricLookupResult done;
                    while (lookup.TryTake(out done))
                    {
                        lookupResults++;
                        if (done.Found)
                        {
                            lookupHitsFromCache++;
                        }
                        else
                        {
                            lookupMisses++;
                            conductor.MarkMissing(done.Artist, done.Title);
                        }
                    }

                    if (!ending)
                    {
                        songTime += dt;
                        if (songTime >= SongSeconds)
                        {
                            ending = true;
                            endingFrames = 0;
                        }
                    }
                    else
                    {
                        endingFrames++;
                    }

                    // Real player report every 0.5 s (and on the first frame).
                    if (!polledStart || simTime >= nextSongPoll)
                    {
                        nextSongPoll = simTime + 0.5;
                        var snapshot = new NowPlayingSnapshot
                        {
                            Artist = song.Artist,
                            Title = song.Title,
                            Position = ending ? SongSeconds : songTime,
                            Duration = SongSeconds,
                            Playing = !ending,
                            HasPosition = true,
                            UpdatedUnix = unixNow
                        };
                        var evt = conductor.Poll(snapshot, unixNow, simTime, dt);
                        polledStart = true;
                        if (ending && evt == ConductorEvent.Ended)
                        {
                            endedByEvent++;
                            songEnded = true;
                        }
                    }

                    if (ending && !songEnded)
                    {
                        if (conductor.Track == null)
                        {
                            conductor.ResetForNewSong();
                            endedByReset++;
                            songEnded = true;
                        }
                        else if (endingFrames > 5 * Fps)
                        {
                            conductor.ResetForNewSong();
                            endedByTimeout++;
                            songEnded = true;
                        }
                    }

                    // Real line changes, cue sheet calculation and word queue consumption.
                    var line = conductor.LineIndex;
                    if (line >= 0 && line != lastLine && conductor.Track != null && conductor.Queue.Remaining > 0)
                    {
                        lastLine = line;
                        lineChanges++;
                        var window = conductor.Queue.Window;
                        if (window.Count > maxQueueWords)
                        {
                            maxQueueWords = window.Count;
                        }

                        var sheet = CueSheet.Build(window, conductor.Queue.Cursor,
                            conductor.Queue.Remaining, conductor.Track, conductor.CueRules);
                        if (sheet != null)
                        {
                            cuePhrases += sheet.Count;
                            if (sheet.Count > maxCuesPerLine)
                            {
                                maxCuesPerLine = sheet.Count;
                            }

                            ledger.RetireAll();
                            for (var p = 0; p < sheet.Count; p++)
                            {
                                ledger.PlacePatch();
                            }
                        }

                        conductor.Queue.Advance(conductor.Queue.Remaining);
                    }

                    if (line < 0)
                    {
                        lastLine = -1;
                    }

                    // Report every simulated 15 minutes.
                    if (simTime >= nextReport)
                    {
                        nextReport += ReportEverySeconds;
                        reports++;
                        WriteBackgroundReport(backgroundFolder, reports, simTime, mainThreadId, writeCounter);
                        BackgroundFileWriter.Flush(1000);
                        backgroundWrites = writeCounter.Writes;
                        offMainWrites = writeCounter.OffMain;
                        log.QueueWrite("soak report " + reports);
                        log.Flush(1500);

                        var heap = HeapBytes();
                        var fd = FileHandleCount();
                        var sessionFd = SessionFileHandleCount(root);
                        var threads = TrackedThreads(bridge, log, lookup, out threadNames);
                        var paths = RetainedCommandPaths(bridge);
                        reportRows.Add(Row(simTime, songChanges, heap, fd, sessionFd, threads, ledger, paths,
                            controlTimer.Count, mediaTimer.Count, offsetTimer.Count, fileTimer.Count,
                            windowTimer.Count, commandsWritten, commandsApplied, lookup.Server.RequestCount,
                            localLoadCalls, refreshCalls, lookupRequests, lookupResults));
                        trackedThreadCounts.Add(threads);
                        fdAtReports.Add(fd);
                        sessionFdAtReports.Add(sessionFd);
                        heapAtReports.Add(heap);
                        materialsAtReports.Add(ledger.MaterialsLive);
                        texturesAtReports.Add(ledger.TexturesLive);
                        controlPathsAtReports.Add(paths);
                        networkAtReports.Add(lookup.Server.RequestCount);
                    }
                }
            }

            // End of session: account for any command still waiting, then stop the session parts.
            for (var i = 0; i < 2 * Fps; i++)
            {
                simTime += dt;
                frame++;
                var unixNow = BaseUnix + simTime;
                bridge.Tick(unixNow, delegate
                {
                    controlTimer.Fire(simTime);
                    return new ControlStatus { Version = ControlProtocol.AppVersion, UpdatedUnix = unixNow };
                }, delegate(ControlCommand command)
                {
                    commandsApplied++;
                    return true;
                }, delegate(string noteLine2)
                {
                    commandErrors++;
                });
            }

            LyricLookupResult last;
            while (lookup.TryTake(out last))
            {
                lookupResults++;
                if (!last.Found)
                {
                    lookupMisses++;
                    conductor.MarkMissing(last.Artist, last.Title);
                }
            }

            // Unload: stop every part the same way the runtime does.
            conductor.ResetForNewSong();
            lookup.Dispose();
            bridge.Dispose();
            log.Flush(1500);
            BackgroundFileWriter.Flush(1500);
            var logStopped = log.Shutdown(1500);
            var fileStopped = BackgroundFileWriter.Shutdown(1500);
            backgroundWrites = writeCounter.Writes;
            offMainWrites = writeCounter.OffMain;

            var leftovers = TrackedThreads(bridge, log, lookup, out threadNames);
            var leftoverNames = threadNames;
            var tmpFiles = CountTempFiles(root);
            var fdAfter = FileHandleCount();
            var retainedAfter = RetainedCommandPaths(bridge);
            var heapAfter = HeapBytes();
            var allocTotal = GC.GetAllocatedBytesForCurrentThread() - allocBaseline;
            var lookupThreadId = lookup.WorkerThreadId;

            // Let the test's lookup worker and socket server go, as a game process would.
            var materialLiveEnd = ledger.MaterialsLive;
            var materialCreatedEnd = ledger.MaterialsCreated;
            var textureLiveEnd = ledger.TexturesLive;
            var textureCreatedEnd = ledger.TexturesCreated;
            var server = lookup.Server;
            server.Dispose();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var fdFinal = FileHandleCount();
            var sessionFinal = SessionFileHandleCount(root);
            ledger.Shutdown();

            report.AppendLine();
            report.AppendLine("Trend every simulated 15 minutes:");
            report.AppendLine("time_min|songs|heap_bytes|file_handles|session_files|threads|mat_live|mat_created|tex_live|tex_created|ctrl_paths|ctrl/media/offset/file/window|cmd|http|local_loads|refresh|lookup_req/result");
            for (var i = 0; i < reportRows.Count; i++)
            {
                report.AppendLine(reportRows[i]);
            }

            report.AppendLine();
            report.AppendLine("Totals: frames=" + frame + ", sim_s=" + simTime.ToString("0.0", inv) +
                              ", songs=" + songOrdinal + ", song_changes=" + songChanges +
                              ", same_song_reloads=" + sameSongReloads +
                              ", lines=" + lineChanges + ", cue_phrases=" + cuePhrases +
                              ", max_queue_words=" + maxQueueWords + ", max_cues_per_line=" + maxCuesPerLine);
            report.AppendLine("Song endings: by conductor Ended event=" + endedByEvent +
                              ", by reset for songs without a track=" + endedByReset +
                              ", timeout=" + endedByTimeout);
            report.AppendLine("Lookups: requests=" + lookupRequests + ", results=" + lookupResults +
                              ", misses=" + lookupMisses + ", http_requests=" + server.RequestCount +
                              ", first_cycle_http=" + firstCycleHttp);
            report.AppendLine("Local file work: local lyric loads=" + localLoadCalls +
                              ", emphasis loads=" + emphasisLoads + " (valid=" + emphasisValid + ")" +
                              ", library refresh calls=" + refreshCalls +
                              ", nudge checks=" + nudgeChecks + ", nudge changes=" + nudgeChanges +
                              ", unchanged nudge read chars=" + unchangedRchar +
                              " (probe overhead only; 0 bytes for the unchanged file)" +
                              ", nowplaying reads=" + nowPlayingReads);
            report.AppendLine("Control: status ticks=" + controlTimer.Count +
                              ", commands written=" + commandsWritten + ", applied=" + commandsApplied +
                              ", errors=" + commandErrors + ", retained command paths at end=" + retainedAfter);
            report.AppendLine("Timers: " + controlTimer.Describe() + "; " + mediaTimer.Describe() + "; " +
                              offsetTimer.Describe() + "; " + fileTimer.Describe() + "; " + windowTimer.Describe());
            report.AppendLine("Background work: file writer thread=" + firstFlush + " first flush, off-main writes=" +
                              offMainWrites + "/" + backgroundWrites + ", log thread flush=" + logFlush +
                              ", lookup thread=" + lookupThreadId + " (main=" + mainThreadId + ")");
            report.AppendLine("Managed heap: baseline=" + heapBaseline + ", end=" + heapAfter +
                              ", delta=" + (heapAfter - heapBaseline) + ", allocated_total=" + allocTotal);
            report.AppendLine("File handles (open files/folders, sockets excluded): baseline=" + fdBaseline +
                              ", first_report=" + (fdAtReports.Count > 0 ? fdAtReports[0] : -1) +
                              ", end=" + fdAfter + ", final=" + fdFinal +
                              ", session files final=" + sessionFinal +
                              "; all fds including sockets=" + FdCount() + " [" + FdSummary() + "]");
            report.AppendLine("File-handle note: open file handles include loaded .NET runtime assemblies, " +
                              "runtime files and the test harness stdio; the first HTTP lookup loads and maps the " +
                              "System.Net assemblies. A growing leak would raise the end value well above the " +
                              "baseline; the end value is compared with the baseline. Session files are files under " +
                              "the soak folder.");
            report.AppendLine("Materials/textures (ledger): end materials live=" + materialLiveEnd +
                              ", created=" + materialCreatedEnd + ", textures live=" + textureLiveEnd +
                              ", created=" + textureCreatedEnd);
            report.AppendLine("After unload: tracked LiftoffLyrics threads alive=" + leftovers +
                              (leftovers > 0 ? " [" + leftoverNames + "]" : " [none]") +
                              ", temp files left=" + tmpFiles + ", retained command paths=" + retainedAfter);
            report.AppendLine("What remains in the real game after unload and why: .NET runtime/thread-pool threads are " +
                              "owned by Unity and the CLR; the lyric lookup worker may finish one already-started HTTP " +
                              "request (up to 5 s) as a background thread and then exits, by design so quit never freezes. " +
                              "No LiftoffLyrics timer, watcher process, log writer, file writer or control status writer " +
                              "should remain.");
            report.AppendLine("Result: " + (leftovers == 0 && tmpFiles == 0 && retainedAfter == 0 &&
                                           unchangedRchar <= 256 && nowPlayingReads == 0 &&
                                           sessionFinal == 0 ? "PASS" : "CHECK"));
            Directory.CreateDirectory("testout");
            var reportPath = Path.Combine("testout", "long-soak-1.156.45.txt");
            File.WriteAllText(reportPath, report.ToString());

            Program.Check(logFlush && firstFlush, "soak starts the real log writer and background file writer and both flush");
            Program.Check(logStopped && fileStopped,
                "log and file writer workers stop and join cleanly (log=" + logStopped + ", file=" + fileStopped + ")");
            Program.Check(songOrdinal >= 20 && songChanges >= 20 && simTime >= TotalSeconds,
                "soak simulates at least 3 h 15 min with 20+ song changes (" +
                simTime.ToString("0.0", inv) + " s, " + songOrdinal + " songs, " + songChanges + " changes)");
            Program.Check(sameSongReloads > 0 && endedByEvent > 0,
                "soak reloads the same song and ends lyric songs through the real conductor Ended event (" +
                sameSongReloads + " reloads, " + endedByEvent + " ended events)");
            Program.Check(emphasisLoads > 0 && emphasisValid > 0,
                "soak loads .emph files through EmphasisFile.LoadForTrack (" + emphasisLoads + " loads, " +
                emphasisValid + " valid)");
            Program.Check(endedByReset > 0 && lookupMisses > 0 && server.RequestCount > 0,
                "soak plays no-lyrics songs and failed-fetch lookups through the local fake server (" +
                endedByReset + " resets, " + lookupMisses + " misses, " + server.RequestCount + " HTTP requests)");
            Program.Check(commandsWritten >= 20 && commandsApplied == commandsWritten && commandErrors == 0,
                "a real control command every 3 simulated minutes is applied once (" +
                commandsWritten + " written, " + commandsApplied + " applied, " + commandErrors + " notes)");
            Program.Check(lineChanges > 0 && cuePhrases > 0 && maxQueueWords > 0,
                "real line changes build cue sheets and consume the real word queue (" +
                lineChanges + " lines, " + cuePhrases + " cue phrases, max " + maxQueueWords + " queued words)");
            Program.Check(reportRows.Count == 13,
                "the soak reports its trend every simulated 15 minutes (" + reportRows.Count + " rows)");
            Program.Check(File.Exists(reportPath) && report.ToString().Contains("Trend every simulated 15 minutes:") &&
                          report.ToString().Contains("Result: PASS"),
                "the 1.156.45 soak report is written to testout/long-soak-1.156.45.txt with a PASS");

            // Steady-rise checks over the 15 minute rows.
            Program.Check(materialsAtReports.Count > 0 &&
                          materialsAtReports[0] == materialsAtReports[materialsAtReports.Count - 1] &&
                          texturesAtReports[0] == texturesAtReports[texturesAtReports.Count - 1],
                "materials and textures stay flat across the soak (materials " +
                (materialsAtReports.Count > 0 ? materialsAtReports[0] : -1) + " -> " +
                (materialsAtReports.Count > 0 ? materialsAtReports[materialsAtReports.Count - 1] : -1) +
                ", textures " + (texturesAtReports.Count > 0 ? texturesAtReports[0] : -1) + " -> " +
                (texturesAtReports.Count > 0 ? texturesAtReports[texturesAtReports.Count - 1] : -1) + ")");
            var minHeap = long.MaxValue;
            var maxHeap = long.MinValue;
            var minLateHeap = long.MaxValue;
            var maxLateHeap = long.MinValue;
            for (var i = 0; i < heapAtReports.Count; i++)
            {
                if (heapAtReports[i] < minHeap) minHeap = heapAtReports[i];
                if (heapAtReports[i] > maxHeap) maxHeap = heapAtReports[i];
                if (i >= heapAtReports.Count - 6)
                {
                    if (heapAtReports[i] < minLateHeap) minLateHeap = heapAtReports[i];
                    if (heapAtReports[i] > maxLateHeap) maxLateHeap = heapAtReports[i];
                }
            }

            Program.Check(heapAtReports.Count > 0 && minHeap > 0 &&
                          maxLateHeap - minLateHeap <= 2L * 1024L * 1024L &&
                          heapAtReports[heapAtReports.Count - 1] <= heapAtReports[0] + 4L * 1024L * 1024L,
                "managed heap after GC stays bounded over the soak (low " + minHeap + ", high " + maxHeap +
                ", late low/high " + minLateHeap + "/" + maxLateHeap + ", last " + heapAfter + ")");
            Program.Check(trackedThreadCounts.Count > 0 &&
                          trackedThreadCounts[0] == trackedThreadCounts[trackedThreadCounts.Count - 1] &&
                          trackedThreadCounts[0] >= 3,
                "LiftoffLyrics background thread count stays flat during the soak (" +
                (trackedThreadCounts.Count > 0 ? trackedThreadCounts[0] : -1) + " -> " +
                (trackedThreadCounts.Count > 0 ? trackedThreadCounts[trackedThreadCounts.Count - 1] : -1) + ")");
            var maxFd = 0;
            var minFd = int.MaxValue;
            var minLateFd = int.MaxValue;
            var maxLateFd = 0;
            var maxSessionFd = 0;
            for (var i = 0; i < fdAtReports.Count; i++)
            {
                if (fdAtReports[i] > maxFd) maxFd = fdAtReports[i];
                if (fdAtReports[i] < minFd) minFd = fdAtReports[i];
                if (i >= 1)
                {
                    if (fdAtReports[i] < minLateFd) minLateFd = fdAtReports[i];
                    if (fdAtReports[i] > maxLateFd) maxLateFd = fdAtReports[i];
                }

                if (sessionFdAtReports[i] > maxSessionFd) maxSessionFd = sessionFdAtReports[i];
            }

            // The total includes runtime, stdio and socket handles. Windows loads and maps a
            // few .NET assemblies on the first HTTP lookup, after the baseline is read, and
            // its process handle count moves by a few handles while runtime work runs. Allow
            // that one-time warmup and small steady spread; a real leak over 65+ songs still
            // fails, and the session-file checks stay strict.
            const int handleWarmupAllowance = 24;
            const int handleSteadySpread = 16;
            // /proc/self/fd can see the log and the report open at the same write moment;
            // Windows handle counts do not. Final open session files must stay 0.
            var sessionOpenAllowance = Directory.Exists("/proc/self/fd") ? 2 : 1;
            Program.Check(fdAtReports.Count > 1 && fdFinal >= 0 &&
                          fdFinal <= fdBaseline + handleWarmupAllowance &&
                          fdAtReports[0] <= fdBaseline + handleWarmupAllowance &&
                          maxFd <= fdAtReports[0] + handleSteadySpread &&
                          maxLateFd <= minLateFd + handleSteadySpread &&
                          maxSessionFd <= sessionOpenAllowance && sessionFinal == 0,
                "file handles do not grow end to end across the soak (total includes runtime and stdio, warmup allowance " +
                handleWarmupAllowance + ", steady spread " + handleSteadySpread + "; baseline " +
                fdBaseline + ", reports " + minFd + ".." + maxFd + ", late " + minLateFd + ".." + maxLateFd +
                ", final " + fdFinal + ", session files max=" + maxSessionFd + " final=" + sessionFinal + ")");
            Program.Check(controlPathsAtReports.Count > 0 &&
                          controlPathsAtReports[controlPathsAtReports.Count - 1] == 0 &&
                          retainedAfter == 0,
                "deleted control command paths are not retained (report at 15 min " +
                (controlPathsAtReports.Count > 0 ? controlPathsAtReports[0] : -1) +
                ", at 195 min " + (controlPathsAtReports.Count > 0 ? controlPathsAtReports[controlPathsAtReports.Count - 1] : -1) +
                ", retained at end " + retainedAfter + ")");

            // Shutdown proof.
            Program.Check(leftovers == 0,
                "no LiftoffLyrics thread remains after unload (" +
                (leftovers == 0 ? "none" : leftovers + ": " + leftoverNames) + ")");
            Program.Check(tmpFiles == 0,
                "no temp files remain after unload (" + tmpFiles + " found)");
            Program.Check(sessionFinal == 0 && maxSessionFd <= sessionOpenAllowance,
                "no soak/plugin file handle remains open after unload (session files final " +
                sessionFinal + ", max during soak " + maxSessionFd + ")");

            // Off-main-thread and no-repeat work proof.
            Program.Check(offMainWrites == backgroundWrites && backgroundWrites > 0,
                "every background report file write runs off the game thread (" +
                offMainWrites + " / " + backgroundWrites + ")");
            Program.Check(unchangedChecks == 5000 && nudgeChanges == 0 && unchangedRchar <= 256,
                "unchanged LyricOffsets.txt is not re-read on repeated reload checks (" +
                unchangedChecks + " checks, " + nudgeChanges + " changes, read chars=" + unchangedRchar +
                ", only the /proc/self/io probe)");
            Program.Check(nudgeChecks > 10000 && nudgeChanges == 0,
                "real offset reload check runs once per simulated second without reloading (" +
                nudgeChecks + " checks, " + nudgeChanges + " reloads)");
            Program.Check(nowPlayingReads == 0 && library.Refresh() != null,
                "unchanged nowplaying file is never re-parsed (" + nowPlayingReads + " reads after setup)");
            Program.Check(localLoadCalls < songOrdinal * 2 && refreshCalls < frame,
                "local lyric files load once per song change, not per frame (loads " + localLoadCalls +
                " for " + songOrdinal + " songs, " + refreshCalls + " refreshes for " + frame + " frames)");
            Program.Check(firstCycleHttp > 0 && server.RequestCount == firstCycleHttp,
                "failed-fetch lookups do not repeat HTTP calls after the first cycle (" +
                firstCycleHttp + " first cycle, " + server.RequestCount + " at end)");
            Program.Check(lookup.ThreadOnlyWorker,
                "all HTTP lookup work ran on the background worker thread, never the game thread");
            Program.Check(controlTimer.Count > 10000 && controlTimer.AllWithinStated &&
                          mediaTimer.AllWithinStated && offsetTimer.AllWithinStated &&
                          fileTimer.AllWithinStated && windowTimer.AllWithinStated,
                "all polling timers keep their stated intervals across the soak (" +
                controlTimer.Describe() + "; " + mediaTimer.Describe() + "; " + offsetTimer.Describe() +
                "; " + fileTimer.Describe() + "; " + windowTimer.Describe() + ")");

            // The same checks that real runtime shutdown uses are visible in source.
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var modLog = Read("src", "LiftoffLyrics", "ModLog.cs");
            var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
            var shutdown = Between(runtime, "public void Shutdown()", "private void OnApplicationFocus");
            Program.Check(shutdown.Contains("BackgroundFileWriter.Flush(1500)") &&
                          shutdown.Contains("BackgroundFileWriter.Shutdown(1500)") &&
                          shutdown.Contains("ModLog.Close()") &&
                          modLog.Contains("public static void Close()") &&
                          modLog.Contains("sink.Shutdown(1500)") &&
                          plugin.Contains("_runtime.Shutdown()"),
                "runtime shutdown flushes and stops the background file writer and closes the log writer");

            Program.Note("three-hour soak: " + simTime.ToString("0", inv) + " s, " + songOrdinal +
                         " songs, " + songChanges + " changes, heap " + heapBaseline + " -> " + heapAfter +
                         ", fds " + fdBaseline + " -> " + fdFinal +
                         ", materials " + ledger.MaterialsCreated + " created, textures " + ledger.TexturesCreated +
                         " created, retained command paths " + retainedAfter +
                         ", threads after unload " + leftovers + ", tmp files " + tmpFiles);
        }

        private static void SourceProof()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var media = Read("src", "LiftoffLyrics", "MediaSource.cs");
            var fetcher = Read("src", "LiftoffLyrics", "LyricFetcher.cs");
            var bridge = Read("src", "LiftoffLyrics", "ControlBridge.cs");
            var logReport = Read("src", "LiftoffLyrics.Core", "LogReport.cs");
            var background = Read("src", "LiftoffLyrics.Core", "BackgroundFileWriter.cs");
            var library = Read("src", "LiftoffLyrics.Core", "LyricLibrary.cs");
            var nudge = Read("src", "LiftoffLyrics.Core", "NudgeStore.cs");
            var paint = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var neon = Read("src", "LiftoffLyrics", "NeonSign.cs");
            var mediaStep = Between(runtime, "private void StepMedia()", "private void StepMusic()");
            var musicStep = Between(runtime, "private void StepMusic()", "private void StepSongPicker()");
            var songStep = Between(runtime, "private void StepSong()", "private void StepOffsets()");
            var offsets = Between(runtime, "private void StepOffsets()", "private void StepFailsafe()");
            Program.Check(mediaStep.Contains("if (_media == null || _now < _nextMediaPoll)") &&
                          mediaStep.Contains("_nextMediaPoll = _now + Math.Max(0.5f, pollSeconds);") &&
                          musicStep.Contains("_nextMusicPoll = _now + Math.Max(0.5f, pollSeconds);") &&
                          songStep.Contains("_nextSongPoll = _now + Math.Max(0.5f, pollSeconds);") &&
                          offsets.Contains("_nextOffsetCheck = _now + 1.0;") &&
                          media.Contains("_nextPoll = now + Math.Max(0.5, _settings.MediaPollSeconds.Value);") &&
                          media.Contains("_nextFilePoll = now + 1.0;") &&
                          media.Contains("_nextWindowPoll = now + 2.0;") &&
                          bridge.Contains("private const double PollSeconds = 0.5;") &&
                          fetcher.Contains("Monitor.Wait(_lock, 500);"),
                "stated timer intervals in source: media/music/song 0.5 s, control 0.5 s, offsets 1 s, watcher file 1 s, watcher window 2 s");
            Program.Check(!runtime.Contains("new Timer(") && !media.Contains("new Timer(") &&
                          !bridge.Contains("new Timer(") && !fetcher.Contains("new Timer(") &&
                          !background.Contains("new Timer(") && !logReport.Contains("new Timer("),
                "the mod uses no hidden System.Threading.Timer; every periodic job is a gated step or a joined worker");
            Program.Check(library.Contains("Directory.GetLastWriteTimeUtc(stampFolder)") &&
                          library.Contains("_missStamps.TryGetValue(paths[i], out known)") &&
                          nudge.Contains("public bool ReloadIfChanged()") &&
                          nudge.Contains("ReadSignature(out exists, out write, out length)") &&
                          media.Contains("_lastRaw") &&
                          bridge.Contains("_done.Remove(path)") &&
                          background.Contains("public static bool Shutdown(") &&
                          logReport.Contains("public bool Shutdown("),
                "unchanged lyric files use folder/file stamps, offsets use a signature, nowplaying skips unchanged text, command paths are released and worker threads have a stop-and-join");
            Program.Check(paint.Contains("public void Dispose()") && paint.Contains("_sign.Dispose()") &&
                          paint.Contains("_brightSign.Dispose()") &&
                          paint.Contains("_workshop.ReleaseWordMesh(_baseMesh)") &&
                          neon.Contains("UnityEngine.Object.Destroy(_coreMaterial)") &&
                          neon.Contains("UnityEngine.Object.Destroy(_haloMaterial)") &&
                          Read("src", "LiftoffLyrics", "SurfacePainter.cs").Contains("_spare.Clear()"),
                "every material and texture is disposed when its patch leaves the pool, and the spare pool is cleared on shutdown");
            Program.Check(bridge.Contains("public void Dispose()") && bridge.Contains("thread.Join(1000)") &&
                          Read("src", "LiftoffLyrics", "LocalMusic.cs").Contains("rescan.Join(1000)") &&
                          Read("src", "LiftoffLyrics.Core", "SongCatalog.cs").Contains("thread.Join(1000)") &&
                          Read("src", "LiftoffLyrics.Core", "WindowsMediaSession.cs").Contains("thread.Join(1000)") &&
                          media.Contains("_watcher.WaitForExit(1000)"),
                "all shutdown paths join their worker or watcher: control status, local music scan, song catalog, media session and watcher process");
            Program.Check(fetcher.Contains("_stop = true;") && fetcher.Contains("Monitor.PulseAll(_lock);") &&
                          !Between(fetcher, "public void Dispose()", "/// <summary>True while the background lookup thread").Contains("Join("),
                "the lyric fetch worker is left as the one intentional background thread: a running 5 s request finishes after quit, then exits, so quit never freezes");
        }

        private static string Row(double simTime, int songs, long heap, int fd, int sessionFd, int threads,
            AssetLedger ledger, int paths, int control, int media, int offset, int file, int window,
            int commandsWritten, int commandsApplied, int http, int localLoads, int refresh,
            int lookupRequests, int lookupResults)
        {
            var inv = CultureInfo.InvariantCulture;
            return (simTime / 60.0).ToString("0.0", inv) + "|" + songs + "|" + heap + "|" + fd + "|" +
                   sessionFd + "|" + threads + "|" + ledger.MaterialsLive + "|" + ledger.MaterialsCreated +
                   "|" + ledger.TexturesLive + "|" + ledger.TexturesCreated + "|" + paths + "|" +
                   control + "/" + media + "/" + offset + "/" + file + "/" + window + "|" +
                   commandsApplied + "/" + commandsWritten + "|" + http + "|" + localLoads + "|" +
                   refresh + "|" + lookupRequests + "/" + lookupResults;
        }

        private static void WriteBackgroundReport(string folder, int number, double simTime,
            int mainThreadId, WriteCounter counter)
        {
            var index = number;
            BackgroundFileWriter.Queue(delegate
            {
                if (Thread.CurrentThread.ManagedThreadId != mainThreadId)
                {
                    Interlocked.Increment(ref counter.OffMain);
                }

                File.WriteAllText(Path.Combine(folder, "report-" + index.ToString("00", CultureInfo.InvariantCulture) + ".txt"),
                    "soak report " + index + " at " + simTime.ToString("0.0", CultureInfo.InvariantCulture) + " s\n");
            });
            counter.Writes++;
        }

        private sealed class WriteCounter
        {
            public int Writes;
            public int OffMain;
        }

        private static List<SoakSong> MakeSongs(string folder)
        {
            var songs = new List<SoakSong>();
            for (var i = 0; i < 12; i++)
            {
                var title = "Song " + i.ToString("00", CultureInfo.InvariantCulture);
                var song = new SoakSong { Artist = "Soak Artist", Title = title, Kind = "good" };
                var path = Path.Combine(folder, "Soak Artist - " + title + ".lrc");
                song.LyricPath = path;
                if (i == 6 || i == 7)
                {
                    song.Kind = "no-lyrics";
                    File.WriteAllText(path, "[ti:" + title + "]\n[ar:Soak Artist]\n");
                }
                else if (i == 8 || i == 9)
                {
                    song.Kind = "failed-fetch";
                    song.LyricPath = string.Empty;
                }
                else if (i == 2)
                {
                    song.Kind = "word-timed";
                    File.WriteAllText(path, MakeLyrics(i, true));
                }
                else
                {
                    if (i == 4 || i == 5)
                    {
                        song.Kind = "emph";
                    }

                    File.WriteAllText(path, MakeLyrics(i, false));
                    if (i == 4 || i == 5)
                    {
                        var json = "{\"version\":1,\"source\":\"soak\",\"effects\":[" +
                                   "{\"line\":0,\"word\":2,\"time\":0,\"text\":\"line0w2\",\"effect\":\"glow\",\"reason\":\"hook\",\"hue\":0}," +
                                   "{\"line\":10,\"word\":1,\"time\":0,\"text\":\"line10w1\",\"effect\":\"strong\",\"reason\":\"hook\",\"hue\":0}," +
                                   "{\"line\":20,\"word\":3,\"time\":0,\"text\":\"line20w3\",\"effect\":\"colour\",\"reason\":\"hook\",\"hue\":200}]}";
                        File.WriteAllText(EmphasisFile.JsonPathFor(path), json);
                    }
                }

                songs.Add(song);
            }

            return songs;
        }

        private static string MakeLyrics(int songIndex, bool wordTimed)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("[ti:Soak Song ").Append(songIndex.ToString("00", inv)).Append("]\n");
            sb.Append("[ar:Soak Artist]\n");
            for (var line = 0; line < SongLines; line++)
            {
                var start = line * 4.0;
                sb.Append('[').Append(TimeText(start)).Append(']');
                for (var word = 0; word < 6; word++)
                {
                    if (wordTimed)
                    {
                        sb.Append('<').Append(TimeText(start + word * 0.5)).Append('>');
                    }

                    if (word > 0)
                    {
                        sb.Append(' ');
                    }

                    sb.Append("line").Append(line.ToString(inv)).Append('w').Append(word.ToString(inv));
                }

                sb.Append('\n');
            }

            return sb.ToString();
        }

        private static string TimeText(double seconds)
        {
            var inv = CultureInfo.InvariantCulture;
            var minutes = (int)(seconds / 60.0);
            var rest = seconds - minutes * 60.0;
            return minutes.ToString("00", inv) + ":" + rest.ToString("00.00", inv);
        }

        private static string FileSignature(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return "missing";
                }

                return File.GetLastWriteTimeUtc(path).Ticks.ToString(CultureInfo.InvariantCulture) + "|" +
                       new FileInfo(path).Length.ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return "error";
            }
        }

        private static int RetainedCommandPaths(ControlBridge bridge)
        {
            try
            {
                var field = typeof(ControlBridge).GetField("_done", BindingFlags.NonPublic | BindingFlags.Instance);
                var set = field != null ? field.GetValue(bridge) : null;
                var count = set != null ? set.GetType().GetProperty("Count") : null;
                return count != null ? Convert.ToInt32(count.GetValue(set, null), CultureInfo.InvariantCulture) : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static int TrackedThreads(ControlBridge bridge, RotatingLogFile log, LookupWorker lookup, out string names)
        {
            var list = new List<string>();
            var bridgeThread = Field(bridge, "_writerThread") as Thread;
            var logThread = Field(log, "_queueThread") as Thread;
            var fileThread = StaticField(typeof(BackgroundFileWriter), "_thread") as Thread;
            var lookupThread = lookup.WorkerThread;
            Add(list, bridgeThread, "control status writer");
            Add(list, logThread, "log writer");
            Add(list, fileThread, "file writer");
            Add(list, lookupThread, "lookup worker");
            names = string.Join(", ", list.ToArray());
            return list.Count;
        }

        private static void Add(List<string> names, Thread thread, string name)
        {
            if (thread != null && thread.IsAlive)
            {
                names.Add(name);
            }
        }

        private static object Field(object target, string name)
        {
            if (target == null)
            {
                return null;
            }

            var field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? field.GetValue(target) : null;
        }

        private static object StaticField(Type type, string name)
        {
            var field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
            return field != null ? field.GetValue(null) : null;
        }

        private static int FdCount()
        {
            try
            {
                if (Directory.Exists("/proc/self/fd"))
                {
                    return Directory.GetFiles("/proc/self/fd").Length;
                }

                using (var process = Process.GetCurrentProcess())
                {
                    return process.HandleCount;
                }
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static int FileHandleCount()
        {
            try
            {
                if (Directory.Exists("/proc/self/fd"))
                {
                    var count = 0;
                    var entries = Directory.GetFiles("/proc/self/fd");
                    for (var i = 0; i < entries.Length; i++)
                    {
                        try
                        {
                            var target = new FileInfo(entries[i]).LinkTarget;
                            if (string.IsNullOrEmpty(target))
                            {
                                var resolved = File.ResolveLinkTarget(entries[i], false);
                                target = resolved != null ? resolved.FullName : string.Empty;
                            }

                            if (target.StartsWith("socket:", StringComparison.Ordinal) ||
                                target.StartsWith("pipe:", StringComparison.Ordinal) ||
                                target.StartsWith("anon_inode:", StringComparison.Ordinal))
                            {
                                continue;
                            }

                            count++;
                        }
                        catch (Exception)
                        {
                        }
                    }

                    return count;
                }

                using (var process = Process.GetCurrentProcess())
                {
                    return process.HandleCount;
                }
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static int SessionFileHandleCount(string folder)
        {
            try
            {
                if (!Directory.Exists("/proc/self/fd"))
                {
                    return 0;
                }

                var root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) +
                           Path.DirectorySeparatorChar;
                var count = 0;
                var entries = Directory.GetFiles("/proc/self/fd");
                for (var i = 0; i < entries.Length; i++)
                {
                    string target = null;
                    try
                    {
                        target = new FileInfo(entries[i]).LinkTarget;
                        if (string.IsNullOrEmpty(target))
                        {
                            var resolved = File.ResolveLinkTarget(entries[i], false);
                            target = resolved != null ? resolved.FullName : null;
                        }
                    }
                    catch (Exception)
                    {
                    }

                    if (!string.IsNullOrEmpty(target) && target.StartsWith(root, StringComparison.Ordinal))
                    {
                        count++;
                    }
                }

                return count;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static string FdSummary()
        {
            try
            {
                if (!Directory.Exists("/proc/self/fd"))
                {
                    return "not available";
                }

                var sockets = 0;
                var pipes = 0;
                var anon = 0;
                var files = 0;
                var nulls = 0;
                var sample = string.Empty;
                var entries = Directory.GetFiles("/proc/self/fd");
                for (var i = 0; i < entries.Length; i++)
                {
                    var target = new FileInfo(entries[i]).LinkTarget;
                    if (string.IsNullOrEmpty(target))
                    {
                        var resolved = File.ResolveLinkTarget(entries[i], false);
                        target = resolved != null ? resolved.FullName : null;
                    }

                    if (target == null)
                    {
                        nulls++;
                        if (sample.Length < 120) sample += "<null>,";
                    }
                    else if (target.StartsWith("socket:", StringComparison.Ordinal))
                    {
                        sockets++;
                    }
                    else if (target.StartsWith("pipe:", StringComparison.Ordinal))
                    {
                        pipes++;
                    }
                    else if (target.StartsWith("anon_inode:", StringComparison.Ordinal))
                    {
                        anon++;
                    }
                    else
                    {
                        files++;
                        if (sample.Length < 120) sample += target + ",";
                    }
                }

                return "files=" + files + " sockets=" + sockets + " pipes=" + pipes +
                       " anon=" + anon + " null=" + nulls + " sample=" + sample;
            }
            catch (Exception)
            {
                return "error";
            }
        }

        private static long HeapBytes()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            return GC.GetTotalMemory(false);
        }

        private static long ReadChars()
        {
            try
            {
                if (!File.Exists("/proc/self/io"))
                {
                    return -1;
                }

                var lines = File.ReadAllLines("/proc/self/io");
                for (var i = 0; i < lines.Length; i++)
                {
                    if (lines[i].StartsWith("rchar:", StringComparison.Ordinal))
                    {
                        long value;
                        var text = lines[i].Substring("rchar:".Length).Trim();
                        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                        {
                            return value;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            return -1;
        }

        private static int CountTempFiles(string folder)
        {
            var count = 0;
            try
            {
                var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
                for (var i = 0; i < files.Length; i++)
                {
                    var extension = Path.GetExtension(files[i]);
                    if (string.Equals(extension, ".tmp", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(extension, ".temp", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(extension, ".partial", StringComparison.OrdinalIgnoreCase))
                    {
                        count++;
                    }
                }
            }
            catch (Exception)
            {
            }

            return count;
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            a += start.Length;
            var b = text.IndexOf(end, a, StringComparison.Ordinal);
            if (b < 0)
            {
                b = text.Length;
            }

            return text.Substring(a, b - a);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private sealed class SoakSong
        {
            public string Artist;
            public string Title;
            public string Kind;
            public string LyricPath;
        }

        private sealed class TimerStat
        {
            private readonly double _stated;
            private readonly double _dt;
            private double _last = double.NaN;
            private double _min = double.MaxValue;
            private double _max;

            public TimerStat(string name, double stated, double dt)
            {
                Name = name;
                _stated = stated;
                _dt = dt;
            }

            public string Name { get; private set; }
            public int Count { get; private set; }
            public int OffCount { get; private set; }
            public bool AllWithinStated { get { return OffCount == 0 && Count > 0; } }

            public void Fire(double now)
            {
                if (!double.IsNaN(_last))
                {
                    var interval = now - _last;
                    if (interval < _min) _min = interval;
                    if (interval > _max) _max = interval;
                    if (interval < _stated - 1e-6 || interval > _stated + _dt + 1e-6)
                    {
                        OffCount++;
                    }
                }

                _last = now;
                Count++;
            }

            public string Describe()
            {
                var inv = CultureInfo.InvariantCulture;
                return Name + " count=" + Count + " interval=" +
                       (Count > 1 ? _min.ToString("0.0000", inv) + ".." + _max.ToString("0.0000", inv) : "n/a") +
                       (OffCount > 0 ? " off=" + OffCount : string.Empty);
            }
        }

        private sealed class AssetLedger
        {
            private const int PatchCap = SessionCaps.MaxPatches;
            private const int MaterialsPerPatch = 8;
            private const int SharedTextures = 2;
            private const int SpareCap = 16;
            private int _active;
            private int _spare;

            public AssetLedger()
            {
                TexturesCreated = SharedTextures;
                TexturesLive = SharedTextures;
            }

            public int MaterialsCreated { get; private set; }
            public int MaterialsLive { get; private set; }
            public int TexturesCreated { get; private set; }
            public int TexturesLive { get; private set; }

            public void PlacePatch()
            {
                if (_spare > 0)
                {
                    _spare--;
                    _active++;
                    return;
                }

                if (_active + _spare < PatchCap)
                {
                    _active++;
                    MaterialsCreated += MaterialsPerPatch;
                    MaterialsLive += MaterialsPerPatch;
                }
            }

            public void RetireAll()
            {
                _spare += _active;
                _active = 0;
                if (_spare > SpareCap)
                {
                    var drop = _spare - SpareCap;
                    _spare = SpareCap;
                    MaterialsLive -= drop * MaterialsPerPatch;
                    if (MaterialsLive < 0)
                    {
                        MaterialsLive = 0;
                    }
                }
            }

            public void Shutdown()
            {
                _active = 0;
                _spare = 0;
                MaterialsLive = 0;
                TexturesLive = 0;
            }
        }

        private sealed class LookupWorker : IDisposable
        {
            private readonly object _lock = new object();
            private readonly Queue<LookupRequest> _requests = new Queue<LookupRequest>();
            private readonly Queue<LyricLookupResult> _results = new Queue<LyricLookupResult>();
            private readonly Thread _thread;
            private readonly string _folder;
            private readonly string _baseUrl;
            private volatile bool _stop;
            private readonly HashSet<int> _threadIds = new HashSet<int>();
            private readonly int _mainThreadId;
            private int _pending;
            private FailServer _server;

            public LookupWorker(string folder, string baseUrl)
            {
                _folder = folder;
                _mainThreadId = Thread.CurrentThread.ManagedThreadId;
                _server = new FailServer();
                _baseUrl = string.IsNullOrEmpty(baseUrl) ? _server.BaseUrl : baseUrl;
                _thread = new Thread(Run) { IsBackground = true, Name = "LiftoffLyrics soak lookup" };
                _thread.Start();
            }

            public FailServer Server { get { return _server; } }
            public Thread WorkerThread { get { return _thread; } }
            public int Pending { get { return Volatile.Read(ref _pending); } }
            public int WorkerThreadId { get; private set; }
            public bool ThreadOnlyWorker
            {
                get
                {
                    lock (_threadIds)
                    {
                        return _threadIds.Count > 0 && !_threadIds.Contains(_mainThreadId);
                    }
                }
            }

            public bool Request(string artist, string title, double duration)
            {
                lock (_lock)
                {
                    if (_stop)
                    {
                        return false;
                    }

                    _requests.Enqueue(new LookupRequest { Artist = artist, Title = title, Duration = duration });
                    Interlocked.Increment(ref _pending);
                    Monitor.Pulse(_lock);
                    return true;
                }
            }

            public bool TryTake(out LyricLookupResult result)
            {
                lock (_lock)
                {
                    if (_results.Count == 0)
                    {
                        result = null;
                        return false;
                    }

                    result = _results.Dequeue();
                    Interlocked.Decrement(ref _pending);
                    return true;
                }
            }

            private void Run()
            {
                WorkerThreadId = Thread.CurrentThread.ManagedThreadId;
                while (!_stop)
                {
                    LookupRequest request;
                    lock (_lock)
                    {
                        while (_requests.Count == 0 && !_stop)
                        {
                            Monitor.Wait(_lock, 500);
                        }

                        if (_stop)
                        {
                            return;
                        }

                        request = _requests.Dequeue();
                    }

                    try
                    {
                        lock (_threadIds)
                        {
                            _threadIds.Add(Thread.CurrentThread.ManagedThreadId);
                        }

                        var result = LyricLookup.Fetch(_folder, request.Artist, request.Title,
                            request.Duration, _baseUrl, 2000, DateTime.UtcNow, false, _baseUrl);
                        lock (_lock)
                        {
                            if (!_stop)
                            {
                                _results.Enqueue(result);
                            }
                        }
                    }
                    catch (Exception)
                    {
                        // A failed test lookup never stops the soak worker.
                    }
                }
            }

            public void Dispose()
            {
                _stop = true;
                lock (_lock)
                {
                    _requests.Clear();
                    _results.Clear();
                    Interlocked.Exchange(ref _pending, 0);
                    Monitor.PulseAll(_lock);
                }

                if (_thread != null && _thread.IsAlive)
                {
                    try
                    {
                        _thread.Join(1500);
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            private sealed class LookupRequest
            {
                public string Artist;
                public string Title;
                public double Duration;
            }
        }

        private sealed class FailServer : IDisposable
        {
            private readonly TcpListener _listener;
            private readonly Thread _thread;
            private volatile bool _stop;
            private int _requests;
            private readonly int _mainThreadId;

            public FailServer()
            {
                _mainThreadId = Thread.CurrentThread.ManagedThreadId;
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                BaseUrl = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture);
                _thread = new Thread(Accept) { IsBackground = true, Name = "LiftoffLyrics soak fake server" };
                _thread.Start();
            }

            public string BaseUrl { get; private set; }
            public int RequestCount { get { return Volatile.Read(ref _requests); } }

            private void Accept()
            {
                while (!_stop)
                {
                    try
                    {
                        var client = _listener.AcceptTcpClient();
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            Handle(client);
                        });
                    }
                    catch (Exception)
                    {
                        if (_stop)
                        {
                            return;
                        }
                    }
                }
            }

            private void Handle(TcpClient client)
            {
                try
                {
                    using (client)
                    {
                        var stream = client.GetStream();
                        stream.ReadTimeout = 1000;
                        var raw = new StringBuilder();
                        var buffer = new byte[2048];
                        while (raw.Length < 8192)
                        {
                            var read = stream.Read(buffer, 0, buffer.Length);
                            if (read <= 0)
                            {
                                break;
                            }

                            raw.Append(Encoding.ASCII.GetString(buffer, 0, read));
                            if (raw.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) >= 0)
                            {
                                break;
                            }
                        }

                        Interlocked.Increment(ref _requests);
                        var body = "Not Found";
                        var bytes = Encoding.UTF8.GetBytes(body);
                        var head = "HTTP/1.1 404 Not Found\r\nContent-Type: text/plain\r\nContent-Length: " +
                                   bytes.Length.ToString(CultureInfo.InvariantCulture) +
                                   "\r\nConnection: close\r\n\r\n";
                        var headBytes = Encoding.ASCII.GetBytes(head);
                        stream.Write(headBytes, 0, headBytes.Length);
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush();
                    }
                }
                catch (Exception)
                {
                    // The client may have gone away.
                }
            }

            public void Dispose()
            {
                _stop = true;
                try
                {
                    _listener.Stop();
                }
                catch (Exception)
                {
                }

                if (_thread != null && _thread.IsAlive)
                {
                    try
                    {
                        _thread.Join(1000);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }
    }
}
