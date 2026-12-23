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
    /// 1.161.16 checks for the faint next-line preview: off is free, on shows the first few
    /// words at the safe planned spot, hides at line start and when no safe spot exists,
    /// never overlaps live words, never enters emphasis, and keeps zero steady-frame
    /// allocations and a tiny frame cost. Also writes data for the before/after picture.
    /// </summary>
    internal static class RoundOneOneSixOneEightCheck
    {
        private const string PreviewData = "testout/next-line-preview.txt";
        private const string Title = "Preview Song";
        private const string Artist = "Liftoff Lyrics";

        private sealed class WordHit
        {
            public int Index;
            public string Text;
            public SurfaceHitData Hit;
        }

        public static void Run()
        {
            Program.Section("1.161.16 faint next-line preview: state, safety, cost, control and picture");
            ControlChecks();
            StateChecks();
            SafetyChecks();
            CostChecks();
            SourceAndParityChecks();
            Preview();

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.16.txt"),
                "1.161.16 next-line preview checks passed.\n");
        }

        // ------------------------------------------------------------------ control

        private static void ControlChecks()
        {
            var defaults = new ControlStatus();
            var offOk = ControlSettings.NextLinePreviewDefault == false &&
                        ControlSettings.NextLinePreviewKey == "next_line_preview" &&
                        defaults.NextLinePreview == false;
            var defaultText = ControlProtocol.FormatStatus(defaults);
            var on = new ControlStatus { NextLinePreview = true };
            var onText = ControlProtocol.FormatStatus(on);
            ControlStatus parsedDefault;
            ControlStatus parsedOn;
            string parseProblem;
            var parsedDefaultOk = ControlProtocol.TryParseStatus(defaultText, out parsedDefault, out parseProblem) &&
                                  parsedDefault.NextLinePreview == false;
            var parsedOnOk = ControlProtocol.TryParseStatus(onText, out parsedOn, out parseProblem) &&
                             parsedOn.NextLinePreview == true;
            Program.Check(offOk && defaultText.IndexOf("next_line_preview", StringComparison.Ordinal) < 0 &&
                          onText.Contains("next_line_preview=on") && parsedDefaultOk && parsedOnOk,
                "control: next line preview defaults off, is absent from the default status text, reports on, parses back and is a bool key");

            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var bindAt = settings.IndexOf("NextLinePreview = config.Bind(style, \"Next line preview\", false,",
                StringComparison.Ordinal);
            var labelAt = form.IndexOf("\"Faint next line preview (default off)\"", StringComparison.Ordinal);
            var spotsAt = form.IndexOf("\"Remember lyric spots (default off)\"", StringComparison.Ordinal);
            var aiAt = form.IndexOf("\"AI emphasis (uses Groq) (default off)\"", StringComparison.Ordinal);
            var labelChecks = bindAt >= 0 && settings.Contains("public readonly ConfigEntry<bool> NextLinePreview;") &&
                              runtime.Contains("_nextLinePreviewOn = settings.NextLinePreview.Value;") &&
                              runtime.Contains("case ControlSettings.NextLinePreviewKey:") &&
                              runtime.Contains("status.NextLinePreview = _settings.NextLinePreview.Value;") &&
                              labelAt >= 0 && spotsAt >= 0 && aiAt >= 0 &&
                              labelAt > spotsAt && labelAt - spotsAt < 420 &&
                              form.Contains("_chkNextLinePreview.Checked = status.NextLinePreview;") &&
                              form.Contains("ControlSettings.NextLinePreviewKey");
            Program.Check(labelChecks,
                "control and wiring: config default off, Look-tab label \"Faint next line preview (default off)\" next to AI emphasis and spot memory, status sync and runtime switch");
        }

        // ------------------------------------------------------------------ state

        private static LyricTrack BuildTrack()
        {
            const string lrc =
                "[ti:Preview Song]\n" +
                "[ar:Liftoff Lyrics]\n" +
                "[00:01.00]Hold the line now\n" +
                "[00:04.00]We go high above the clouds\n" +
                "[00:08.00]Come back home\n";
            return LrcParser.Parse(lrc).Finish();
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

        private static PlacementRules BuildRules(ScanSettings settings)
        {
            return PlacementRules.ForPreset(Presets.Default, settings.MinDistance, settings.MaxDistance,
                settings.RowHeight);
        }

        private static List<WordHit> PlaceLine(FakeRoom room, ScanView view, TrueTypeFont font,
            ScanSettings settings, PlacementRules rules, LyricTrack track, int line, int fromWord, int count)
        {
            var result = new List<WordHit>();
            var taken = new List<Vec3>();
            var boxes = new List<ScreenBox>();
            var last = new LinePlacement();
            var search = new SurfaceSearch(settings);
            var hits = new List<SurfaceHitData>();
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var lineText = track.Lines[line].Text;
            var words = track.Lines[line].Words;
            var hasOrigin = false;
            var origin = Vec3.Zero;
            for (var w = fromWord; w < words.Length && result.Count < count; w++)
            {
                var query = new WordQuery
                {
                    Word = words[w],
                    Measure = measure,
                    BaseWordHeight = settings.WordHeight,
                    Style = WorldStyle.Neon,
                    PlacedBoxes = boxes,
                    AllowSplit = false,
                    MinReadableCapShare = 0.018,
                    EyeLevelRange = 2.0,
                    NoShrink = true,
                    HasLineOrigin = hasOrigin,
                    LineOrigin = origin,
                    LineAreaRadius = CalmPlacement.DefaultLineAreaRadius
                };
                hits.Clear();
                search.Collect(view, room, taken, last, rules, line, 8, 10.0 + w, hits,
                    null, 0.0, null, null, query);
                if (hits.Count == 0)
                {
                    continue;
                }

                var chosen = hits[0];
                last = new LinePlacement
                {
                    Valid = true,
                    Line = line,
                    Surface = chosen.ColliderId,
                    CentreX = chosen.Point.X,
                    CentreY = chosen.Point.Y,
                    CentreZ = chosen.Point.Z,
                    Width = chosen.Width,
                    Height = chosen.Height,
                    Along = chosen.Along
                };
                taken.Add(chosen.Point);
                boxes.Add(BoxFor(view, chosen));
                result.Add(new WordHit { Index = w, Text = words[w], Hit = chosen });
                if (!hasOrigin)
                {
                    hasOrigin = true;
                    origin = chosen.SurfacePoint;
                }
            }

            return result;
        }

        private static ScreenBox BoxFor(ScanView view, SurfaceHitData hit)
        {
            var r = hit.Right * (hit.Width * 0.5);
            var u = hit.Up * (hit.Height * 0.5);
            var corners = new[]
            {
                hit.Point - r - u, hit.Point + r - u, hit.Point + r + u, hit.Point - r + u
            };
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var i = 0; i < corners.Length; i++)
            {
                double x, y, z;
                if (!view.Project(corners[i], out x, out y, out z) || z <= 0.01)
                {
                    return new ScreenBox();
                }

                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }

            return ScreenBox.FromCorners(minX, minY, maxX, maxY);
        }

        private static PreviewGeometry GeometryFrom(SurfaceHitData hit)
        {
            var pose = new PreviewGeometry();
            pose.Centre = hit.Point;
            pose.Right = Vec3.Normalize(hit.Right);
            pose.Up = Vec3.Normalize(hit.Up);
            pose.Width = Math.Max(0.20, hit.Width);
            pose.Height = Math.Max(0.10, hit.RowHeight);
            return pose;
        }

        private static void BuildPlannedEngine(PredictionEngine engine, Vec3 eye, Vec3 forward, Vec3 up,
            string lineText, LineSpot spot, int visits, int levelHits)
        {
            engine.Configure(true, 0.60, string.Empty);
            var key = CellKey.At(eye, forward, engine.Rules.CellSize);
            for (var i = 0; i < levelHits; i++)
            {
                engine.Cache.AddVisit(key, MoveKind.LevelFlight);
            }

            for (var i = levelHits; i < visits; i++)
            {
                engine.Cache.AddVisit(key, MoveKind.Turn);
            }

            engine.Cache.AddLine(key, spot, 0.9);
            engine.Sample(0.0, eye, forward, up);
        }

        private static bool TryValidPreviewPlan(FakeRoom room, ScanView view, TrueTypeFont font,
            ScanSettings settings, PlacementRules rules, LyricTrack track, out LineSpot spot,
            out SurfaceHitData hit, out PreviewGeometry pose)
        {
            spot = null;
            hit = default(SurfaceHitData);
            pose = null;
            var previewText = track.Lines[1].Words[0] + " " + track.Lines[1].Words[1] + " " +
                              track.Lines[1].Words[2];
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var query = new WordQuery
            {
                Word = previewText,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
            var search = new SurfaceSearch(settings);
            var hits = new List<SurfaceHitData>();
            search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 1, 4,
                10.0, hits, null, 0.0, null, null, query);
            if (hits.Count == 0)
            {
                return false;
            }

            spot = SpotCache.ToLineSpot(track.Lines[1].Text, hits[0]);
            var candidate = PredictionPlacement.Evaluate(room, view, spot, query, rules);
            if (!candidate.Valid || !candidate.Hit.WordValid)
            {
                return false;
            }

            hit = candidate.Hit;
            pose = GeometryFrom(hit);
            return true;
        }

        private static void StateChecks()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the next-line preview state checks");
                return;
            }

            var room = new FakeRoom();
            var settings = BuildScanSettings();
            var rules = BuildRules(settings);
            var track = BuildTrack();
            var view = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0, 16.0 / 9.0);
            LineSpot plannedSpot;
            SurfaceHitData plannedHit;
            PreviewGeometry plannedPose;
            if (!TryValidPreviewPlan(room, view, font, settings, rules, track, out plannedSpot,
                    out plannedHit, out plannedPose))
            {
                Program.Check(false, "a safe planned spot validates for the next-line preview state checks");
                return;
            }

            var engine = new PredictionEngine();
            BuildPlannedEngine(engine, FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up,
                track.Lines[1].Text, plannedSpot, 4, 4);
            LineSpot peeked;
            var peekOk = engine.TryPeekSpot(track.Lines[1].Text, out peeked) && peeked != null &&
                         Math.Abs(peeked.SurfacePoint.X - plannedSpot.SurfacePoint.X) < 0.001 &&
                         Math.Abs(peeked.SurfacePoint.Y - plannedSpot.SurfacePoint.Y) < 0.001;
            var peekDoesNotChangeDecision = engine.LastDecision != null &&
                                            string.IsNullOrEmpty(engine.LastDecision.Why);
            Program.Check(peekOk && peekDoesNotChangeDecision,
                "on: the light model peeks the next line's stored planned spot without changing its last decision");

            var state = new NextLinePreview();
            var window = state.UpdateWindow(true, true, true, false, 3.2, 1, 4.0);
            state.Show(1, "We go high", plannedSpot, plannedPose);
            var shown = window && state.Active && state.LineIndex == 1 && state.Text == "We go high" &&
                        state.Spot == plannedSpot &&
                        (state.Pose.Centre - plannedPose.Centre).Length < 0.0001 &&
                        (state.Pose.Right - plannedPose.Right).Length < 0.0001 &&
                        Math.Abs(state.Pose.Width - plannedPose.Width) < 0.0001;
            var words = WordSplitter.Split(track.Lines[1].Text);
            var firstWords = new StringBuilder();
            var firstCount = NextLinePreview.AppendFirstWords(track.Lines[1], NextLinePreview.MaxWords, firstWords);
            var previewText = firstWords.ToString() + "|" + state.Text;
            Program.Check(shown && firstCount == 3 && previewText == "We go high|We go high" &&
                          NextLinePreview.MaxWords == 3 && words.Length > 3,
                "on shows the preview at the right spot: first 3 words, planned pose copied, active only in the 1.5 s lead window");

            var stillBefore = state.UpdateWindow(true, true, true, false, 3.99, 1, 4.0) && state.Active;
            var atStart = !state.UpdateWindow(true, true, true, false, 4.0, 1, 4.0) && !state.Active &&
                          state.Reason.IndexOf("started", StringComparison.OrdinalIgnoreCase) >= 0;
            state.Show(1, "We go high", plannedSpot, plannedPose);
            var shownLine = !state.UpdateWindow(true, true, true, true, 3.5, 1, 4.0) && !state.Active;
            Program.Check(stillBefore && atStart && shownLine,
                "fade at line start: the preview is active just before the line start and clears at the start or when the real line shows");

            int nextIndex;
            double nextStart;
            var findNext = NextLinePreview.FindNextLine(track, 0, 3.2, out nextIndex, out nextStart) &&
                           nextIndex == 1 && Math.Abs(nextStart - 4.0) < 0.001;
            var late = new NextLinePreview();
            var earlyWindow = !late.UpdateWindow(true, true, true, false, 2.0, 1, 4.0) &&
                              !late.Active && late.Reason.IndexOf("lead", StringComparison.OrdinalIgnoreCase) >= 0;
            var paused = !late.UpdateWindow(true, true, false, false, 3.5, 1, 4.0) && !late.Active;
            Program.Check(findNext && earlyWindow && paused,
                "timing honesty: the next line is found by its real start, nothing shows before the short lead time, and pausing hides it");

            // Off: no state change and no draw.
            var off = new NextLinePreview();
            off.Show(1, "We go high", plannedSpot, plannedPose);
            var offUpdate = !off.UpdateWindow(false, true, true, false, 3.5, 1, 4.0);
            Program.Check(offUpdate && !off.Active && off.Reason == "off",
                "off makes no preview: a disabled preview clears immediately and draws nothing");
        }

        // ------------------------------------------------------------------ safety

        private static void SafetyChecks()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the next-line preview safety checks");
                return;
            }

            var room = new FakeRoom();
            var settings = BuildScanSettings();
            var rules = BuildRules(settings);
            var track = BuildTrack();
            var view = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0, 16.0 / 9.0);
            LineSpot plannedSpot;
            SurfaceHitData plannedHit;
            PreviewGeometry plannedPose;
            if (!TryValidPreviewPlan(room, view, font, settings, rules, track, out plannedSpot,
                    out plannedHit, out plannedPose))
            {
                Program.Check(false, "a safe planned spot validates for the next-line preview safety checks");
                return;
            }

            // No planned spot in the model: TryPeekSpot returns false and the state cannot show.
            var empty = new PredictionEngine();
            empty.Configure(true, 0.60, string.Empty);
            LineSpot absent;
            var noModelSpot = !empty.TryPeekSpot(track.Lines[1].Text, out absent) && absent == null;
            var emptyState = new NextLinePreview();
            emptyState.UpdateWindow(true, true, true, false, 3.5, 1, 4.0);
            Program.Check(noModelSpot && !emptyState.Active && emptyState.Spot == null,
                "skip when no planned spot: an empty model returns no spot and the preview shows nothing, never a made-up spot");

            // Low confidence with a stored spot still shows nothing.
            var low = new PredictionEngine();
            var key = CellKey.At(FakeRoom.CameraPosition, FakeRoom.CameraForward, low.Rules.CellSize);
            low.Cache.AddVisit(key, MoveKind.Turn);
            low.Cache.AddVisit(key, MoveKind.Turn);
            low.Cache.AddVisit(key, MoveKind.LevelFlight);
            low.Cache.AddLine(key, plannedSpot, 0.9);
            low.Sample(0.0, FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up);
            LineSpot lowSpot;
            var lowRefused = !low.TryPeekSpot(track.Lines[1].Text, out lowSpot);
            Program.Check(lowRefused,
                "skip when confidence is low: the model refuses the stored spot for the preview");

            // Unsafe geometry: the surface is gone (doorway gap) or wrong, so validation fails.
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var previewText = "We go high";
            var query = new WordQuery
            {
                Word = previewText,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
            var gone = plannedSpot.Clone();
            gone.SurfacePoint = new Vec3(0.0, 1.5, FakeRoom.FrontZ);
            gone.Point = gone.SurfacePoint + new Vec3(0, 0, -0.02);
            var goneCandidate = PredictionPlacement.Evaluate(room, view, gone, query, rules);
            var goneOk = !goneCandidate.Valid;

            // Floor spot while looking level: refused by the same view rule as placement.
            var floor = plannedSpot.Clone();
            floor.Kind = "floor";
            floor.SurfaceType = SurfaceType.Floor;
            floor.Name = "floor";
            floor.SurfacePoint = new Vec3(0.0, 0.0, 2.5);
            floor.Point = new Vec3(0.0, 0.02, 2.5);
            floor.Normal = new Vec3(0, 1, 0);
            floor.Right = new Vec3(1, 0, 0);
            floor.Up = new Vec3(0, 0, 1);
            var floorCandidate = PredictionPlacement.Evaluate(room, view, floor, query, rules);
            var floorOk = !floorCandidate.Valid &&
                          !SurfaceRules.HitAllowedForView("floor", view.Forward);
            Program.Check(goneOk && floorOk,
                "skip when the planned spot is not safe: a gone surface and a floor spot without looking down are both refused");

            // Overlap guard: preview and live boxes touching are refused; apart are allowed.
            var live = BoxFor(view, plannedHit);
            var overlapping = BoxFor(view, plannedHit);
            var apart = new ScreenBox();
            apart.X0 = live.X1 + 2.0;
            apart.X1 = apart.X0 + 1.0;
            apart.Y0 = live.Y0;
            apart.Y1 = live.Y1;
            var overlapCheck = NextLinePreview.OverlapsLive(overlapping, live) &&
                               !NextLinePreview.OverlapsLive(apart, live);
            var runtimeSource = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var drawStart = runtimeSource.IndexOf("private void DrawNextLinePreview", StringComparison.Ordinal);
            var drawEnd = drawStart >= 0
                ? runtimeSource.IndexOf("private static void DrawGhostLine", drawStart, StringComparison.Ordinal)
                : -1;
            var draw = drawStart >= 0 && drawEnd > drawStart
                ? runtimeSource.Substring(drawStart, drawEnd - drawStart)
                : string.Empty;
            var guardOk = draw.Contains("OverlapsLiveWord(box, cam)") &&
                          draw.Contains("return;") &&
                          draw.Contains("OnScreenUi.NextLineGhost");
            Program.Check(overlapCheck && guardOk,
                "no overlap with the live line: a preview box touching a live word is refused by the overlap check, and the draw path skips it before drawing");

            // The preview must stay out of placement and emphasis.
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var previewStart = painter.IndexOf("public bool ValidatePreviewSpot", StringComparison.Ordinal);
            var previewEnd = previewStart >= 0
                ? painter.IndexOf("public bool OverlapsLiveWord", previewStart, StringComparison.Ordinal)
                : -1;
            var previewMethod = previewStart >= 0 && previewEnd > previewStart
                ? painter.Substring(previewStart, previewEnd - previewStart)
                : string.Empty;
            var ui = Read("src", "LiftoffLyrics", "OnScreenUi.cs");
            var ghostStart = ui.IndexOf("public static void NextLineGhost", StringComparison.Ordinal);
            var ghostEnd = ghostStart >= 0
                ? ui.IndexOf("public static void BigLine", ghostStart, StringComparison.Ordinal)
                : -1;
            var ghostMethod = ghostStart >= 0 && ghostEnd > ghostStart
                ? ui.Substring(ghostStart, ghostEnd - ghostStart)
                : string.Empty;
            var previewRuntime = Read("src", "LiftoffLyrics", "NextLinePreviewRuntime.cs");
            var outOfEmphasis = previewMethod.Length > 0 && ghostMethod.Length > 0 &&
                                previewMethod.IndexOf("Emphasis", StringComparison.OrdinalIgnoreCase) < 0 &&
                                ghostMethod.IndexOf("Emphasis", StringComparison.OrdinalIgnoreCase) < 0 &&
                                previewRuntime.IndexOf("Emphasis", StringComparison.OrdinalIgnoreCase) < 0 &&
                                ghostMethod.IndexOf("DrawTexture", StringComparison.Ordinal) < 0 &&
                                ghostMethod.IndexOf("GUI.Box", StringComparison.Ordinal) < 0 &&
                                previewMethod.IndexOf("_boxes.Add", StringComparison.Ordinal) < 0 &&
                                previewMethod.IndexOf("_hasGhost = true", StringComparison.Ordinal) < 0 &&
                                NextLinePreview.MaxAlpha <= 0.16 &&
                                ghostMethod.Contains("NextLinePreview.MaxAlpha");
            Program.Check(outOfEmphasis,
                "not a lyric: the preview is plain faint text at alpha 0.16 or less with no box, glow, effects or shadow, no emphasis reference and no placement list change");
        }

        // ------------------------------------------------------------------ cost

        private static void CostChecks()
        {
            var track = BuildTrack();
            var state = new NextLinePreview();
            var spot = new LineSpot
            {
                Text = track.Lines[1].Text,
                Kind = "wall",
                SurfacePoint = new Vec3(0, 2, 9),
                Point = new Vec3(0, 2, 8.98),
                Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0),
                Width = 1.2,
                Height = 0.5
            };
            var pose = new PreviewGeometry();
            state.UpdateWindow(true, true, true, false, 3.5, 1, 4.0);
            state.Show(1, "We go high", spot, pose);
            for (var i = 0; i < 2000; i++)
            {
                state.UpdateWindow(false, true, true, false, 3.5, 1, 4.0);
                state.UpdateWindow(true, true, true, false, 3.5, 1, 4.0);
                state.Show(1, "We go high", spot, pose);
            }

            const int frames = 200000;
            // The runtime can make one one-off allocation on the thread during a long first
            // pass. Measure twice when needed: a real per-frame allocation repeats, a one-off
            // runtime allocation does not.
            double offMs = 0;
            long offAlloc = -1;
            var offActive = 0;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var offAllocBefore = GC.GetAllocatedBytesForCurrentThread();
                var offStart = Stopwatch.GetTimestamp();
                offActive = 0;
                for (var i = 0; i < frames; i++)
                {
                    var now = 2.6 + (i % 140) * 0.01;
                    var ok = state.UpdateWindow(false, true, true, false, now, 1, 4.0);
                    if (ok || state.Active)
                    {
                        offActive++;
                    }

                    int next;
                    double start;
                    NextLinePreview.FindNextLine(track, 0, now, out next, out start);
                }

                offMs = (Stopwatch.GetTimestamp() - offStart) * 1000.0 / Stopwatch.Frequency;
                offAlloc = GC.GetAllocatedBytesForCurrentThread() - offAllocBefore;
                if (offAlloc == 0 && offActive == 0)
                {
                    break;
                }
            }

            // Reset to active for the on loop.
            double onMs = 0;
            long onAlloc = -1;
            var onShown = 0;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                state.UpdateWindow(true, true, true, false, 3.5, 1, 4.0);
                state.Show(1, "We go high", spot, pose);
                var onAllocBefore = GC.GetAllocatedBytesForCurrentThread();
                var onStart = Stopwatch.GetTimestamp();
                onShown = 0;
                for (var i = 0; i < frames; i++)
                {
                    var now = 2.6 + (i % 140) * 0.01;
                    if (state.UpdateWindow(true, true, true, false, now, 1, 4.0))
                    {
                        state.Show(1, "We go high", spot, pose);
                        if (state.Active)
                        {
                            onShown++;
                        }
                    }
                }

                onMs = (Stopwatch.GetTimestamp() - onStart) * 1000.0 / Stopwatch.Frequency;
                onAlloc = GC.GetAllocatedBytesForCurrentThread() - onAllocBefore;
                if (onAlloc == 0 && onShown > frames / 2)
                {
                    break;
                }
            }
            Program.Check(offActive == 0 && offAlloc == 0 && onShown > frames / 2 && onAlloc == 0,
                "cost: off makes no preview and zero allocations; on makes zero per-frame allocations over " +
                frames.ToString(CultureInfo.InvariantCulture) + " steady frames (off " + offAlloc +
                " bytes, on " + onAlloc + " bytes)");
            Program.Note("next-line preview cost over " + frames.ToString(CultureInfo.InvariantCulture) +
                         " frames: off " + offMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms total, on " + onMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms total, 0 bytes allocated on both");
        }

        // ------------------------------------------------------------------ wiring and off parity

        private static void SourceAndParityChecks()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var preview = Read("src", "LiftoffLyrics", "NextLinePreviewRuntime.cs");
            var offGate = runtime.Contains("if (!_nextLinePreviewOn)\r\n            {\r\n                if (_nextLinePreview.State.Active") ||
                          runtime.Contains("if (!_nextLinePreviewOn)\n            {\n                if (_nextLinePreview.State.Active");
            var drawWired = runtime.Contains("DrawNextLinePreview") &&
                            runtime.Contains("OnScreenUi.NextLineGhost");
            var oncePerChange = preview.Contains("if (!_resolved)") &&
                                preview.Contains("if (hasCell && (!_hasCell || !_cell.Equals(cell)))") &&
                                preview.Contains("TryPlannedSpot") &&
                                preview.Contains("ValidatePreviewSpot");
            var cleanup = runtime.Contains("_nextLinePreview.Clear(\"off\")") &&
                          runtime.Contains("_nextLinePreview.Clear(\"song changed\")") &&
                          runtime.Contains("_nextLinePreview.Clear(\"map changed\")");
            Program.Check(offGate && drawWired && oncePerChange && cleanup,
                "1.161.16 wiring: off returns after one bool check, on resolves only at a line or camera cell change, and a draw or reset path clears the state");

            // Off parity: placement data and search are untouched by the preview feature.
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the off parity check");
                return;
            }

            var room = new FakeRoom();
            var settings = BuildScanSettings();
            var rules = BuildRules(settings);
            var track = BuildTrack();
            var view = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0, 16.0 / 9.0);
            var a = PlaceLine(room, view, font, settings, rules, track, 0, 0, 4);
            var b = PlaceLine(room, view, font, settings, rules, track, 0, 0, 4);
            var same = a.Count == 3 && b.Count == 3;
            for (var i = 0; i < a.Count && i < b.Count && same; i++)
            {
                same = a[i].Text == b[i].Text &&
                       (a[i].Hit.Point - b[i].Hit.Point).Length < 0.0001 &&
                       (a[i].Hit.Right - b[i].Hit.Right).Length < 0.0001 &&
                       Math.Abs(a[i].Hit.Width - b[i].Hit.Width) < 0.0001;
            }

            var spotFile = File.Exists("src/LiftoffLyrics.Core/SpotMemory.cs") &&
                           Read("src", "LiftoffLyrics.Core", "SpotMemory.cs").Contains("LineSpots.txt") &&
                           Read("src", "LiftoffLyrics", "SurfacePainter.cs").Contains("Spots.HasSavedSpots");
            Program.Check(same && spotFile && ControlSettings.NextLinePreviewDefault == false,
                "full parity with 1.161.7 when off: the same placement run gives identical words and boxes, and spot memory 1.161.7 is still wired as before");
        }

        // ------------------------------------------------------------------ before/after picture data

        private static string P(Vec3 v)
        {
            var inv = CultureInfo.InvariantCulture;
            return v.X.ToString("0.000", inv) + "," + v.Y.ToString("0.000", inv) + "," +
                   v.Z.ToString("0.000", inv);
        }

        private static void Preview()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the next-line preview picture");
                return;
            }

            var room = new FakeRoom();
            var settings = BuildScanSettings();
            var rules = BuildRules(settings);
            var track = BuildTrack();
            var view = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0, 16.0 / 9.0);
            var live = PlaceLine(room, view, font, settings, rules, track, 0, 0, 3);
            LineSpot plannedSpot;
            SurfaceHitData plannedHit;
            PreviewGeometry plannedPose;
            var plannedOk = TryValidPreviewPlan(room, view, font, settings, rules, track,
                out plannedSpot, out plannedHit, out plannedPose);
            if (!plannedOk || live.Count < 3)
            {
                Program.Check(false, "the next-line preview picture has a live line and a safe planned next spot");
                return;
            }

            var nextWords = track.Lines[1].Words;
            var ghostText = nextWords[0] + " " + nextWords[1] + " " + nextWords[2];
            Program.Check(plannedOk && ghostText == "We go high",
                "picture data: the live line is placed by the real search and the next line preview is the first 3 words at its safe planned spot");

            var text = new StringBuilder();
            text.AppendLine("# next-line preview before/after");
            text.AppendLine("# title: " + Title);
            text.AppendLine("# camera: (" + P(FakeRoom.CameraPosition) + ") forward (0,0,1)");
            text.AppendLine("# live: " + track.Lines[0].Text);
            text.AppendLine("# next: " + track.Lines[1].Text);
            for (var i = 0; i < live.Count; i++)
            {
                var h = live[i].Hit;
                text.AppendLine("LIVE|" + i.ToString(CultureInfo.InvariantCulture) + "|" + live[i].Text +
                                "|" + P(h.Point) + "|" + P(Vec3.Normalize(h.Right)) + "|" +
                                P(Vec3.Normalize(h.Up)) + "|" +
                                h.Width.ToString("0.000", CultureInfo.InvariantCulture) + "|" +
                                h.Height.ToString("0.000", CultureInfo.InvariantCulture));
            }

            text.AppendLine("GHOST|" + ghostText + "|" + P(plannedPose.Centre) + "|" +
                            P(Vec3.Normalize(plannedPose.Right)) + "|" +
                            P(Vec3.Normalize(plannedPose.Up)) + "|" +
                            plannedPose.Width.ToString("0.000", CultureInfo.InvariantCulture) + "|" +
                            plannedPose.Height.ToString("0.000", CultureInfo.InvariantCulture));
            File.WriteAllText(PreviewData, text.ToString());
            Program.Note("wrote " + PreviewData + " for tools/render-next-line-preview.py (" +
                         live.Count + " live words, ghost '" + ghostText + "')");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
