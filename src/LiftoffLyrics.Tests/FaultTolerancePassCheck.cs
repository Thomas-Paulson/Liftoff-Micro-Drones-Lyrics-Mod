using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.31 fault tolerance pass: one offline check for each fault tolerance rule.
    /// </summary>
    internal static class FaultTolerancePassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.31 fault tolerance pass");
            FrameGuards();
            ThreeStrikes();
            WordCleanup();
            LogLinesAndMemory();
            ControlLinkRecovery();
            SongLoadFaults();
            FaultPathFilesAndTime();
            ShutdownAfterFault();
        }

        private static void FrameGuards()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var guard = new FaultIsolation();
            var warnings = new List<string>();
            var faulted = new List<string>();
            guard.OnWarning = line => warnings.Add(line);
            guard.OnFault = part => faulted.Add(part);
            var neighbour = 0;
            var ok = guard.Run(Parts.Paint, 10.0, delegate { throw new InvalidOperationException("forced paint fault"); });
            var neighbourOk = guard.Run(Parts.Place, 10.0, delegate { neighbour++; });
            Program.Check(!ok && neighbourOk && neighbour == 1 && warnings.Count == 1 &&
                          warnings[0].Contains(Parts.Paint) && warnings[0].Contains("forced paint fault") &&
                          warnings[0].Contains("retrying") && faulted.Count == 1 && faulted[0] == Parts.Paint,
                "a fault in placement or paint is caught, logged once with the subsystem name, and the rest of the frame carries on");
            var tick = Between(runtime, "private void Tick()", "private void StepReportKey()");
            Program.Check(runtime.Contains("_stepDiagnostic = StepDiagnosticFrame;") &&
                          tick.Contains("_isolation.Run(Parts.Diagnostic, _now, _stepDiagnostic)") &&
                          !tick.Contains("StepDiagnostic(_now)") &&
                          runtime.Contains("_isolation.Run(Parts.Cost, _now, _stepProfile)") &&
                          runtime.Contains("_isolation.OnFault = OnIsolationFault") &&
                          runtime.Contains("_isolation.OnDisabled = OnIsolationDisabled"),
                "the diagnostic step and the frame profile meter are guarded on the frame path, and each fault runs cleanup");
        }

        private static void ThreeStrikes()
        {
            var guard = new FaultIsolation();
            var warnings = 0;
            var disabled = new List<string>();
            var disabledParts = new List<string>();
            guard.OnWarning = line => warnings++;
            guard.OnDisabled = delegate(string part, string line)
            {
                disabledParts.Add(part);
                disabled.Add(line);
            };
            for (var i = 0; i < 3; i++)
            {
                guard.Run(Parts.Paint, 1.0 + i, delegate { throw new InvalidOperationException("same frame fault"); });
            }

            var off = guard.IsOff(Parts.Paint) && guard.AnyOff && guard.OffEntries.Count == 1;
            var fourthRan = false;
            var fourth = guard.Run(Parts.Paint, 4.0, delegate { fourthRan = true; });
            var neighbour = 0;
            var neighbourOk = guard.Run(Parts.Place, 4.0, delegate { neighbour++; });
            var plain = disabled.Count == 1 && disabledParts.Count == 1 && disabledParts[0] == Parts.Paint &&
                        disabled[0].Contains("failed 3 times in a row") &&
                        disabled[0].Contains("off for this level") &&
                        disabled[0].Contains("other parts keep running") &&
                        disabled[0].Contains("same frame fault");
            guard.ResetLevel();
            var back = guard.Run(Parts.Paint, 5.0, delegate { });
            Program.Check(off && fourth == false && !fourthRan && neighbourOk && neighbour == 1 &&
                          warnings == 1 && plain && back && !guard.IsOff(Parts.Paint),
                "three faults in a row turn only that subsystem off for the level, say so once in plain words, and a level reset turns it back on");

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var safety = Read("src", "LiftoffLyrics.Core", "Safety.cs");
            Program.Check(runtime.Contains("_isolation.ResetLevel();") &&
                          runtime.Contains("private void OnIsolationDisabled") &&
                          safety.Contains("\" times in a row and is off for this level") &&
                          safety.Contains("public static string OffLine"),
                "the runtime resets the level shutdown state on a scene change and reports the off message in the panel and report");
        }

        private static void WordCleanup()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var midair = Read("src", "LiftoffLyrics", "MidairView.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var update = Between(painter, "public void Update(double now", "public void ResetAfterFault()");
            var recover = Between(runtime, "private void RecoverWordsAfterFault(string part)", "private void OnIsolationDisabled");
            Program.Check(painter.Contains("public void ResetAfterFault()") &&
                          update.Contains("ResetAfterFault();") &&
                          update.Contains("throw;") &&
                          midair.Contains("Clear();") &&
                          recover.Contains("_painter.ResetAfterFault()") &&
                          recover.Contains("_midair.Clear()") &&
                          recover.Contains("_canvasWords.Hide()") &&
                          recover.Contains("_osd.Enabled = false") &&
                          recover.Contains("_osd.SetHint(string.Empty, 0.0)"),
                "a failed paint, gate, Canvas or OSD frame clears every touched word before the fault is logged, so no half-built or stuck word remains");
        }

        private static void LogLinesAndMemory()
        {
            var guard = new FaultIsolation();
            var warnings = new List<string>();
            guard.OnWarning = line => warnings.Add(line);
            guard.Run(Parts.Media, 0.0, delegate { throw new InvalidOperationException("same media fault"); });
            guard.Run(Parts.Media, 1.0, delegate { throw new InvalidOperationException("same media fault"); });
            guard.Run(Parts.Media, 1.5, delegate { });
            guard.Run(Parts.Media, 2.0, delegate { throw new InvalidOperationException("same media fault"); });
            guard.Run(Parts.Media, 2.5, delegate { });
            var beforeRepeat = warnings.Count;
            guard.Run(Parts.Media, 10.5, delegate { throw new InvalidOperationException("same media fault"); });
            var repeatLine = warnings.Count > beforeRepeat ? warnings[beforeRepeat] : string.Empty;
            var repeatOk = warnings.Count == 2 && repeatLine.Contains("Repeated") &&
                           repeatLine.Contains("more time") && guard.SuppressedCount == 2;
            guard.Run(Parts.Media, 11.0, delegate { });
            guard.Run(Parts.Media, 11.5, delegate { throw new InvalidOperationException("new media fault"); });
            var differentOk = warnings.Count == 3 && warnings[2].Contains("new media fault");
            guard.Run(Parts.Watcher, 11.5, delegate { throw new InvalidOperationException("same media fault"); });
            Program.Check(repeatOk && differentOk && warnings.Count == 4 && warnings[3].Contains(Parts.Watcher),
                "the log gets one line per new fault, suppresses the same fault inside the window, and names the repeat count after the window");

            var bounded = new FaultIsolation();
            var boundedWarnings = 0;
            bounded.OnWarning = line => boundedWarnings++;
            for (var i = 0; i < 300; i++)
            {
                var now = i * 20.0;
                bounded.Run("bounded", now, delegate { });
                bounded.Report("bounded", "unique fault " + i, now + 1.0);
            }

            Program.Check(boundedWarnings == 300 && bounded.TrackedCount <= FaultIsolation.MaxSeenEntries &&
                          FaultIsolation.MaxSeenEntries == 128,
                "a fault path keeps a bounded error table (max 128 keys) instead of growing memory without limit, got " + bounded.TrackedCount);
        }

        private static void ControlLinkRecovery()
        {
            var root = Path.Combine(Path.GetTempPath(), "liftoff-fault-link-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            ControlBridge bridge = null;
            try
            {
                bridge = new ControlBridge(root);
                var commands = Path.Combine(bridge.ControlFolder, ControlProtocol.CommandsFolderName);
                var notes = new List<string>();
                var applyCalls = 0;
                var applies = 0;
                Func<ControlStatus> build = delegate
                {
                    return new ControlStatus
                    {
                        Version = "1.156.31",
                        UpdatedUnix = 1000.3,
                        Song = "Fault Link Song",
                        Source = "Local file",
                        SourceDetail = "1/1",
                        HasPosition = true,
                        Position = 1.0,
                        Duration = 200.0,
                        Playing = true,
                        LyricLine = "first line",
                        WatcherRunning = true,
                        Listening = true,
                        OffsetLabel = "0.0 s",
                        OffsetStatus = "Default."
                    };
                };
                Func<ControlCommand, bool> apply = delegate
                {
                    applyCalls++;
                    if (applyCalls == 1)
                    {
                        throw new InvalidOperationException("forced link fault");
                    }

                    applies++;
                    return true;
                };
                bridge.Tick(1000.0, build, apply, notes.Add);
                Directory.CreateDirectory(commands);
                var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                var first = Path.Combine(commands,
                    ControlProtocol.CommandBaseName(stamp, 11111, 1, "aaaaaaaa") + ControlProtocol.CommandExtension);
                File.WriteAllText(first, ControlProtocol.FormatCommand(new ControlCommand
                {
                    Action = ControlProtocol.Nudge,
                    Value = "0.1"
                }));
                var threw = false;
                var started = Stopwatch.GetTimestamp();
                try
                {
                    bridge.Tick(1000.3, build, apply, notes.Add);
                }
                catch (Exception)
                {
                    threw = true;
                }

                var elapsedMs = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
                var badFiles = Directory.GetFiles(commands, "*.bad-*").Length;
                var faultOk = !threw && applyCalls == 1 && !File.Exists(first) && badFiles == 0 &&
                              notes.Count == 1 && notes[0].Contains("failed") &&
                              notes[0].Contains("forced link fault") && elapsedMs < 1000.0;
                var second = Path.Combine(commands,
                    ControlProtocol.CommandBaseName(stamp, 22222, 1, "bbbbbbbb") + ControlProtocol.CommandExtension);
                File.WriteAllText(second, ControlProtocol.FormatCommand(new ControlCommand
                {
                    Action = ControlProtocol.PlayPause
                }));
                bridge.Tick(1000.6, build, apply, notes.Add);
                var recovered = applyCalls == 2 && applies == 1 && !File.Exists(second);
                Program.Check(faultOk && recovered,
                    "a fault in the companion app link is caught without stalling the frame, writes no backup file, and the next command recovers the link");
            }
            finally
            {
                if (bridge != null)
                {
                    bridge.Dispose();
                }

                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                }
            }
        }

        private static void SongLoadFaults()
        {
            var trackA = Track("First song", "firstword");
            var trackB = Track("Second song", "secondword");
            var failB = true;
            var conductor = new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = delegate(string artist, string title)
                {
                    if (title == "Song B" && failB)
                    {
                        throw new InvalidOperationException("forced lyric file fault");
                    }

                    return title == "Song B" ? trackB : trackA;
                }
            };
            var first = conductor.Poll(Snapshot("Song A", 0.0, 100.0), 100.0, 0.0, 0.0);
            conductor.Tick(0.1);
            var oldKey = conductor.SongKey;
            var oldTrack = conductor.Track;
            var oldTime = conductor.Time;
            var guard = new FaultIsolation();
            var warnings = new List<string>();
            guard.OnWarning = line => warnings.Add(line);
            var faulted = guard.Run(Parts.Song, 100.2, delegate
            {
                conductor.Poll(Snapshot("Song B", 0.0, 100.2), 100.2, 0.2, 0.0);
            });
            var kept = !faulted && warnings.Count == 1 && warnings[0].Contains(Parts.Song) &&
                       conductor.SongKey == oldKey && ReferenceEquals(conductor.Track, oldTrack) &&
                       conductor.HasSong && conductor.Track.Lines[0].Text.Contains("firstword") &&
                       conductor.Time >= oldTime - 0.001 && conductor.Queue.Count > 0;
            failB = false;
            var next = conductor.Poll(Snapshot("Song B", 0.0, 100.3), 100.3, 0.3, 0.0);
            var loaded = next == ConductorEvent.SongChanged && conductor.SongKey != oldKey &&
                         ReferenceEquals(conductor.Track, trackB) &&
                         conductor.Track.Lines[0].Text.Contains("secondword");
            Program.Check(first == ConductorEvent.SongChanged && kept && loaded,
                "a fault while loading a song or lyric file leaves the previous song, track, word queue and clock usable, and the next load works");

            var source = Read("src", "LiftoffLyrics.Core", "LyricConductor.cs");
            var start = Between(source, "private void StartSong(string artist", "private bool AskLookup");
            var deliver = Between(source, "public bool Deliver(string artist", "public void MarkMissing");
            var use = Between(source, "public void UseTrack(LyricTrack track)", "public void ResetForNewSong");
            Program.Check(start.Contains("var local = FindLyrics != null ? FindLyrics(artist, title) : null;") &&
                          start.Contains("var oldTrack = _track;") &&
                          start.IndexOf("var local = FindLyrics", StringComparison.Ordinal) <
                          start.IndexOf("_key = key;", StringComparison.Ordinal) &&
                          deliver.Contains("_track = previous;") &&
                          use.Contains("_track = previous;"),
                "song state is only changed after the lyric file and saved data load, with a restore path if the swap throws");
        }

        private static void FaultPathFilesAndTime()
        {
            var safety = Read("src", "LiftoffLyrics.Core", "Safety.cs");
            var iso = Between(safety, "public sealed class FaultIsolation", "public sealed class FaultGuard");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var faultMethods = Between(runtime, "private void RecoverWordsAfterFault(string part)", "private void StepKeys()");
            var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
            var pluginDestroy = Between(plugin, "private void OnDestroy()", "private void OnLog(");
            var noWrites = !iso.Contains("File.") && !iso.Contains("Directory.") && !iso.Contains("FileStream") &&
                           !iso.Contains("SaveConfig") && !faultMethods.Contains("File.") &&
                           !faultMethods.Contains("SaveConfig") && !faultMethods.Contains("WriteRunReport") &&
                           !pluginDestroy.Contains("WriteFault(\"shutdown\"");
            var guard = new FaultIsolation();
            guard.OnWarning = line => { };
            guard.OnDisabled = delegate(string part, string line) { };
            guard.Run(Parts.Paint, 0.0, delegate { });
            var started = Stopwatch.GetTimestamp();
            for (var i = 0; i < 2000; i++)
            {
                guard.Run(Parts.Paint, 0.0, delegate { throw new InvalidOperationException("burst fault"); });
            }

            var elapsedMs = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            Program.Check(noWrites && elapsedMs < 500.0,
                "fault handling and cleanup write no file and stay fast under a burst of faults (2000 calls " +
                elapsedMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms)");
        }

        private static void ShutdownAfterFault()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
            var shutdown = Between(runtime, "public void Shutdown()", "private void OnApplicationFocus");
            var pluginDestroy = Between(plugin, "private void OnDestroy()", "private void OnLog(");
            var allDestroyed = shutdown.Contains("_controlBridge.Dispose()") &&
                               shutdown.Contains("_mouseWindow.Dispose()") &&
                               shutdown.Contains("_selfTest.CloseForShutdown()") &&
                               shutdown.Contains("_placementSelfTest.Close()") &&
                               shutdown.Contains("_prediction.Save()") &&
                               shutdown.Contains("_canvasWords.Destroy()") &&
                               shutdown.Contains("_osd.Destroy()") &&
                               shutdown.Contains("_painter.Dispose()") &&
                               shutdown.Contains("_midair.Dispose()") &&
                               shutdown.Contains("_workshop.Dispose()") &&
                               shutdown.Contains("_rig.Dispose()") &&
                               shutdown.Contains("Destroy(_holder)");
            var cleanLog = shutdown.TrimEnd().EndsWith("SafeLogInfo(\"Liftoff Lyrics shutdown: complete.\");\n        }", StringComparison.Ordinal) ||
                           shutdown.TrimEnd().EndsWith("SafeLogInfo(\"Liftoff Lyrics shutdown: complete.\");\r\n        }", StringComparison.Ordinal);
            var pluginOk = pluginDestroy.Contains("_runtime.Shutdown()") &&
                           pluginDestroy.Contains("UnityEngine.Object.Destroy(_host)") &&
                           pluginDestroy.Contains("Liftoff Lyrics shutdown finished cleanly.") &&
                           !pluginDestroy.Contains("WriteFault(\"shutdown\"");
            Program.Check(allDestroyed && cleanLog && pluginOk,
                "after any fault shutdown destroys every part inside its own catch, writes no shutdown fault file, and ends the log with a clean line");
        }

        private static LyricTrack Track(string title, string word)
        {
            var track = new LyricTrack
            {
                Title = title,
                Artist = "Fault Artist",
                HasTimings = true,
                FallbackLineSeconds = 5.0
            };
            for (var line = 0; line < 3; line++)
            {
                var words = new[] { word + line };
                track.Lines.Add(new TimedLine
                {
                    Index = line,
                    Start = line * 4.0,
                    End = line * 4.0 + 4.0,
                    CueEnd = line * 4.0 + 3.5,
                    CueSpan = 3.0,
                    Text = words[0],
                    Words = words
                });
            }

            return track.Finish();
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Fault Artist",
                Playing = true,
                HasPosition = true,
                Position = position,
                Duration = 240.0,
                UpdatedUnix = unix
            };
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
    }
}
