using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.106.0 offline fault isolation check. It injects a fault into each subsystem in
    /// turn, proves the other parts keep running and the failed part recovers on its next
    /// call, and proves the same error is logged at most once per 10 s. It also checks
    /// recovery from a bad lyric file, a missing lyrics folder and an empty offset file.
    /// The proof is written to testout/fault-isolation.txt.
    /// </summary>
    internal static class FaultIsolationCheck
    {
        public static void Run()
        {
            Program.Section("1.106.0 fault isolation: guarded subsystems, rate limit and file recovery");

            var report = new StringBuilder();
            var total = 0;
            var failed = 0;
            report.AppendLine("Liftoff Lyrics 1.106.0 fault isolation check");
            report.AppendLine("Repeat window: " + FaultIsolation.RepeatSeconds.ToString("0.0") + " s per subsystem and error");
            report.AppendLine();

            Action<bool, string> check = delegate(bool ok, string what)
            {
                Program.Check(ok, what);
                total++;
                if (!ok)
                {
                    failed++;
                }

                report.AppendLine((ok ? "PASS  " : "FAIL  ") + what);
            };

            // ---- guard: warning name, suppression window, immediate different error, recovery
            var guard = new FaultIsolation();
            var warnings = new List<string>();
            guard.OnWarning = line => warnings.Add(line);
            var neighbour = 0;
            var recover = 0;
            var faultMessage = "forced media fault";

            var bad = guard.Run(Parts.Media, 100.0,
                delegate { throw new InvalidOperationException(faultMessage); });
            check(!bad && warnings.Count == 1, "a thrown fault is caught and logged once at warning level");
            check(warnings.Count == 1 && warnings[0].Contains(Parts.Media) &&
                  warnings[0].Contains(faultMessage) && warnings[0].Contains("retrying"),
                "the warning names the subsystem and the error: " + (warnings.Count > 0 ? warnings[0] : "none"));
            check(guard.Run(Parts.Paint, 100.0, delegate { neighbour++; }) && neighbour == 1,
                "the other subsystems continue in the same frame after a fault");
            check(!guard.Run(Parts.Media, 101.0,
                      delegate { throw new InvalidOperationException(faultMessage); }) &&
                  warnings.Count == 1 && guard.SuppressedCount == 1,
                "the same error from the same subsystem repeats at most once per 10 s");
            check(guard.Run(Parts.Media, 101.5, delegate { }) &&
                  !guard.Run(Parts.Media, 102.0,
                      delegate { throw new InvalidOperationException("different media fault"); }) &&
                  warnings.Count == 2 && warnings[1].Contains(Parts.Media) &&
                  warnings[1].Contains("different media fault"),
                "a good call resets the streak and a different error in the same subsystem logs at once");
            check(guard.Run(Parts.Media, 102.5, delegate { }) &&
                  !guard.Run(Parts.Watcher, 102.0,
                      delegate { throw new InvalidOperationException(faultMessage); }) &&
                  warnings.Count == 3 && warnings[2].Contains(Parts.Watcher),
                "the same error in another subsystem logs at once with its own name");
            check(guard.Run(Parts.Media, 102.6, delegate { }) &&
                  !guard.Run(Parts.Media, 110.0,
                      delegate { throw new InvalidOperationException(faultMessage); }) &&
                  warnings.Count == 4 && warnings[3].Contains("Repeated 1 more time"),
                "the same error logs again after 10 s with the repeat count");
            check(guard.Run(Parts.Media, 110.5, delegate { recover++; }) && recover == 1 &&
                  warnings.Count == 4 && !guard.IsOff(Parts.Media),
                "the failed subsystem recovers on its next call without disabling it");
            report.AppendLine();

            // ---- every subsystem in turn: fault, neighbour runs, recovery next cycle
            var subsystems = new[]
            {
                Parts.Scene, Parts.Keys, Parts.Camera, Parts.Media, Parts.Watcher, Parts.Music,
                Parts.Song, Parts.Offsets, Parts.Library, Parts.Lookups, Parts.Paint, Parts.Place,
                Parts.Gates, Parts.Panel, Parts.Control, Parts.Update, Parts.Cost, Parts.Report
            };
            report.AppendLine("Subsystem fault injection (each fault is caught, neighbour runs, recovery on next cycle):");
            for (var i = 0; i < subsystems.Length; i++)
            {
                var name = subsystems[i];
                var one = new FaultIsolation();
                var oneWarnings = 0;
                var oneWarningText = string.Empty;
                one.OnWarning = line =>
                {
                    oneWarnings++;
                    oneWarningText = line;
                };
                var neighbourName = name == Parts.Paint ? Parts.Place : Parts.Paint;
                var neighbourRuns = 0;
                var recovered = 0;
                var caught = one.Run(name, 10.0,
                    delegate { throw new InvalidOperationException("forced " + name + " fault"); });
                var neighbourOk = one.Run(neighbourName, 10.0, delegate { neighbourRuns++; });
                var recoverOk = one.Run(name, 10.5, delegate { recovered++; });
                var ok = !caught && oneWarnings == 1 && oneWarningText.Contains(name) &&
                         neighbourOk && neighbourRuns == 1 && recoverOk && recovered == 1;
                check(ok, "fault in '" + name + "' is isolated: neighbour '" + neighbourName +
                          "' runs and '" + name + "' recovers next cycle");
                report.AppendLine("  " + name + ": warning=" + oneWarnings +
                                  " neighbourRan=" + neighbourRuns + " recovered=" + recovered +
                                  " line=\"" + oneWarningText + "\"");
            }
            report.AppendLine();

            // ---- runtime wiring: all frame calls use the recovery guard, not permanent-off
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var mediaSource = Read("src/LiftoffLyrics/MediaSource.cs");
            var safety = Read("src/LiftoffLyrics.Core/Safety.cs");
            var nudgeStore = Read("src/LiftoffLyrics.Core/NudgeStore.cs");
            var wired = runtime.Contains("_isolation.Run(Parts.Scene, _now, _stepScene)") &&
                        runtime.Contains("_isolation.Run(Parts.Keys, _now, _stepKeys)") &&
                        runtime.Contains("_isolation.Run(Parts.Camera, _now, _stepCameraPoll)") &&
                        runtime.Contains("_isolation.Run(Parts.Media, _now, _stepMedia)") &&
                        runtime.Contains("_isolation.Run(Parts.Music, _now, _stepMusic)") &&
                        runtime.Contains("_isolation.Run(Parts.Song, _now, _stepSong)") &&
                        runtime.Contains("_isolation.Run(Parts.Offsets, _now, _stepOffsets)") &&
                        runtime.Contains("_isolation.Run(Parts.Lookups, _now, _stepLookups)") &&
                        runtime.Contains("_isolation.Run(Parts.Paint, _now, _stepPaint)") &&
                        runtime.Contains("_isolation.Run(Parts.Place, _now, _stepPlace)") &&
                        runtime.Contains("_isolation.Run(Parts.Gates, _now, _stepGates)") &&
                        runtime.Contains("_isolation.Run(Parts.Panel, _now, _stepNotices)") &&
                        runtime.Contains("_isolation.Run(Parts.Control, _now, _stepControl)") &&
                        runtime.Contains("_isolation.Run(Parts.Update, _now, _stepDrawCount)") &&
                        runtime.Contains("_stepNotices = StepNotices;") &&
                        runtime.Contains("_stepControl = StepControl;") &&
                        runtime.Contains("_stepOffsets = StepOffsets;") &&
                        runtime.Contains("_stepDrawCount = UpdateDrawCount;") &&
                        runtime.Contains("_stepReportKey = StepReportKey;") &&
                        runtime.Contains("_stepWindowCursor = ApplyWindowCursor;") &&
                        runtime.Contains("_stepProofKey = StepProofKey;") &&
                        runtime.Contains("_stepSongClock = StepSongClock;") &&
                        runtime.Contains("_stepMediaPoll = StepMediaPoll;") &&
                        runtime.Contains("_isolation.Report(Parts.Update, exception, _now)") &&
                        runtime.Contains("private void OnGUI()") &&
                        runtime.Contains("private void DrawGui()") &&
                        runtime.Contains("_isolation.Report(Parts.Panel, exception, _now)") &&
                        runtime.Contains("_isolation.Report(Parts.Library, exception, _now)") &&
                        runtime.Contains("ReloadIfChanged()") &&
                        runtime.Contains("recovered while the song plays") &&
                        !runtime.Contains("_guard.Trip(Parts.Update") &&
                        !runtime.Contains("_guard.Trip(Parts.Library") &&
                        mediaSource.Contains("_isolation.Run(Parts.Media, now") &&
                        mediaSource.Contains("_isolation.Run(Parts.Watcher, now") &&
                        safety.Contains("RepeatSeconds = 10.0") &&
                        nudgeStore.Contains("ReloadIfChanged()");
            check(wired, "the runtime, media source and offset store wire every frame and poll path to the recovery guard");
            check(runtime.Contains("_isolation.Run(Parts.Library, now, delegate") ||
                  runtime.Contains("_isolation.Run(Parts.Library, _now, delegate"),
                "lyric reload retries are a guarded call of their own");
            report.AppendLine();

            // ---- bad lyric file: handled, then fixed and loaded without a restart
            var root = Path.Combine(Path.GetTempPath(), "liftoff-fault-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var lyricsFolder = Path.Combine(root, "lyrics");
                Directory.CreateDirectory(lyricsFolder);
                var lyricPath = Path.Combine(lyricsFolder, "Artist - Song.lrc");
                File.WriteAllText(lyricPath, string.Empty);
                var lyricNotes = new List<string>();
                var library = new LyricLibrary(lyricsFolder, null, line => lyricNotes.Add(line))
                {
                    PlainLineSeconds = 3.0
                };
                library.Refresh();
                var match = library.FindSong("Artist", "Song");
                check(match.Found && Path.GetFileName(match.Path) == "Artist - Song.lrc",
                    "the lyric file with the song name is found before loading");
                check(library.Load(match.Path, 3.0) == null &&
                      !string.IsNullOrEmpty(library.LastProblem),
                    "a bad (empty) lyric file is skipped with a clear problem, with no throw");

                var lyricGuard = new FaultIsolation();
                var lyricWarnings = new List<string>();
                lyricGuard.OnWarning = line => lyricWarnings.Add(line);
                LyricTrack track = null;
                var badLoad = lyricGuard.Run(Parts.Library, 0.0, delegate
                {
                    library.Refresh();
                    var found = library.FindSong("Artist", "Song");
                    track = found.Found ? library.Load(found.Path, 3.0) : null;
                    if (track == null || track.Count == 0)
                    {
                        throw new InvalidOperationException("bad lyric file: Artist - Song.lrc");
                    }
                });
                check(!badLoad && track == null && lyricWarnings.Count == 1 &&
                      lyricWarnings[0].Contains(Parts.Library),
                    "a bad lyric file fault is caught and logged with the lyric subsystem name");

                File.WriteAllText(lyricPath,
                    "[00:01.00]Hello there\n[00:03.00]Second line\n[00:05.00]Third line\n");
                var fixedLoad = lyricGuard.Run(Parts.Library, 1.0, delegate
                {
                    library.Refresh();
                    var found = library.FindSong("Artist", "Song");
                    track = found.Found ? library.Load(found.Path, 3.0) : null;
                    if (track == null || track.Count == 0)
                    {
                        throw new InvalidOperationException("fixed lyric file did not load");
                    }
                });
                check(fixedLoad && track != null && track.Count == 3 &&
                      track.Lines[0].Text == "Hello there",
                    "the fixed lyric file loads on the next retry without a restart");
                report.AppendLine("Bad lyric file: skipped while bad, loaded " + (track != null ? track.Count : 0) +
                                  " line(s) after the file was fixed; warning=\"" +
                                  (lyricWarnings.Count > 0 ? lyricWarnings[0] : "none") + "\"");
                report.AppendLine();

                // ---- missing lyrics folder: no throw, then present and loaded
                var missingFolder = Path.Combine(root, "lyrics-not-there");
                var missingNotes = new List<string>();
                var missingLibrary = new LyricLibrary(missingFolder, null, line => missingNotes.Add(line))
                {
                    PlainLineSeconds = 3.0
                };
                var none = missingLibrary.Refresh();
                check(none.Count == 0 && missingLibrary.Load(Path.Combine(missingFolder, "Artist - Song.lrc"), 3.0) == null,
                    "a missing lyrics folder gives no files and no throw");
                Directory.CreateDirectory(missingFolder);
                File.WriteAllText(Path.Combine(missingFolder, "Artist - Song.lrc"),
                    "[00:02.00]Back again\n[00:04.00]Words show\n");
                var returned = missingLibrary.Refresh();
                var missingMatch = missingLibrary.FindSong("Artist", "Song");
                var recoveredLyrics = missingMatch.Found
                    ? missingLibrary.Load(missingMatch.Path, 3.0) : null;
                check(returned.Count == 1 && missingMatch.Found && recoveredLyrics != null &&
                      recoveredLyrics.Count == 2,
                    "the missing lyrics folder is picked up and its songs load when created");
                report.AppendLine("Missing lyrics folder: files while missing=0; after folder created files=" +
                                  returned.Count + " lines=" + (recoveredLyrics != null ? recoveredLyrics.Count : 0));
                report.AppendLine();

                // ---- empty offset file: defaults, then fixed values reload and apply
                var offsetsPath = Path.Combine(root, "LyricOffsets.txt");
                File.WriteAllText(offsetsPath, string.Empty);
                var offsetNotes = new List<string>();
                var offsets = new NudgeFile(offsetsPath, line => offsetNotes.Add(line));
                check(offsets.Count == 0 && Math.Abs(offsets.Get("Artist", "Song")) < 1e-9 &&
                      offsets.UsedDefault,
                    "an empty offset file gives 0.0 s defaults without a throw");

                var key = TitleClean.Key("Artist", "Song");
                File.WriteAllText(offsetsPath, key + "\t0.75\n");
                File.SetLastWriteTimeUtc(offsetsPath, DateTime.UtcNow.AddSeconds(5));
                var reloaded = offsets.ReloadIfChanged();
                check(reloaded && Math.Abs(offsets.Get("Artist", "Song") - 0.75) < 0.005,
                    "the fixed offset file reloads while the game runs");
                check(!offsets.ReloadIfChanged(),
                    "an unchanged offset file is not reloaded again");
                File.WriteAllText(offsetsPath, key + "\t-0.25\n");
                File.SetLastWriteTimeUtc(offsetsPath, DateTime.UtcNow.AddSeconds(10));
                check(offsets.ReloadIfChanged() &&
                      Math.Abs(offsets.Get("Artist", "Song") + 0.25) < 0.005,
                    "a later offset file change is picked up too");

                var offsetGuard = new FaultIsolation();
                var offsetWarnings = new List<string>();
                offsetGuard.OnWarning = line => offsetWarnings.Add(line);
                var offsetFault = true;
                var saved = false;
                var offsetBad = offsetGuard.Run(Parts.Offsets, 0.0, delegate
                {
                    if (offsetFault)
                    {
                        throw new IOException("offset file locked");
                    }

                    offsets.Set("Artist", "Song", 0.50);
                    saved = true;
                });
                check(!offsetBad && offsetWarnings.Count == 1 &&
                      offsetWarnings[0].Contains(Parts.Offsets) && !saved,
                    "an offset write fault is caught and logged with the offset subsystem name");
                offsetFault = false;
                var offsetGood = offsetGuard.Run(Parts.Offsets, 1.0, delegate
                {
                    offsets.Set("Artist", "Song", 0.50);
                    saved = true;
                });
                check(offsetGood && saved && Math.Abs(offsets.Get("Artist", "Song") - 0.50) < 0.005,
                    "the offset write recovers on its next poll without a restart");
                report.AppendLine("Empty offset file: defaults=0.0 s; fixed reload=" +
                                  (!reloaded ? "FAIL" : "0.75 s") + "; write fault recovered=" + saved);
                report.AppendLine();

                // ---- watcher file: a fault stops here and the next poll reads the fixed file
                var watchPath = Path.Combine(root, "nowplaying.txt");
                var watchGuard = new FaultIsolation();
                var watchWarnings = new List<string>();
                watchGuard.OnWarning = line => watchWarnings.Add(line);
                var watchFail = true;
                var polls = 0;
                var title = string.Empty;
                var watchBad = watchGuard.Run(Parts.Watcher, 20.0, delegate
                {
                    polls++;
                    if (watchFail)
                    {
                        throw new IOException("watcher file locked");
                    }

                    var read = FileResilience.ReadText(watchPath);
                    if (read.State != SafeFileState.Ok)
                    {
                        throw new InvalidOperationException("watcher file is missing");
                    }

                    title = NowPlayingFile.Parse(read.Text).Title;
                });
                File.WriteAllText(watchPath, "title=Pumped Up Kicks\nartist=Foster The People\nposition=12.5\n");
                watchFail = false;
                var watchGood = watchGuard.Run(Parts.Watcher, 20.5, delegate
                {
                    polls++;
                    if (watchFail)
                    {
                        throw new IOException("watcher file locked");
                    }

                    var read = FileResilience.ReadText(watchPath);
                    if (read.State != SafeFileState.Ok)
                    {
                        throw new InvalidOperationException("watcher file is missing");
                    }

                    title = NowPlayingFile.Parse(read.Text).Title;
                });
                check(!watchBad && watchWarnings.Count == 1 &&
                      watchWarnings[0].Contains(Parts.Watcher) &&
                      watchGood && polls == 2 && title == "Pumped Up Kicks",
                    "the media file watcher recovers on the next poll after its fixed file is written");
                report.AppendLine("Watcher file recovery: polls=" + polls + " title=\"" + title +
                                  "\" warning=\"" + (watchWarnings.Count > 0 ? watchWarnings[0] : "none") + "\"");
                report.AppendLine();
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                    // A leftover temp file never fails the check.
                }
            }

            report.AppendLine(total + " checks, " + failed + " failed.");
            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "fault-isolation.txt"), report.ToString());

            check(File.Exists(Path.Combine("testout", "fault-isolation.txt")),
                "testout/fault-isolation.txt is written with the fault-injection proof");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
