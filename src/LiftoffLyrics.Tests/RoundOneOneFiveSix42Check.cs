using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.79 fresh-install handover check. Unpacks the real release zip into an empty
    /// folder, runs the real startup pieces that need no Unity (folders, log, report,
    /// control bridge, library and conductor), proves the empty state creates each item
    /// once, then adds one song and one lyric file and proves the words play.
    /// </summary>
    internal static class RoundOneOneFiveSix42Check
    {
        private const int Fps = 60;
        private const int IdleFrames = 20 * Fps;
        private const double StartUnix = 1000000.0;

        private sealed class FreshRun
        {
            public bool BeforeConfigAbsent;
            public bool BeforeMusicAbsent;
            public bool BeforeLyricsAbsent;
            public bool BeforeLogsAbsent;
            public bool BeforeControlAbsent;
            public bool BeforeReportAbsent;
            public bool ConfigGuardMissing;
            public bool CacheMatchesLyrics;
            public bool LogFlushed;
            public bool LogStopped;
            public int LogQueued;
            public int LogFileLines;
            public string LogText = string.Empty;
            public int LibraryFiles;
            public string ScanProblem = string.Empty;
            public int PlaylistSongs;
            public int ScannedPlaylists;
            public int Frames;
            public int Notes;
            public bool MusicCreated;
            public bool LyricsCreated;
            public bool ReportExists;
            public bool ReportFlushed;
            public bool ReportStopped;
            public int ReportWrites;
            public int ReportRefreshDue;
            public string ReportText = string.Empty;
            public bool ControlReady;
            public bool StatusFileExists;
            public bool StatusParsed;
            public string StatusProblem = string.Empty;
            public string StatusText = string.Empty;
            public string FirstRunState = string.Empty;
            public int StatusBuilds;
            public int StatusCommands;
            public int StatusNotes;
            public string Problem = string.Empty;
        }

        public static void Run()
        {
            Program.Section("1.161.79 fresh install and handover check");
            var zipPath = Path.Combine("dist", "LiftoffLyrics-1.161.79.zip");
            var root = Path.Combine("testout", "fresh-1.161.79");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.161.79 fresh-install check");
            report.AppendLine("Headless note: Unity cannot start in this runner. This unpacks the real release zip " +
                              "into an empty folder and runs the real folder, log, report, control, library and " +
                              "conductor code that startup uses. The config write is source-checked because " +
                              "BepInEx ConfigFile is not part of this runner.");
            report.AppendLine();

            // 1.161.79: the unpack checks make the real release zip from the Release build
            // output first, the same way a real install does. Missing build output is built
            // here before zipping.
            var zipExists = EnsureReleaseZip(zipPath);
            report.AppendLine("Release zip made by the check from the Release build output: " +
                              (zipExists ? "PASS (" + zipPath + ")" : "FAIL"));
            var exact = new FreshRun();
            var empty = new FreshRun();
            var exactPlugin = string.Empty;
            var emptyPlugin = string.Empty;
            var exactUnpackOk = false;
            var emptyUnpackOk = false;
            var spaceUnpackOk = false;
            var spaceFound = false;
            var space = new FreshRun();
            var spacePlugin = string.Empty;

            var required = new[]
            {
                "LiftoffLyrics.dll", "LiftoffLyricsControl.exe", "ArchivoBlack-Regular.ttf",
                "NeonGlyphs.txt", "MediaWatcher.ps1", "SourceCheck.exe"
            };
            if (zipExists)
            {
                var exactRoot = Path.Combine(root, "exact");
                ZipFile.ExtractToDirectory(zipPath, exactRoot);
                exactPlugin = Path.Combine(exactRoot, "BepInEx", "plugins", "LiftoffLyrics");
                var sixThere = true;
                for (var i = 0; i < required.Length; i++)
                {
                    if (!File.Exists(Path.Combine(exactPlugin, required[i])))
                    {
                        sixThere = false;
                    }
                }

                exactUnpackOk = sixThere &&
                                File.Exists(Path.Combine(exactPlugin, "lyrics", "example.lrc")) &&
                                !Directory.Exists(Path.Combine(exactRoot, "BepInEx", "config")) &&
                                !Directory.Exists(Path.Combine(exactPlugin, "Music")) &&
                                !Directory.Exists(Path.Combine(exactPlugin, "logs")) &&
                                !Directory.Exists(Path.Combine(exactPlugin, "control")) &&
                                !File.Exists(Path.Combine(exactPlugin, "report.txt"));
                exact = RunStartup(exactRoot, exactPlugin, false);
            }

            // 1.161.79: the empty-start and idle checks do not need the release zip. When
            // the zip is missing they run on an empty fresh plugin folder of their own.
            var emptyRoot = Path.Combine(root, "empty");
            emptyPlugin = Path.Combine(emptyRoot, "BepInEx", "plugins", "LiftoffLyrics");
            if (zipExists)
            {
                ZipFile.ExtractToDirectory(zipPath, emptyRoot);
                var sample = Path.Combine(emptyPlugin, "lyrics", "example.lrc");
                if (File.Exists(sample))
                {
                    File.Delete(sample);
                }

                if (Directory.Exists(Path.Combine(emptyPlugin, "lyrics")))
                {
                    Directory.Delete(Path.Combine(emptyPlugin, "lyrics"), true);
                }
            }
            else
            {
                Directory.CreateDirectory(emptyPlugin);
            }

            emptyUnpackOk = !Directory.Exists(Path.Combine(emptyPlugin, "lyrics")) &&
                            !Directory.Exists(Path.Combine(emptyPlugin, "Music")) &&
                            !Directory.Exists(Path.Combine(emptyRoot, "BepInEx", "config")) &&
                            !Directory.Exists(Path.Combine(emptyPlugin, "logs")) &&
                            !Directory.Exists(Path.Combine(emptyPlugin, "control")) &&
                            !File.Exists(Path.Combine(emptyPlugin, "report.txt"));
            empty = RunStartup(emptyRoot, emptyPlugin, true);

            if (zipExists)
            {
                // 1.161.79 fresh-install check: a game folder and plugin folder with spaces,
                // and no Music, lyrics or config before the first run. The user folders and
                // config guard must work in a path with spaces, and the plugin folder must
                // still be found from beside the app and from the plugins folder.
                var spaceRoot = Path.Combine(root, "game folder with spaces", "Liftoff Lyrics 1.161.79");
                ZipFile.ExtractToDirectory(zipPath, spaceRoot);
                spacePlugin = Path.Combine(spaceRoot, "BepInEx", "plugins", "LiftoffLyrics");
                var spaceSample = Path.Combine(spacePlugin, "lyrics", "example.lrc");
                if (File.Exists(spaceSample))
                {
                    File.Delete(spaceSample);
                }

                if (Directory.Exists(Path.Combine(spacePlugin, "lyrics")))
                {
                    Directory.Delete(Path.Combine(spacePlugin, "lyrics"), true);
                }

                var spaceSixThere = true;
                for (var i = 0; i < required.Length; i++)
                {
                    if (!File.Exists(Path.Combine(spacePlugin, required[i])))
                    {
                        spaceSixThere = false;
                    }
                }

                var foundBeside = ControlAppPaths.FindPluginFolder(spacePlugin, null);
                var foundFromPlugins = ControlAppPaths.FindPluginFolder(Path.Combine(spaceRoot, "BepInEx", "plugins"), null);
                spaceFound = foundBeside != null && foundBeside.Found &&
                             FolderRules.Same(foundBeside.PluginFolder, spacePlugin) &&
                             foundFromPlugins != null && foundFromPlugins.Found &&
                             FolderRules.Same(foundFromPlugins.PluginFolder, spacePlugin);
                spaceUnpackOk = spacePlugin.IndexOf(' ') >= 0 && spaceSixThere &&
                                !Directory.Exists(Path.Combine(spacePlugin, "lyrics")) &&
                                !Directory.Exists(Path.Combine(spacePlugin, "Music")) &&
                                !Directory.Exists(Path.Combine(spaceRoot, "BepInEx", "config")) &&
                                !Directory.Exists(Path.Combine(spacePlugin, "logs")) &&
                                !Directory.Exists(Path.Combine(spacePlugin, "control")) &&
                                !File.Exists(Path.Combine(spacePlugin, "report.txt"));
                space = RunStartup(spaceRoot, spacePlugin, true);
            }

            // 1.161.79: the add-one-song check does not need the release zip. It runs on its
            // own fresh plugin folder so it tests the real scan, library and conductor
            // without a zip build.
            var addPlugin = Path.Combine(root, "add-one", "BepInEx", "plugins", "LiftoffLyrics");
            if (!zipExists)
            {
                Directory.CreateDirectory(addPlugin);
                RunStartup(Path.Combine(root, "add-one"), addPlugin, true);
            }

            // Add one song and one lyric file the way a user does, then play through the
            // real local playlist, library, local playback snapshot and conductor.
            var playOk = false;
            var playDetail = "not run";
            if (zipExists ? emptyUnpackOk : Directory.Exists(Path.Combine(addPlugin, "Music")))
            {
                var music = Path.Combine(zipExists ? emptyPlugin : addPlugin, "Music");
                var lyrics = Path.Combine(zipExists ? emptyPlugin : addPlugin, "lyrics");
                var songPath = Path.Combine(music, "Test Artist - Test Song.ogg");
                var lyricPath = Path.Combine(lyrics, "Test Artist - Test Song.lrc");
                File.WriteAllText(songPath, "test audio stub; playlist scan reads the name and extension");
                File.WriteAllText(lyricPath,
                    "[00:01.00]first line words here\n[00:05.00]second line words here\n");

                string scanProblem;
                List<string> scanNotes;
                var playlists = LocalPlaylists.ScanFolder(music, out scanProblem, out scanNotes);
                var songCount = 0;
                for (var i = 0; i < playlists.Count; i++)
                {
                    songCount += playlists[i].Files.Count;
                }

                var library = new LyricLibrary(lyrics, music);
                library.Refresh();
                var match = library.FindSong("Test Artist", "Test Song");
                var track = match.Found && !string.IsNullOrEmpty(match.Path)
                    ? library.Load(match.Path, 3.4)
                    : null;
                var snapshot = LocalPlayback.Snapshot(LocalPlaylists.NameOf(songPath), 1.2, 20.0,
                    true, 1.0, StartUnix);
                var conductor = new LyricConductor
                {
                    LookaheadLines = 2,
                    LeadSeconds = 0.35,
                    CueRules = PieceRules.Cues(),
                    FindLyrics = delegate(string artist, string title)
                    {
                        var found = library.FindSong(artist, title);
                        if (!found.Found || string.IsNullOrEmpty(found.Path))
                        {
                            return null;
                        }

                        var loaded = library.Load(found.Path, 3.4);
                        return loaded != null && loaded.Count > 0 ? loaded : null;
                    }
                };
                conductor.Poll(snapshot, StartUnix, 0.0, 0.016);
                var firstLine = conductor.LineIndex;
                var firstTrack = conductor.Track != null && conductor.Track.Count == 2;
                var second = LocalPlayback.Snapshot(LocalPlaylists.NameOf(songPath), 6.0, 20.0,
                    true, 1.0, StartUnix + 5.0);
                conductor.Poll(second, StartUnix + 5.0, 5.0, 0.016);
                var secondLine = conductor.LineIndex;
                var state = FirstRunState.Build("LED", playlists.Count > 0 ? songCount : 0,
                    library.Files.Count, conductor.Track != null, track != null);
                playOk = scanProblem.Length == 0 && scanNotes.Count == 0 &&
                         playlists.Count == 1 && songCount == 1 && library.Files.Count == 1 &&
                         match.Found && track != null && track.Count == 2 &&
                         snapshot.Artist == "Test Artist" && snapshot.Title == "Test Song" &&
                         snapshot.Playing && firstTrack && firstLine == 0 && secondLine == 1 &&
                         state == "Loaded: LED style; songs: 1; lyric files: 1; next: none; words are loaded.";
                playDetail = "playlists=" + playlists.Count + ", songs=" + songCount +
                             ", lyric files=" + library.Files.Count + ", lines=" + (track != null ? track.Count : 0) +
                             ", line index " + firstLine + " -> " + secondLine +
                             ", snapshot='" + snapshot.Artist + " - " + snapshot.Title + "'" +
                             ", first run='" + state + "'";
            }

            report.AppendLine("Fresh zip unpack: " + (exactUnpackOk
                ? "PASS (six plugin files, one shipped sample lyric, no Music, config, logs, control or report)"
                : "FAIL"));
            report.AppendLine("Exact fresh start: " + Summary(exact));
            report.AppendLine("Empty fresh start (sample lyric removed): " + Summary(empty));
            report.AppendLine("Fresh start in a path with spaces (sample lyric removed): " + Summary(space));
            report.AppendLine("Added one song and one lyric: " + (playOk ? "PASS " : "FAIL ") + playDetail);

            // Source proof for the parts that the headless runner cannot create: BepInEx config
            // creation, the one-time log policy, the 1 Hz report and the one-time folder guards.
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var settingsStore = Norm(Read("src", "LiftoffLyrics", "SettingsStore.cs"));
            var modLog = Norm(Read("src", "LiftoffLyrics", "ModLog.cs"));
            var localPlaylists = Norm(Read("src", "LiftoffLyrics.Core", "LocalPlaylists.cs"));
            var bridge = Norm(Read("src", "LiftoffLyrics", "ControlBridge.cs"));
            var reportWriter = Norm(Read("src", "LiftoffLyrics", "ReportWriter.cs"));
            var sourceOk = plugin.Contains("ModLog.SetLogFile(PluginFolder);") &&
                           plugin.Contains("SettingsStore.Save(settings, out saveError)") &&
                           plugin.Contains("_runtime.Initialise(this, settings, Logger);") &&
                           plugin.Contains("Logger.Info(PluginName + \" \" + PluginVersion + \" loaded. Song folder: \"") &&
                           settingsStore.Contains("FileResilience.WriteAtomicShared(path, text, out error)") &&
                           settingsStore.Contains("SettingsFileGuard.LastGoodPathFor(path)") &&
                           modLog.Contains("LogPolicy.InfoAllowed(prefixed, Diagnostic)") &&
                           modLog.Contains("sink.QueueWrite(") &&
                           localPlaylists.Contains("Directory.CreateDirectory(folder);") &&
                           runtime.Contains("Directory.CreateDirectory(_settings.LyricsFolderPath);") &&
                           runtime.Contains("FirstRunState.StartupLog(_settings.SongFolderPath,") &&
                           runtime.Contains("_hintText = FirstRunState.StartupHint;") &&
                           runtime.Contains("_hintUntil = Time.time + 10.0;") &&
                           runtime.Contains("if (!_firstRunReportDone)") &&
                           runtime.Contains("if (_report.RefreshDue(_now))") &&
                           runtime.Contains("if (_now < _nextMusicPoll)") &&
                           runtime.Contains("_controlBridge.Tick(UnixTime.Now(), _buildControlStatus, _applyControlCommand, _controlNote);") &&
                           runtime.Contains("_controlBridge.Dispose();") &&
                           runtime.Contains("BackgroundFileWriter.Shutdown(1500)") &&
                           bridge.Contains("if (_foldersReady)") &&
                           bridge.Contains("_foldersReady = true;") &&
                           reportWriter.Contains("_clock.Due(now, text)") &&
                           reportWriter.Contains("BackgroundFileWriter.Queue(");
            report.AppendLine("Source proof startup/config once: " + (sourceOk ? "PASS" : "FAIL"));

            // The handover sheet is short, plain, has ten steps and no em dash.
            var docPath = Path.Combine("docs", "TUESDAY-CHECK.md");
            var doc = File.Exists(docPath) ? Norm(File.ReadAllText(docPath)) : string.Empty;
            var docLines = doc.Split('\n');
            var maxLine = 0;
            var numbered = 0;
            for (var i = 0; i < docLines.Length; i++)
            {
                var line = docLines[i].TrimEnd();
                if (line.Length > maxLine)
                {
                    maxLine = line.Length;
                }

                if (Regex.IsMatch(line, "^\\d+\\. "))
                {
                    numbered++;
                }
            }

            var docOk = doc.Length > 0 && doc.IndexOf('\u2014') < 0 && maxLine <= 120 && numbered == 10 &&
                        doc.Contains("LiftoffLyrics-1.161.79.zip") &&
                        doc.Contains("BepInEx\\plugins\\LiftoffLyrics") &&
                        doc.Contains("Start Liftoff") &&
                        doc.Contains("F6") && doc.Contains("Numpad /") &&
                        doc.Contains("LiftoffLyricsControl.exe") &&
                        doc.Contains("AI emphasis") && doc.Contains("off") &&
                        doc.Contains("AI emphasis (uses Groq) (default off)") &&
                        doc.Contains("Make AI marks") &&
                        doc.Contains("`Rooftop` on a real floor") &&
                        doc.Contains("Rooftop skipped: no valid floor spot near the player") &&
                        doc.Contains("Painted at distance") && doc.Contains("30 to 50 m") &&
                        doc.Contains("Numpad 8") && doc.Contains("F3") &&
                        doc.Contains("stutter") &&
                        doc.Contains("Collect.bat") && doc.Contains("send-me.zip") &&
                        doc.Contains("LogOutput.log");
            report.AppendLine("Tuesday check doc: " + (docOk
                ? "PASS (10 steps, max line " + maxLine + ", no em dash)"
                : "FAIL (numbered=" + numbered + ", max line=" + maxLine + ")"));

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "fresh-install-1.161.79.txt"), report.ToString());

            Program.Check(zipExists && exactUnpackOk,
                "1.161.79: the release zip unpacks into an empty game folder with the six plugin files and the shipped sample lyric, and no Music, config, logs, control or report before start" +
                (zipExists ? string.Empty : " (zip not built)"));
            Program.Check(zipExists && exactUnpackOk &&
                          exact.BeforeConfigAbsent && exact.BeforeMusicAbsent && exact.BeforeLogsAbsent &&
                          exact.BeforeControlAbsent && exact.BeforeReportAbsent &&
                          exact.ConfigGuardMissing && exact.CacheMatchesLyrics &&
                          exact.LogQueued == 1 && exact.LogFileLines == 1 && exact.LogFlushed && exact.LogStopped &&
                          exact.LogText.Contains("Liftoff Lyrics 1.161.79 loaded") &&
                          exact.LibraryFiles == 1 && exact.MusicCreated && exact.PlaylistSongs == 0 &&
                          exact.ReportExists && exact.ReportWrites <= 11 && exact.ReportRefreshDue <= 22 &&
                          exact.ControlReady && exact.StatusFileExists && exact.StatusParsed &&
                          exact.StatusCommands == 0 && exact.StatusNotes == 0 && exact.Problem.Length == 0 &&
                          exact.FirstRunState == "Loaded: LED style; songs: 0; lyric files: 1; next: put songs in Music.",
                "1.161.79: an exact zip unpack starts cleanly, creates Music, logs, control and report once, writes one log line and reports one sample lyric file with no failure");
            Program.Check(emptyUnpackOk &&
                          empty.BeforeConfigAbsent && empty.BeforeMusicAbsent && empty.BeforeLyricsAbsent &&
                          empty.BeforeLogsAbsent && empty.BeforeControlAbsent && empty.BeforeReportAbsent &&
                          empty.ConfigGuardMissing && empty.CacheMatchesLyrics &&
                          empty.LogQueued == 1 && empty.LogFileLines == 1 && empty.LogFlushed && empty.LogStopped &&
                          empty.LogText.Contains("Liftoff Lyrics 1.161.79 loaded") &&
                          empty.LibraryFiles == 0 && empty.MusicCreated && empty.LyricsCreated &&
                          empty.PlaylistSongs == 0 && empty.ReportExists && empty.ControlReady &&
                          empty.StatusFileExists && empty.StatusParsed &&
                          empty.Problem.Length == 0 &&
                          empty.FirstRunState == "Loaded: LED style; songs: 0; lyric files: 0; next: put songs in Music and .lrc files in lyrics.",
                "1.161.79: an empty start with no Music, no lyrics and no config starts cleanly, creates what it needs, logs one start line, and shows the first-run next step");
            Program.Check(emptyUnpackOk && empty.Frames == IdleFrames &&
                          empty.ReportWrites == 10 && empty.ReportRefreshDue == 20 &&
                          empty.StatusBuilds == 40 &&
                          empty.StatusCommands == 0 && empty.StatusNotes == 0 &&
                          empty.LogFileLines == 1 && empty.LogQueued == 1 &&
                          empty.ScannedPlaylists == 0 && empty.LibraryFiles == 0 &&
                          empty.ReportWrites < IdleFrames / 2,
                "1.161.79: 20 s of empty idle frames does no per-frame repeat work (1200 frames -> 10 report writes, 20 report refreshes, " +
                empty.StatusBuilds + " control status builds, 1 log line, 1 music scan, 1 library refresh, 0 commands)");
            Program.Check(playOk,
                "1.161.79: adding one song and one matching lyric file is picked up by the real scan and library and plays through line 1 then line 2 (" +
                playDetail + ")");
            var spaceMusic = FolderRules.Resolve(spacePlugin, "Music", FolderRules.DefaultSongFolder);
            var spaceLyrics = FolderRules.Resolve(spacePlugin, "lyrics", FolderRules.DefaultLyricsFolder);
            var spaceFoldersOk = FolderRules.Same(spaceMusic, Path.Combine(spacePlugin, "Music")) &&
                                 FolderRules.Same(spaceLyrics, Path.Combine(spacePlugin, "lyrics")) &&
                                 FolderRules.Same(FolderRules.ResolveCache(spacePlugin, "lyrics", spaceLyrics), spaceLyrics);
            var mediaSource = Norm(Read("src", "LiftoffLyrics", "MediaSource.cs"));
            var localMusic = Norm(Read("src", "LiftoffLyrics", "LocalMusic.cs"));
            var watcherQuoted = mediaSource.Contains("-File \\\"") &&
                                mediaSource.Contains("script + \"\\\" -OutFile \\\"") &&
                                mediaSource.Contains("DataFile + \"\\\"\"");
            var spaceSafe = spaceUnpackOk && spaceFound && spaceFoldersOk &&
                            space.BeforeConfigAbsent && space.BeforeMusicAbsent && space.BeforeLyricsAbsent &&
                            space.BeforeLogsAbsent && space.BeforeControlAbsent && space.BeforeReportAbsent &&
                            space.ConfigGuardMissing && space.CacheMatchesLyrics &&
                            space.LogQueued == 1 && space.LogFileLines == 1 && space.LogFlushed && space.LogStopped &&
                            space.LogText.Contains("Liftoff Lyrics 1.161.79 loaded") &&
                            space.LogText.Contains("Song folder: Music") && !space.LogText.Contains(spacePlugin) &&
                            space.MusicCreated && space.LyricsCreated && space.LibraryFiles == 0 && space.PlaylistSongs == 0 &&
                            space.ReportExists && space.ControlReady && space.StatusFileExists && space.StatusParsed &&
                            space.StatusCommands == 0 && space.StatusNotes == 0 && space.Problem.Length == 0 &&
                            space.FirstRunState == "Loaded: LED style; songs: 0; lyric files: 0; next: put songs in Music and .lrc files in lyrics." &&
                            watcherQuoted && localMusic.Contains("new Uri(path).AbsoluteUri");
            Program.Check(zipExists && spaceSafe,
                "1.161.79: the release zip in a folder path with spaces finds the plugin folder and its files, makes empty Music and lyrics folders on first run, writes the log, report and control files there, and quotes the watcher path for spaces" +
                (zipExists ? (spaceSafe ? string.Empty : " (problem: " + space.Problem + ", unpack " + spaceUnpackOk +
                    ", found " + spaceFound + ", folders " + spaceFoldersOk + ", watcher quoted " + watcherQuoted + ")") : " (zip not built)"));
            Program.Check(sourceOk,
                "1.161.79: source proof shows startup saves the config once, allows only the start log line in normal play, creates the folders under one-time guards and schedules report/control work on timers, not every frame");
            Program.Check(docOk,
                "1.161.79: docs/TUESDAY-CHECK.md is short and plain for Thomas, with the zip, the exact folder, how to start, ten check steps covering every requested item, what to send back, short lines and no em dash");
        }

        private static bool EnsureReleaseZip(string zipPath)
        {
            var pluginDll = Path.Combine("src", "LiftoffLyrics", "bin", "Release", "netstandard2.1", "LiftoffLyrics.dll");
            var controlExe = Path.Combine("app", "LiftoffLyricsControl", "bin", "Release", "net472", "LiftoffLyricsControl.exe");
            var sourceCheckExe = Path.Combine("tools", "SourceCheck", "bin", "Release", "net472", "SourceCheck.exe");
            var built = true;
            if (!File.Exists(pluginDll))
            {
                built = Build("src", "LiftoffLyrics", "LiftoffLyrics.csproj", "-p:UseOfflineRefs=true") && built;
            }

            if (!File.Exists(controlExe))
            {
                built = Build("app", "LiftoffLyricsControl", "LiftoffLyricsControl.csproj") && built;
            }

            if (!File.Exists(sourceCheckExe))
            {
                built = Build("tools", "SourceCheck", "SourceCheck.csproj") && built;
            }

            if (!built || !File.Exists(pluginDll) || !File.Exists(controlExe) || !File.Exists(sourceCheckExe) ||
                !File.Exists("RELEASE-FILES.txt"))
            {
                return false;
            }

            var plugin = "BepInEx/plugins/LiftoffLyrics";
            var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { plugin + "/LiftoffLyrics.dll", pluginDll },
                { plugin + "/LiftoffLyricsControl.exe", controlExe },
                { plugin + "/MediaWatcher.ps1", Path.Combine("src", "LiftoffLyrics", "MediaWatcher.ps1") },
                { plugin + "/ArchivoBlack-Regular.ttf", Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf") },
                { plugin + "/NeonGlyphs.txt", Path.Combine("src", "LiftoffLyrics", "NeonGlyphs.txt") },
                { plugin + "/SourceCheck.exe", sourceCheckExe },
                { plugin + "/lyrics/example.lrc", Path.Combine("samples", "example.lrc") },
                { "SourceCheck.exe", sourceCheckExe }
            };

            var staging = Path.Combine("testout", "round65-zip-staging");
            try
            {
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, true);
                }

                Directory.CreateDirectory(staging);
                var manifest = File.ReadAllLines("RELEASE-FILES.txt");
                for (var i = 0; i < manifest.Length; i++)
                {
                    var key = manifest[i].Trim().Replace('\\', '/');
                    if (key.Length == 0)
                    {
                        continue;
                    }

                    string source;
                    if (!sources.TryGetValue(key, out source))
                    {
                        source = key.Replace('/', Path.DirectorySeparatorChar);
                    }

                    if (!File.Exists(source))
                    {
                        return false;
                    }

                    var dest = Path.Combine(staging, key.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    File.Copy(source, dest, true);
                }

                var dist = Path.GetDirectoryName(zipPath);
                if (!string.IsNullOrEmpty(dist))
                {
                    Directory.CreateDirectory(dist);
                }

                if (File.Exists(zipPath))
                {
                    File.Delete(zipPath);
                }

                ZipFile.CreateFromDirectory(staging, zipPath);
                return File.Exists(zipPath);
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, true);
                }
            }
        }

        private static bool Build(string folder, string projectName, string projectFile, params string[] extra)
        {
            try
            {
                var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
                if (string.IsNullOrEmpty(dotnet))
                {
                    dotnet = "dotnet";
                }

                var arguments = "build \"" + Path.Combine(folder, projectFile) + "\" -c Release -v q --nologo";
                for (var i = 0; i < extra.Length; i++)
                {
                    arguments += " " + extra[i];
                }

                var info = new ProcessStartInfo(dotnet, arguments)
                {
                    WorkingDirectory = Directory.GetCurrentDirectory(),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var process = Process.Start(info))
                {
                    if (process == null)
                    {
                        return false;
                    }

                    process.StandardOutput.ReadToEnd();
                    process.StandardError.ReadToEnd();
                    return process.WaitForExit(240000) && process.ExitCode == 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static FreshRun RunStartup(string gameRoot, string pluginFolder, bool removeSample)
        {
            var result = new FreshRun();
            try
            {
                var music = FolderRules.Resolve(pluginFolder, "Music", FolderRules.DefaultSongFolder);
                var lyrics = FolderRules.Resolve(pluginFolder, "lyrics", FolderRules.DefaultLyricsFolder);
                var cache = FolderRules.ResolveCache(pluginFolder, "lyrics", lyrics);
                var configPath = Path.Combine(gameRoot, "BepInEx", "config", "com.freebuff.liftofflyrics.cfg");
                var logPath = Path.Combine(pluginFolder, "logs", "LiftoffLyrics.log");
                var reportPath = Path.Combine(pluginFolder, "report.txt");
                var controlFolder = Path.Combine(pluginFolder, "control");

                result.BeforeConfigAbsent = !File.Exists(configPath);
                result.BeforeMusicAbsent = !Directory.Exists(music);
                result.BeforeLyricsAbsent = !Directory.Exists(lyrics);
                result.BeforeLogsAbsent = !Directory.Exists(Path.Combine(pluginFolder, "logs"));
                result.BeforeControlAbsent = !Directory.Exists(controlFolder);
                result.BeforeReportAbsent = !File.Exists(reportPath);
                result.ConfigGuardMissing = SettingsFileGuard.Prepare(configPath, null).State == SettingsFileState.Missing;
                result.CacheMatchesLyrics = FolderRules.Same(cache, lyrics);

                // Real log writer with the same normal-play policy as ModLog: only the one
                // start line passes for Info; the first-run and startup detail lines stay out.
                var log = new RotatingLogFile(logPath, RotatingLogFile.DefaultMaxBytes);
                var startLine = "Liftoff Lyrics 1.161.79 loaded. Song folder: " + music +
                                "; lyrics folder: " + lyrics;
                var startupLines = new[]
                {
                    startLine,
                    FirstRunState.StartupLog(music, lyrics),
                    "Text: no text library. Lyric files: 0 in " + lyrics,
                    "Style: LED. F6 steps the word style; Shift with it steps the colour."
                };
                for (var i = 0; i < startupLines.Length; i++)
                {
                    if (LogPolicy.InfoAllowed(startupLines[i], false))
                    {
                        log.QueueWrite(startupLines[i]);
                        result.LogQueued++;
                    }
                }

                result.LogFlushed = log.Flush(1500);
                result.LogStopped = log.Shutdown(1500);
                if (File.Exists(logPath))
                {
                    result.LogText = File.ReadAllText(logPath);
                    result.LogFileLines = File.ReadAllLines(logPath).Length;
                }

                // InitLibrary creates the lyrics folder and refreshes once.
                Directory.CreateDirectory(lyrics);
                result.LyricsCreated = Directory.Exists(lyrics);
                var library = new LyricLibrary(lyrics, music);
                library.Refresh();
                result.LibraryFiles = library.Files.Count;

                // LocalPlaylists.ScanFolder creates the Music folder once during LocalMusic.Start.
                List<string> notes;
                var playlists = LocalPlaylists.ScanFolder(music, out result.ScanProblem, out notes);
                result.Notes = notes.Count;
                result.MusicCreated = Directory.Exists(music);
                result.PlaylistSongs = 0;
                result.ScannedPlaylists = playlists.Count;
                for (var i = 0; i < playlists.Count; i++)
                {
                    result.PlaylistSongs += playlists[i].Files.Count;
                }

                var firstState = FirstRunState.Build("LED", result.PlaylistSongs, result.LibraryFiles,
                    false, false);
                result.FirstRunState = firstState;

                // Real ReportWriter: first frame, once a second for ten seconds, then only on change.
                var writerLog = new List<string>();
                var reportWriter = new ReportWriter(pluginFolder,
                    "Liftoff Lyrics 1.161.79 - first run report (written in place, once a second for the first ten seconds)",
                    "Rollback: delete this folder and unzip the last LiftoffLyrics zip in its place.",
                    line => writerLog.Add(line));

                // Real ControlBridge: folder creation once, status every 0.5 s, no commands.
                var bridge = new ControlBridge(pluginFolder);
                var bridgeNotes = new List<string>();
                var dt = 1.0 / Fps;
                for (var frame = 0; frame < IdleFrames; frame++)
                {
                    var now = frame * dt;
                    if (reportWriter.RefreshDue(now))
                    {
                        result.ReportRefreshDue++;
                    }

                    reportWriter.Tick(now);
                    bridge.Tick(StartUnix + now, delegate
                    {
                        result.StatusBuilds++;
                        return new ControlStatus
                        {
                            Version = ControlProtocol.AppVersion,
                            UpdatedUnix = StartUnix + now,
                            Style = "LED",
                            FirstRunState = firstState
                        };
                    }, delegate(ControlCommand command)
                    {
                        result.StatusCommands++;
                        return true;
                    }, bridgeNotes.Add);
                }

                result.Frames = IdleFrames;
                result.ReportWrites = reportWriter.Writes;
                result.ReportFlushed = BackgroundFileWriter.Flush(1500);
                Thread.Sleep(50);
                bridge.Dispose();
                result.ReportStopped = BackgroundFileWriter.Shutdown(1500);
                result.ControlReady = Directory.Exists(controlFolder) &&
                                      Directory.Exists(Path.Combine(controlFolder, "commands"));
                var statusPath = Path.Combine(controlFolder, "status.txt");
                result.StatusFileExists = File.Exists(statusPath);
                if (result.StatusFileExists)
                {
                    result.StatusText = File.ReadAllText(statusPath);
                    ControlStatus parsed;
                    string parseProblem;
                    result.StatusParsed = ControlProtocol.TryParseStatus(result.StatusText, out parsed, out parseProblem) &&
                                          parsed != null && parsed.FirstRunState == firstState;
                    result.StatusProblem = parseProblem ?? string.Empty;
                }

                result.ReportExists = File.Exists(reportPath);
                if (result.ReportExists)
                {
                    result.ReportText = File.ReadAllText(reportPath);
                }

                result.StatusNotes = bridgeNotes.Count + writerLog.Count;
            }
            catch (Exception exception)
            {
                result.Problem = exception.GetType().Name + ": " + exception.Message;
            }

            return result;
        }

        private static string Summary(FreshRun run)
        {
            return "log lines=" + run.LogFileLines + " (queued=" + run.LogQueued + "), report writes=" +
                   run.ReportWrites + " / refreshes=" + run.ReportRefreshDue + ", control builds=" +
                   run.StatusBuilds + " / commands=" + run.StatusCommands + " / notes=" + run.StatusNotes +
                   ", scan songs=" + run.PlaylistSongs + ", library files=" + run.LibraryFiles +
                   ", folders: Music=" + run.MusicCreated + " lyrics=" + run.LyricsCreated +
                   " control=" + run.ControlReady + " report=" + run.ReportExists +
                   ", status parsed=" + run.StatusParsed +
                   (run.Problem.Length > 0 ? ", problem=" + run.Problem : string.Empty);
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
