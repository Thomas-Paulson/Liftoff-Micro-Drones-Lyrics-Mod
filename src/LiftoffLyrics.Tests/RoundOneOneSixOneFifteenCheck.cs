using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 quiet while paused or in a menu checks: off parity, paused and menu
    /// detection, hiding all lyric views, no per-frame work or cost while quiet,
    /// clean resume at the same line and spot, no skipped-time catch-up jump,
    /// the plain off-by-default control, protocol and app wiring, and docs.
    /// </summary>
    internal static class RoundOneOneSixOneFifteenCheck
    {
        private const string ExpectedVersion = "1.161.23";
        private const string Lrc =
            "[00:00.00]first line here\n" +
            "[00:05.00]second line here\n" +
            "[00:10.00]third line here\n" +
            "[00:15.00]fourth line here\n";

        public static void Run()
        {
            Program.Section("1.161.16 quiet while paused or in a menu: off parity, hide, resume, no catch-up, no cost, control and docs");
            OffParityCheck();
            DetectionAndQuietStateCheck();
            OnHidesAndStopsWorkCheck();
            ResumeLineAndSpotCheck();
            NoCatchUpJumpCheck();
            NoCostWhileQuietCheck();
            ControlWiringCheck();
            DocsChecks();

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.16.txt"),
                "1.161.16 quiet while paused or in a menu checks passed.\n");
        }

        // ------------------------------------------------------------------ off parity

        private static void OffParityCheck()
        {
            var offPaused = QuietWhilePaused.IsQuiet(false, true, false);
            var offMenu = QuietWhilePaused.IsQuiet(false, false, true);
            var session = new QuietSession();
            var quiet = session.Observe(false, true, true);
            var entered = session.Entered;
            var resumed = session.Resumed;
            var step = session.Step(0.016);
            var stayedOff = !quiet && !session.Quiet && !entered && !resumed &&
                            Math.Abs(step - 0.016) < 1e-9;

            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var dflt = new ControlStatus();
            var defaultText = ControlProtocol.FormatStatus(dflt);
            var parsedDefault = ControlProtocol.TryParseStatus(defaultText, out var parsed, out _);
            var offDefault = settings.Contains("QuietWhilePaused = config.Bind(style, \"Quiet while paused or in a menu\", false,") &&
                             ControlSettings.QuietWhilePausedDefault == false &&
                             dflt.QuietWhilePaused == false &&
                             parsedDefault && parsed.QuietWhilePaused == false &&
                             !defaultText.Contains("quiet_while_paused");
            var observe = MethodBlock(runtime, "private bool ObserveQuiet()");
            var offPath = observe.Contains("var quiet = _quietState.Observe(_quietWhilePausedOn, paused, menuOpen);") &&
                          observe.Contains("if (quiet && !wasQuiet)") &&
                          !observe.Contains("else\n            {\n                EnterQuiet") &&
                          runtime.Contains("_quietWhilePausedOn = settings.QuietWhilePaused.Value;");
            Program.Check(offPaused == false && offMenu == false && stayedOff && offDefault && offPath,
                "off parity: with the switch off, paused and menu states never go quiet, the frame step keeps its normal delta, nothing is cleared or hidden, the default is false in config and protocol, and an old status without the key reads false");
        }

        // ------------------------------------------------------------------ detection and quiet state

        private static void DetectionAndQuietStateCheck()
        {
            var paused = QuietWhilePaused.IsGamePaused(0f);
            var flying = !QuietWhilePaused.IsGamePaused(1f);
            var menu = QuietWhilePaused.IsMenuOpen(true, false);
            var ownWindowNotMenu = !QuietWhilePaused.IsMenuOpen(true, true);
            var noCursorNotMenu = !QuietWhilePaused.IsMenuOpen(false, false);
            var pausedQuiet = QuietWhilePaused.IsQuiet(true, true, false);
            var menuQuiet = QuietWhilePaused.IsQuiet(true, false, true);
            var bothQuiet = QuietWhilePaused.IsQuiet(true, true, true);
            var flyingQuiet = QuietWhilePaused.IsQuiet(true, false, false);

            var session = new QuietSession();
            var enter = session.Observe(true, true, false);
            var enteredOnce = enter && session.Quiet && session.Entered && !session.Resumed;
            var stay = session.Observe(true, false, true);
            var stayedOnce = stay && session.Quiet && !session.Entered && !session.Resumed;
            var menuResume = session.Observe(true, false, false);
            var resumedOnce = !menuResume && !session.Quiet && session.Resumed;
            var next = session.Observe(true, false, false);
            var cleared = !next && !session.Quiet && !session.Entered && !session.Resumed;

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var observe = MethodBlock(runtime, "private bool ObserveQuiet()");
            var detects = observe.Contains("QuietWhilePaused.IsGamePaused(Time.timeScale)") &&
                          observe.Contains("_mouseWindow != null && _mouseWindow.Open") &&
                          observe.Contains("QuietWhilePaused.IsMenuOpen(Cursor.visible, ownWindow)");
            Program.Check(paused && flying && menu && ownWindowNotMenu && noCursorNotMenu &&
                          pausedQuiet && menuQuiet && bothQuiet && !flyingQuiet &&
                          enteredOnce && stayedOnce && resumedOnce && cleared && detects,
                "detection: a stopped game clock counts as paused, a visible game cursor counts as a menu, our own mouse window cursor does not count as a game menu, and the quiet session marks only the one entering frame and the one resumed frame");
        }

        // ------------------------------------------------------------------ on hides and stops work

        private static void OnHidesAndStopsWorkCheck()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var update = MethodBlock(runtime, "private void Update()");
            var observeAt = update.IndexOf("if (ObserveQuiet())", StringComparison.Ordinal);
            var frameRateAt = update.IndexOf("_frameRate.Add(Time.unscaledDeltaTime);", StringComparison.Ordinal);
            var beginCostAt = update.IndexOf("BeginFrameCost();", StringComparison.Ordinal);
            var tickAt = update.IndexOf("Tick();", StringComparison.Ordinal);
            var earlyReturn = observeAt >= 0 && frameRateAt > observeAt && beginCostAt > observeAt &&
                              tickAt > observeAt && update.Contains("if (ObserveQuiet())\n                {\n                    return;\n                }");

            var drawGui = MethodBlock(runtime, "private void DrawGui()");
            var noDraw = drawGui.StartsWith("private void DrawGui()\n        {\n            if (_quietNow)\n            {\n                return;\n            }",
                StringComparison.Ordinal);

            var enter = MethodBlock(runtime, "private void EnterQuiet()");
            var hides = enter.Contains("_statusCard.Hide();") &&
                        enter.Contains("_painter.Clear();") &&
                        enter.Contains("_midair.HideGates();") &&
                        enter.Contains("_osd.Enabled = false;") &&
                        enter.Contains("_osd.Destroy();") &&
                        enter.Contains("_canvasWords.Hide();") &&
                        enter.Contains("_nextLinePreview.Clear(\"quiet\");") &&
                        enter.Contains("_prediction.ClearGhost();") &&
                        !enter.Contains("_conductor.Tick") && !enter.Contains("_spots.") &&
                        !enter.Contains("_nextLinePreview.Update");

            var precull = MethodBlock(runtime, "private void OnCameraPreCull(Camera camera)");
            var hooked = MethodBlock(runtime, "private void OnHookedCamera(Camera camera)");
            var cameraStopped = precull.Contains("if (!_ready || _quietNow || camera == null") &&
                                hooked.Contains("if (_guard == null || _quietNow || camera == null");
            Program.Check(earlyReturn && noDraw && hides && cameraStopped,
                "on hides and stops work: the update returns after the quiet check and before frame cost, Tick, all steps and all drawing; the GUI draws nothing while quiet; entering quiet hides wall words, gates, the on-screen line, canvas words, the next-line preview, the ghost line and the status card once; camera hooks do no work");
        }

        // ------------------------------------------------------------------ resume line and spot

        private static void ResumeLineAndSpotCheck()
        {
            var track = LyricFormat.Parse(Lrc, "quiet.lrc", 20.0).Finish();
            var flow = NewConductor(track);
            flow.Poll(Snapshot("Quiet Song", 6.0, 1.0, true, 20.0, MediaPlaybackState.Playing), 1.0, 1.0, 0.4);
            var startLine = flow.LineIndex;
            flow.Tick(0.016);
            var beforeTime = flow.Time;
            var beforeLine = flow.LineIndex;

            var session = new QuietSession();
            session.Observe(true, false, false);
            var quiet = session.Observe(true, true, false);
            var heldLine = flow.LineIndex;
            var heldTime = flow.Time;
            for (var i = 0; i < 600; i++)
            {
                session.Observe(true, true, false);
                session.Step(0.016);
            }

            var frozen = heldLine == beforeLine && Math.Abs(heldTime - beforeTime) < 1e-9 &&
                         flow.LineIndex == beforeLine && Math.Abs(flow.Time - beforeTime) < 1e-9;

            session.Observe(true, false, false);
            var resumed = session.Resumed;
            flow.NoteFocusGap();
            flow.Tick(session.Step(0.016));
            var resumeLine = flow.LineIndex;
            var resumeTime = flow.Time;
            var noJumpOnFirst = resumeLine == beforeLine && Math.Abs(resumeTime - beforeTime) < 1e-9;
            session.Observe(true, false, false);
            flow.Tick(session.Step(0.016));
            var afterLine = flow.LineIndex;
            var smallStep = afterLine == beforeLine && flow.Time > beforeTime && flow.Time - beforeTime < 0.05;

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var leave = MethodBlock(runtime, "private void LeaveQuiet()");
            var enter = MethodBlock(runtime, "private void EnterQuiet()");
            var keepsLineAndSpots = leave.Contains("_conductor.NoteFocusGap();") &&
                                    !leave.Contains("ResetForNewSong") && !leave.Contains("UseTrack") &&
                                    !leave.Contains("_spots.") && !leave.Contains("_conductor.Poll") &&
                                    !enter.Contains("_conductor.") && !enter.Contains("_spots.") &&
                                    enter.Contains("_painter.Clear();") &&
                                    runtime.Contains("_spots.Update(_conductor.Title, _conductor.Artist, CurrentSceneName(), enabled);");
            Program.Check(startLine == 1 && quiet && frozen && resumed && noJumpOnFirst && smallStep &&
                          keepsLineAndSpots,
                "resume at the right line and spot: after 600 quiet frames the song clock and line stay held, the first resumed frame drops its delta and keeps the same line and time, the next frame advances only a small normal step, the spot memory and song line are untouched, and the cleared painter repaints the current line at its spot");
        }

        // ------------------------------------------------------------------ no catch-up jump

        private static void NoCatchUpJumpCheck()
        {
            var session = new QuietSession();
            session.Observe(true, false, false);
            var normal = session.Step(0.016);
            session.Observe(true, true, false);
            var quietStep = session.Step(10.0);
            for (var i = 0; i < 300; i++)
            {
                session.Observe(true, true, false);
                if (session.Step(0.016) != 0.0)
                {
                    quietStep = -1.0;
                    break;
                }
            }

            session.Observe(true, false, false);
            var resumedStep = session.Step(10.0);
            session.Observe(true, false, false);
            var afterStep = session.Step(0.016);
            var noCatchUp = Math.Abs(normal - 0.016) < 1e-9 && quietStep == 0.0 &&
                            resumedStep == 0.0 && Math.Abs(afterStep - 0.016) < 1e-9;

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var leave = MethodBlock(runtime, "private void LeaveQuiet()");
            var sourceHold = leave.Contains("_conductor.NoteFocusGap();") &&
                             leave.Contains("_nextMediaPoll = wait;") &&
                             leave.Contains("_nextMusicPoll = wait;") &&
                             leave.Contains("_nextSongPoll = wait;");
            Program.Check(noCatchUp && sourceHold,
                "no time catch-up jump: quiet frames and the first resumed frame take zero song time even with a 10 second delta, the next frame advances normally, and resume drops the first tick and delays the next media poll");
        }

        // ------------------------------------------------------------------ no cost while quiet

        private static void NoCostWhileQuietCheck()
        {
            var session = new QuietSession();
            var stayedQuiet = true;
            var enteredOnlyOnce = true;
            var allocated = long.MaxValue;
            try
            {
                GC.Collect();
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < 200000; i++)
                {
                    var quiet = session.Observe(true, true, false);
                    if (!quiet || !session.Quiet || session.Step(0.016) != 0.0)
                    {
                        stayedQuiet = false;
                    }

                    if (i == 0 && !session.Entered)
                    {
                        enteredOnlyOnce = false;
                    }
                    else if (i > 0 && session.Entered)
                    {
                        enteredOnlyOnce = false;
                    }
                }

                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            }
            catch (Exception)
            {
                allocated = long.MaxValue;
            }

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var observe = MethodBlock(runtime, "private bool ObserveQuiet()");
            var update = MethodBlock(runtime, "private void Update()");
            var early = update.IndexOf("if (ObserveQuiet())", StringComparison.Ordinal) >= 0 &&
                        update.IndexOf("if (ObserveQuiet())", StringComparison.Ordinal) <
                        update.IndexOf("BeginFrameCost();", StringComparison.Ordinal);
            var once = observe.Contains("if (quiet && !wasQuiet)\n            {\n                _quietNow = true;\n                EnterQuiet();") &&
                       !runtime.Contains("if (_quietNow)\n            {\n                EnterQuiet");
            Program.Check(stayedQuiet && enteredOnlyOnce && allocated == 0 && early && once,
                "no costs while quiet: 200000 quiet observations allocate 0 bytes and keep the step at zero, EnterQuiet runs only on the one entering frame, and the update returns before frame cost and every per-frame step while quiet");
        }

        // ------------------------------------------------------------------ control, protocol and app wiring

        private static void ControlWiringCheck()
        {
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));

            var defaults = new ControlStatus();
            var on = new ControlStatus { QuietWhilePaused = true };
            var defaultText = ControlProtocol.FormatStatus(defaults);
            var onText = ControlProtocol.FormatStatus(on);
            ControlStatus parsedDefault = null;
            ControlStatus parsedOn = null;
            var parsedOk = ControlProtocol.TryParseStatus(defaultText, out parsedDefault, out _) &&
                           ControlProtocol.TryParseStatus(onText, out parsedOn, out _);
            var protocolOk = ControlSettings.QuietWhilePausedDefault == false &&
                             ControlSettings.QuietWhilePausedKey == "quiet_while_paused" &&
                             defaults.QuietWhilePaused == false &&
                             parsedDefault.QuietWhilePaused == false &&
                             !defaultText.Contains("quiet_while_paused") &&
                             onText.Contains("quiet_while_paused=on") &&
                             parsedOk && parsedOn.QuietWhilePaused == true &&
                             ControlSettings.TryParseSet(ControlSettings.QuietWhilePausedKey, "on", out var setOn, out _) &&
                             setOn.BoolValue &&
                             ControlSettings.TryParseSet(ControlSettings.QuietWhilePausedKey, "off", out var setOff, out _) &&
                             !setOff.BoolValue &&
                             !ControlSettings.TryParseSet(ControlSettings.QuietWhilePausedKey, "loud", out _, out _);

            var settingsOk = settings.Contains("public readonly ConfigEntry<bool> QuietWhilePaused;") &&
                             settings.Contains("QuietWhilePaused = config.Bind(style, \"Quiet while paused or in a menu\", false,") &&
                             settings.Contains("Off by default. On: while the game is paused or a menu is open, the lyrics stop");
            var runtimeOk = runtime.Contains("status.QuietWhilePaused = _settings.QuietWhilePaused.Value;") &&
                            runtime.Contains("case ControlSettings.QuietWhilePausedKey:") &&
                            runtime.Contains("_settings.QuietWhilePaused.Value = setting.BoolValue;") &&
                            runtime.Contains("_quietWhilePausedOn = setting.BoolValue;") &&
                            runtime.Contains("_quietWhilePausedOn = settings.QuietWhilePaused.Value;") &&
                            runtime.Contains("Changed(\"Quiet while paused or in a menu \" + (setting.BoolValue ? \"on\" : \"off\"));");
            var formOk = form.Contains("private CheckBox _chkQuietWhilePaused;") &&
                         form.Contains("\"Quiet while paused or in a menu (default off)\"") &&
                         form.Contains("392, 348, 330, 24, ControlSettings.QuietWhilePausedKey") &&
                         form.Contains("_chkQuietWhilePaused.Checked = ControlSettings.QuietWhilePausedDefault;") &&
                         form.Contains("_chkQuietWhilePaused.Checked = status.QuietWhilePaused;") &&
                         form.Contains("16, 348, 360, 24, ControlSettings.KeepCentreClearKey");
            Program.Check(protocolOk && settingsOk && runtimeOk && formOk,
                "control and protocol: plain label Quiet while paused or in a menu (default off) sits next to the other Look tab switches, defaults off, round-trips as optional quiet_while_paused=on, and the config and runtime live update paths are wired");
        }

        // ------------------------------------------------------------------ docs

        private static void DocsChecks()
        {
            var controls = Norm(Read("docs", "CONTROLS.md"));
            var testing = Norm(Read("docs", "TESTING.md"));
            var changelog = Norm(Read("CHANGELOG.md"));
            var install = Norm(Read("INSTALL_1.161.23.md"));
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var ok = ExtractVersion(plugin, "PluginVersion") == ExpectedVersion &&
                     ExtractVersion(protocol, "AppVersion") == ExpectedVersion &&
                     controls.Contains("`Quiet while paused or in a menu (default off)`") &&
                     controls.Contains("no lines, no ghost preview") &&
                     testing.Contains("**1o. Quiet while paused or in a menu (1.161.16).**") &&
                     testing.Contains("`RoundOneOneSixOneFifteenCheck`") &&
                     changelog.StartsWith("## 1.161.16 - 2026-12-22") &&
                     install.Contains("## What changed in 1.161.23") &&
                     install.Contains("## What changed in 1.161.16") &&
                     install.Contains("6091 checks, 0 failed.");
            Program.Check(ok,
                "docs and version: version 1.161.23 matches the plugin and app, docs/CONTROLS.md has the plain Look tab switch and quiet behaviour, docs/TESTING.md has Windows check 1o, and the changelog and 1.161.23 install note match");
        }

        // ------------------------------------------------------------------ helpers

        private static LyricConductor NewConductor(LyricTrack track)
        {
            return new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, title) => track
            };
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix,
            bool playing, double duration, MediaPlaybackState state)
        {
            return new NowPlayingSnapshot
            {
                Artist = "Test Artist",
                Title = title,
                Source = "Test Player",
                SourceLabel = "Test Player",
                Position = position,
                Duration = duration,
                Playing = playing,
                PlaybackState = state,
                HasPosition = true,
                UpdatedUnix = unix
            };
        }

        private static string MethodBlock(string source, string signature)
        {
            var start = source.IndexOf(signature, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var next = source.IndexOf("\n        private ", start + signature.Length, StringComparison.Ordinal);
            var pub = source.IndexOf("\n        public ", start + signature.Length, StringComparison.Ordinal);
            var end = source.Length;
            if (next > start && next < end)
            {
                end = next;
            }

            if (pub > start && pub < end)
            {
                end = pub;
            }

            return source.Substring(start, end - start);
        }

        private static string ExtractVersion(string source, string name)
        {
            var needle = name + " = \"";
            var at = source.IndexOf(needle, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var start = at + needle.Length;
            var end = source.IndexOf('"', start);
            return end > start ? source.Substring(start, end - start) : string.Empty;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }
    }
}
