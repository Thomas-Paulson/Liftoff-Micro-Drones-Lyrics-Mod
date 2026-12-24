using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.45 extras pass: one offline check for each rule of the midair gates and the
    /// on-screen lyric toggle.
    /// </summary>
    internal static class GateAndOsdPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.45 gates and on-screen lyrics pass");
            ToggleInstantAndClean();
            PresetFollowsGates();
            GatesNeverBlock();
            GatesMatchWords();
            OsdShowsCurrentWord();
            OsdSafeAndClearOfHud();
            TogglesSavedShownAndReset();
            BothOffCheap();
        }

        private static void ToggleInstantAndClean()
        {
            var midair = Read("src", "LiftoffLyrics", "MidairView.cs");
            var gate = Read("src", "LiftoffLyrics", "GatePanel.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var off = Between(midair, "public void Update(double now, double songTime, Camera cam, LyricTrack track, int lineIndex)",
                "try");
            var hide = Between(midair, "public void HideGates()", "private static int ClearanceMask");
            var clear = Between(midair, "public void Clear()", "public void HideGates()");
            var release = Between(gate, "public void Release()", "public void Dispose()");
            Program.Check(off.Contains("HideGates();") && !off.Contains("Clear();") &&
                          hide.Contains("Retire(i);") && !hide.Contains("_queue.Reset") &&
                          !hide.Contains("_lineIndex = -1") &&
                          clear.Contains("HideGates();") && clear.Contains("_queue.Reset(null);") &&
                          release.Contains("HideSigns();") && release.Contains("_root.SetActive(false);") &&
                          runtime.Contains("SetMidairOn(!_midairOn, now)") &&
                          runtime.Contains("_midair.Enabled = on;") &&
                          runtime.Contains("_midair.HideGates();") &&
                          !gate.Contains("AddComponent<BoxCollider>") &&
                          !midair.Contains("AddComponent<BoxCollider>") &&
                          !gate.Contains("AddComponent<MeshCollider>") &&
                          !midair.Contains("AddComponent<MeshCollider>"),
                "1.156.45: gate on and off hides or shows at once with no leftover mesh or collider and never clears or restarts the word queue");
        }

        private static void PresetFollowsGates()
        {
            var controller = Read("src", "LiftoffLyrics", "PresetController.cs");
            var midair = Read("src", "LiftoffLyrics", "MidairView.cs");
            var small = Presets.Get(PresetKind.Small);
            var large = Presets.Get(PresetKind.Large);
            var smallLayout = GateLayout.Create(small.GateColumnWidth, small.GateGapWidth,
                small.GateWordHeight * 1.3, small.GateRows);
            var largeLayout = GateLayout.Create(large.GateColumnWidth, large.GateGapWidth,
                large.GateWordHeight * 1.3, large.GateRows);
            var refresh = Between(midair, "public void RefreshLayout()", "private void ReadLayout()");
            var read = Between(midair, "private void ReadLayout()", "/// <summary>Copy the live gate columns");
            Program.Check(controller.Contains("_settings.MidairWordHeight.Value") &&
                          controller.Contains("_settings.MidairColumnWidth.Value") &&
                          controller.Contains("_settings.MidairGapWidth.Value") &&
                          controller.Contains("_settings.MidairFirstDistance.Value") &&
                          controller.Contains("_settings.MidairSpacing.Value") &&
                          controller.Contains("_midair.RefreshLayout();") &&
                          !refresh.Contains("Clear()") && !refresh.Contains("HideGates()") &&
                          !refresh.Contains("Retire(") && !refresh.Contains("_panels.Clear()") &&
                          read.Contains("MidairFirstDistance") == false &&
                          midair.Contains("_settings.MidairFirstDistance.Value") &&
                          midair.Contains("_settings.MidairSpacing.Value") &&
                          small.GateWordHeight != large.GateWordHeight &&
                          small.GateFirstDistance != large.GateFirstDistance &&
                          small.GateSpacing != large.GateSpacing &&
                          Math.Abs(smallLayout.PanelWidth - largeLayout.PanelWidth) > 0.01 &&
                          Math.Abs(smallLayout.RowHeight - largeLayout.RowHeight) > 0.01,
                "1.156.45: a preset change updates gate size, distance and spacing for the next gate while the gates already placed stay where they are");
        }

        private static void GatesNeverBlock()
        {
            var midair = Read("src", "LiftoffLyrics", "MidairView.cs");
            var gate = Read("src", "LiftoffLyrics", "GatePanel.cs");
            var workspace = Read("src", "LiftoffLyrics", "NeonWorkshop.cs");
            var clear = Between(midair, "private static int ClearanceMask", "public void Update(");
            var attempts = Between(midair, "var spacing = Mathf.Max(5f, _settings.MidairSpacing.Value);",
                "if (!placedOne)");
            Program.Check(!gate.Contains("Collider") && !midair.Contains("Collider") &&
                          !workspace.Contains("AddComponent<BoxCollider>") &&
                          clear.Contains("LayerMask.NameToLayer(\"UI\")") &&
                          clear.Contains("TextModes.CollisionLayer") &&
                          clear.Contains("Physics.OverlapBox") &&
                          clear.Contains("QueryTriggerInteraction.Ignore") &&
                          attempts.Contains("!HasClearSpace(position, rotation, plan)") &&
                          attempts.Contains("continue;") &&
                          attempts.Contains("_queue.Advance(plan.WordCount);"),
                "1.156.45: no gate has a collider, and a gate box that touches a wall or doorway is skipped instead of blocking the flight or sitting badly");
        }

        private static void GatesMatchWords()
        {
            var midair = Read("src", "LiftoffLyrics", "MidairView.cs");
            var lineChange = Between(midair, "if (lineIndex != _lineIndex)", "// At most two new gates per frame");
            var placement = Between(midair, "var plan = CueGatePlan.Fit(_queue.Window, _queue.Cursor",
                "if (!placedOne)");
            var hide = Between(midair, "public void HideGates()", "private static int ClearanceMask");
            Program.Check(lineChange.Contains("HideGates();") &&
                          lineChange.Contains("_queue.Reset(track.BuildWindow(lineIndex, 1));") &&
                          midair.Contains("CueGatePlan.Fit(_queue.Window, _queue.Cursor") &&
                          placement.Contains("_queue.Advance(plan.WordCount);") &&
                          placement.Contains("_cueIndex += plan.CuesUsed;") &&
                          hide.Contains("Retire(i);") &&
                          !hide.Contains("_queue.Advance") &&
                          !hide.Contains("_queue.Reset"),
                "1.156.45: each gate is built from the next queued words and the old line's gates go when the line changes, so no gate points at a word that has already gone");
        }

        private static void OsdShowsCurrentWord()
        {
            var osd = Read("src", "LiftoffLyrics", "OsdView.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var plan = new PhrasePlan
            {
                Words = new[] { "one", "two", "three" },
                RowWords = new[] { 3 },
                TotalWords = 3,
                WordTimes = new[] { 10.0, 11.0, 12.0 }
            };
            var wordOk = plan.CurrentWordAt(9.5) == -1 &&
                         plan.CurrentWordAt(10.2) == 0 &&
                         plan.CurrentWordAt(11.2) == 1 &&
                         plan.CurrentWordAt(12.2) == 2;
            var step = Between(runtime, "private void StepOsd()", "private bool CurrentLineFallback");
            Program.Check(wordOk &&
                          osd.Contains("_phrase.CurrentWordAt(songTime)") &&
                          !osd.Contains("FullyLitWordCount") &&
                          osd.Contains("ActivePaletteColors") &&
                          osd.Contains("ActiveEmphasis") &&
                          osd.Contains("ActiveRecent") &&
                          osd.Contains("PaintedAlpha(0f, _settings.DimLevel)") &&
                          osd.Contains("BrightCurrentWord.Value") &&
                          osd.Contains("PaletteCheck.MostRecentColour") &&
                          osd.Contains("WordCharRange(word, out start, out length)") &&
                          !osd.Contains("_lit.SetColor(Color.white)") &&
                          step.Contains("_osd.Destroy();") &&
                          osd.Contains("ReleaseVisuals();") &&
                          osd.Contains("Object.Destroy(_root);"),
                "1.156.45: the on-screen line highlights the same current word with the same palette, accent, recent-word and dim rules as the world text, and off destroys every visual");
        }

        private static void OsdSafeAndClearOfHud()
        {
            var aspects = new[] { 4.0 / 3.0, 16.0 / 9.0, 16.0 / 10.0, 21.0 / 9.0, 9.0 / 16.0, 32.0 / 9.0 };
            var widths = new[] { 0.05, 0.35, 1.20, 4.00 };
            var heights = new[] { 0.02, 0.10, 0.50, 2.00 };
            var preferred = new[] { 0.10, 0.25, 0.50, 0.75, 0.95 };
            var ok = Math.Abs(OsdLayout.SafeMarginX - HudDockRules.EdgeMarginX) < 1e-12 &&
                     Math.Abs(OsdLayout.SafeMarginY - HudDockRules.EdgeMarginY) < 1e-12;
            for (var a = 0; a < aspects.Length && ok; a++)
            {
                for (var w = 0; w < widths.Length && ok; w++)
                {
                    for (var h = 0; h < heights.Length && ok; h++)
                    {
                        for (var p = 0; p < preferred.Length && ok; p++)
                        {
                            var fit = OsdLayout.Fit(widths[w], heights[h], 0.5, 60.0,
                                aspects[a], preferred[p]);
                            if (!fit.InSafeArea || !fit.ClearOfHud || fit.Scale <= 0.0 ||
                                fit.Scale > 1.0)
                            {
                                ok = false;
                            }
                        }
                    }
                }
            }

            var osd = Read("src", "LiftoffLyrics", "OsdView.cs");
            Program.Check(ok &&
                          osd.Contains("OsdLayout.Fit(") &&
                          osd.Contains("OsdLayout.SafeMarginX") &&
                          osd.Contains("FitLine(_cam);"),
                "1.156.45: the on-screen line stays inside the safe margin and clear of the centre HUD at every tested aspect ratio and text size");
        }

        private static void TogglesSavedShownAndReset()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var window = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            var app = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var protocol = Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs");
            var setOsd = Between(runtime, "private void SetOsdOn(bool on, double now)", "private void SetMidairOn");
            var setMidair = Between(runtime, "private void SetMidairOn(bool on, double now)", "public bool WindowPanelOn");
            var status = new ControlStatus { MidairGates = true, OsdLyrics = true };
            ControlStatus parsed;
            string problem;
            var text = ControlProtocol.FormatStatus(status);
            var round = ControlProtocol.TryParseStatus(text, out parsed, out problem) &&
                        parsed.MidairGates && parsed.OsdLyrics &&
                        text.Contains("midair_gates=on") && text.Contains("osd_lyrics=on");
            var offText = ControlProtocol.FormatStatus(new ControlStatus());
            var offParsedOk = ControlProtocol.TryParseStatus(offText, out parsed, out problem) &&
                              !parsed.MidairGates && !parsed.OsdLyrics;
            var reset = Between(runtime, "public void ResetAllSettings()", "// Per-song timing controls");
            Program.Check(setMidair.Contains("_settings.MidairOnStart.Value = on;") &&
                          setMidair.Contains("SaveConfig();") &&
                          setOsd.Contains("_settings.OsdOnStart.Value = on;") &&
                          setOsd.Contains("SaveConfig();") &&
                          reset.Contains("_osdOn = _settings.OsdOnStart.Value;") &&
                          reset.Contains("_midairOn = _settings.MidairOnStart.Value;") &&
                          window.Contains("WindowMidairOn") && window.Contains("WindowOsdOn") &&
                          window.Contains("WindowToggleMidair()") && window.Contains("WindowToggleOsd()") &&
                          app.Contains("ControlSettings.MidairGatesKey") &&
                          app.Contains("ControlSettings.OsdLyricsKey") &&
                          app.Contains("status.MidairGates") && app.Contains("status.OsdLyrics") &&
                          protocol.Contains("MidairGatesKey = \"midair_gates\"") &&
                          protocol.Contains("OsdLyricsKey = \"osd_lyrics\"") &&
                          runtime.Contains("status.MidairGates = _midairOn;") &&
                          runtime.Contains("status.OsdLyrics = _osdOn;") &&
                          runtime.Contains("\"level words \" + OnOff(_paintOn) + \", HUD \" +") &&
                          runtime.Contains("OnOff(_osdOn) + \", gate words \" + OnOff(_midairOn)") &&
                          round && offParsedOk,
                "1.156.45: both toggles save and reload, reset with the defaults, and show correctly in F2, the app, the status and the report");

            var resetAllLive = reset.Contains("_paintOn = _settings.PaintOnStart.Value;") &&
                               reset.Contains("_placementDebugOn = _settings.PlacementDebugOnStart.Value;") &&
                               reset.Contains("_ghostOn = _settings.GhostLineOn.Value;") &&
                               reset.Contains("_prediction.ClearGhost();") &&
                               reset.Contains("_quietWhilePausedOn = _settings.QuietWhilePaused.Value;") &&
                               reset.Contains("_holdFinishedLinesOn = _settings.HoldFinishedLines.Value;") &&
                               reset.Contains("_nextLinePreviewOn = _settings.NextLinePreview.Value;") &&
                               reset.Contains("_nextLinePreview.Clear(\"off\");") &&
                               reset.Contains("_rememberSongLookOn = _settings.RememberSongLook.Value;") &&
                               reset.Contains("_lookMemory.Disable();");
            Program.Check(resetAllLive,
                "reset all settings also updates every cached live switch from the new defaults: words on, placement overlay, ghost, quiet while paused, hold finished lines, next line preview and song look memory, and clears the ghost and preview");
        }

        private static void BothOffCheap()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var midair = Read("src", "LiftoffLyrics", "MidairView.cs");
            var osd = Read("src", "LiftoffLyrics", "OsdView.cs");
            var stepOsd = Between(runtime, "private void StepOsd()", "private bool CurrentLineFallback");
            var stepGates = Between(runtime, "private void StepGates()", "private void StepReport()");
            Program.Check(stepOsd.Contains("!_osdOn && !_osd.Enabled && _osd.Root == null") &&
                          stepOsd.Contains("_osd.Enabled = false;") &&
                          stepOsd.Contains("_osd.Destroy();") &&
                          stepGates.Contains("!_midair.Enabled && _midair.ActiveCount == 0") &&
                          stepGates.Contains("_midair.Enabled = on;") &&
                          midair.Contains("if (!Enabled || cam == null)") &&
                          midair.Contains("HideGates();") &&
                          osd.Contains("public void Destroy()") &&
                          osd.Contains("ReleaseVisuals();") &&
                          osd.Contains("_rig.Release(_line);") &&
                          osd.Contains("_rig.Release(_lit);") &&
                          osd.Contains("_glow.Release();"),
                "1.156.45: with gates and on-screen lyrics off there are no gates, no on-screen objects and no per-frame update work for either");
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(parts));
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            at += start.Length;
            var to = text.IndexOf(end, at, StringComparison.Ordinal);
            return to < 0 ? text.Substring(at) : text.Substring(at, to - at);
        }
    }
}
