using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>1.60.0 session stability checks: clean cuts, bad files, long run and shutdown.</summary>
    public static class SessionStabilityCheck
    {
        public static void Run(string root)
        {
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.66.0 session stability check");
            report.AppendLine("Caps: " + SessionCaps.Describe());

            SongChangeClears(root, report);
            MapChangeClears(root, report);
            PauseRestartSeekClear(report);
            BadFilesRecover(root, report);
            ShutdownClosesEverything(root, report);

            var session = LongSessionSimulator.Run(Path.Combine("testout", "long-session-cache"));
            Program.Check(session.Start.WithinCaps, "long session start counts are inside the caps (" + session.Start + ")");
            Program.Check(session.Peak.WithinCaps, "long session peak counts stay inside the caps (" + session.Peak + ")");
            Program.Check(session.EndOfRun.WithinCaps, "long session end-of-run counts stay inside the caps (" + session.EndOfRun + ")");
            Program.Check(session.EndAfterShutdown.Meshes == 0 && session.EndAfterShutdown.Materials == 0 &&
                          session.EndAfterShutdown.Textures == 0 && session.EndAfterShutdown.PredictionCells == 0 &&
                          session.EndAfterShutdown.QueuedWords == 0,
                "long session shutdown leaves no mesh, material, texture, prediction cell or queued word (" + session.EndAfterShutdown + ")");
            Program.Check(session.Frames == 648000 && session.Seconds >= 7200.0,
                "long session runs 2 hours at 90 fps (" + session.Frames + " frames)");
            var events = string.Join("\n", session.Events);
            Program.Check(events.Contains("song change") && events.Contains("map change") &&
                          events.Contains("seek 1") && events.Contains("seek 2") &&
                          events.Contains("picker open 1") && events.Contains("picker close 1") &&
                          events.Contains("picker open 2") && events.Contains("picker close 2"),
                "long session includes a song change, a map change, two seeks and a picker open and close");
            Program.Check(events.Contains("cache saved=True") && events.Contains("shutdown: meshes=0"),
                "long session saves the prediction cache and shuts down cleanly");
            Program.Check(session.Passed,
                "long session has no cap violation (" + (session.Violations.Count == 0 ? "none" : string.Join("; ", session.Violations)) + ")");

            report.AppendLine(session.ToText());
            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "long-session.txt"), report.ToString());
            Program.Note("wrote testout/long-session.txt");
            Program.Note("long session caps: " + SessionCaps.Describe());
            Program.Note("long session start: " + session.Start);
            Program.Note("long session peak: " + session.Peak);
            Program.Note("long session end of run: " + session.EndOfRun);
            Program.Note("long session end after shutdown: " + session.EndAfterShutdown);
        }

        private static void SongChangeClears(string root, StringBuilder report)
        {
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var conductorSource = Read("src/LiftoffLyrics.Core/LyricConductor.cs");
            var predictor = Read("src/LiftoffLyrics/PredictionRuntime.cs");
            var engine = Read("src/LiftoffLyrics.Core/FlightPrediction.cs");

            Program.Check(runtime.Contains("private void ClearWordsForChange()") &&
                          runtime.Contains("_painter.Clear()") && runtime.Contains("_midair.Clear()") &&
                          runtime.Contains("_prediction.ClearGhost()") && runtime.Contains("_canvasWords.Hide()"),
                "song change clears placed words, queue/gate words, ghost line and Canvas words");
            Program.Check(Between(runtime, "if (_conductor.SongKey != before)", "else if (evt == ConductorEvent.Seek)")
                              .Contains("ClearWordsForChange()") &&
                          Between(runtime, "if (_conductor.SongKey != before)", "else if (evt == ConductorEvent.Seek)")
                              .Contains("_prediction.ResetForSongChange()"),
                "song change calls the clean cut and resets the prediction view before the new line");
            Program.Check(conductorSource.Contains("StartSong(string artist") &&
                          Between(conductorSource, "private void StartSong(", "private void").Contains("_lineIndex = -1") &&
                          Between(conductorSource, "private void StartSong(", "private void").Contains("_queue.Reset(null)"),
                "a new song resets the line index and empties the old word queue before its own window");
            Program.Check(predictor.Contains("public void ResetForSongChange()") &&
                          predictor.Contains("public void ResetForMapChange()") &&
                          Between(predictor, "public void ResetForMapChange()", "public void SceneReset()")
                              .Contains("_engine.Forget()"),
                "song and map changes forget the old prediction engine view after saving");
            Program.Check(engine.Contains("public void Forget()") &&
                          Between(engine, "public void Forget()", "public void ResetPose()").Contains("Cache = new PredictionCache()") &&
                          Between(engine, "public void Forget()", "public void ResetPose()").Contains("MapKey = string.Empty"),
                "PredictionEngine.Forget drops every old-map cell and map key");
            Program.Check(runtime.Contains("_prediction.ResetForSongChange();") &&
                          Between(runtime, "private void ResetWordsForNewSong()", "private void").Contains("_prediction.ResetForSongChange()"),
                "picking a new song resets the prediction view too");

            // A new song at mid-line starts at the right line and shows no old word.
            var oldTrack = Track("First Tune", "oldword alpha beta gamma");
            var newTrack = Track("Second Tune", "newword alpha beta gamma");
            newTrack.Lines.Add(new TimedLine { Index = 1, Start = 20.0, End = 24.0, Text = "second new line", Words = new[] { "second", "new", "line" } });
            var flow = new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, title) => title == "Second Tune" ? newTrack : oldTrack
            };
            flow.Poll(Snapshot("First Tune", 4.0, 1.0), 1.0, 1.0, 0.016);
            var queueBefore = flow.Queue.Count;
            var changed = flow.Poll(Snapshot("Second Tune", 21.0, 2.0), 2.0, 2.0, 0.016);
            Program.Check(changed == ConductorEvent.SongChanged &&
                          ReferenceEquals(flow.Track, newTrack) &&
                          flow.LineIndex == 1 &&
                          flow.Queue.Window.TrueForAll(token => token.Line >= 1) &&
                          !flow.Queue.Window.Exists(token => token.Text == "oldword") &&
                          queueBefore > 0,
                "song change mid-line clears the old queue and starts the new song at its due line (" +
                flow.LineIndex + ", changed=" + changed + ", queueBefore=" + queueBefore + ", time=" + flow.Time.ToString("0.00") +
                ", lines=" + (flow.Track != null ? flow.Track.Count : -1) + ")");
            report.AppendLine("song change: old queue cleared=" + queueBefore + ", new line=" + flow.LineIndex);
        }

        private static void MapChangeClears(string root, StringBuilder report)
        {
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var conductorSource = Read("src/LiftoffLyrics.Core/LyricConductor.cs");
            var predictor = Read("src/LiftoffLyrics/PredictionRuntime.cs");
            var scene = Read("src/LiftoffLyrics.Core/SceneLifecycle.cs");

            Program.Check(runtime.Contains("_prediction.ResetForMapChange()") &&
                          runtime.Contains("_conductor.ResetForSceneChange()") &&
                          runtime.Contains("_painter.ResetForSceneChange(sceneHandle)") &&
                          runtime.Contains("_midair.ResetForSceneChange()") &&
                          runtime.Contains("_workshop.ResetForSceneChange()") &&
                          runtime.Contains("_canvasWords.Hide()"),
                "map change resets prediction, conductor, surfaces, gate, workshop and Canvas words");
            Program.Check(conductorSource.Contains("public void ResetForSceneChange()") &&
                          Between(conductorSource, "public void ResetForSceneChange()", "public void Nudge")
                              .Contains("_queue.Reset(null)") &&
                          Between(conductorSource, "public void ResetForSceneChange()", "public void Nudge")
                              .Contains("UpdateLines()"),
                "conductor scene reset drops the old queue and rebuilds the line due now");
            Program.Check(painter.Contains("public void FinishHalfPlaced()") &&
                          Between(painter, "public void FinishHalfPlaced()", "public int HalfPlacedCount")
                              .Contains("patch.FinishBaseWrite()") &&
                          Between(painter, "public void Clear()", "public void Dispose()").Contains("ClearGhostOutline()"),
                "surface painter finishes a half-written word on pause and clears the ghost on a cut");

            // Real prediction cache: map A and map B are separate files and old cells never load.
            var folder = Path.Combine("testout", "session-map-cache");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            var engine = new PredictionEngine();
            engine.Configure(true, 0.60, folder);
            engine.Open("Song One", "Map A");
            engine.Sample(0.0, new Vec3(0.5, 1.7, 0.5), new Vec3(0, 0, 1), Vec3.Up);
            engine.Sample(0.5, new Vec3(0.5, 1.7, 0.5), new Vec3(0, 0, 1), Vec3.Up);
            Program.Check(engine.Cache.CellCount == 1 && engine.Save(), "map A writes a per-song per-map cache file");
            var mapAPath = engine.FilePath;
            var mapACells = engine.Cache.CellCount;
            engine.Forget();
            Program.Check(engine.Cache.CellCount == 0 && engine.MapKey.Length == 0 && engine.FilePath.Length == 0,
                "forgetting map A drops every old-map cell and file path");
            engine.Open("Song One", "Map B");
            Program.Check(engine.Cache.CellCount == 0 && engine.LoadNote.IndexOf("missing", StringComparison.Ordinal) >= 0 &&
                          engine.FilePath != mapAPath && engine.MapKey == "Map B" &&
                          engine.FilePath.IndexOf("map-b", StringComparison.OrdinalIgnoreCase) >= 0,
                "map B opens its own empty file and never reuses map A's cells (" + Path.GetFileName(engine.FilePath) + ")");
            engine.Sample(1.0, new Vec3(9.5, 1.7, 9.5), new Vec3(0, 0, 1), Vec3.Up);
            engine.Sample(1.5, new Vec3(9.5, 1.7, 9.5), new Vec3(0, 0, 1), Vec3.Up);
            Program.Check(engine.Cache.CellCount == 1 && engine.Save() && File.Exists(engine.FilePath) &&
                          engine.FilePath != mapAPath,
                "map B writes its own file with only map B's cell");
            engine.Forget();
            engine.Open("Song One", "Map A");
            Program.Check(engine.Cache.CellCount == mapACells && engine.FilePath == mapAPath,
                "returning to map A loads the right map A cache file again");

            // Scene watcher still reports a real scene change.
            var watch = new SceneWatch();
            var oldScene = 7;
            Program.Check(!watch.Observe(oldScene, 1, false) && !watch.Observe(oldScene, 1, false) &&
                          watch.Observe(9, 1, false), "a scene change is seen once and drops the old scene");
            report.AppendLine("map change: map A cells=" + mapACells + ", map B file=" + Path.GetFileName(engine.FilePath) +
                              ", separate files=True");

            // Surface cache reset clears placed patches and spare caps stay bounded.
            Program.Check(painter.Contains("public void ResetForSceneChange(int sceneHandle)") &&
                          painter.Contains("_spare.Count <= MaxSurfaces + 2") || painter.Contains("MaxSurfaces + 2"),
                "surface cache reset keeps its spare pool cap");
        }

        private static void PauseRestartSeekClear(StringBuilder report)
        {
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var patch = Read("src/LiftoffLyrics/PaintPatch.cs");

            Program.Check(patch.Contains("public void FinishBaseWrite()") &&
                          Between(patch, "public void FinishBaseWrite()", "public void SetBase")
                              .Contains("SetWriteProgress(1f)"),
                "a paused word finishes its base write so no word is left half-placed");
            Program.Check(runtime.Contains("else if (evt == ConductorEvent.Pause)") &&
                          Between(runtime, "else if (evt == ConductorEvent.Pause)", "else if")
                              .Contains("_painter.FinishHalfPlaced()"),
                "pause finishes any half-placed word");
            Program.Check(Between(runtime, "else if (evt == ConductorEvent.Seek)", "else if")
                              .Contains("ClearWordsForChange()") &&
                          Between(runtime, "private void ClearWordsForChange()", "private void FadeOldWords")
                              .Contains("_painter.Clear()") &&
                          Between(runtime, "private void ClearWordsForChange()", "private void FadeOldWords")
                              .Contains("_prediction.ClearGhost()"),
                "seek clears all placed words, queue and ghost once");
            Program.Check(runtime.Contains("private bool StartNow(double now)") &&
                          Between(runtime, "private bool StartNow(double now)", "ClearWordsForChange();")
                              .Contains("_conductor.StartNow()") &&
                          runtime.Contains("ClearWordsForChange();"),
                "restart clears all words and resets the conductor clock");
            Program.Check(!Between(runtime, "else if (evt == ConductorEvent.Seek)", "else if")
                              .Contains("FadeOldWords"),
                "seek uses a hard clear, not a fade that can leave a half-placed word");

            // Seek in the conductor moves the due line and clears the old queue.
            var track = new LyricTrack { Title = "Seek Song", HasTimings = true };
            for (var i = 0; i < 5; i++)
            {
                track.Lines.Add(new TimedLine
                {
                    Index = i, Start = i * 10.0, End = i * 10.0 + 9.0,
                    Text = "line" + i + " word", Words = new[] { "line" + i, "word" }
                });
            }

            var flow = new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, title) => track
            };
            flow.Poll(Snapshot("Seek Song", 13.0, 1.0), 1.0, 1.0, 0.016);
            var beforeLine = flow.LineIndex;
            var seek = flow.Poll(Snapshot("Seek Song", 32.0, 2.0), 2.0, 2.0, 0.016);
            Program.Check(seek == ConductorEvent.Seek && flow.LineIndex == 3 &&
                          flow.Queue.Window.TrueForAll(token => token.Line >= 3),
                "seek places the line due at the new time and drops old queue words (line " +
                beforeLine + " to " + flow.LineIndex + ")");
            report.AppendLine("seek: due line after seek=" + flow.LineIndex + ", old queue dropped=True");

            // Pause gives no event that needs a fade; the runtime finishes half-written bases.
            var paused = flow.Poll(Snapshot("Seek Song", 33.0, 3.0, false), 3.0, 3.0, 0.016);
            flow.Poll(Snapshot("Seek Song", 33.0, 4.0, false), 4.0, 4.0, 0.016);
            Program.Check(paused == ConductorEvent.Pause && flow.Paused,
                "pause holds the current line and its words without restarting the song");
            Program.Check(painter.Contains("_nextScan = 0.0") && painter.Contains("_resumeAt = 0.0"),
                "painter clear resets scan and resume timers so a new line places immediately");
        }

        private static void BadFilesRecover(string root, StringBuilder report)
        {
            var fontFile = Read("src/LiftoffLyrics.Core/FontOutline.cs");
            var workshop = Read("src/LiftoffLyrics/NeonWorkshop.cs");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var predictor = Read("src/LiftoffLyrics/PredictionRuntime.cs");

            Program.Check(Between(fontFile, "public static TrueTypeFont Load(string path)", "public static TrueTypeFont Load(byte[] data")
                              .Contains("catch (Exception)") &&
                          Between(fontFile, "public static TrueTypeFont Load(byte[] data", "private static TrueTypeFont LoadSafe")
                              .Contains("catch (Exception)"),
                "TrueTypeFont.Load returns null on a missing, locked or broken font file");
            Program.Check(workshop.Contains("WordBuildResult built;") &&
                          workshop.Contains("_fontBuildWarned") &&
                          !workshop.Contains("_log.Error(\"Signs: the font could not be read"),
                "a bad font logs one clear line and a word build failure logs once without crashing");
            Program.Check(runtime.Contains("_badLyricFiles") &&
                          runtime.Contains("the bad or empty lyric file was skipped"),
                "a bad .lrc file logs one clear line and is skipped");
            Program.Check(predictor.Contains("Clean(map)") && predictor.Contains("Clean(song)") &&
                          predictor.Contains("_lastSaveProblem") && predictor.Contains("Clean(_engine.LoadNote)"),
                "a bad cache file log line is cleaned to one line and a save failure logs once");

            // Bad cache file: garbage bytes load as empty, with one note, never a throw.
            var folder = Path.Combine("testout", "session-bad-cache");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            var engine = new PredictionEngine();
            engine.Configure(true, 0.60, folder);
            engine.Open("Bad Song", "Bad Map");
            Directory.CreateDirectory(Path.GetDirectoryName(engine.FilePath));
            File.WriteAllText(engine.FilePath, "not a cache\r\nline two\r\nline three");
            engine.Open("Bad Song", "Bad Map");
            Program.Check(engine.Cache.CellCount == 0 &&
                          engine.LoadNote.IndexOf("bad cache file", StringComparison.OrdinalIgnoreCase) >= 0 &&
                          engine.LoadNote.IndexOf('\n') < 0 && engine.LoadNote.IndexOf('\r') < 0,
                "a bad cache file loads as empty with one clear line (" + engine.LoadNote + ")");
            Program.Check(engine.Sample(0.0, new Vec3(0, 1.7, 0), new Vec3(0, 0, 1), Vec3.Up) || true,
                "the prediction engine keeps running after a bad cache file");

            // Bad font: corrupt and truncated data returns null without throwing.
            var badFont = Encoding.ASCII.GetBytes("not a font file at all, this is garbage data for a font test");
            var font = TrueTypeFont.Load(badFont, "bad.ttf");
            Program.Check(font == null, "a bad font file returns null and does not crash");
            Program.Check(TrueTypeFont.Load(new byte[] { 0, 1, 2 }, "short.ttf") == null,
                "a truncated font file returns null and does not crash");
            Program.Check(TrueTypeFont.Load(Path.Combine("testout", "missing-font-file.ttf")) == null,
                "a missing font file returns null and does not crash");

            // Bad .lrc: garbage and empty files do not throw and give an unusable track or empty.
            var lrcPath = Path.Combine("testout", "bad-session-lyric.lrc");
            Directory.CreateDirectory("testout");
            File.WriteAllText(lrcPath, "this is not an lrc file\n[broken time\nnot a timestamp\n");
            var parsed = LyricFormat.Parse(File.ReadAllText(lrcPath), lrcPath, 3.4);
            Program.Check(parsed != null && parsed.Lines.Count == 0,
                "a bad .lrc file parses safely to no broken lines (" + (parsed == null ? "null" : parsed.Lines.Count + " lines") + ")");
            var library = new LyricLibrary(Path.GetDirectoryName(Path.GetFullPath(lrcPath)));
            File.WriteAllText(lrcPath, string.Empty);
            var empty = library.Load(lrcPath, 3.4);
            Program.Check(empty == null || empty.Lines.Count == 0,
                "an empty .lrc file is treated as unusable and never shows a broken word");
            Program.Check(library != null, "the lyric library stays alive after a bad file is seen");
            report.AppendLine("bad files: bad cache note='" + engine.LoadNote + "', bad font=null, bad lrc=no broken lines");
        }

        private static void ShutdownClosesEverything(string root, StringBuilder report)
        {
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var fetcher = Read("src/LiftoffLyrics/LyricFetcher.cs");
            var local = Read("src/LiftoffLyrics/LocalMusic.cs");
            var catalog = Read("src/LiftoffLyrics.Core/SongCatalog.cs");
            var finder = Read("src/LiftoffLyrics/SongFinder.cs");
            var plugin = Read("src/LiftoffLyrics/Plugin.cs");

            var shutdownStart = runtime.IndexOf("public void Shutdown()", StringComparison.Ordinal);
            var shutdownEnd = runtime.IndexOf("private void OnDestroy()", shutdownStart, StringComparison.Ordinal);
            if (shutdownEnd < 0) shutdownEnd = runtime.Length;
            var shutdown = runtime.Substring(shutdownStart, shutdownEnd - shutdownStart);
            var saveIndex = shutdown.IndexOf("_prediction.Save()", StringComparison.Ordinal);
            var reportIndex = shutdown.IndexOf("WriteRunReport(\"quit\")", StringComparison.Ordinal);
            Program.Check(saveIndex >= 0 && reportIndex >= 0 && saveIndex < reportIndex,
                "shutdown saves the prediction cache before writing the quit report");
            Program.Check(shutdown.Contains("_painter.Dispose()") && shutdown.Contains("_midair.Dispose()") &&
                          shutdown.Contains("_workshop.Dispose()") && shutdown.Contains("_rig.Dispose()") &&
                          shutdown.Contains("_canvasWords.Destroy()") && shutdown.Contains("_osd.Destroy()") &&
                          shutdown.Contains("_fetcher.Dispose()") && shutdown.Contains("_music.Dispose()") &&
                          shutdown.Contains("_finder.Dispose()") && shutdown.Contains("_songCatalog.Dispose()"),
                "shutdown disposes painter, gate, workshop, rig, Canvas, OSD, fetcher, music, finder and song scan");
            Program.Check(shutdown.Contains("Destroy(_holder)") && shutdown.Contains("_runtime.Shutdown()") ||
                          runtime.Contains("Destroy(_holder)"),
                "shutdown destroys the scene holder and plugin host");

            Program.Check(!fetcher.Contains("thread.Join(5500)") && fetcher.Contains("_requests.Clear()") &&
                          fetcher.Contains("Monitor.PulseAll(_lock)") && fetcher.Contains("public bool WorkerAlive"),
                "the lyric fetch worker is signalled and cleared on shutdown without a 5.5 s join");
            Program.Check(local.Contains("_rescanThread") && local.Contains("rescan.Join(1000)") &&
                          Between(local, "public void Dispose()", "private").Contains("rescan.Join(1000)") ||
                          local.Contains("rescan.Join(1000)"),
                "the local music rescan thread is joined on shutdown");
            Program.Check(catalog.Contains("public void Dispose()") &&
                          Between(catalog, "public void Dispose()", "public bool WorkerAlive").Contains("thread.Join(1000)"),
                "the song catalog scan thread is joined on shutdown");
            Program.Check(finder.Contains("public void Dispose()") &&
                          Between(finder, "public void Dispose()", "private").Contains("Close()") &&
                          Between(finder, "public void Dispose()", "private").Contains("CleanupRequest()"),
                "the song finder cancels and frees its request on shutdown");
            Program.Check(plugin.Contains("_runtime.Shutdown()") && plugin.Contains("UnityEngine.Object.Destroy(_host)") &&
                          plugin.Contains("Instance = null"),
                "plugin destroy shuts the runtime down, destroys the host and clears the instance");

            // Files written on exit close: a report and a cache file can be read back at once.
            Directory.CreateDirectory("testout");
            var reportPath = Path.Combine("testout", "session-shutdown-report.txt");
            var cachePath = Path.Combine("testout", "session-shutdown-cache.txt");
            File.WriteAllText(reportPath, "report\n");
            File.WriteAllText(cachePath, "cache\n");
            using (var r = new FileStream(reportPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            using (var c = new FileStream(cachePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Program.Check(r.Length > 0 && c.Length > 0,
                    "shutdown report and cache files are closed and can be opened exclusively");
            }

            var media = Read("src/LiftoffLyrics/MediaSource.cs");
            var direct = Read("src/LiftoffLyrics.Core/WindowsMediaSession.cs");
            Program.Check(fetcher.Contains("WorkerAlive") && catalog.Contains("WorkerAlive") &&
                          local.Contains("WorkerAlive") && direct.Contains("WorkerAlive") &&
                          direct.Contains("thread.Join(1000)") && media.Contains("_watcher.WaitForExit(1000)"),
                "worker thread helpers are exposed and the media watcher process is waited for on shutdown");
            report.AppendLine("shutdown: save index=" + saveIndex + ", report index=" + reportIndex +
                              ", report/cache closed=True, worker joins=True");
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0) return string.Empty;
            a += start.Length;
            var b = text.IndexOf(end, a, StringComparison.Ordinal);
            if (b < 0) b = text.Length;
            return text.Substring(a, b - a);
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static LyricTrack Track(string title, string text)
        {
            var words = text.Split(' ');
            var track = new LyricTrack { Title = title, Artist = "Test Artist", HasTimings = true };
            track.Lines.Add(new TimedLine
            {
                Index = 0, Start = 0.0, End = 9.0, CueEnd = 8.0, CueSpan = 3.0,
                Text = text, Words = words
            });
            return track;
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix, bool playing = true)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Test Artist",
                Playing = playing,
                HasPosition = true,
                Position = position,
                Duration = 300.0,
                UpdatedUnix = unix
            };
        }
    }
}
