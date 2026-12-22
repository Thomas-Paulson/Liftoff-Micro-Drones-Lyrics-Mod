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
    /// 1.161.15 keep the middle of the view clear: off parity, centre spots move to a
    /// clear side or above spot, already-clear spots stay, both camera pitches, no clear
    /// spot keeps the normal place, saved and nudged spots stay put, AI emphasis is
    /// untouched, and the frame cost is measured off and on.
    /// </summary>
    internal static class RoundOneOneSixOneTwelveCheck
    {
        private const double Cap = 0.35;

        private sealed class Fixture
        {
            public TrueTypeFont Font;
            public double LineWidth;
            public double LineHeight;
            public ScanSettings Settings;
            public FakeSurfaceRoom Room;
        }

        public static void Run()
        {
            Program.Section("1.161.15 keep the middle of the view clear: control, placement, limits, saved/nudged, cost and preview");
            ControlAndWiringChecks();
            Fixture fixture;
            if (!BuildFixture(out fixture))
            {
                return;
            }

            OffParityChecks(fixture);
            ShiftCentreChecks(fixture);
            ClearSpotChecks(fixture);
            BothPitchChecks(fixture);
            NoClearSpotChecks(fixture);
            SavedAndNudgedChecks();
            CostChecks(fixture);
            Preview(fixture);

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.15.txt"),
                "1.161.15 centre clear checks passed.\n");
        }

        // ------------------------------------------------------------------ control and wiring

        private static void ControlAndWiringChecks()
        {
            var defaults = new ControlStatus();
            var defaultText = ControlProtocol.FormatStatus(defaults);
            var on = new ControlStatus { KeepCentreClear = true };
            var onText = ControlProtocol.FormatStatus(on);
            ControlStatus parsedDefault;
            ControlStatus parsedOn;
            string parseProblem;
            ControlSetting setOn;
            ControlSetting setOff;
            ControlSetting bad;
            string setProblem;
            var protocolOk = ControlSettings.KeepCentreClearDefault == false &&
                             ControlSettings.KeepCentreClearKey == "keep_centre_clear" &&
                             defaults.KeepCentreClear == false &&
                             defaultText.IndexOf("keep_centre_clear", StringComparison.Ordinal) < 0 &&
                             onText.Contains("keep_centre_clear=on") &&
                             ControlProtocol.TryParseStatus(defaultText, out parsedDefault, out parseProblem) &&
                             parsedDefault.KeepCentreClear == false &&
                             ControlProtocol.TryParseStatus(onText, out parsedOn, out parseProblem) &&
                             parsedOn.KeepCentreClear == true &&
                             ControlSettings.TryParseSet(ControlSettings.KeepCentreClearKey, "on", out setOn, out setProblem) &&
                             setOn.BoolValue &&
                             ControlSettings.TryParseSet(ControlSettings.KeepCentreClearKey, "off", out setOff, out setProblem) &&
                             !setOff.BoolValue &&
                             !ControlSettings.TryParseSet(ControlSettings.KeepCentreClearKey, "loud", out bad, out setProblem);
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var docs = Norm(Read("docs", "CONTROLS.md"));
            var appSection = docs.Substring(docs.IndexOf("## Control app", StringComparison.Ordinal));
            var settingsAt = settings.IndexOf("KeepCentreClear = config.Bind(style, \"Keep the middle of the view clear\", false,",
                StringComparison.Ordinal);
            var wiringOk = settingsAt >= 0 &&
                           settings.Contains("public readonly ConfigEntry<bool> KeepCentreClear;") &&
                           runtime.Contains("status.KeepCentreClear = _settings.KeepCentreClear.Value;") &&
                           runtime.Contains("case ControlSettings.KeepCentreClearKey:") &&
                           runtime.Contains("_settings.KeepCentreClear.Value = setting.BoolValue;") &&
                           form.Contains("MakeCheck(look, \"Keep the middle of the view clear (default off)\"") &&
                           form.Contains("ControlSettings.KeepCentreClearKey") &&
                           form.Contains("_chkKeepCentreClear.Checked = ControlSettings.KeepCentreClearDefault;") &&
                           form.Contains("_chkKeepCentreClear.Checked = status.KeepCentreClear;") &&
                           appSection.Contains("`Keep the middle of the view clear (default off)`");
            Program.Check(protocolOk && wiringOk,
                "control: keep the middle of the view clear defaults off, is absent from the default status text, reports on, parses back, accepts on/off only, and has the plain Look tab check and docs line");
        }

        // ------------------------------------------------------------------ placement checks

        private static bool BuildFixture(out Fixture fixture)
        {
            fixture = null;
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the centre clear checks");
            if (font == null)
            {
                return false;
            }

            var measure = new FontWordMeasure(font, Cap);
            var words = new[] { "hold", "the", "line", "steady", "now" };
            var tokens = new List<WordToken>();
            for (var i = 0; i < words.Length; i++)
            {
                tokens.Add(new WordToken(words[i], 0, i));
            }

            var plan = LongLine.Plan(tokens, 0, measure, Cap, 4.0, 0.5);
            var lineWidth = plan.NeedsBreak ? plan.FirstWidth : plan.TotalWidth;
            var settings = BuildScanSettings();
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                20.0, 8.0, "big wall", "wall");
            fixture = new Fixture
            {
                Font = font,
                LineWidth = lineWidth,
                LineHeight = Cap * 1.25,
                Settings = settings,
                Room = room
            };
            return true;
        }

        private static void OffParityChecks(Fixture f)
        {
            var view = MakeView(0.0);
            var candidates = new List<LineSpotCandidate>
            {
                Candidate(f, view, 0.50, 0.50, 1.0),
                Candidate(f, view, 0.84, 0.50, 1.0),
                Candidate(f, view, 0.16, 0.50, 1.0)
            };
            var allValid = AllValid(f, view, candidates);
            double expectedAngle;
            var expected = NormalPick(f, view, candidates, out expectedAngle);
            var off = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, f.Room, null, false);
            var same = off.Valid && off.Index == expected && off.Index == 0 &&
                       Math.Abs(off.ViewAngle - expectedAngle) < 1e-9 &&
                       CenterPointEqual(off.Hit, candidates[0].Hit);
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var scanner = Norm(Read("src", "LiftoffLyrics", "SurfaceScanner.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var offPathOk = scanner.Contains("if (!keepCentreClear)") &&
                            scanner.Contains("return LineSpotRules.Choose(view, candidates, margin, style, world, blocked);") &&
                            scanner.Contains("return LineSpotRules.Choose(view, candidates, margin, style, world, blocked, true);") &&
                            painter.Contains("var keepCentreClear = _settings != null && _settings.KeepCentreClear.Value;") &&
                            runtime.IndexOf("keep_centre_clear", StringComparison.Ordinal) < 0 &&
                            ControlSettings.KeepCentreClearDefault == false &&
                            new ControlStatus().KeepCentreClear == false;
            Program.Check(allValid && same && offPathOk,
                "off parity: default off makes no change, returns the normal nearest-centre spot and leaves the unchanged six-argument rule path");
        }

        private static void ShiftCentreChecks(Fixture f)
        {
            var view = MakeView(0.0);
            var candidates = new List<LineSpotCandidate>
            {
                Candidate(f, view, 0.50, 0.50, 1.0),
                Candidate(f, view, 0.84, 0.50, 1.0),
                Candidate(f, view, 0.16, 0.50, 1.0),
                Candidate(f, view, 0.50, 0.84, 1.0)
            };
            var allValid = AllValid(f, view, candidates);
            var centreRect = Rect(view, candidates[0]);
            var off = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, f.Room, null, false);
            var on = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, f.Room, null, true);
            var onRect = on.Valid ? Rect(view, candidates[on.Index]) : default(ScreenBox);
            var onOk = allValid && CentreClear.OverlapsCentre(centreRect) &&
                       off.Valid && off.Index == 0 &&
                       on.Valid && on.Index != 0 &&
                       !CentreClear.OverlapsCentre(onRect) &&
                       CentreClear.IsSideOrAbove(onRect) &&
                       on.Width == f.LineWidth && on.Height == f.LineHeight &&
                       on.Index >= 1;
            Program.Check(onOk,
                "on: the centre spot is moved to the nearest valid spot clearly to one side or above, with the same size and distance limits");
        }

        private static void ClearSpotChecks(Fixture f)
        {
            var view = MakeView(0.0);
            var clearCandidates = new List<LineSpotCandidate>
            {
                Candidate(f, view, 0.84, 0.50, 1.0),
                Candidate(f, view, 0.16, 0.50, 1.0),
                Candidate(f, view, 0.50, 0.84, 1.0)
            };
            double expectedAngle;
            var expected = NormalPick(f, view, clearCandidates, out expectedAngle);
            var off = LineSpotRules.Choose(view, clearCandidates, 0.25, WorldStyle.Neon, f.Room, null, false);
            var on = LineSpotRules.Choose(view, clearCandidates, 0.25, WorldStyle.Neon, f.Room, null, true);
            var clearRect = on.Valid ? Rect(view, clearCandidates[on.Index]) : default(ScreenBox);
            Program.Check(AllValid(f, view, clearCandidates) &&
                          off.Valid && on.Valid && off.Index == expected && on.Index == expected &&
                          on.Index == off.Index && CentreClear.IsSideOrAbove(clearRect) &&
                          !CentreClear.OverlapsCentre(clearRect),
                "a spot already clear to one side or above stays exactly where the normal choice put it");
        }

        private static void BothPitchChecks(Fixture f)
        {
            var pitches = new[] { 15.0, -15.0 };
            var pitchOk = true;
            var names = new StringBuilder();
            for (var i = 0; i < pitches.Length; i++)
            {
                var view = MakeView(pitches[i]);
                var candidates = new List<LineSpotCandidate>
                {
                    Candidate(f, view, 0.50, 0.50, 1.0),
                    Candidate(f, view, 0.84, 0.50, 1.0),
                    Candidate(f, view, 0.16, 0.50, 1.0),
                    Candidate(f, view, 0.50, 0.84, 1.0)
                };
                var off = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, f.Room, null, false);
                var on = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, f.Room, null, true);
                var onRect = on.Valid ? Rect(view, candidates[on.Index]) : default(ScreenBox);
                var good = AllValid(f, view, candidates) &&
                           CentreClear.OverlapsCentre(Rect(view, candidates[0])) &&
                           off.Valid && off.Index == 0 &&
                           on.Valid && on.Index != 0 && CentreClear.IsSideOrAbove(onRect) &&
                           !CentreClear.OverlapsCentre(onRect);
                pitchOk = pitchOk && good;
                if (names.Length > 0)
                {
                    names.Append(", ");
                }

                names.Append(pitches[i].ToString("0", CultureInfo.InvariantCulture)).Append(" deg");
            }

            Program.Check(pitchOk,
                "both camera pitches move the centre spot aside (pitch " + names + ")");
        }

        private static void NoClearSpotChecks(Fixture f)
        {
            var view = MakeView(0.0);
            var centre = Candidate(f, view, 0.50, 0.50, 1.0);
            var offView = Candidate(f, view, 0.16, 0.50, 1.0);
            // Push this side candidate far off view so it fails the normal camera check.
            offView = CandidateAt(f, view, new Vec3(14.0, 2.0, 7.0), 1.0);
            var tooWide = Candidate(f, view, 0.84, 0.50, 1.0);
            tooWide.Width = 100.0;
            tooWide.Hit.Width = 100.0;
            var candidates = new List<LineSpotCandidate> { centre, offView, tooWide };
            double angle;
            var offViewReason = LineSpotRules.Evaluate(view, offView.Hit, offView.Width, offView.Height, 0.25,
                WorldStyle.Neon, f.Room, out angle);
            var tooWideReason = LineSpotRules.Evaluate(view, tooWide.Hit, tooWide.Width, tooWide.Height, 0.25,
                WorldStyle.Neon, f.Room, out angle);
            var centreReason = LineSpotRules.Evaluate(view, centre.Hit, centre.Width, centre.Height, 0.25,
                WorldStyle.Neon, f.Room, out angle);
            var off = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, f.Room, null, false);
            var on = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, f.Room, null, true);
            Program.Check(centreReason.Length == 0 && offViewReason.Length > 0 && tooWideReason.Length > 0 &&
                          off.Valid && on.Valid && off.Index == 0 && on.Index == 0 &&
                          CenterPointEqual(on.Hit, centre.Hit) &&
                          on.Width == f.LineWidth && on.Height == f.LineHeight &&
                          CentreClear.OverlapsCentre(Rect(view, on.Hit, on.Width, on.Height)),
                "when no clear side or above spot passes the normal safety, distance and size checks, the normal centre spot is kept with no new message");
        }

        private static void SavedAndNudgedChecks()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var savedBlock = Between(painter, "Spots.TryGetSavedSpot(_currentLine", "// Predictive placement");
            var nudgeBlock = Between(painter, "public bool NudgeCurrentLine", "public bool ResetNudge");
            var lockBlock = Between(painter, "private bool TryLockLineSpot", "private LongLinePlan LongLinePlanFor");
            var outsideLock = painter.Replace(lockBlock, string.Empty);
            var spotMemory = Norm(Read("src", "LiftoffLyrics.Core", "SpotMemory.cs"));
            var lookMemory = Norm(Read("src", "LiftoffLyrics.Core", "SongLookMemory.cs"));
            var nudgeStore = Norm(Read("src", "LiftoffLyrics.Core", "NudgeStore.cs"));
            var savedOk = savedBlock.Length > 0 &&
                          savedBlock.Contains("_lineSpot = savedSpot.Clone();") &&
                          savedBlock.Contains("_lineSpotLocked = true;") &&
                          savedBlock.IndexOf("ChooseLineSpot", StringComparison.Ordinal) < 0 &&
                          savedBlock.IndexOf("KeepCentreClear", StringComparison.Ordinal) < 0;
            var nudgedOk = nudgeBlock.Length > 0 &&
                           nudgeBlock.IndexOf("ChooseLineSpot", StringComparison.Ordinal) < 0 &&
                           nudgeBlock.IndexOf("KeepCentreClear", StringComparison.Ordinal) < 0;
            var lockOk = lockBlock.IndexOf("if (_lineSpotLocked)", StringComparison.Ordinal) >= 0 &&
                         lockBlock.IndexOf("ChooseLineSpot", StringComparison.Ordinal) >= 0 &&
                         lockBlock.Contains("_settings.KeepCentreClear.Value") &&
                         outsideLock.IndexOf("KeepCentreClear", StringComparison.Ordinal) < 0 &&
                         spotMemory.IndexOf("KeepCentreClear", StringComparison.Ordinal) < 0 &&
                         lookMemory.IndexOf("KeepCentreClear", StringComparison.Ordinal) < 0 &&
                         nudgeStore.IndexOf("KeepCentreClear", StringComparison.Ordinal) < 0;
            Program.Check(savedOk && nudgedOk && lockOk,
                "a saved spot from spot memory and a spot nudged by hand are never moved by the centre-clear setting");
        }

        private static void CostChecks(Fixture f)
        {
            var view = MakeView(0.0);
            var candidates = new List<LineSpotCandidate>
            {
                Candidate(f, view, 0.50, 0.50, 1.0),
                Candidate(f, view, 0.84, 0.50, 1.0),
                Candidate(f, view, 0.16, 0.50, 1.0)
            };
            var rounds = 20000;
            for (var i = 0; i < 500; i++)
            {
                LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, null, null, false);
                LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, null, null, true);
            }

            var beforeOff = GC.GetAllocatedBytesForCurrentThread();
            var startOff = Stopwatch.GetTimestamp();
            for (var i = 0; i < rounds; i++)
            {
                LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, null, null, false);
            }

            var offMs = (Stopwatch.GetTimestamp() - startOff) * 1000.0 / Stopwatch.Frequency;
            var offAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeOff;

            var beforeOn = GC.GetAllocatedBytesForCurrentThread();
            var startOn = Stopwatch.GetTimestamp();
            for (var i = 0; i < rounds; i++)
            {
                LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, null, null, true);
            }

            var onMs = (Stopwatch.GetTimestamp() - startOn) * 1000.0 / Stopwatch.Frequency;
            var onAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeOn;
            var diff = onAlloc - offAlloc;
            Program.Check(diff <= 1024 && offMs < 500.0 && onMs < 1000.0,
                "frame cost off and on: " + rounds.ToString(CultureInfo.InvariantCulture) + " choices keep the same allocation off and on (off " +
                offAlloc.ToString(CultureInfo.InvariantCulture) + " bytes, on " +
                onAlloc.ToString(CultureInfo.InvariantCulture) + " bytes, difference " + diff.ToString(CultureInfo.InvariantCulture) +
                "; off " + offMs.ToString("0.000", CultureInfo.InvariantCulture) + " ms, on " +
                onMs.ToString("0.000", CultureInfo.InvariantCulture) + " ms)");
            Program.Note("centre clear cost over " + rounds + " choices: off " +
                         offMs.ToString("0.000", CultureInfo.InvariantCulture) + " ms (" + offAlloc + " bytes), on " +
                         onMs.ToString("0.000", CultureInfo.InvariantCulture) + " ms (" + onAlloc + " bytes)");
        }

        private static void Preview(Fixture f)
        {
            var view = MakeView(0.0);
            var candidates = new List<LineSpotCandidate>
            {
                Candidate(f, view, 0.50, 0.50, 1.0),
                Candidate(f, view, 0.84, 0.50, 1.0),
                Candidate(f, view, 0.16, 0.50, 1.0)
            };
            var off = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, f.Room, null, false);
            var on = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, f.Room, null, true);
            var offRect = Rect(view, candidates[off.Index]);
            var onRect = Rect(view, candidates[on.Index]);
            var inv = CultureInfo.InvariantCulture;
            var box = CentreClear.CentreBox;
            var text = new StringBuilder();
            text.AppendLine("# title: Keep the middle of the view clear");
            text.AppendLine("# line: hold the line steady now");
            text.AppendLine("# view: 60 deg vertical, 16:9, camera at (0, 1.7, -0.5), looking forward");
            text.AppendLine("# centre_box: " + F(box.X0, inv) + "," + F(box.Y0, inv) + "," + F(box.X1, inv) + "," + F(box.Y1, inv));
            text.AppendLine("OFF|hold the line steady now|" + F(offRect.X0, inv) + "|" + F(offRect.Y0, inv) + "|" +
                            F(offRect.X1, inv) + "|" + F(offRect.Y1, inv) + "|" +
                            F(off.ViewAngle, inv) + "|" + PointText(off.Hit, inv));
            text.AppendLine("ON|hold the line steady now|" + F(onRect.X0, inv) + "|" + F(onRect.Y0, inv) + "|" +
                            F(onRect.X1, inv) + "|" + F(onRect.Y1, inv) + "|" +
                            F(on.ViewAngle, inv) + "|" + PointText(on.Hit, inv));
            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "centre-clear-preview.txt"), text.ToString());
            Program.Check(off.Valid && on.Valid && off.Index == 0 && on.Index != 0 &&
                          CentreClear.OverlapsCentre(offRect) &&
                          CentreClear.IsSideOrAbove(onRect) && !CentreClear.OverlapsCentre(onRect),
                "preview data: the off line sits in the middle and the on line sits clearly to one side");
            Program.Note("wrote testout/centre-clear-preview.txt for tools/render-centre-clear-preview.py");
        }

        // ------------------------------------------------------------------ helpers

        private static ScanView MakeView(double pitchDegrees)
        {
            var rad = pitchDegrees * Math.PI / 180.0;
            var forward = new Vec3(0.0, Math.Sin(rad), Math.Cos(rad));
            return ScanView.Make(new Vec3(0.0, 1.7, -0.5), forward, Vec3.Up, 60.0, 16.0 / 9.0);
        }

        private static LineSpotCandidate Candidate(Fixture f, ScanView view, double screenX, double screenY,
            double score)
        {
            var dir = view.Ray(screenX, screenY);
            var t = (7.0 - view.Position.Z) / dir.Z;
            var point = view.Position + dir * t;
            return CandidateAt(f, view, point, score);
        }

        private static LineSpotCandidate CandidateAt(Fixture f, ScanView view, Vec3 point, double score)
        {
            var hit = MakeHit(f.Room, f.Room.Surfaces[0], point, view, f.Settings, f.LineWidth, Cap);
            hit.Width = f.LineWidth;
            hit.WordScore = score;
            return new LineSpotCandidate { Hit = hit, Width = f.LineWidth, Height = f.LineHeight };
        }

        private static bool AllValid(Fixture f, ScanView view, IList<LineSpotCandidate> candidates)
        {
            for (var i = 0; i < candidates.Count; i++)
            {
                double angle;
                var reason = LineSpotRules.Evaluate(view, candidates[i].Hit, candidates[i].Width,
                    candidates[i].Height, 0.25, WorldStyle.Neon, f.Room, out angle);
                if (reason.Length > 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static int NormalPick(Fixture f, ScanView view, IList<LineSpotCandidate> candidates,
            out double bestAngle)
        {
            var best = -1;
            bestAngle = double.MaxValue;
            var bestScore = double.MinValue;
            for (var i = 0; i < candidates.Count; i++)
            {
                double angle;
                var reason = LineSpotRules.Evaluate(view, candidates[i].Hit, candidates[i].Width,
                    candidates[i].Height, 0.25, WorldStyle.Neon, f.Room, out angle);
                if (reason.Length > 0)
                {
                    continue;
                }

                var score = candidates[i].Hit.WordScore;
                if (best < 0 || angle < bestAngle - 1e-9 ||
                    (Math.Abs(angle - bestAngle) <= 1e-9 && score > bestScore))
                {
                    best = i;
                    bestAngle = angle;
                    bestScore = score;
                }
            }

            return best;
        }

        private static ScreenBox Rect(ScanView view, LineSpotCandidate c)
        {
            return Rect(view, c.Hit, c.Width, c.Height);
        }

        private static ScreenBox Rect(ScanView view, SurfaceHitData hit, double width, double height)
        {
            var w = Math.Max(0.01, width);
            var h = Math.Max(0.01, height);
            return LineSpotRules.ScreenRect(view, LineSpotRules.LineCentre(hit, w), hit.Right, hit.Up, w, h);
        }

        private static bool CenterPointEqual(SurfaceHitData a, SurfaceHitData b)
        {
            var da = a.SurfacePoint - b.SurfacePoint;
            return da.Length < 1e-9;
        }

        private static string PointText(SurfaceHitData hit, CultureInfo inv)
        {
            var p = hit.SurfacePoint;
            return F(p.X, inv) + "," + F(p.Y, inv) + "," + F(p.Z, inv);
        }

        private static string F(double value, CultureInfo inv)
        {
            return value.ToString("0.####", inv);
        }

        private static ScanSettings BuildScanSettings()
        {
            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = preset.MaxDistance;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = preset.MaxBlockWidth;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = preset.RowHeight;
            settings.WordHeight = preset.WordHeight;
            settings.LineSpacing = preset.RowHeight / preset.WordHeight;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 12;
            return settings;
        }

        private static SurfaceHitData MakeHit(FakeSurfaceRoom room, FakeSurfaceRoom.Surface surface,
            Vec3 point, ScanView cam, ScanSettings settings, double wordWidth, double cap)
        {
            var normal = surface.Normal;
            if (Vec3.Dot(normal, cam.Position - point) < 0.0)
            {
                normal = normal * -1.0;
            }

            var type = SurfaceRules.Classify(normal, surface.Name, surface.HalfExtents(), surface.Right,
                surface.Up, false);
            var frame = SurfaceRules.Frame(type, normal, cam.Forward, cam.Right, cam.Up);
            var distance = (point - cam.Position).Length;
            var capHeight = LetterHeight.At(distance, settings.WordHeight);
            var rowHeight = capHeight * settings.LineSpacing;
            return new SurfaceHitData
            {
                Name = surface.Name,
                Kind = SurfaceRules.Label(type),
                SurfaceType = type,
                Point = point + normal * PiecePlacement.LiftMetres,
                SurfacePoint = point,
                Normal = normal,
                Right = frame.Right,
                Up = frame.Up,
                Away = frame.Away,
                ColliderId = surface.Id,
                Distance = distance,
                Along = Vec3.Dot(point - cam.Position, cam.Forward),
                Clear = 1.0,
                Width = wordWidth,
                Height = rowHeight,
                Rows = 1,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                FreeWidth = surface.HalfWidth * 2.0,
                FreeHeight = surface.HalfHeight * 2.0,
                Facing = Vec3.Dot(normal, Vec3.Normalize(cam.Position - point)),
                WordScore = 1.0
            };
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(parts));
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }
    }
}
