using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 checks for manual line nudges: off is one bool check and free, each allowed
    /// nudge moves the line spot and validates with the normal placement rules, limits and
    /// blockers/ledges stop it, the moved spot saves and reuses, reset returns to fresh
    /// placement, bad memory falls back cleanly, and the default path keeps 1.161.9 parity.
    /// </summary>
    internal static class RoundOneOneSixOneTenCheck
    {
        private const string PreviewData = "testout/nudge-preview.txt";
        private const string Title = "Nudge Preview Song";
        private const string Artist = "Liftoff Lyrics";
        private const string Map = "Nudge Test Map";
        private const string LineText = "Hold the line";

        private sealed class Fixture
        {
            public TrueTypeFont Font;
            public ScanSettings Settings;
            public PlacementRules Rules;
            public SurfaceHitData BaseHit;
        }

        public static void Run()
        {
            Program.Section("1.161.16 manual line nudge: control, rules, limits, save, reset and parity");
            ControlAndWiringChecks();
            Fixture fixture;
            if (!BuildFixture(out fixture))
            {
                return;
            }

            CoreNudgeChecks(fixture);
            LimitChecks(fixture);
            BlockerAndLedgeChecks(fixture);
            SaveReuseChecks(fixture);
            ResetChecks(fixture);
            CorruptMemoryChecks(fixture);
            OffAndParityChecks();
            Preview(fixture);

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.16.txt"),
                "1.161.16 line nudge checks passed.\n");
        }

        // ------------------------------------------------------------------ control and wiring

        private static void ControlAndWiringChecks()
        {
            var defaults = new ControlStatus();
            var defaultText = ControlProtocol.FormatStatus(defaults);
            var on = new ControlStatus { NudgeLine = true };
            var onText = ControlProtocol.FormatStatus(on);
            ControlStatus parsedDefault;
            ControlStatus parsedOn;
            string parseProblem;
            ControlSetting setOn;
            ControlSetting setOff;
            ControlSetting bad;
            string setProblem;
            var offOk = ControlSettings.NudgeLineDefault == false &&
                        ControlSettings.NudgeLineKey == "nudge_line" &&
                        defaults.NudgeLine == false;
            var parsedDefaultOk = ControlProtocol.TryParseStatus(defaultText, out parsedDefault, out parseProblem) &&
                                  parsedDefault.NudgeLine == false;
            var parsedOnOk = ControlProtocol.TryParseStatus(onText, out parsedOn, out parseProblem) &&
                             parsedOn.NudgeLine == true;
            var setOk = ControlSettings.TryParseSet(ControlSettings.NudgeLineKey, "on", out setOn, out setProblem) &&
                        setOn.BoolValue &&
                        ControlSettings.TryParseSet(ControlSettings.NudgeLineKey, "off", out setOff, out setProblem) &&
                        !setOff.BoolValue &&
                        !ControlSettings.TryParseSet(ControlSettings.NudgeLineKey, "loud", out bad, out setProblem);
            Program.Check(offOk && defaultText.IndexOf("nudge_line", StringComparison.Ordinal) < 0 &&
                          onText.Contains("nudge_line=on") && parsedDefaultOk && parsedOnOk && setOk,
                "control: nudge the current line defaults off, is absent from the default status text, reports on, parses back and accepts on/off only");

            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var bindAt = settings.IndexOf("NudgeLine = config.Bind(style, \"Nudge the current line\", false,", StringComparison.Ordinal);
            var labelAt = form.IndexOf("\"Nudge the current line (default off)\"", StringComparison.Ordinal);
            var previewAt = form.IndexOf("\"Faint next line preview (default off)\"", StringComparison.Ordinal);
            var lookAt = form.IndexOf("\"Remember song look (default off)\"", StringComparison.Ordinal);
            var spotsAt = form.IndexOf("\"Remember lyric spots (default off)\"", StringComparison.Ordinal);
            var uiOk = bindAt >= 0 && settings.Contains("public readonly ConfigEntry<bool> NudgeLine;") &&
                       labelAt >= 0 && previewAt >= 0 && lookAt >= 0 && spotsAt >= 0 &&
                       labelAt > previewAt && labelAt - previewAt < 500 &&
                       form.Contains("_chkNudgeLine.Checked = ControlSettings.NudgeLineDefault;") &&
                       form.Contains("_chkNudgeLine.Checked = status.NudgeLine;") &&
                       form.Contains("ControlSettings.NudgeLineKey") &&
                       form.Contains("AddButton(nudge, \"Left\"") &&
                       form.Contains("AddButton(nudge, \"Right\"") &&
                       form.Contains("AddButton(nudge, \"Turn left\"") &&
                       form.Contains("AddButton(nudge, \"Turn right\"") &&
                       form.Contains("AddButton(nudge, \"Reset line\"") &&
                       form.Contains("AddButton(nudge, \"Reset song\"");
            Program.Check(uiOk,
                "control and UI: Look-tab label \"Nudge the current line (default off)\" next to the other new toggles, status sync, and plain Left, Right, Turn left, Turn right, Reset line and Reset song buttons");

            var actionsOk = protocol.Contains("public const string NudgeLineLeft = \"nudge_line_left\";") &&
                            protocol.Contains("public const string NudgeLineRight = \"nudge_line_right\";") &&
                            protocol.Contains("public const string NudgeLineTurnLeft = \"nudge_line_turn_left\";") &&
                            protocol.Contains("public const string NudgeLineTurnRight = \"nudge_line_turn_right\";") &&
                            protocol.Contains("public const string ResetLineSpot = \"reset_line_spot\";") &&
                            protocol.Contains("public const string ResetSongSpots = \"reset_song_spots\";") &&
                            runtime.Contains("case ControlProtocol.NudgeLineLeft:") &&
                            runtime.Contains("case ControlProtocol.ResetSongSpots:") &&
                            runtime.Contains("case ControlSettings.NudgeLineKey:") &&
                            runtime.Contains("status.NudgeLine = _settings.NudgeLine.Value;");
            Program.Check(actionsOk,
                "control wiring: the six app buttons have known actions, the runtime handles them and the toggle syncs through status and settings");

            var keysOk = settings.Contains("public readonly ConfigEntry<KeyCode> KeyNudgeLeft;") &&
                         settings.Contains("public readonly ConfigEntry<KeyCode> KeyNudgeRight;") &&
                         settings.Contains("public readonly ConfigEntry<KeyCode> KeyNudgeTurnLeft;") &&
                         settings.Contains("public readonly ConfigEntry<KeyCode> KeyNudgeTurnRight;") &&
                         settings.Contains("public readonly ConfigEntry<KeyCode> KeyNudgeReset;") &&
                         settings.Contains("KeyCode.LeftBracket") &&
                         settings.Contains("KeyCode.RightBracket") &&
                         settings.Contains("KeyCode.Semicolon") &&
                         settings.Contains("KeyCode.Quote") &&
                         settings.Contains("KeyCode.Backspace") &&
                         runtime.Contains("Input.GetKeyDown(_settings.KeyNudgeLeft.Value)") &&
                         runtime.Contains("Input.GetKeyDown(_settings.KeyNudgeRight.Value)") &&
                         runtime.Contains("Input.GetKeyDown(_settings.KeyNudgeTurnLeft.Value)") &&
                         runtime.Contains("Input.GetKeyDown(_settings.KeyNudgeTurnRight.Value)") &&
                         runtime.Contains("Input.GetKeyDown(_settings.KeyNudgeReset.Value)") &&
                         runtime.Contains("ResetNudgeLine(CtrlDown(), now);");
            Program.Check(keysOk,
                "keys: defaults are [ and ] to slide, ; and ' to turn, Backspace to reset this line and Ctrl+Backspace to reset the song spots");

            var safetyOk = painter.Contains("public bool NudgeCurrentLine(LineNudgeAction action, SpotMemory memory, out string message)") &&
                           painter.Contains("var check = _scanner.EvaluatePredicted(_frameCamera, probe, query, Rules());") &&
                           painter.Contains("if (!check.Valid)") &&
                           painter.Contains("memory.NoteLinePlaced(_currentLine, _currentLineText, candidate);") &&
                           painter.Contains("memory.SaveNow();") &&
                           painter.Contains("LineNudgeRules.TryStep(") &&
                           painter.Contains("public bool ResetNudge(") &&
                           painter.Contains("memory.RemoveSpot(line, text)") &&
                           painter.Contains("memory.ClearCurrentSongSpots()") &&
                           painter.Contains("queue.Reset(track.BuildWindow(line,") &&
                           painter.Contains("ResetLineSpot();") &&
                           patch.Contains("public void MoveRigid(") &&
                           patch.Contains("_sign.SetPose(basePosition, newRotation);") &&
                           patch.Contains("_brightSign.SetPose(");
            var nudgeBody = Between(painter, "public bool NudgeCurrentLine(", "public bool ResetNudge(");
            var resetBody = Between(painter, "public bool ResetNudge(", "private void ResetLineSpot()");
            var noPlayerMove = nudgeBody.IndexOf("Camera.main", StringComparison.Ordinal) < 0 &&
                               nudgeBody.IndexOf("transform.position =", StringComparison.Ordinal) < 0 &&
                               nudgeBody.IndexOf("Rigidbody", StringComparison.Ordinal) < 0 &&
                               nudgeBody.IndexOf("Player", StringComparison.Ordinal) < 0 &&
                               resetBody.IndexOf("Camera.main", StringComparison.Ordinal) < 0 &&
                               resetBody.IndexOf("transform.position =", StringComparison.Ordinal) < 0 &&
                               resetBody.IndexOf("Rigidbody", StringComparison.Ordinal) < 0;
            Program.Check(safetyOk && noPlayerMove,
                "safety wiring: nudges validate the whole line with PredictionPlacement before moving, move only the line pieces and signs, save through the same memory, and never move the camera or the player");
        }

        // ------------------------------------------------------------------ fixture

        private static bool BuildFixture(out Fixture fixture)
        {
            fixture = null;
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for line nudge checks");
                return false;
            }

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

            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            fixture = new Fixture
            {
                Font = font,
                Settings = settings,
                Rules = rules,
                BaseHit = MakeWallHit(0.0)
            };
            return true;
        }

        private static SurfaceHitData MakeWallHit(double x)
        {
            return new SurfaceHitData
            {
                Name = "nudge wall",
                Kind = "wall",
                SurfaceType = SurfaceType.Wall,
                ColliderId = 1,
                SurfacePoint = new Vec3(x, 2.0, 9.0),
                Point = new Vec3(x, 2.0, 8.98),
                Normal = new Vec3(0, 0, -1),
                Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0),
                Away = new Vec3(0, 0, 1),
                Distance = 10.5,
                Along = 10.5,
                Facing = 1.0,
                Width = 2.0,
                Height = 0.5,
                Rows = 1,
                CapHeight = 0.35,
                RowHeight = 0.4,
                Clear = 1.0,
                WordValid = true,
                WordClear = 1.0,
                WordScore = 0.8
            };
        }

        private static FakeSurfaceRoom WallRoom(double halfWidth)
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 9.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                halfWidth, 1.5, "nudge wall", "wall");
            return room;
        }

        private static FakeSurfaceRoom WideWallRoom(double halfWidth = 6.0, double halfHeight = 4.0)
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 9.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                halfWidth, halfHeight, "nudge wall", "wall");
            return room;
        }

        private static FakeSurfaceRoom LedgeRoom(Fixture fixture, out double halfWidth)
        {
            var query = QueryFor(fixture, LineText);
            var cap = LetterHeight.At(10.5, fixture.Settings.WordHeight);
            var margin = Math.Max(SurfaceGuard.AroundWordGapMetres,
                Math.Max(query.MinMargin, cap * query.MarginShare));
            var width = new FontWordMeasure(fixture.Font, cap).Measure(LineText);
            var need = width * 0.5 + margin;
            halfWidth = need + 0.8;
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(need + 0.05 - halfWidth, 2.0, 9.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                halfWidth, 4.0, "nudge wall", "wall");
            return room;
        }

        private static ScanView WallView()
        {
            return ScanView.Make(new Vec3(0.0, 1.7, -1.5), new Vec3(0, 0, 1), Vec3.Up,
                60.0, 16.0 / 9.0);
        }

        private static WordQuery QueryFor(Fixture fixture, string word)
        {
            return new WordQuery
            {
                Word = word,
                Measure = new FontWordMeasure(fixture.Font, fixture.Settings.WordHeight),
                BaseWordHeight = fixture.Settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                PlacedWords = new List<PlacedWordShape>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
        }

        private static bool ValidAt(Fixture fixture, IRayWorld room, LineSpot spot, string text)
        {
            return PredictionPlacement.Evaluate(room, WallView(), spot, QueryFor(fixture, text),
                fixture.Rules).Valid;
        }

        private static LineSpot BaseSpot(Fixture fixture)
        {
            var spot = SpotCache.ToLineSpot(LineText, fixture.BaseHit);
            spot.Width = 2.0;
            spot.Height = 0.5;
            spot.FreeWidth = 0.0;
            spot.FreeHeight = 0.0;
            return spot;
        }

        private static LineSpot Step(LineSpot current, ref double slide, ref double turn,
            LineNudgeAction action, out string reason)
        {
            LineSpot next;
            double nextSlide, nextTurn;
            if (!LineNudgeRules.TryStep(current, slide, turn, action, current.Up, out next,
                    out nextSlide, out nextTurn, out reason))
            {
                return null;
            }

            slide = nextSlide;
            turn = nextTurn;
            return next;
        }

        // ------------------------------------------------------------------ core moves

        private static void CoreNudgeChecks(Fixture fixture)
        {
            var baseSpot = BaseSpot(fixture);
            var room = WideWallRoom(6.0);
            var startValid = ValidAt(fixture, room, baseSpot, LineText);
            double slide = 0.0, turn = 0.0;
            string reason;
            var right = Step(baseSpot, ref slide, ref turn, LineNudgeAction.Right, out reason);
            var rightOk = right != null && Math.Abs(right.SurfacePoint.X - 0.10) < 1e-6 &&
                          Math.Abs(right.SurfacePoint.Z - 9.0) < 1e-6 &&
                          ValidAt(fixture, room, right, LineText) && Math.Abs(slide - 0.10) < 1e-6;
            var left = right != null ? Step(right, ref slide, ref turn, LineNudgeAction.Left, out reason) : null;
            var leftOk = left != null && Math.Abs(left.SurfacePoint.X) < 1e-6 && ValidAt(fixture, room, left, LineText);
            Program.Check(startValid && rightOk && leftOk,
                "nudge left/right: each press slides the line spot 0.10 m along its surface right/left, stays on the same wall and passes the normal placement check");

            double turnSlide = 0.0, turnTurn = 0.0;
            var turnedLeft = Step(baseSpot, ref turnSlide, ref turnTurn, LineNudgeAction.TurnLeft, out reason);
            var turnedRight = baseSpot;
            double rSlide = 0.0, rTurn = 0.0;
            turnedRight = Step(turnedRight, ref rSlide, ref rTurn, LineNudgeAction.TurnRight, out reason);
            var turnOk = turnedLeft != null && turnedRight != null &&
                         Math.Abs(turnTurn - 5.0) < 1e-6 && Math.Abs(rTurn + 5.0) < 1e-6 &&
                         Math.Abs(turnedLeft.SurfacePoint.X) < 1e-6 &&
                         Vec3.Dot(turnedLeft.Right, baseSpot.Right) < 0.999 &&
                         Vec3.Dot(turnedLeft.Up, baseSpot.Up) < 0.999 &&
                         Math.Abs(Vec3.Dot(turnedLeft.Right, turnedLeft.Normal)) < 0.02 &&
                         Math.Abs(Vec3.Dot(turnedLeft.Up, turnedLeft.Normal)) < 0.02 &&
                         Vec3.Dot(turnedLeft.Up, baseSpot.Up) >= Math.Cos(LineNudgeRules.MaxTurnDegrees * Math.PI / 180.0) &&
                         ValidAt(fixture, room, turnedLeft, LineText) &&
                         ValidAt(fixture, room, turnedRight, LineText);
            var pivot = new Vec3(0.0, 2.0, 9.0);
            var movedPoint = LineNudgeRules.MovePoint(new Vec3(0.5, 2.0, 9.0), pivot, baseSpot.Right,
                baseSpot.Up, turnedLeft.Right, turnedLeft.Up, baseSpot.Normal, Vec3.Zero);
            var rigidOk = Math.Abs(movedPoint.X - 0.5 * Math.Cos(5.0 * Math.PI / 180.0)) < 1e-6 &&
                          Math.Abs(movedPoint.Y - (2.0 + 0.5 * Math.Sin(5.0 * Math.PI / 180.0))) < 1e-6 &&
                          Math.Abs(movedPoint.Z - 9.0) < 1e-6;
            Program.Check(turnOk && rigidOk,
                "nudge turn left/right: each press turns the line 5 degrees around the surface normal, keeps the words upright within 15 degrees and on the wall, and the live pieces rotate rigidly around the line centre");
        }

        private static void LimitChecks(Fixture fixture)
        {
            var baseSpot = BaseSpot(fixture);
            var cur = baseSpot;
            double slide = 0.0, turn = 0.0;
            string reason;
            for (var i = 0; i < 5; i++)
            {
                cur = Step(cur, ref slide, ref turn, LineNudgeAction.Right, out reason);
            }

            var atMax = cur != null && Math.Abs(slide - LineNudgeRules.MaxSlideMetres) < 1e-6 &&
                        Math.Abs(cur.SurfacePoint.X - LineNudgeRules.MaxSlideMetres) < 1e-6;
            var blockedSlide = Step(cur, ref slide, ref turn, LineNudgeAction.Right, out reason) == null &&
                               reason == "slide limit" && Math.Abs(slide - LineNudgeRules.MaxSlideMetres) < 1e-6;
            double leftSlide = 0.0, leftTurn = 0.0;
            var leftCur = baseSpot;
            for (var i = 0; i < 5; i++)
            {
                leftCur = Step(leftCur, ref leftSlide, ref leftTurn, LineNudgeAction.Left, out reason);
            }

            var leftMax = leftCur != null && Math.Abs(leftSlide + LineNudgeRules.MaxSlideMetres) < 1e-6 &&
                          Step(leftCur, ref leftSlide, ref leftTurn, LineNudgeAction.Left, out reason) == null &&
                          reason == "slide limit";
            var turnCur = baseSpot;
            double turnSlide = 0.0, turnUsed = 0.0;
            for (var i = 0; i < 3; i++)
            {
                turnCur = Step(turnCur, ref turnSlide, ref turnUsed, LineNudgeAction.TurnLeft, out reason);
            }

            var turnMax = turnCur != null && Math.Abs(turnUsed - LineNudgeRules.MaxTurnDegrees) < 1e-6 &&
                          Step(turnCur, ref turnSlide, ref turnUsed, LineNudgeAction.TurnLeft, out reason) == null &&
                          reason == "turn limit";
            double zeroSlide = 0.0, zeroTurn = 0.0;
            var zeroTurnCur = baseSpot;
            for (var i = 0; i < 3; i++)
            {
                zeroTurnCur = Step(zeroTurnCur, ref zeroSlide, ref zeroTurn, LineNudgeAction.TurnRight, out reason);
            }

            var turnRightMax = zeroTurnCur != null &&
                               Math.Abs(zeroTurn + LineNudgeRules.MaxTurnDegrees) < 1e-6 &&
                               Step(zeroTurnCur, ref zeroSlide, ref zeroTurn, LineNudgeAction.TurnRight, out reason) == null &&
                               reason == "turn limit";
            Program.Check(atMax && blockedSlide && leftMax && turnMax && turnRightMax &&
                          LineNudgeRules.SlideStepMetres == 0.10 && LineNudgeRules.TurnStepDegrees == 5.0 &&
                          LineNudgeRules.MaxSlideMetres == 0.50 && LineNudgeRules.MaxTurnDegrees == 15.0,
                "limits: each slide is 0.10 m and stops at 0.50 m either way; each turn is 5 degrees and stops at 15 degrees either way; extra presses are refused with slide limit or turn limit");
        }

        private static void BlockerAndLedgeChecks(Fixture fixture)
        {
            var baseSpot = BaseSpot(fixture);
            var room = WideWallRoom(6.0);
            double slide = 0.0, turn = 0.0;
            string reason;
            var cur = baseSpot;
            for (var i = 0; i < 3; i++)
            {
                cur = Step(cur, ref slide, ref turn, LineNudgeAction.Right, out reason);
            }

            var startValid = ValidAt(fixture, room, baseSpot, LineText);
            var movedValid = cur != null && ValidAt(fixture, room, cur, LineText);

            var blockedRoom = WideWallRoom(6.0);
            blockedRoom.Box(new Vec3(0.25, 0.0, 8.7), new Vec3(0.35, 3.0, 8.9), "blocker", "wall");
            var blockerBlocked = cur != null && !ValidAt(fixture, blockedRoom, cur, LineText);

            double ledgeHalfWidth;
            var ledgeRoom = LedgeRoom(fixture, out ledgeHalfWidth);
            var ledgeBase = BaseSpot(fixture);
            var ledgeStart = ValidAt(fixture, ledgeRoom, ledgeBase, LineText);
            double ledgeSlide = 0.0, ledgeTurn = 0.0;
            var ledgeCur = Step(ledgeBase, ref ledgeSlide, ref ledgeTurn, LineNudgeAction.Right, out reason);
            var ledgeStopped = ledgeCur != null && ledgeStart &&
                               !ValidAt(fixture, ledgeRoom, ledgeCur, LineText);

            var source = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var fitReal = source.Contains("probe.FreeWidth = 0.0;") &&
                          source.Contains("probe.FreeHeight = 0.0;") &&
                          source.Contains("_scanner.EvaluatePredicted(_frameCamera, probe, query, Rules())") &&
                          source.Contains("if (!check.Valid)");
            Program.Check(startValid && movedValid && blockerBlocked && ledgeStopped && fitReal,
                "blockers and ledges: a blocker in front of the moved spot or a wall edge (ledge) beyond the line makes the normal check refuse the nudge, and the painter forces real wall-fit probes instead of trusting cached free space");

            var blockerStillFallsBack = source.Contains("EvaluateSaved(cam, savedSpot, wordQuery") &&
                                        source.Contains("PredictionPlacement.Evaluate") == false;
            Program.Check(blockerStillFallsBack,
                "saved spot safety stays: a nudged spot is still validated with the normal per-letter rules on reuse and a later blocked spot falls back to fresh placement");
        }

        // ------------------------------------------------------------------ save and reuse

        private static void SaveReuseChecks(Fixture fixture)
        {
            var root = Temp("ll-nudge-save-");
            try
            {
                var path = SpotCache.FilePath(root);
                var logs = new List<string>();
                var memory = new SpotMemory(root, logs.Add);
                memory.Update(Title, Artist, Map, true);
                var baseSpot = BaseSpot(fixture);
                var firstSaved = memory.NoteLinePlaced(0, LineText, baseSpot);
                var firstWrite = memory.Save();
                var flushedFirst = BackgroundFileWriter.Flush(3000);
                var onDiskAfterFirst = SpotCache.Load(path);
                var firstSpot = onDiskAfterFirst.Get(TitleClean.StoredKey(TitleClean.Key(Artist, Title)));
                var firstOk = firstSaved && firstWrite && flushedFirst && firstSpot != null &&
                              Math.Abs(firstSpot.Lines[0].Spot.SurfacePoint.X) < 1e-6;

                var cur = baseSpot;
                double slide = 0.0, turn = 0.0;
                string reason;
                for (var i = 0; i < 3; i++)
                {
                    cur = Step(cur, ref slide, ref turn, LineNudgeAction.Right, out reason);
                }

                cur = Step(cur, ref slide, ref turn, LineNudgeAction.TurnLeft, out reason);
                var noted = memory.NoteLinePlaced(0, LineText, cur);
                var savedNow = memory.SaveNow();
                var flushed = BackgroundFileWriter.Flush(3000);

                var reloadLogs = new List<string>();
                var reloaded = new SpotMemory(root, reloadLogs.Add);
                reloaded.Update(Title, Artist, Map, true);
                LineSpot reused = null;
                var reusedOk = reloaded.HasSavedSpots && reloaded.TryGetSavedSpot(0, LineText, out reused);
                var movedReused = reusedOk &&
                                  Math.Abs(reused.SurfacePoint.X - cur.SurfacePoint.X) < 1e-4 &&
                                  Math.Abs(reused.SurfacePoint.Y - cur.SurfacePoint.Y) < 1e-4 &&
                                  Vec3.Dot(reused.Right, cur.Right) > 0.9999 &&
                                  Vec3.Dot(reused.Up, cur.Up) > 0.9999 &&
                                  Vec3.Dot(reused.Normal, cur.Normal) > 0.9999;
                var room = WideWallRoom(6.0);
                var reusedValid = reusedOk && ValidAt(fixture, room, reused, LineText);
                Program.Check(firstOk && noted && savedNow && flushed && movedReused && reusedValid,
                    "save and reuse: the first spot save and a later SaveNow for a nudged spot both write LineSpots.txt in the background; a fresh memory reuses the moved position and rotation and the moved spot passes the normal check");

                var workerThread = 0;
                var caller = Thread.CurrentThread.ManagedThreadId;
                BackgroundFileWriter.Queue(delegate { workerThread = Thread.CurrentThread.ManagedThreadId; });
                BackgroundFileWriter.Flush(3000);
                var core = Norm(Read("src", "LiftoffLyrics.Core", "SpotMemory.cs"));
                var backgroundOk = core.Contains("SpotCache.SaveBackground(path, snapshot);") &&
                                   core.Contains("public bool SaveNow()") &&
                                   core.Contains("BackgroundFileWriter.Queue(delegate") &&
                                   workerThread != 0 && workerThread != caller;
                Program.Check(backgroundOk,
                    "background write: nudged saves use the same background file writer as spot memory, never the frame thread");
            }
            finally
            {
                Cleanup(root);
            }
        }

        // ------------------------------------------------------------------ reset and bad memory

        private static void ResetChecks(Fixture fixture)
        {
            var root = Temp("ll-nudge-reset-");
            try
            {
                var path = SpotCache.FilePath(root);
                var memory = new SpotMemory(root, null);
                memory.Update(Title, Artist, Map, true);
                memory.NoteLinePlaced(0, "First line", MakeWallHit(-1.0));
                memory.NoteLinePlaced(1, "Second line", MakeWallHit(1.0));
                memory.Save();
                BackgroundFileWriter.Flush(3000);

                var removed = memory.RemoveSpot(0, "First line");
                var savedReset = memory.SaveNow();
                BackgroundFileWriter.Flush(3000);
                var afterLine = SpotCache.Load(path);
                var song = afterLine.Get(TitleClean.StoredKey(TitleClean.Key(Artist, Title)));
                var lineResetOk = removed && savedReset && song != null && song.Lines.Count == 1 &&
                                  song.Lines[0].Line == 1;
                var memory2 = new SpotMemory(root, null);
                memory2.Update(Title, Artist, Map, true);
                LineSpot first, second;
                var noFirst = !memory2.TryGetSavedSpot(0, "First line", out first);
                var hasSecond = memory2.TryGetSavedSpot(1, "Second line", out second);

                var cleared = memory2.ClearCurrentSongSpots();
                var savedSong = memory2.SaveNow();
                BackgroundFileWriter.Flush(3000);
                var afterSong = SpotCache.Load(path);
                var songResetOk = cleared && savedSong && afterSong.Count == 0 &&
                                  !memory2.HasSavedSpots;
                var freshMemory = new SpotMemory(root, null);
                freshMemory.Update(Title, Artist, Map, true);
                LineSpot any;
                var freshFallback = !freshMemory.HasSavedSpots &&
                                    !freshMemory.TryGetSavedSpot(1, "Second line", out any);

                var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
                var resetBody = Between(painter, "public bool ResetNudge(", "private void ResetLineSpot()");
                var resetWired = resetBody.Contains("memory.RemoveSpot(line, text)") &&
                                 resetBody.Contains("memory.ClearCurrentSongSpots()") &&
                                 resetBody.Contains("memory.SaveNow()") &&
                                 resetBody.Contains("Retire(i);") &&
                                 resetBody.Contains("ResetLineSpot();") &&
                                 resetBody.Contains("queue.Reset(track.BuildWindow(line,") &&
                                 resetBody.Contains("_lineGate.ResetTo(") &&
                                 !resetBody.Contains("NudgeCurrentLine");
                Program.Check(lineResetOk && noFirst && hasSecond && songResetOk && freshFallback && resetWired,
                    "reset: Reset line removes only that line's saved spot, Reset song clears every saved spot for the song on disk, the current line is retired and restarts through fresh placement, and the reset uses the same background save");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void CorruptMemoryChecks(Fixture fixture)
        {
            var root = Temp("ll-nudge-bad-");
            try
            {
                var badPath = SpotCache.FilePath(root);
                File.WriteAllText(badPath,
                    "this is not a spot cache\r\nspot\tbad\tline\r\n" +
                    SpotCache.Header + "\r\nspot\tnot-a-number\r\n");
                var loadedBad = SpotCache.Load(badPath);
                var logs = new List<string>();
                var memory = new SpotMemory(root, logs.Add);
                var threw = false;
                try
                {
                    memory.Update(Title, Artist, Map, true);
                }
                catch (Exception)
                {
                    threw = true;
                }

                LineSpot badSpot;
                var cleanFallback = !threw && logs.Count == 1 &&
                                    logs[0].Contains("fresh placement ran") &&
                                    logs[0].IndexOf("error", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    !memory.HasSavedSpots && !memory.TryGetSavedSpot(0, LineText, out badSpot) &&
                                    loadedBad.Count == 0;
                var baseSpot = BaseSpot(fixture);
                var noted = memory.NoteLinePlaced(0, LineText, baseSpot);
                var saved = memory.SaveNow();
                BackgroundFileWriter.Flush(3000);
                var repaired = SpotCache.Load(badPath);
                var repairedSpot = repaired.Get(TitleClean.StoredKey(TitleClean.Key(Artist, Title)));
                var repairOk = noted && saved && repaired.Count == 1 && repairedSpot != null &&
                               repairedSpot.Lines.Count == 1 &&
                               Math.Abs(repairedSpot.Lines[0].Spot.SurfacePoint.X) < 1e-6;
                Program.Check(cleanFallback && repairOk,
                    "corrupt memory: a bad file never throws, normal fresh placement runs with one plain log line and no error text, and the next nudge save repairs the file cleanly");
            }
            finally
            {
                Cleanup(root);
            }
        }

        // ------------------------------------------------------------------ off and parity

        private static void OffAndParityChecks()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var program = Norm(Read("src", "LiftoffLyrics.Tests", "Program.cs"));
            var readKeys = Between(runtime, "// 1.161.16: manual nudges", "if (Input.GetKeyDown(_settings.KeyMenu.Value))");
            var keyBlock = Between(runtime, "if (_settings.NudgeLine.Value)", "if (Input.GetKeyDown(_settings.KeyPanel.Value))");
            var nudgeHelper = Between(runtime, "private void NudgeLineKey(", "private void ResetNudgeLine(");
            var resetHelper = Between(runtime, "private void ResetNudgeLine(", "private void Nudge(double seconds");
            var guarded = keyBlock.Contains("Input.GetKeyDown(_settings.KeyNudgeLeft.Value)") &&
                          keyBlock.Contains("Input.GetKeyDown(_settings.KeyNudgeReset.Value)") &&
                          nudgeHelper.Contains("!_settings.NudgeLine.Value") &&
                          resetHelper.Contains("!_settings.NudgeLine.Value");
            var noFrameHook = !program.Contains("StepNudge") && !program.Contains("NudgeLineCheck") &&
                              !painter.Contains("StepNudge") &&
                              Between(painter, "private void UpdateCore(", "private void SkipRooftopCue(")
                                  .IndexOf("NudgeCurrentLine", StringComparison.Ordinal) < 0;
            var oneCall = Count(runtime, "NudgeCurrentLine(") == 1 && Count(runtime, "ResetNudge(") == 1;
            var defaultsOff = ControlSettings.NudgeLineDefault == false &&
                              new ControlStatus().NudgeLine == false &&
                              ControlProtocol.FormatStatus(new ControlStatus())
                                  .IndexOf("nudge_line", StringComparison.Ordinal) < 0;

            var frames = 200000;
            var loads = 0;
            var writes = 0;
            var root = Temp("ll-nudge-off-");
            try
            {
                var memory = new SpotMemory(root, null,
                    delegate(string p) { loads++; return new SpotCache(); },
                    delegate(string p, SpotCache c) { writes++; });
                memory.Update(Title, Artist, Map, false);
                for (var i = 0; i < 1000; i++)
                {
                    memory.Update(Title, Artist, Map, false);
                }

                var start = Stopwatch.GetTimestamp();
                var alloc = MeasureOffSpotMemory(memory, frames);
                var ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                Program.Check(guarded && noFrameHook && oneCall && defaultsOff &&
                              loads == 0 && writes == 0 && alloc == 0,
                    "off cost and parity: keys are read only behind the off-by-default switch, the helpers return at once when off, no per-frame nudge step exists, and the off spot memory path makes no read, write or allocation over " +
                    frames.ToString(CultureInfo.InvariantCulture) + " frames (allocated " + alloc + " bytes)");
                Program.Note("nudge off cost over " + frames.ToString(CultureInfo.InvariantCulture) +
                             " frames: " + ms.ToString("0.000", CultureInfo.InvariantCulture) +
                             " ms total, " + alloc + " bytes allocated; off path is one bool check in ReadKeys");
            }
            finally
            {
                Cleanup(root);
            }
        }

        // Full optimization before entry keeps tiered JIT or OSR allocation out of this
        // current-thread allocation window, so the measured 200000 calls stay exact.
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static long MeasureOffSpotMemory(SpotMemory memory, int frames)
        {
            // One warm-up call absorbs the one-time cost of the first call from this
            // optimized method (seen as 7824 bytes on Linux .NET 8).
            memory.Update(Title, Artist, Map, false);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < frames; i++)
            {
                memory.Update(Title, Artist, Map, false);
            }

            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        // ------------------------------------------------------------------ preview

        private static void Preview(Fixture fixture)
        {
            var baseSpot = BaseSpot(fixture);
            var room = WideWallRoom(6.0);
            double slide = 0.0, turn = 0.0;
            string reason;
            var nudged = baseSpot;
            for (var i = 0; i < 2; i++)
            {
                nudged = Step(nudged, ref slide, ref turn, LineNudgeAction.Right, out reason);
            }

            nudged = Step(nudged, ref slide, ref turn, LineNudgeAction.TurnLeft, out reason);
            var valid = nudged != null && ValidAt(fixture, room, nudged, LineText);
            if (!valid)
            {
                Program.Check(false, "preview: the nudged line spot validates in the wall room");
                return;
            }

            var inv = CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("# title: " + Title);
            sb.AppendLine("# line: " + LineText);
            sb.AppendLine("# slide_m: " + slide.ToString("0.00", inv));
            sb.AppendLine("# turn_deg: " + turn.ToString("0", inv));
            sb.AppendLine("# wall_half_width: 2.0");
            sb.AppendLine("# wall_half_height: 1.5");
            sb.AppendLine("# camera: 0,1.7,-1.5 forward 0,0,1");
            AppendSpot(sb, "BASE", baseSpot, "original spot (fresh placement)");
            AppendSpot(sb, "NUDGE", nudged, "nudged right twice, turned left once");

            // Also write the blocked/ledge evidence used by the checks.
            var blockedRoom = WideWallRoom(6.0);
            blockedRoom.Box(new Vec3(0.25, 0.0, 8.7), new Vec3(0.35, 3.0, 8.9), "blocker", "wall");
            double bs = 0.0, bt = 0.0;
            var blockedCur = baseSpot;
            for (var i = 0; i < 3; i++)
            {
                blockedCur = Step(blockedCur, ref bs, ref bt, LineNudgeAction.Right, out reason);
            }

            var blockedValid = blockedCur != null && ValidAt(fixture, blockedRoom, blockedCur, LineText);
            var ledgeRoom = WideWallRoom(1.9);
            double ls = 0.0, lt = 0.0;
            var ledgeCur = Step(baseSpot, ref ls, ref lt, LineNudgeAction.Right, out reason);
            var ledgeValid = ledgeCur != null && ValidAt(fixture, ledgeRoom, ledgeCur, LineText);
            sb.AppendLine("CHECK|blocker_valid|" + (blockedValid ? "1" : "0"));
            sb.AppendLine("CHECK|ledge_valid|" + (ledgeValid ? "1" : "0"));
            sb.AppendLine("CHECK|nudged_valid|" + (valid ? "1" : "0"));
            File.WriteAllText(PreviewData, sb.ToString());
            Program.Check(!blockedValid && !ledgeValid && valid,
                "preview data: the nudged line is valid on its wall while the same move is refused in front of a blocker and past a wall ledge");
            Program.Note("wrote " + PreviewData + " for tools/render-nudge-preview.py");
        }

        private static void AppendSpot(System.Text.StringBuilder sb, string kind, LineSpot spot, string note)
        {
            var inv = CultureInfo.InvariantCulture;
            sb.Append(kind).Append('|')
                .Append(LineText).Append('|')
                .Append(spot.Kind).Append('|')
                .Append(spot.SurfacePoint.X.ToString("0.####", inv)).Append(',')
                .Append(spot.SurfacePoint.Y.ToString("0.####", inv)).Append(',')
                .Append(spot.SurfacePoint.Z.ToString("0.####", inv)).Append('|')
                .Append(spot.Right.X.ToString("0.####", inv)).Append(',')
                .Append(spot.Right.Y.ToString("0.####", inv)).Append(',')
                .Append(spot.Right.Z.ToString("0.####", inv)).Append('|')
                .Append(spot.Up.X.ToString("0.####", inv)).Append(',')
                .Append(spot.Up.Y.ToString("0.####", inv)).Append(',')
                .Append(spot.Up.Z.ToString("0.####", inv)).Append('|')
                .Append(spot.Width.ToString("0.####", inv)).Append('|')
                .Append(spot.Height.ToString("0.####", inv)).Append('|')
                .Append(note).AppendLine();
        }

        // ------------------------------------------------------------------ helpers

        private static int Count(string text, string value)
        {
            var count = 0;
            var at = 0;
            while ((at = text.IndexOf(value, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += value.Length;
            }

            return count;
        }

        private static string Between(string text, string start, string end)
        {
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

        private static string Temp(string prefix)
        {
            var path = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static void Cleanup(string root)
        {
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
