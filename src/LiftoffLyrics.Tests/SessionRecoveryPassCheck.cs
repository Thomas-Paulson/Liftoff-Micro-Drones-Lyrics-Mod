using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.20 long-session and recovery pass. One offline check per defect:
    /// 2 hours with 20 songs, scene reset cleanup, pause/time scale, focus gap,
    /// VR camera toggle, companion app reopen, shutdown cleanup and fast song skips.
    /// </summary>
    internal static class SessionRecoveryPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.20 long session and recovery pass");
            LongRun();
            SceneResetAndShutdown();
            PauseTimeScaleAndFocus();
            VrCameraToggle();
            CompanionAppReopen();
            FastSongSkip();
        }

        private static void LongRun()
        {
            var session = LongSessionSimulator.Run(Path.Combine("testout", "long-session-cache-15620"));
            var five = session.AtFiveMinutes;
            var two = session.AtTwoHours;
            Program.Check(five.Meshes > 0 && five.Materials > 0 && five.Textures > 0 && five.GameObjects > 0 &&
                          five.Meshes == two.Meshes && five.Materials == two.Materials &&
                          five.Textures == two.Textures && five.GameObjects == two.GameObjects,
                "20 songs over 2 hours keep mesh, material, texture and GameObject counts flat from 5 minutes to 2 hours (5 min " +
                five + "; 2 h " + two + ")");
            Program.Check(session.EndAfterShutdown.Meshes == 0 && session.EndAfterShutdown.Materials == 0 &&
                          session.EndAfterShutdown.Textures == 0 && session.EndAfterShutdown.GameObjects == 0 &&
                          session.EndAfterShutdown.PredictionCells == 0 && session.EndAfterShutdown.QueuedWords == 0,
                "shutdown after the long run leaves no mesh, material, texture, GameObject, prediction cell or queued word");
            Program.Check(session.Frames == 648000 && session.Seconds >= 7200.0 &&
                          string.Join("\n", session.Events).Contains("Session Song 20") &&
                          session.Passed,
                "the long run covers 20 songs, all 2 hours at 90 fps, with no cap or growth violation");

            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.156.20 long session counts");
            report.AppendLine("At 5 minutes: " + five);
            report.AppendLine("At 2 hours: " + two);
            report.AppendLine("Peak: " + session.Peak);
            report.AppendLine("End after shutdown: " + session.EndAfterShutdown);
            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "long-session-15620.txt"), report.ToString());
            Program.Note("long session 5 minutes: " + five);
            Program.Note("long session 2 hours: " + two);
        }

        private static void SceneResetAndShutdown()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var bridge = Read("src", "LiftoffLyrics", "ControlBridge.cs");
            var mouse = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            var reset = Between(runtime, "private void ResetForSceneChange(string reason, int sceneHandle)",
                "private static int CurrentSceneHandle()");
            Program.Check(reset.Contains("_selfTest.Dispose()") && !reset.Contains("_selfTest.Finish()") &&
                          reset.Contains("_osd.Enabled = false;") &&
                          reset.Contains("_osd.SetHint(string.Empty, 0.0);") &&
                          reset.Contains("_canvasWords.Hide()") &&
                          reset.Contains("_painter.ResetForSceneChange(sceneHandle)") &&
                          reset.Contains("_midair.ResetForSceneChange()") &&
                          reset.Contains("_workshop.ResetForSceneChange()") &&
                          reset.Contains("_conductor.ResetForSceneChange()"),
                "a scene change disposes the self-test objects, hides on-screen and Canvas text, and resets painter, gate, workshop and conductor");

            var shutdown = Between(runtime, "public void Shutdown()", "private void OnDestroy()");
            Program.Check(bridge.Contains("public void Dispose()") && bridge.Contains("_stopping = true;") &&
                          bridge.Contains("while (!_stopping)") && bridge.Contains("thread.Join(1000)") &&
                          shutdown.Contains("_controlBridge.Dispose()") &&
                          mouse.Contains("public void Dispose()") && mouse.Contains("DestroyTexture(ref _windowTex)") &&
                          mouse.Contains("DestroyTexture(ref _thumbTex)") &&
                          mouse.Contains("UnityEngine.Object.Destroy(texture)") &&
                          shutdown.Contains("_mouseWindow.Dispose()"),
                "shutdown stops the control status writer thread and destroys every control window texture");

            // A second level load after shutdown starts from a clean scene watch and accepts its first scene.
            var watch = new SceneWatch();
            watch.Observe(10, 1, false);
            Program.Check(watch.Observe(11, 1, false), "the first level change is detected");
            watch.Forget();
            var accepted = !watch.Observe(12, 2, false) && watch.HasScene && watch.Handle == 12;
            Program.Check(shutdown.Contains("SceneManager.sceneLoaded -= OnSceneLoaded") &&
                          runtime.Contains("SceneManager.sceneLoaded += OnSceneLoaded") && accepted,
                "after shutdown the scene hook is removed and a fresh level load can be accepted without a crash");
        }

        private static void PauseTimeScaleAndFocus()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var conductorSource = Read("src", "LiftoffLyrics.Core", "LyricConductor.cs");
            var frameClock = Between(runtime, "private static double SongFrameSeconds()", "/// <summary>Move the own clock");
            Program.Check(frameClock.Contains("Time.unscaledDeltaTime") &&
                          !frameClock.Contains("Time.deltaTime") &&
                          !frameClock.Contains("Math.Max(delta, unscaled)") &&
                          runtime.Contains("OnApplicationFocus(bool hasFocus)") &&
                          runtime.Contains("_conductor.NoteFocusGap()") &&
                          conductorSource.Contains("public void NoteFocusGap()") &&
                          conductorSource.Contains("_dropNextDelta = false;"),
                "the song clock uses unscaled frame seconds and a focus change drops the first frame instead of catching up");

            var track = RecoveryTrack("Recovery Song");
            var flow = NewConductor(track, "Recovery Song");
            var start = Snapshot("Recovery Song", 0.0, 100.0, true);
            Program.Check(flow.Poll(start, 100.0, 0.0, 0.0) == ConductorEvent.SongChanged,
                "the pause check starts the song");
            flow.Tick(1.0 / 90.0);
            flow.Poll(Snapshot("Recovery Song", 0.2, 100.2, true), 100.2, 0.2, 1.0 / 90.0);
            var paused = flow.Poll(Snapshot("Recovery Song", 0.2, 100.4, false), 100.4, 0.4, 0.0);
            var heldTime = flow.Time;
            for (var i = 0; i < 10; i++)
            {
                flow.Tick(0.1);
            }

            var heldStill = Math.Abs(flow.Time - heldTime) < 1e-6 && flow.Paused;
            var resumed = flow.Poll(Snapshot("Recovery Song", 0.2, 101.0, true), 101.0, 1.0, 1.0 / 90.0);
            flow.Tick(1.0 / 90.0);
            var texts = new HashSet<string>(StringComparer.Ordinal);
            var duplicateWords = 0;
            var window = flow.Queue.Window;
            for (var i = 0; i < window.Count; i++)
            {
                if (!texts.Add(window[i].Text))
                {
                    duplicateWords++;
                }
            }

            Program.Check(paused == ConductorEvent.Pause && heldStill && resumed == ConductorEvent.Resume &&
                          flow.Time >= heldTime && duplicateWords == 0,
                "pause holds the words and clock still, and resume adds no duplicate word or cue");

            var focusFlow = NewConductor(RecoveryTrack("Focus Song"), "Focus Song");
            var browser = BrowserSnapshot("Focus Song", 200.0);
            focusFlow.Poll(browser, 200.0, 0.0, 0.0);
            focusFlow.Tick(1.0 / 90.0);
            var beforeGap = focusFlow.Time;
            focusFlow.NoteFocusGap();
            focusFlow.Tick(4.0);
            var afterGap = focusFlow.Time;
            focusFlow.Tick(1.0 / 90.0);
            var afterReturn = focusFlow.Time;
            Program.Check(Math.Abs(afterGap - beforeGap) < 1e-6 &&
                          afterReturn > afterGap &&
                          afterReturn - afterGap <= 1.0 / 90.0 + 1e-6,
                "losing and regaining focus drops the gap and does not dump a burst of late words");
        }

        private static void VrCameraToggle()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var flat = Read("src", "LiftoffLyrics", "FlatTagView.cs");
            var setCamera = Between(runtime, "private void SetCamera(Camera camera)", "/// <summary>The game's frame entry point");
            var poll = Between(runtime, "private void StepCameraPoll()", "private static Camera ReadMainCamera()");
            Program.Check(setCamera.Contains("_flat.ViewCamera = camera") &&
                          setCamera.Contains("_painter.ForgetHudPose()") &&
                          poll.Contains("!UsableCamera(_cam)") && poll.Contains("SetCamera(null)") &&
                          painter.Contains("public void ForgetHudPose()") &&
                          flat.Contains("if (cam.stereoEnabled)"),
                "a VR or headset camera swap clears the stale camera and HUD pose, and the flat panel stays off in stereo");

            var route = new PollingRoute<FakeCamera>(camera => camera != null && camera.Usable);
            var oldVr = new FakeCamera { Name = "VR camera", Usable = false };
            var newFlat = new FakeCamera { Name = "Flat camera", Usable = true };
            var picked = route.ReadInUpdate(() => oldVr, () => newFlat);
            var pickedBack = route.ReadInUpdate(() => newFlat, () => oldVr);
            Program.Check(ReferenceEquals(picked, newFlat) && ReferenceEquals(pickedBack, newFlat) &&
                          route.MainCameraReads == 2,
                "when the headset camera turns off the camera route picks the live flat camera and back again");
        }

        private static void CompanionAppReopen()
        {
            var root = Path.Combine("testout", "control-reopen-15620");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var bridge = new ControlBridge(root);
            var applied = 0;
            var appliedActions = new List<string>();
            var buildCalls = 0;
            Func<ControlStatus> build = delegate
            {
                buildCalls++;
                return MakeStatus("1.156.20");
            };
            Func<ControlCommand, bool> apply = delegate(ControlCommand command)
            {
                applied++;
                appliedActions.Add(command.Action);
                return true;
            };
            var notes = new List<string>();
            bridge.Tick(1000.0, build, apply, notes.Add);
            var commands = Path.Combine(bridge.ControlFolder, ControlProtocol.CommandsFolderName);
            Directory.CreateDirectory(commands);
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var firstPath = Path.Combine(commands,
                ControlProtocol.CommandBaseName(stamp, 11111, 1, "aaaaaaaa") + ControlProtocol.CommandExtension);
            File.WriteAllText(firstPath, ControlProtocol.FormatCommand(new ControlCommand
            {
                Action = ControlProtocol.Nudge, Value = "0.1"
            }));
            bridge.Tick(1000.3, build, apply, notes.Add);
            var firstOk = applied == 1 && !File.Exists(firstPath);

            // The companion app closes and opens again; its next command has a new process id.
            var secondPath = Path.Combine(commands,
                ControlProtocol.CommandBaseName(stamp, 22222, 1, "bbbbbbbb") + ControlProtocol.CommandExtension);
            File.WriteAllText(secondPath, ControlProtocol.FormatCommand(new ControlCommand
            {
                Action = ControlProtocol.NextSong
            }));
            bridge.Tick(1000.6, build, apply, notes.Add);
            bridge.Tick(1000.9, build, apply, notes.Add);
            var secondOk = applied == 2 && appliedActions.Count == 2 &&
                           !File.Exists(secondPath);

            var statusPath = Path.Combine(bridge.ControlFolder, ControlProtocol.StatusFileName);
            var statusReady = WaitFor(delegate
            {
                var read = ControlStatusReader.Read(statusPath, 1000.6);
                return read.State == ControlStatusReadState.Ok && read.Status != null;
            });
            var statusRead = ControlStatusReader.Read(statusPath, 1000.6);
            var statusOk = statusReady && statusRead.Status != null &&
                           statusRead.Status.Song == "Reopen Song" &&
                           statusRead.Status.Version == "1.156.20";
            Program.Check(firstOk && secondOk && statusOk && buildCalls >= 1 &&
                          notes.Count == 0 && appliedActions[0] == ControlProtocol.Nudge &&
                          appliedActions[1] == ControlProtocol.NextSong,
                "commands in both directions work after the companion app closes and reopens, and no old command runs twice");

            // A leftover command from before a game restart is ignored, and a disposed bridge stops.
            var oldPath = Path.Combine(commands,
                ControlProtocol.CommandBaseName(stamp, 33333, 1, "cccccccc") + ControlProtocol.CommandExtension);
            File.WriteAllText(oldPath, ControlProtocol.FormatCommand(new ControlCommand
            {
                Action = ControlProtocol.PlayPause
            }));
            File.SetLastWriteTimeUtc(oldPath, DateTime.UtcNow.AddMinutes(-10));
            bridge.Dispose();
            var beforeDisposedTick = applied;
            var buildsBeforeDisposedTick = buildCalls;
            bridge.Tick(1001.2, build, apply, notes.Add);
            var disposedOk = applied == beforeDisposedTick && buildCalls == buildsBeforeDisposedTick;

            var restarted = new ControlBridge(root);
            var restartedApplied = 0;
            var restartedNotes = new List<string>();
            restarted.Tick(2000.0, build, delegate { restartedApplied++; return true; }, restartedNotes.Add);
            var staleIgnored = restartedApplied == 0 && !File.Exists(oldPath);
            restarted.Dispose();
            Program.Check(disposedOk && staleIgnored,
                "a disposed bridge stops polling and writing, and a command left from before a restart is ignored and removed");
        }

        private static void FastSongSkip()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var reset = Between(runtime, "private void ResetWordsForNewSong()", "private void NextStyle(double now)");
            Program.Check(reset.Contains("_conductor.ResetForNewSong()") &&
                          reset.Contains("_prediction.ClearGhost()") &&
                          reset.Contains("_painter.Clear()") &&
                          reset.Contains("_midair.Clear()") &&
                          reset.Contains("_osd.SetHint(string.Empty, 0.0)") &&
                          reset.Contains("_canvasWords.Hide()") &&
                          reset.Contains("_manualLyricChoice = false;") &&
                          reset.Contains("_alignedKey = string.Empty;") &&
                          reset.Contains("_cueSongTime = 0.0;") &&
                          reset.Contains("_lastHold = string.Empty;"),
                "a fast song change clears the painter, gate words, ghost, Canvas/OSD hint, queue and old cue state");

            var flow = new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = delegate(string artist, string title) { return RecoveryTrack(title); }
            };
            var seenWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var repeats = 0;
            var oldWords = 0;
            for (var i = 0; i < 10; i++)
            {
                var title = "Skip Song " + i;
                var evt = flow.Poll(Snapshot(title, 0.0, 300.0 + i, true), 300.0 + i, i * 0.05, 0.0);
                flow.Tick(1.0 / 90.0);
                var window = flow.Queue.Window;
                if (evt != ConductorEvent.SongChanged || flow.LineIndex != 0 || window.Count == 0)
                {
                    oldWords++;
                }

                var prefix = "skip" + i;
                for (var w = 0; w < window.Count; w++)
                {
                    var text = window[w].Text ?? string.Empty;
                    if (!text.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        oldWords++;
                    }

                    if (!seenWords.Add(text))
                    {
                        repeats++;
                    }
                }

                flow.ResetForNewSong();
            }

            Program.Check(oldWords == 0 && repeats == 0 && flow.Track == null &&
                          flow.LineIndex == -1 && flow.Queue.Count == 0,
                "ten fast skips in a row each start cleanly with no stuck old word, repeated cue or growing queue");
        }

        private static LyricTrack RecoveryTrack(string title)
        {
            var track = new LyricTrack
            {
                Title = title,
                Artist = "Recovery Artist",
                HasTimings = true,
                FallbackLineSeconds = 5.0
            };
            var prefix = title.StartsWith("Skip Song ", StringComparison.Ordinal)
                ? "skip" + title.Substring("Skip Song ".Length)
                : "recover";
            for (var line = 0; line < 4; line++)
            {
                var words = new[] { prefix + "l" + line + "w0", prefix + "l" + line + "w1" };
                track.Lines.Add(new TimedLine
                {
                    Index = line,
                    Start = line * 5.0,
                    End = line * 5.0 + 5.0,
                    CueEnd = line * 5.0 + 4.2,
                    CueSpan = 3.0,
                    Text = string.Join(" ", words),
                    Words = words
                });
            }

            return track.Finish();
        }

        private static LyricConductor NewConductor(LyricTrack track, string title)
        {
            return new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = delegate(string artist, string wanted) { return track; }
            };
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix, bool playing)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Recovery Artist",
                Playing = playing,
                HasPosition = true,
                Position = position,
                Duration = 300.0,
                UpdatedUnix = unix
            };
        }

        private static NowPlayingSnapshot BrowserSnapshot(string title, double unix)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Recovery Artist",
                Playing = true,
                HasPosition = false,
                Position = 0.0,
                Duration = 300.0,
                UpdatedUnix = unix
            };
        }

        private static ControlStatus MakeStatus(string version)
        {
            return new ControlStatus
            {
                Version = version,
                UpdatedUnix = 1000.6,
                Song = "Reopen Song",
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
                OffsetStatus = "Default.",
                Colour = "ff8a3d",
                Preset = "Medium 0.35 m",
                LookQuality = "Normal",
                LastError = "none",
                StatusMessage = "ready"
            };
        }

        private static bool WaitFor(Func<bool> condition)
        {
            var end = DateTime.UtcNow.AddSeconds(2.0);
            while (DateTime.UtcNow < end)
            {
                if (condition())
                {
                    return true;
                }

                Thread.Sleep(20);
            }

            return condition();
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

        private sealed class FakeCamera
        {
            public string Name;
            public bool Usable;
        }
    }
}
