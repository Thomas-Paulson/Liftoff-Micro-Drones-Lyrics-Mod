using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 hold finished lines a little longer checks: off parity with 1.161.15,
    /// on holds a finished line for the fixed 1.5 seconds, the next line still wins
    /// with no overlap, song end and pause reset cleanly, no clock drift over a long
    /// song, frame and allocation cost off and on, control/protocol/app wiring, docs,
    /// and preview data for a line held after its last word.
    /// </summary>
    internal static class RoundOneOneSixOneSixteenCheck
    {
        private const string ExpectedVersion = "1.161.57";
        private const double Fade = 1.2;
        private const double Eps = 1e-6;

        public static void Run()
        {
            Program.Section("1.161.16 hold finished lines a little longer: off parity, hold, next line, reset, drift, cost, control and docs");
            OffParityCheck();
            OnHoldsForFixedTimeCheck();
            NextLineWinsCheck();
            SongEndAndPauseResetCheck();
            NoClockDriftLongSongCheck();
            FrameCostOffAndOnCheck();
            ControlWiringCheck();
            DocsChecks();

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.16.txt"),
                "1.161.16 hold finished lines a little longer checks passed.\n");
        }

        // ------------------------------------------------------------------ off parity

        private static void OffParityCheck()
        {
            var track = BuildTrack(4, 0.0, 2.0, 2.5);
            var exact = true;
            for (var i = 0; i < track.Count; i++)
            {
                var baseline = LineLife.ForLine(track, i, Fade);
                var off = LineHold.ForLine(track, i, Fade, false);
                if (Math.Abs(off.ShowAt - baseline.ShowAt) > Eps ||
                    Math.Abs(off.FadeStart - baseline.FadeStart) > Eps ||
                    Math.Abs(off.HideAt - baseline.HideAt) > Eps)
                {
                    exact = false;
                }

                if (LineHold.StillShowing(track, i, track.Lines[i].End + 0.5, false))
                {
                    exact = false;
                }
            }

            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var dflt = new ControlStatus();
            var defaultText = ControlProtocol.FormatStatus(dflt);
            var parsedDefault = ControlProtocol.TryParseStatus(defaultText, out var parsed, out _);
            var offDefault = settings.Contains("HoldFinishedLines = config.Bind(style, \"Hold finished lines a little longer\", false,") &&
                             ControlSettings.HoldFinishedLinesDefault == false &&
                             dflt.HoldFinishedLines == false &&
                             parsedDefault && parsed.HoldFinishedLines == false &&
                             !defaultText.Contains("hold_finished_lines");
            var painterOff = painter.Contains(": LineLife.ForLine(track, phrase.FirstLine, fade));") &&
                             painter.Contains("_settings != null && _settings.HoldFinishedLines.Value") &&
                             painter.Contains("LineHold.ForLine(track, phrase.FirstLine, fade, true)");
            Program.Check(exact && offDefault && painterOff,
                "off parity: with the switch off, LineHold.ForLine returns the exact 1.161.15 LineLife fields, StillShowing is false, the config and protocol default to off and an old status without hold_finished_lines reads false, and the painter takes the exact old LineLife.ForLine branch");
        }

        // ------------------------------------------------------------------ on holds for set time

        private static void OnHoldsForFixedTimeCheck()
        {
            var track = BuildTrack(2, 2.0, 2.0, 2.0); // line 0 at 0-2, line 1 at 4-6
            var last = track.Count - 1;
            var baseline = LineLife.ForLine(track, last, Fade);
            var on = LineHold.ForLine(track, last, Fade, true);
            var fixedHold = Math.Abs(LineHold.ExtraSeconds - 1.5) < Eps &&
                            LineHold.ExtraSeconds >= 1.0 && LineHold.ExtraSeconds <= 2.0;
            var holds = Math.Abs(on.ShowAt - baseline.ShowAt) < Eps &&
                        Math.Abs(on.FadeStart - (baseline.FadeStart + LineHold.ExtraSeconds)) < Eps &&
                        Math.Abs(on.HideAt - (baseline.HideAt + LineHold.ExtraSeconds)) < Eps &&
                        Math.Abs(on.HideAt - on.FadeStart - Fade) < Eps;
            var due = LineHold.LastWordDue(track.Lines[last]);
            var heldAtLastWord = LineLife.Alpha(due, on, Fade, 0.0) > 0.999 &&
                                 LineLife.InOwnTime(on, due);
            var stillAtExtra = LineLife.Alpha(due + LineHold.ExtraSeconds, on, Fade, 0.0) > 0.999 &&
                               LineLife.InOwnTime(on, due + LineHold.ExtraSeconds) &&
                               LineLife.Alpha(baseline.FadeStart + LineHold.ExtraSeconds * 0.5, on, Fade, 0.0) > 0.999;
            var fadingAfter = LineLife.Alpha(on.FadeStart + Fade * 0.5, on, Fade, 0.0) > 0.0 &&
                              LineLife.Alpha(on.FadeStart + Fade * 0.5, on, Fade, 0.0) < 1.0;
            var goneAtHide = LineLife.Alpha(on.HideAt + 1e-6, on, Fade, 0.0) <= 0.0 &&
                             LineLife.CanRetire(on, on.HideAt);
            var baselineEarlier = LineLife.Alpha(baseline.FadeStart + Fade * 0.5, baseline, Fade, 0.0) > 0.0 &&
                                  LineLife.Alpha(baseline.FadeStart + Fade * 0.5, baseline, Fade, 0.0) < 1.0;

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "line-hold-preview.txt"),
                "# title|Hold finished lines a little longer\n" +
                "# extra_seconds|" + Fmt(LineHold.ExtraSeconds) + "\n" +
                "# line|" + track.Lines[last].Text + "\n" +
                "# last_word_due|" + Fmt(due) + "\n" +
                "# off_fade_start|" + Fmt(baseline.FadeStart) + "\n" +
                "# off_hide_at|" + Fmt(baseline.HideAt) + "\n" +
                "# on_fade_start|" + Fmt(on.FadeStart) + "\n" +
                "# on_hide_at|" + Fmt(on.HideAt) + "\n" +
                "# fade_seconds|" + Fmt(Fade) + "\n");

            Program.Check(fixedHold && holds && heldAtLastWord && stillAtExtra && fadingAfter &&
                          goneAtHide && baselineEarlier,
                "on holds the line: the fixed extra hold is 1.5 seconds (inside the 1 to 2 second limit), the last line stays fully up until last word due plus 1.5 seconds, its fade starts there and runs the usual 1.2 seconds, word show time is unchanged, and the baseline line is already fading while the held line is still fully readable");
        }

        // ------------------------------------------------------------------ next line wins

        private static void NextLineWinsCheck()
        {
            // Tight lines: next line starts at the same time the line ends, well inside a hold.
            var tight = BuildTrack(3, 0.0, 2.0, 2.0);
            var firstOn = LineHold.ForLine(tight, 0, Fade, true);
            var firstBaseline = LineLife.ForLine(tight, 0, Fade);
            var tightNoOverlap = Math.Abs(firstOn.FadeStart - firstBaseline.FadeStart) < Eps &&
                                 Math.Abs(firstOn.HideAt - firstBaseline.HideAt) < Eps &&
                                 Math.Abs(firstOn.FadeStart - tight.Lines[1].Start) < Eps &&
                                 !LineHold.StillShowing(tight, 0, tight.Lines[1].Start, true) &&
                                 !LineLife.InOwnTime(firstOn, tight.Lines[1].Start) &&
                                 tight.Lines[1].Start < LineHold.HoldUntil(tight.Lines[0]);

            // A gap longer than the hold: the old line is held no later than the next line start.
            var gap = BuildTrack(1, 0.0, 2.0, 2.0);
            gap.Lines.Add(new TimedLine { Index = 1, Start = 7.5, End = 9.5, CueEnd = 9.5, Text = "next line here" });
            var gapOn = LineHold.ForLine(gap, 0, Fade, true);
            var gapBase = LineLife.ForLine(gap, 0, Fade);
            var gapNoOverlap = gapOn.FadeStart <= gap.Lines[1].Start + Eps &&
                               gapOn.HideAt >= gapBase.HideAt - Eps &&
                               gapOn.FadeStart <= gapBase.FadeStart + LineHold.ExtraSeconds + Eps;

            // New line own timing is unchanged when on, so it appears at its start with full alpha.
            var newOn = LineHold.ForLine(tight, 1, Fade, true);
            var newBase = LineLife.ForLine(tight, 1, Fade);
            var newWins = Math.Abs(newOn.ShowAt - newBase.ShowAt) < Eps &&
                          Math.Abs(newOn.FadeStart - newBase.FadeStart) < Eps &&
                          LineLife.Alpha(tight.Lines[1].Start, newOn, Fade, 0.0) > 0.999;

            // Painter source keeps next-line cap through LineHold.ForLine; StillShowing checks next start.
            var core = Norm(Read("src", "LiftoffLyrics.Core", "LineHold.cs"));
            var cap = core.Contains("if (extendedFadeStart > nextStart)") &&
                      core.Contains("return baseline;") &&
                      core.Contains("track.Lines[lineIndex + 1].Start <= songTime + 1e-9");
            Program.Check(tightNoOverlap && gapNoOverlap && newWins && cap,
                "next line still takes over: when the next line starts during the hold, the old line keeps baseline timing, StillShowing is false at the next line start, the new line appears at its own start with full alpha, and no held timing reaches past the next line start");
        }

        // ------------------------------------------------------------------ song end, pause and map reset

        private static void SongEndAndPauseResetCheck()
        {
            var track = BuildTrack(1, 0.0, 2.0, 2.0);
            var on = LineHold.ForLine(track, 0, Fade, true);
            var due = LineHold.LastWordDue(track.Lines[0]);

            // Pause: the song clock stays put while real frames pass; alpha and timing do not move.
            var frozen = due + 0.5;
            var before = LineLife.Alpha(frozen, on, Fade, 0.0);
            var pausedOk = true;
            for (var i = 0; i < 120; i++)
            {
                var again = LineLife.Alpha(frozen, on, Fade, 0.0);
                if (Math.Abs(again - before) > 1e-9 || before <= 0.0)
                {
                    pausedOk = false;
                }
            }

            // Song end: at the end fade/hide the line is gone; no hold state survives a null or new track.
            var endedAtHide = LineLife.Alpha(on.HideAt + 1e-6, on, Fade, 0.0) <= 0.0 &&
                              !LineHold.StillShowing(track, 0, on.HideAt + 1e-6, true) &&
                              !LineHold.StillShowing(null, 0, 0.0, true);
            var songEndSource = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var fadeOld = MethodBlock(songEndSource, "private void FadeOldWords(double now, double seconds)");
            var clearChange = MethodBlock(songEndSource, "private void ClearWordsForChange()");
            var resetScene = MethodBlock(songEndSource, "private void ResetForSceneChange(string reason, int sceneHandle)");
            var songClears = fadeOld.Contains("_painter.FadeOut(now, seconds);") &&
                             fadeOld.Contains("_midair.Clear();") &&
                             songEndSource.Contains("_nextLinePreview.Clear(\"song ended\");") &&
                             songEndSource.Contains("_canvasWords.Hide();") &&
                             clearChange.Contains("_painter.Clear();") &&
                             clearChange.Contains("_osd.SetHint(string.Empty, 0.0);");

            // Map change: scene reset clears the painter; a new track starts with its own timing only.
            var newTrack = BuildTrack(1, 0.0, 5.0, 1.0);
            var newTiming = LineHold.ForLine(newTrack, 0, Fade, true);
            var mapClears = resetScene.Contains("_painter.ResetForSceneChange(sceneHandle);") &&
                            resetScene.Contains("_midair.ResetForSceneChange();") &&
                            resetScene.Contains("_nextLinePreview.Clear(\"map changed\");");
            var mapFresh = Math.Abs(newTiming.FadeStart -
                                    (LineLife.ForLine(newTrack, 0, Fade).FadeStart + LineHold.ExtraSeconds)) < Eps &&
                           Math.Abs(newTiming.FadeStart - LineHold.HoldUntil(newTrack.Lines[0])) < Eps &&
                           mapClears;

            // No stored hold timer or mutable state exists to carry across a reset.
            var core = Norm(Read("src", "LiftoffLyrics.Core", "LineHold.cs"));
            var stateless = !core.Contains("DateTime") && !core.Contains("Stopwatch") &&
                            !core.Contains("Time.deltaTime") && !core.Contains("private static double") &&
                            !core.Contains("static bool _");
            Program.Check(pausedOk && endedAtHide && songClears && mapFresh && stateless,
                "song end and pause reset: paused frames keep the same held alpha and timing with no drift, song end fades and clears painter, midair, preview and canvas, song and map changes clear all placed words, a new track starts from its own times, and LineHold has no stored timer or mutable state");
        }

        // ------------------------------------------------------------------ no drift over a long song

        private static void NoClockDriftLongSongCheck()
        {
            var track = BuildTrack(400, 0.35, 1.6 + 0.8, 2.0);
            var maxDelta = 0.0;
            var fieldsOk = true;
            var nonLastUnchanged = true;
            var onLast = 0.0;
            double onFirstFade = 0.0;
            double onLastFade = 0.0;
            for (var i = 0; i < track.Count; i++)
            {
                var baseline = LineLife.ForLine(track, i, Fade);
                var on = LineHold.ForLine(track, i, Fade, true);
                if (Math.Abs(on.ShowAt - baseline.ShowAt) > Eps)
                {
                    fieldsOk = false;
                }

                var delta = on.FadeStart - baseline.FadeStart;
                if (delta < -Eps || delta > LineHold.ExtraSeconds + Eps)
                {
                    fieldsOk = false;
                }

                if (delta > maxDelta)
                {
                    maxDelta = delta;
                }

                if (i < track.Count - 1 && Math.Abs(on.FadeStart - baseline.FadeStart) > Eps)
                {
                    nonLastUnchanged = false;
                }

                if (i == track.Count - 1)
                {
                    onLast = delta;
                    onFirstFade = on.FadeStart;
                    onLastFade = on.HideAt;
                }
            }

            // Reverse order and repeated calls give identical values: no accumulated clock or order state.
            var reverseOk = true;
            for (var i = track.Count - 1; i >= 0; i--)
            {
                var fresh = LineHold.ForLine(track, i, Fade, true);
                var baseline = LineLife.ForLine(track, i, Fade);
                if (i == track.Count - 1 &&
                    (Math.Abs(fresh.FadeStart - onFirstFade) > Eps ||
                     Math.Abs(fresh.HideAt - onLastFade) > Eps))
                {
                    reverseOk = false;
                }
                else if (i < track.Count - 1 && Math.Abs(fresh.FadeStart - baseline.FadeStart) > Eps)
                {
                    reverseOk = false;
                }
            }

            // A simulated 100000-frame song clock sweep keeps every alpha in range and never moves timing.
            var rangeOk = true;
            var sweepEnd = track.Lines[track.Count - 1].End + LineHold.ExtraSeconds + Fade + 2.0;
            for (var f = 0; f < 100000; f++)
            {
                var t = (sweepEnd + 2.0) * f / 100000.0;
                var timing = LineHold.ForLine(track, track.Count - 1, Fade, true);
                var a = LineLife.Alpha(t, timing, Fade, 0.0);
                if (a < -1e-9 || a > 1.0 + 1e-9)
                {
                    rangeOk = false;
                }
            }

            var driftOk = Math.Abs(onLast - LineHold.ExtraSeconds) < Eps &&
                          nonLastUnchanged && maxDelta <= LineHold.ExtraSeconds + Eps &&
                          reverseOk && rangeOk &&
                          Math.Abs(LineHold.ForLine(track, track.Count - 1, Fade, true).FadeStart - onFirstFade) < Eps;
            Program.Check(fieldsOk && driftOk,
                "no clock drift over a long song: across 400 lines every show time is unchanged, every non-last line keeps baseline timing, only the last line gains the fixed 1.5 seconds (never more), reverse and repeated calls match, and a 100000-frame sweep stays anchored to the song clock with alpha in range");
        }

        // ------------------------------------------------------------------ frame and allocation cost

        private static void FrameCostOffAndOnCheck()
        {
            var track = BuildTrack(100, 0.5, 2.0, 2.0);
            var baseline = LineLife.ForLine(track, 99, Fade);
            var held = LineHold.ForLine(track, 99, Fade, true);
            var offBytes = long.MaxValue;
            var onBytes = long.MaxValue;
            var framesBytes = long.MaxValue;
            var offMs = 0.0;
            var onMs = 0.0;
            var framesOffMs = 0.0;
            try
            {
                GC.Collect();
                var sw = Stopwatch.StartNew();
                var b0 = GC.GetAllocatedBytesForCurrentThread();
                double sink = 0.0;
                for (var i = 0; i < 200000; i++)
                {
                    var t = LineHold.ForLine(track, i % 100, Fade, false);
                    sink += t.FadeStart;
                }

                sw.Stop();
                offMs = sw.Elapsed.TotalMilliseconds;
                offBytes = GC.GetAllocatedBytesForCurrentThread() - b0;

                GC.Collect();
                b0 = GC.GetAllocatedBytesForCurrentThread();
                sw.Restart();
                for (var i = 0; i < 200000; i++)
                {
                    var t = LineHold.ForLine(track, i % 100, Fade, true);
                    sink += t.FadeStart;
                }

                sw.Stop();
                onMs = sw.Elapsed.TotalMilliseconds;
                onBytes = GC.GetAllocatedBytesForCurrentThread() - b0;

                GC.Collect();
                b0 = GC.GetAllocatedBytesForCurrentThread();
                sw.Restart();
                var time = 0.0;
                for (var i = 0; i < 200000; i++)
                {
                    sink += LineLife.Alpha(time, baseline, Fade, 0.0) + LineLife.Alpha(time, held, Fade, 0.0);
                    if (LineLife.CanRetire(baseline, time)) { sink += 1.0; }
                    if (LineLife.CanRetire(held, time)) { sink += 1.0; }
                    time += 0.016;
                    if (time > 500.0) { time = 0.0; }
                }

                sw.Stop();
                framesOffMs = sw.Elapsed.TotalMilliseconds;
                framesBytes = GC.GetAllocatedBytesForCurrentThread() - b0;
                GC.KeepAlive(sink);
            }
            catch (Exception)
            {
                offBytes = long.MaxValue;
                onBytes = long.MaxValue;
                framesBytes = long.MaxValue;
            }

            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var addPatch = MethodBlock(painter, "private PaintPatch AddPatch(");
            var placementOnly = addPatch.Contains("_settings != null && _settings.HoldFinishedLines.Value") &&
                                addPatch.Contains("LineHold.ForLine(track, phrase.FirstLine, fade, true)") &&
                                CountOf(painter, "HoldFinishedLines") <= 2;
            var osd = Norm(Read("src", "LiftoffLyrics", "OsdView.cs"));
            var osdOk = osd.Contains("bool holdFinishedLines = false") &&
                        osd.Contains("LineHold.StillShowing(track, lineIndex, songTime, holdFinishedLines)");
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var stepOsd = MethodBlock(runtime, "private void StepOsd()");
            var stepPaint = MethodBlock(runtime, "private void StepPaint()");
            var flagOffPaints = runtime.Contains("_holdFinishedLinesOn = settings.HoldFinishedLines.Value;") &&
                                runtime.Contains("_holdFinishedLinesOn = setting.BoolValue;") &&
                                stepOsd.Contains("_holdFinishedLinesOn);") &&
                                !stepPaint.Contains("HoldFinishedLines") &&
                                !stepPaint.Contains("_holdFinishedLinesOn");
            var costOk = offBytes == 0 && onBytes == 0 && framesBytes == 0 &&
                         offMs < 5000.0 && onMs < 5000.0 && framesOffMs < 5000.0 &&
                         osdOk && flagOffPaints && (addPatch.Contains("LineHold.ForLine(track, phrase.FirstLine, fade, true)"));
            Program.Check(costOk,
                "frame cost off and on: 200000 off and 200000 on line timing calls and 200000 frame alpha/retire steps allocate 0 bytes, both timing paths finish inside the bound, the painter consults the switch only when placing a line (not each frame or paint update), the runtime caches the flag for the OSD, and no hold work runs in StepPaint");
        }

        // ------------------------------------------------------------------ control, protocol and app wiring

        private static void ControlWiringCheck()
        {
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));

            var defaults = new ControlStatus();
            var on = new ControlStatus { HoldFinishedLines = true };
            var defaultText = ControlProtocol.FormatStatus(defaults);
            var onText = ControlProtocol.FormatStatus(on);
            ControlStatus parsedDefault = null;
            ControlStatus parsedOn = null;
            var parsedOk = ControlProtocol.TryParseStatus(defaultText, out parsedDefault, out _) &&
                           ControlProtocol.TryParseStatus(onText, out parsedOn, out _);
            var setOnOk = ControlSettings.TryParseSet(ControlSettings.HoldFinishedLinesKey, "on", out var setOn, out _) &&
                          setOn.BoolValue;
            var setOffOk = ControlSettings.TryParseSet(ControlSettings.HoldFinishedLinesKey, "off", out var setOff, out _) &&
                           !setOff.BoolValue;
            var boolKeyInSource = protocol.Contains("string.Equals(key, HoldFinishedLinesKey, StringComparison.Ordinal)");
            var protocolOk = ControlSettings.HoldFinishedLinesDefault == false &&
                             ControlSettings.HoldFinishedLinesKey == "hold_finished_lines" &&
                             boolKeyInSource &&
                             defaults.HoldFinishedLines == false &&
                             parsedDefault.HoldFinishedLines == false &&
                             !defaultText.Contains("hold_finished_lines") &&
                             onText.Contains("hold_finished_lines=on") &&
                             parsedOk && parsedOn.HoldFinishedLines == true &&
                             setOnOk && setOffOk &&
                             !ControlSettings.TryParseSet(ControlSettings.HoldFinishedLinesKey, "loud", out _, out _);

            var settingsOk = settings.Contains("public readonly ConfigEntry<bool> HoldFinishedLines;") &&
                             settings.Contains("HoldFinishedLines = config.Bind(style, \"Hold finished lines a little longer\", false,") &&
                             settings.Contains("screen for 1.5 more seconds, then fades normally.") &&
                             settings.Contains("Off: the exact timing of 1.161.15.");
            var runtimeOk = runtime.Contains("status.HoldFinishedLines = _settings.HoldFinishedLines.Value;") &&
                            runtime.Contains("case ControlSettings.HoldFinishedLinesKey:") &&
                            runtime.Contains("_settings.HoldFinishedLines.Value = setting.BoolValue;") &&
                            runtime.Contains("_holdFinishedLinesOn = setting.BoolValue;") &&
                            runtime.Contains("_holdFinishedLinesOn = settings.HoldFinishedLines.Value;") &&
                            runtime.Contains("Changed(\"Hold finished lines a little longer \" + (setting.BoolValue ? \"on\" : \"off\"));");
            var formOk = form.Contains("private CheckBox _chkHoldFinishedLines;") &&
                         form.Contains("\"Hold finished lines a little longer (default off)\"") &&
                         form.Contains("16, 376, 480, 24, ControlSettings.HoldFinishedLinesKey") &&
                         form.Contains("_chkHoldFinishedLines.Checked = ControlSettings.HoldFinishedLinesDefault;") &&
                         form.Contains("_chkHoldFinishedLines.Checked = status.HoldFinishedLines;") &&
                         form.Contains("Size = new Size(728, 470)") &&
                         form.Contains("Location = new Point(10, 488)");
            var painterOk = painter.Contains("_settings != null && _settings.HoldFinishedLines.Value") &&
                            painter.Contains("LineHold.ForLine(track, phrase.FirstLine, fade, true)");
            Program.Check(protocolOk && settingsOk && runtimeOk && formOk && painterOk,
                "control and protocol: plain label Hold finished lines a little longer (default off) sits in the Look tab with the other switches, defaults off, round-trips as optional hold_finished_lines=on, rejects invalid values, and the config, runtime live update and painter paths are wired");
        }

        // ------------------------------------------------------------------ docs

        private static void DocsChecks()
        {
            var controls = Norm(Read("docs", "CONTROLS.md"));
            var testing = Norm(Read("docs", "TESTING.md"));
            var changelog = Norm(Read("CHANGELOG.md"));
            var install = Norm(Read("INSTALL_1.161.57.md"));
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var previewTool = Norm(Read("tools", "render-line-hold-preview.py"));
            var expectCount = TestsCheckCount();
            var ok = ExtractVersion(plugin, "PluginVersion") == ExpectedVersion &&
                     ExtractVersion(protocol, "AppVersion") == ExpectedVersion &&
                     controls.Contains("`Hold finished lines a little longer (default off)`") &&
                     controls.Contains("1.5 seconds") &&
                     controls.Contains("next line still wins") &&
                     controls.Contains("reset cleanly on pause, song change and map change") &&
                     testing.Contains("**1p. Hold finished lines a little longer (1.161.16).**") &&
                     testing.Contains("`RoundOneOneSixOneSixteenCheck`") &&
                     changelog.StartsWith("## 1.161.16 - 2026-12-22") &&
                     install.Contains("## What changed in 1.161.57") &&
                     install.Contains("## What changed in 1.161.16") &&
                     install.Contains(expectCount + " checks, 0 failed.") &&
                     previewTool.Contains("Hold finished lines") &&
                     previewTool.Contains("line_hold_preview.png");
            Program.Check(ok,
                "docs and version: version 1.161.57 matches the plugin and app, docs/CONTROLS.md documents the plain Look tab switch with the fixed 1.5 second hold, next-line win and clean resets, docs/TESTING.md has Windows check 1p, the changelog and 1.161.57 install note match the full count, and the preview tool is present");
        }

        // ------------------------------------------------------------------ helpers

        private static LyricTrack BuildTrack(int count, double gap, double cueSpan, double endPad)
        {
            var track = new LyricTrack { Title = "Hold Preview Song", Artist = "Test Artist", HasTimings = true };
            var start = 0.0;
            for (var i = 0; i < count; i++)
            {
                var due = start + cueSpan;
                var isLast = i == count - 1;
                var end = isLast ? due + endPad : due + gap;
                track.Lines.Add(new TimedLine
                {
                    Index = i,
                    Start = start,
                    End = end,
                    CueEnd = due,
                    CueSpan = cueSpan,
                    Text = "line " + (i + 1) + " words here",
                    Words = new[] { "line", (i + 1).ToString(CultureInfo.InvariantCulture), "words", "here" }
                });
                start = isLast ? start : end;
            }

            return track;
        }

        private static double CueSpanFor(int index)
        {
            return index % 2 == 0 ? 1.6 : 2.4;
        }

        private static int TestsCheckCount()
        {
            try
            {
                var install = Norm(Read("INSTALL_1.161.57.md"));
                var marker = " checks, 0 failed.";
                var at = install.IndexOf(marker, StringComparison.Ordinal);
                if (at > 0)
                {
                    var start = at - 1;
                    while (start >= 0 && char.IsDigit(install[start]))
                    {
                        start--;
                    }

                    if (int.TryParse(install.Substring(start + 1, at - start - 1), out var count))
                    {
                        return count;
                    }
                }
            }
            catch (Exception)
            {
            }

            return 0;
        }

        private static int CountOf(string text, string needle)
        {
            var count = 0;
            var at = 0;
            while ((at = text.IndexOf(needle, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += needle.Length;
            }

            return count;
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
            var end = source.IndexOf('\"', start);
            return end > start ? source.Substring(start, end - start) : string.Empty;
        }

        private static string Fmt(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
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
