using System;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.33 flat-screen gameplay pass: one offline check for each fix found in the
    /// normal game view, the on-screen line, placement, presets and the companion app.
    /// </summary>
    internal static class FlatGameplayPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.33 flat-screen gameplay pass");
            FallbackStaysInDistanceRange();
            WrappedRowMovesSurfacePoint();
            OsdBandFollowsPreference();
            CompanionCanPickOffStyle();
            DefaultStyleNameAgrees();
            DiagnosticLogMatchesInApp();
            SurfaceFacesIsLegacyAndHonest();
            OsdStartSettingDocumented();
        }

        private static void FallbackStaysInDistanceRange()
        {
            var min5 = FallbackPlacement.NearDistancesWithin(5.0, 15.0);
            var inside5 = min5.Length > 0 && Math.Abs(min5[0] - 8.0) < 1e-6;
            for (var i = 0; i < min5.Length; i++)
            {
                if (min5[i] < 5.0 - 1e-6 || min5[i] > 15.0 + 1e-6)
                {
                    inside5 = false;
                }
            }

            var min8 = FallbackPlacement.NearDistancesWithin(8.0, 15.0);
            var inside8 = min8.Length == 1 && Math.Abs(min8[0] - 8.0) < 1e-6;

            var min12 = FallbackPlacement.NearDistancesWithin(12.0, 15.0);
            var inside12 = min12.Length == 1 && Math.Abs(min12[0] - 12.0) < 1e-6;

            var painter = Normalize(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var fallback = Between(painter,
                "private bool TryPlaceFallbackWord(Camera cam, WordToken token, string word, WordQueue queue,",
                "for (var tryIndex = 0; tryIndex < 4; tryIndex++)");
            Program.Check(inside5 && inside8 && inside12 &&
                          fallback.Contains("airDistances = FallbackPlacement.NearDistancesWithin(_settings.MinDistance.Value, reach);") &&
                          !fallback.Contains("reach < FallbackPlacement.NearDistance"),
                "1.156.33: the near air fallback always stays inside the configured minimum and maximum placement distance, even with a high minimum or close backup slots");
        }

        private static void WrappedRowMovesSurfacePoint()
        {
            var painter = Normalize(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var place = Between(painter, "private void PlaceRest(",
                "if (page == null || page.IsEmpty)");
            Program.Check(place.Contains("var wrapDown = hit.Up * (float)ReferencePlacement.WrapRowPitch(cap);") &&
                          place.Contains("rest.Point = hit.Point - wrapDown;") &&
                          place.Contains("rest.SurfacePoint = hit.SurfacePoint - wrapDown;") &&
                          !place.Contains("rest.Point = hit.Point - hit.Up * (float)ReferencePlacement.WrapRowPitch(cap);"),
                "1.156.33: a wrapped continuation row moves its surface point with its centre, so hit tests, occlusion and the curve centre stay on that row");
        }

        private static void OsdBandFollowsPreference()
        {
            var aspects = new[] { 4.0 / 3.0, 16.0 / 9.0, 21.0 / 9.0, 9.0 / 16.0 };
            var ok = true;
            for (var i = 0; i < aspects.Length; i++)
            {
                var top = OsdLayout.Fit(1.2, 0.12, 0.5, 60.0, aspects[i], 0.90);
                var bottom = OsdLayout.Fit(1.2, 0.12, 0.5, 60.0, aspects[i], 0.15);
                if (!top.InSafeArea || !top.ClearOfHud ||
                    top.CentreY - top.HeightShare * 0.5 < OsdLayout.HudTop - 1e-9 ||
                    !bottom.InSafeArea || !bottom.ClearOfHud ||
                    bottom.CentreY + bottom.HeightShare * 0.5 > OsdLayout.HudBottom + 1e-9)
                {
                    ok = false;
                }
            }

            var layout = Normalize(Read("src", "LiftoffLyrics.Core", "OsdLayout.cs"));
            Program.Check(ok && layout.Contains("var top = preferredViewportY > 0.5;") &&
                          !layout.Contains("!(preferredViewportY > HudTop)"),
                "1.156.33: an on-screen height preference in the upper half picks the top band, and one in the lower half picks the bottom band, still inside the safe area and clear of the HUD");
        }

        private static void CompanionCanPickOffStyle()
        {
            var hasOff = false;
            for (var i = 0; i < ControlSettings.StyleNames.Length; i++)
            {
                if (ControlSettings.StyleNames[i] == "Off")
                {
                    hasOff = true;
                }
            }

            string style;
            ControlSetting setting;
            string problem;
            var parsedOff = ControlSettings.TryParseStyle("off", out style) && style == "Off";
            var setOff = ControlSettings.TryParseSet(ControlSettings.StyleKey, "Off", out setting, out problem) &&
                         setting.TextValue == "Off";
            var rejected = !ControlSettings.TryParseSet(ControlSettings.StyleKey, "Purple", out setting, out problem) &&
                           problem.Contains("Off");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            Program.Check(hasOff && parsedOff && setOff && rejected &&
                          ControlSettings.StyleDefault == "LED" &&
                          form.Contains("_cmbStyle.Items.AddRange(ControlSettings.StyleNames);") &&
                          Read("tools", "SourceCheck", "Program.cs").Length > 0,
                "1.156.33: the companion app style list and parser accept Off, reject other names with an error that names Off, and keep LED as the default");
        }

        private static void DefaultStyleNameAgrees()
        {
            WorldStyle parsed;
            Program.Check(WorldStyles.DefaultName == ControlSettings.StyleDefault &&
                          WorldStyles.TryParse(WorldStyles.DefaultName, out parsed) && parsed == WorldStyle.Led,
                "1.156.33: the core style default name is LED, the same as the protocol and settings default");
        }

        private static void DiagnosticLogMatchesInApp()
        {
            var status = new ControlStatus { Version = "1.156.33", DiagnosticLog = true };
            var sb = new StringBuilder();
            ControlProtocol.FormatStatus(status, sb);
            ControlStatus read;
            string problem;
            var roundTrip = ControlProtocol.TryParseStatus(sb.ToString(), out read, out problem) &&
                            read.DiagnosticLog;
            var offStatus = new ControlStatus { Version = "1.156.33", DiagnosticLog = false };
            var offText = new StringBuilder();
            ControlProtocol.FormatStatus(offStatus, offText);
            var legacyText = new StringBuilder();
            var lines = offText.ToString().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < lines.Length; i++)
            {
                if (!lines[i].StartsWith("diagnostic_log=", StringComparison.Ordinal))
                {
                    legacyText.AppendLine(lines[i]);
                }
            }

            var offReads = offText.ToString().Contains("diagnostic_log=off") &&
                           ControlProtocol.TryParseStatus(legacyText.ToString(), out read, out problem) &&
                           !read.DiagnosticLog;
            ControlSetting setting;
            var commandOk = ControlSettings.TryParseSet(ControlSettings.DiagnosticLogKey, "on", out setting, out problem) &&
                            setting.IsBool && setting.BoolValue;

            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var protocol = Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs");
            Program.Check(roundTrip && offReads && commandOk &&
                          form.Contains("Diagnostic log (default off; adds detail for 120 s)") &&
                          form.Contains("ControlSettings.DiagnosticLogKey") &&
                          form.Contains("_chkDiagnosticLog.Checked = status.DiagnosticLog;") &&
                          runtime.Contains("case ControlSettings.DiagnosticLogKey:") &&
                          runtime.Contains("SetDiagnosticLog(setting.BoolValue);") &&
                          runtime.Contains("SetDiagnosticLog(!_diagnostic.Active);") &&
                          runtime.Contains("status.DiagnosticLog = _diagnostic.Active;") &&
                          protocol.Contains("public const string DiagnosticLogKey = \"diagnostic_log\";") &&
                          protocol.Contains("Line(sb, \"diagnostic_log\", BoolText(status.DiagnosticLog));"),
                "1.156.33: the companion app has the Diagnostic log switch, sends diagnostic_log, and the mod runs the same 120 s session as F2 and reports its live state back");
        }

        private static void SurfaceFacesIsLegacyAndHonest()
        {
            var form = Normalize(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var settings = Normalize(Read("src", "LiftoffLyrics", "Settings.cs"));
            var runtime = Normalize(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var settingsDoc = Normalize(Read("SETTINGS.md"));
            Program.Check(!form.Contains("_chkFaces") &&
                          !form.Contains("Surface words face the player") &&
                          settings.Contains("Legacy setting kept for old configs. It has no effect") &&
                          settingsDoc.Contains("no effect; legacy setting kept for old configs") &&
                          runtime.Contains("case ControlSettings.SurfaceFacesKey:"),
                "1.156.33: the dead surface-turn setting is no longer offered as a live app switch, docs and config say it is a legacy no-effect key, and old configs still load it");
        }

        private static void OsdStartSettingDocumented()
        {
            var settingsDoc = Normalize(Read("SETTINGS.md"));
            var runtime = Normalize(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            Program.Check(settingsDoc.Contains("| On-screen lyrics at start | 1 - General | on or off | false (off: starts hidden; on: starts shown) |") &&
                          !settingsDoc.Contains("On-screen lyrics at start | 1 - General | on or off | false (no effect") &&
                          runtime.Contains("_osdOn = settings.OsdOnStart.Value;"),
                "1.156.33: SETTINGS.md says On-screen lyrics at start really starts the on-screen line hidden or shown, matching the runtime");
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(parts));
        }

        private static string Normalize(string text)
        {
            return text.Replace("\r\n", "\n");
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
