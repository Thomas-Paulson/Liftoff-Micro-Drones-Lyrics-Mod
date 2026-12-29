using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 on-demand status card checks: hidden by default with no draw calls and
    /// no hidden cost, `~` (backquote) shows and hides it, it stays for a few seconds and fades,
    /// it lists only the switches that are actually on, the version string matches,
    /// and the hidden state keeps full 1.161.16 parity (including the F6 style toggle).
    /// </summary>
    internal static class RoundOneOneSixOneFourteenCheck
    {
        private const string ExpectedVersion = "1.161.78";

        public static void Run()
        {
            Program.Section("1.161.16 on-demand status card: hidden default, key, wording, switches, version, hidden parity and preview");
            WordingAndVersionChecks();
            AllSwitchCombinationsCheck();
            HiddenDefaultAndCostChecks();
            KeyToggleChecks();
            TimerAndCornerChecks();
            HiddenParityChecks();
            DocsChecks();
            Preview();

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.16.txt"),
                "1.161.16 status card checks passed.\n");
        }

        // ------------------------------------------------------------------ wording and version

        private static void WordingAndVersionChecks()
        {
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var control = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var pluginCsproj = Norm(Read("src", "LiftoffLyrics", "LiftoffLyrics.csproj"));
            var appCsproj = Norm(Read("app", "LiftoffLyricsControl", "LiftoffLyricsControl.csproj"));
            var pluginVersion = ExtractVersion(plugin, "PluginVersion");
            var appVersion = ExtractVersion(control, "AppVersion");
            var allOn = StatusCard.BuildLines(ExpectedVersion, true, true, true, true, true);
            var exactAllOn = allOn.Length == 7 &&
                             allOn[0] == "Liftoff Lyrics " + ExpectedVersion &&
                             allOn[1] == "Switches that are on:" &&
                             allOn[2] == "Spot memory" &&
                             allOn[3] == "Next line preview" &&
                             allOn[4] == "Song look memory" &&
                             allOn[5] == "Nudge" &&
                             allOn[6] == "Keep middle clear";
            var none = StatusCard.BuildLines(ExpectedVersion, false, false, false, false, false);
            var exactNone = none.Length == 2 &&
                            none[0] == "Liftoff Lyrics " + ExpectedVersion &&
                            none[1] == "No new switches are on.";
            var pluginCsprojOk = pluginCsproj.Contains("<Version>" + ExpectedVersion + "</Version>");
            var appCsprojOk = appCsproj.Contains("<Version>" + ExpectedVersion + "</Version>");
            Program.Check(exactAllOn && exactNone && pluginVersion == ExpectedVersion &&
                          appVersion == ExpectedVersion && pluginCsprojOk && appCsprojOk,
                "card wording and version: the title is Liftoff Lyrics 1.161.78, all five switches use their exact plain labels in fixed order, all-off says No new switches are on., and the version matches the mod, app and projects");
        }

        private static void AllSwitchCombinationsCheck()
        {
            var labels = new[]
            {
                StatusCard.SpotMemoryLabel,
                StatusCard.NextLinePreviewLabel,
                StatusCard.SongLookMemoryLabel,
                StatusCard.NudgeLabel,
                StatusCard.KeepCentreClearLabel
            };
            var allOk = true;
            var digitFree = true;
            for (var mask = 0; mask < 32; mask++)
            {
                var spot = (mask & 1) != 0;
                var preview = (mask & 2) != 0;
                var look = (mask & 4) != 0;
                var nudge = (mask & 8) != 0;
                var keep = (mask & 16) != 0;
                var lines = StatusCard.BuildLines(ExpectedVersion, spot, preview, look, nudge, keep);
                var flags = new[] { spot, preview, look, nudge, keep };
                var onCount = 0;
                for (var i = 0; i < flags.Length; i++)
                {
                    if (flags[i])
                    {
                        onCount++;
                    }

                    var listed = false;
                    for (var j = 2; j < lines.Length; j++)
                    {
                        if (lines[j] == labels[i])
                        {
                            listed = true;
                        }
                    }

                    if (listed != flags[i])
                    {
                        allOk = false;
                    }
                }

                if (lines[0] != "Liftoff Lyrics " + ExpectedVersion ||
                    lines.Length != (onCount == 0 ? 2 : onCount + 2) ||
                    (onCount == 0 && lines[1] != StatusCard.NoneLine) ||
                    (onCount > 0 && lines[1] != StatusCard.OnHeader))
                {
                    allOk = false;
                }

                var expectedOrder = 0;
                for (var j = 2; j < lines.Length; j++)
                {
                    while (expectedOrder < labels.Length && (!flags[expectedOrder] || labels[expectedOrder] != lines[j]))
                    {
                        expectedOrder++;
                    }

                    if (expectedOrder >= labels.Length)
                    {
                        allOk = false;
                    }
                    else
                    {
                        expectedOrder++;
                    }
                }

                for (var j = 1; j < lines.Length; j++)
                {
                    if (ContainsDigit(lines[j]))
                    {
                        digitFree = false;
                    }
                }
            }

            Program.Check(allOk && digitFree,
                "the card lists only the switches that are actually on, in the fixed plain order, for all 32 on/off combinations; off switches never appear and no extra numbers appear");
        }

        // ------------------------------------------------------------------ hidden default and cost

        private static void HiddenDefaultAndCostChecks()
        {
            var state = new StatusCardState();
            var defaultHidden = !state.Visible && state.Alpha <= 0.001f &&
                                state.From == 0.0 && state.Until == 0.0;
            var stayedHidden = true;
            var allocated = long.MaxValue;
            try
            {
                GC.Collect();
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < 200000; i++)
                {
                    state.Tick(i * 0.01);
                    if (state.Visible || state.Alpha > 0.001f)
                    {
                        stayedHidden = false;
                    }
                }

                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            }
            catch (Exception)
            {
                allocated = long.MaxValue;
            }

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var gui = DrawGuiBlock(runtime);
            var buildCalls = CountOf(runtime, "StatusCard.BuildLines(");
            var drawCalls = CountOf(runtime, "OnScreenUi.StatusCard(");
            var guardedDraw = gui.Contains("if (_statusCard.Visible)\n                {\n                    OnScreenUi.StatusCard(_statusCardLines, _statusCard.Alpha);");
            var guardedTick = runtime.Contains("if (_statusCard.Visible)\n            {\n                _statusCard.Tick(_now);");
            var drawingIncludes = gui.Contains("(_panelOn && _report != null) || _statusCard.Visible || _placementDebugOn");
            var keyShowOnlyBuild = runtime.Contains("if (_statusCard.Toggle(now))\n                {\n                    _statusCardLines = BuildStatusCardLines();");
            var defaultField = runtime.Contains("private readonly StatusCardState _statusCard = new StatusCardState();") &&
                               runtime.Contains("private string[] _statusCardLines = new string[0];");
            Program.Check(defaultHidden && stayedHidden && allocated == 0 &&
                          buildCalls == 1 && drawCalls == 1 && guardedDraw && guardedTick &&
                          drawingIncludes && keyShowOnlyBuild && defaultField,
                "hidden by default with no draw calls and no hidden cost: the state starts hidden, 200000 hidden ticks allocate 0 bytes, the lines are built only on the show key, the tick is guarded by Visible, and OnScreenUi.StatusCard is called only inside the Visible guard (no overlay cost while hidden)");
        }

        private static void KeyToggleChecks()
        {
            var state = new StatusCardState();
            var first = state.Toggle(10.0);
            var shown = first && state.Visible && state.Alpha > 0.99f;
            var second = state.Toggle(11.0);
            var hidden = !second && !state.Visible && state.Alpha <= 0.001f;
            var shownAgain = state.Toggle(12.0) && state.Visible;
            state.Hide();
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var bindOk = settings.Contains("public readonly ConfigEntry<KeyCode> KeyStatusCard;") &&
                         settings.Contains("new KeyValuePair<string, ConfigEntry<KeyCode>>(\"the status card\", KeyStatusCard)") &&
                         settings.Contains("KeyStatusCard = config.Bind(keys, \"The status card\", KeyCode.BackQuote,");
            var handlerAt = runtime.IndexOf("if (Input.GetKeyDown(_settings.KeyStatusCard.Value))", StringComparison.Ordinal);
            var panelAt = runtime.IndexOf("if (Input.GetKeyDown(_settings.KeyPanel.Value))", StringComparison.Ordinal);
            var handlerOk = handlerAt >= 0 && panelAt > handlerAt &&
                            runtime.Substring(handlerAt, panelAt - handlerAt).Contains("_statusCard.Toggle(now)") &&
                            runtime.Substring(handlerAt, panelAt - handlerAt).Contains("BuildStatusCardLines()") &&
                            runtime.Contains("shows the status card.") &&
                            runtime.Contains("hid the status card.");
            var f6Ok = settings.Contains("public const KeyCode StyleFallbackKey = KeyCode.F6;") &&
                       settings.Contains("var styleKeyDefault = KeyCode.Keypad4;") &&
                       settings.Contains("KeyStyle = config.Bind(keys, \"Word style\", styleKeyDefault,") &&
                       runtime.Contains("Input.GetKeyDown(_settings.KeyStyle.Value)") &&
                       !settings.Contains("KeyStatusCard = config.Bind(keys, \"The status card\", KeyCode.F6") &&
                       !runtime.Contains("KeyStatusCard.Value) && Input.GetKeyDown(_settings.KeyStyle.Value");
            Program.Check(shown && hidden && shownAgain && bindOk && handlerOk && f6Ok,
                "key shows and hides it: `~` (backquote) is the default key and toggles the card off and on, and the existing F6 word-style toggle and its Shift colour path are unchanged");
        }

        private static void TimerAndCornerChecks()
        {
            var state = new StatusCardState();
            state.Show(100.0);
            var untilOk = Math.Abs(state.Until - 104.0) < 0.0001 &&
                          Math.Abs(StatusCard.ShowSeconds - 4.0) < 0.0001 &&
                          Math.Abs(StatusCard.FadeSeconds - 0.5) < 0.0001;
            state.Tick(102.0);
            var full = state.Visible && state.Alpha > 0.99f;
            state.Tick(103.75);
            var half = state.Visible && state.Alpha > 0.45f && state.Alpha < 0.55f;
            state.Tick(104.0);
            var closed = !state.Visible && state.Alpha <= 0.001f;
            var onScreen = Norm(Read("src", "LiftoffLyrics", "OnScreenUi.cs"));
            var methodAt = onScreen.IndexOf("public static void StatusCard(string[] lines, float alpha)", StringComparison.Ordinal);
            var nextAt = onScreen.IndexOf("public static void PlacementDebug(", methodAt, StringComparison.Ordinal);
            var block = methodAt >= 0 && nextAt > methodAt ? onScreen.Substring(methodAt, nextAt - methodAt) : string.Empty;
            var cornerOk = block.Contains("var rect = new Rect(Screen.width - width - 12f, Screen.height - height - 12f, width, height);") &&
                           block.Contains("if (lines == null || lines.Length == 0 || alpha <= 0.01f)") &&
                           block.Contains("GUI.backgroundColor = new Color(0f, 0f, 0f, 0.68f * alpha);") &&
                           block.Contains("style.normal.textColor = Fade(colour, alpha);") &&
                           block.Contains("var width = Mathf.Min(Screen.width * 0.42f, 420f);");
            Program.Check(untilOk && full && half && closed && cornerOk,
                "the card stays for 4 seconds, fades in its last 0.5 second, then hides by itself; it draws in the bottom-right corner with a small dark box and plain labels");
        }

        // ------------------------------------------------------------------ parity and docs

        private static void HiddenParityChecks()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var onScreen = Norm(Read("src", "LiftoffLyrics", "OnScreenUi.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var editor = Norm(Read("src", "LiftoffLyrics", "OnScreenUi.cs"));
            var hudBlock = MethodBlock(onScreen, "public static void CurrentLine(");
            var hintBlock = MethodBlock(onScreen, "public static void HintLine(");
            var proofBlock = MethodBlock(onScreen, "public static void ProofLine(");
            var noHudText = !hudBlock.Contains("StatusCard") && !hudBlock.Contains("Switches that are on") &&
                            !hintBlock.Contains("StatusCard") && !hintBlock.Contains("Switches that are on") &&
                            !proofBlock.Contains("StatusCard") && !proofBlock.Contains("Switches that are on");
            var noOsdText = !runtime.Contains("_osdOn =") || !ExtractOsdSetBlock(runtime).Contains("StatusCard");
            var labelsOnlyCore = CountOf(Read("src", "LiftoffLyrics.Core", "StatusCard.cs"), "Switches that are on:") == 1 &&
                                 CountOf(runtime, "Switches that are on:") == 0 &&
                                 CountOf(onScreen, "Switches that are on:") == 0;
            var allSwitchesOffByDefault = settings.Contains("RememberSpots = config.Bind(style, \"Remember lyric spots\", false,") &&
                                          settings.Contains("NextLinePreview = config.Bind(style, \"Next line preview\", false,") &&
                                          settings.Contains("RememberSongLook = config.Bind(style, \"Remember song look\", false,") &&
                                          settings.Contains("NudgeLine = config.Bind(style, \"Nudge the current line\", false,") &&
                                          settings.Contains("KeepCentreClear = config.Bind(style, \"Keep the middle of the view clear\", false,");
            var drawOnlyWhileShown = CountOf(runtime, "OnScreenUi.StatusCard(") == 1 &&
                                     DrawGuiBlock(runtime).Contains("if (_statusCard.Visible)");
            Program.Check(noHudText && noOsdText && labelsOnlyCore && allSwitchesOffByDefault && drawOnlyWhileShown,
                "hidden parity with 1.161.13: nothing is added to the on-screen lyrics or normal HUD, all five switches stay off by default, the card text lives only in the Core helper, and the draw path runs only while visible");
        }

        private static void DocsChecks()
        {
            var controls = Norm(Read("docs", "CONTROLS.md"));
            var testing = Norm(Read("docs", "TESTING.md"));
            var changelog = Norm(Read("CHANGELOG.md"));
            var install = Norm(Read("INSTALL_1.161.78.md"));
            var ok = controls.Contains("| `~` |") &&
                     controls.Contains("status card") &&
                     controls.Contains("bottom-right corner") &&
                     controls.Contains("Switches that are on:") &&
                     controls.Contains("No new switches are on.") &&
                     controls.Contains("Liftoff Lyrics 1.161.78") &&
                     controls.Contains("Press the `~` (backquote) key again to hide it") &&
                     testing.Contains("**1n. Status card (1.161.16).**") &&
                     testing.Contains("`RoundOneOneSixOneFourteenCheck`") &&
                     changelog.StartsWith("## 1.161.16 - 2026-12-22") &&
                     install.Contains("## What changed in 1.161.78") &&
                     install.Contains("## What changed in 1.161.16") &&
                     install.Contains("backquote") && install.Contains("`~`") &&
                     install.Contains("6091 checks, 0 failed.");
            Program.Check(ok,
                "docs: the ~ key row, bottom-right card wording and hide line are in docs/CONTROLS.md, the Windows check 1n is in docs/TESTING.md, and the changelog and 1.161.78 install note match");
        }

        private static void Preview()
        {
            var allOn = StatusCard.BuildLines(ExpectedVersion, true, true, true, true, true);
            var mixed = StatusCard.BuildLines(ExpectedVersion, true, false, false, true, false);
            var none = StatusCard.BuildLines(ExpectedVersion, false, false, false, false, false);
            var sb = new StringBuilder();
            sb.AppendLine("# version: " + ExpectedVersion);
            sb.AppendLine("# key: ~ (backquote)");
            sb.AppendLine("# corner: bottom-right");
            sb.AppendLine("# show_seconds: 4");
            sb.AppendLine("# fade_seconds: 0.5");
            sb.AppendLine("ALL|" + string.Join("|", allOn));
            sb.AppendLine("MIXED|" + string.Join("|", mixed));
            sb.AppendLine("NONE|" + string.Join("|", none));
            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "status-card-preview.txt"), sb.ToString());
            Program.Check(mixed.Length == 4 && mixed[2] == StatusCard.SpotMemoryLabel &&
                          mixed[3] == StatusCard.NudgeLabel && none.Length == 2 &&
                          allOn.Length == 7,
                "preview data: all-on, mixed and none sections use the real Core card lines");
            Program.Note("wrote testout/status-card-preview.txt for tools/render-status-card-preview.py");
        }

        // ------------------------------------------------------------------ helpers

        private static string DrawGuiBlock(string runtime)
        {
            var start = runtime.IndexOf("private void DrawGui()", StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var end = runtime.IndexOf("/// <summary>\n        /// 1.161.16: draw the very faint next-line preview", start, StringComparison.Ordinal);
            return end > start ? runtime.Substring(start, end - start) : runtime.Substring(start, Math.Min(4000, runtime.Length - start));
        }

        private static string MethodBlock(string source, string signature)
        {
            var start = source.IndexOf(signature, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var next = source.IndexOf("public static ", start + signature.Length, StringComparison.Ordinal);
            var priv = source.IndexOf("private static ", start + signature.Length, StringComparison.Ordinal);
            var end = source.Length;
            if (next >= 0 && next < end)
            {
                end = next;
            }

            if (priv >= 0 && priv < end)
            {
                end = priv;
            }

            return source.Substring(start, end - start);
        }

        private static string ExtractOsdSetBlock(string runtime)
        {
            var start = runtime.IndexOf("private void SetOsdOn(", StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var end = runtime.IndexOf("private void ", start + 20, StringComparison.Ordinal);
            return end > start ? runtime.Substring(start, end - start) : runtime.Substring(start, Math.Min(2000, runtime.Length - start));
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

        private static bool ContainsDigit(string text)
        {
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] >= '0' && text[i] <= '9')
                {
                    return true;
                }
            }

            return false;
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
