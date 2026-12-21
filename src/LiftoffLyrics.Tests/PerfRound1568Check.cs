using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.10 performance checks: count the work a steady second now does on the report,
    /// words-where text, prediction song key and HUD gap path, and pin the hot-path fixes
    /// so a regression is caught without the game.
    /// </summary>
    internal static class PerfRound1568Check
    {
        public static void Run()
        {
            Program.Section("1.156.10 performance: counted steady work and per-frame allocation fixes");
            CountWordsWhere();
            CountSongKey();
            CountReport();
            CountHudGap();
            CheckRuntimeDelegates();
            CheckReportWiring();
            CheckHudPath();
            CheckOverlapProjection();
            CheckLodGate();
            CheckCurveAndFont();
            CheckNeonSign();
        }

        private static void CountWordsWhere()
        {
            var state = new WordsWhereState();
            var exact = state.Update(WordsWhereState.Gate, 2) &&
                        state.Text == "on a gate (2 gate(s))" &&
                        state.Update(WordsWhereState.Wall, 3) &&
                        state.Text == "on a wall (3 piece(s))" &&
                        state.Update(WordsWhereState.Canvas, 0) &&
                        state.Text == "on a world-space Canvas (Canvas text path)" &&
                        state.Update(WordsWhereState.Waiting, 0) &&
                        state.Text == "no surface for this line yet" &&
                        state.Update(WordsWhereState.None, 0) &&
                        state.Text.Length == 0;
            Program.Check(exact, "words-where cache builds the exact gate, wall, canvas, waiting and none text");

            var steady = new WordsWhereState();
            steady.Update(WordsWhereState.Wall, 3);
            var changes = steady.Changes;
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 90; i++)
            {
                steady.Update(WordsWhereState.Wall, 3);
            }

            var alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            Program.Check(alloc == 0 && steady.Changes == changes,
                "1.156.10: 90 steady words-where frames allocate zero bytes (got " + alloc +
                " bytes, " + (steady.Changes - changes) + " extra text changes)");
        }

        private static void CountSongKey()
        {
            var cache = new SongKeyCache();
            var first = cache.Key("Daft Punk", "Get Lucky");
            var before = GC.GetAllocatedBytesForCurrentThread();
            string again = null;
            for (var i = 0; i < 90; i++)
            {
                again = cache.Key("Daft Punk", "Get Lucky");
            }

            var alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            Program.Check(first == "Daft Punk - Get Lucky" && ReferenceEquals(first, again) &&
                          cache.Key("New", "Song") == "New - Song" &&
                          cache.Key("", "") == "unknown song" &&
                          cache.Key(null, null) == "unknown song",
                "1.156.10: the prediction song key is exact and changes with a new title");
            Program.Check(alloc == 0,
                "1.156.10: 90 steady prediction frames allocate zero song-key bytes (got " + alloc + " bytes)");
        }

        private static void CountReport()
        {
            var report = new FirstRunReport();
            report.Pass("Words", "3 sign(s) up");
            var version = report.Version;
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 90; i++)
            {
                report.Pass("Words", "3 sign(s) up");
            }

            var alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            Program.Check(alloc == 0 && report.Version == version && report.Count == 1,
                "1.156.10: 90 steady report lines with the same text allocate zero bytes and do not change the report version (got " +
                alloc + " bytes)");
            report.Pass("Words", "4 sign(s) up");
            Program.Check(report.Version == version + 1,
                "a changed report line still raises the version so the writer re-renders");

            var clock = new ReportClock();
            var refreshes = 0;
            for (var i = 0; i < 30; i++)
            {
                if (clock.RefreshDue(20.0 + i / 30.0))
                {
                    refreshes++;
                }
            }

            Program.Check(refreshes == 1 && clock.RefreshDue(21.0),
                "1.156.10: the report refresh clock asks for one fill in a steady second, not one per frame (" +
                refreshes + ")");
        }

        private static void CountHudGap()
        {
            var items = new List<HudDockItem>(8);
            for (var i = 0; i < 8; i++)
            {
                items.Add(new HudDockItem
                {
                    Tag = i,
                    Line = 1,
                    WordStart = i,
                    WordEnd = i,
                    FirstWord = 0,
                    ShowAt = i,
                    Active = true,
                    Docked = i == 0 || i == 7
                });
            }

            var into = new List<HudDockItem>(4);
            HudDockBoard.FillGaps(items, 1, into);
            for (var i = 0; i < 6; i++)
            {
                if (i != 0 && i != 7)
                {
                    items[i].Docked = true;
                }
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            var filled = 0;
            for (var i = 0; i < 90; i++)
            {
                if (HudDockBoard.FillGaps(items, 1, into))
                {
                    filled++;
                }
            }

            var alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            Program.Check(alloc == 0 && filled == 0 && into.Count == 0,
                "1.156.10: 90 steady HUD gap-fill calls allocate zero bytes and find no new gap (" +
                alloc + " bytes)");
        }

        private static void CheckRuntimeDelegates()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var tick = Between(runtime, "private void Tick()", "private void StepReportKey()");
            var song = Between(runtime, "private void StepSong()", "private void StepOffsets()");
            var control = Between(runtime, "private void StepControl()", "private ControlStatus BuildControlStatus()");
            var init = Between(runtime, "public void Initialise(", "private void StartUp()");
            Program.Check(tick.Length > 0 && !tick.Contains("delegate") && !tick.Contains("=>") &&
                          tick.Contains("_isolation.Run(Parts.Report, _now, _stepReportKey)") &&
                          tick.Contains("_isolation.Run(Parts.Panel, _now, _stepWindowCursor)") &&
                          tick.Contains("_isolation.Run(Parts.Proof, _now, _stepProofKey)") &&
                          tick.Contains("_isolation.Run(Parts.Offsets, _now, _stepOffsets)") &&
                          tick.Contains("_isolation.Run(Parts.Update, _now, _stepDrawCount)") &&
                          tick.Contains("_isolation.Run(Parts.Panel, _now, _stepNotices)") &&
                          tick.Contains("_isolation.Run(Parts.Control, _now, _stepControl)") &&
                          song.Length > 0 && !song.Contains("delegate") &&
                          song.Contains("_isolation.Run(Parts.Song, _now, _stepSongClock)") &&
                          song.Contains("_isolation.Run(Parts.Song, _now, _stepMediaPoll)") &&
                          control.Length > 0 && !control.Contains("message =>") &&
                          control.Contains("_controlBridge.Tick(UnixTime.Now(), _buildControlStatus, _applyControlCommand, _controlNote)") &&
                          init.Contains("_stepReportKey = StepReportKey;") &&
                          init.Contains("_stepSongClock = StepSongClock;") &&
                          init.Contains("_controlNote = SafeLogWarning;") &&
                          init.Contains("_buildControlStatus = BuildControlStatus;") &&
                          init.Contains("_applyControlCommand = ApplyControlCommand;"),
                "1.156.10: the guarded frame steps and control bridge pass cached delegates, with no closure allocated in Tick, StepSong or StepControl");
        }

        private static void CheckReportWiring()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var writer = Norm(Read("src", "LiftoffLyrics", "ReportWriter.cs"));
            Program.Check(runtime.Contains("if (_report.RefreshDue(_now))") &&
                          runtime.Contains("FillReport();") &&
                          runtime.Contains("SetWordsWhereState(WordsWhereState.Wall, _painter.ActiveCount)") &&
                          runtime.Contains("_wordsWhereState.Update(code, count)") &&
                          !runtime.Contains("\"on a wall (\" +") &&
                          writer.Contains("public bool RefreshDue(double now)") &&
                          writer.Contains("_clock.PhaseDue(now)") &&
                          writer.Contains("_renderedVersion"),
                "1.156.10: StepReport fills at most once a second and the writer renders only on a change or first-phase tick");
            var prediction = Norm(Read("src", "LiftoffLyrics", "PredictionRuntime.cs"));
            Program.Check(prediction.Contains("_songKeyCache.Key(artist, title)") &&
                          !prediction.Contains("(artist ?? string.Empty) + \" - \""),
                "1.156.10: PredictionRuntime uses the cached song key instead of rebuilding it every frame");
        }

        private static void CheckHudPath()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var dock = Between(painter, "private void UpdateDock(Camera cam", "private void DockPatch(");
            var pose = Between(painter, "private void HudPose(Camera cam", "private int DockedCount(");
            var assign = Between(painter, "private void AssignHudPlacement(Camera cam", "private void AddHudLineItem(");
            var start = Between(painter, "private bool DockStart(Camera cam", "private void TrimDocked(");
            Program.Check(dock.Length > 0 && dock.Contains("PrepareHudView(cam);") &&
                          !dock.Contains("SyncHudItems();") &&
                          pose.Length > 0 && !pose.Contains("Mathf.Tan") &&
                          !pose.Contains("LookRotation") && pose.Contains("_hudViewHeight") &&
                          !assign.Contains("Mathf.Tan") && assign.Contains("_hudViewHeight") &&
                          !start.Contains("Mathf.Tan") && start.Contains("_hudRotation") &&
                          painter.Contains("_hudViewHeight = 2f * distance * tanHalf;"),
                "1.156.10: the HUD dock computes camera pose once per frame, syncs the HUD items once, and docked words skip the visibility maths");
            var visibility = Between(painter, "private void UpdateVisibility(Camera cam", "private void ApplyOverlapGuard(");
            Program.Check(visibility.Length > 0 &&
                          visibility.IndexOf("if (patch.Docked)", StringComparison.Ordinal) >= 0 &&
                          visibility.IndexOf("if (patch.Docked)", StringComparison.Ordinal) <
                          visibility.IndexOf("var pieceRight", StringComparison.Ordinal),
                "1.156.10: docked words take the early visibility exit before the piece-axis maths");
        }

        private static void CheckOverlapProjection()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var core = Between(painter, "private void UpdateCore(", "private void RevealPatches(");
            var visibility = Between(painter, "private void UpdateVisibility(Camera cam", "private void ApplyOverlapGuard(");
            var guard = Between(painter, "private void ApplyOverlapGuard(Camera cam", "private WordLodLevel LodFor(");
            Program.Check(!core.Contains("TrackOverlap") &&
                          visibility.Contains("TrackOverlap(cam);") &&
                          visibility.IndexOf("TrackOverlap(cam);", StringComparison.Ordinal) <
                          visibility.IndexOf("ApplyOverlapGuard(cam);", StringComparison.Ordinal) &&
                          guard.Length > 0 && guard.Contains("_trackBoxes[i]") &&
                          !guard.Contains("BoxFor(") &&
                          Between(painter, "private void TrackOverlap(Camera cam)", "public void SetGhostOutline(")
                              .Contains("BoxFor(patch, cam)"),
                "1.156.10: each live word is projected once per frame and the overlap guard reuses those boxes");
        }

        private static void CheckLodGate()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var update = Between(painter, "private void UpdateWordLod(Camera cam)", "private PaintPatch Rent(");
            var overload = Between(patch, "public bool TryUpdateLod(Camera cam", "private bool ApplyLod(");
            Program.Check(update.Length > 0 &&
                          update.Contains("patch.TryUpdateLod(cam, distance, _lodBudget)") &&
                          !update.Contains("patch.ScreenShare(cam)") &&
                          overload.Length > 0 &&
                          overload.Contains("WordLodFade.CanSwitch") &&
                          overload.IndexOf("WordLodFade.CanSwitch", StringComparison.Ordinal) <
                          overload.IndexOf("ScreenShare(cam)", StringComparison.Ordinal),
                "1.156.10: the word LOD fade gate runs before ScreenShare projects the word");
        }

        private static void CheckCurveAndFont()
        {
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var curve = Between(patch, "private void ApplyCurve(", "private void BendMesh(");
            var font = Between(workshop, "private NeonSignMesh FontMesh(", "var look = _settings.LookNow;");
            Program.Check(curve.Length > 0 && curve.Contains("_curveSlots") &&
                          !curve.Contains("new List<LetterSlot>") &&
                          patch.Contains("private readonly List<LetterSlot> _curveSlots"),
                "1.156.10: curved-letter placement reuses one letter-slot list instead of allocating one per word");
            Program.Check(font.Length > 0 &&
                          font.Contains("if (cache)") &&
                          font.IndexOf("if (cache)", StringComparison.Ordinal) <
                          font.IndexOf("key = FontKey(", StringComparison.Ordinal) &&
                          !font.Contains("var key = FontKey("),
                "1.156.10: the uncached bright word layer builds no font cache key");
        }

        private static void CheckNeonSign()
        {
            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            Program.Check(sign.Contains("var firstShow = !_shown;") &&
                          sign.Contains("RefreshLight(workshop, position, normal, Time.time, firstShow);") &&
                          sign.Contains("private bool _shadowApplied;") &&
                          sign.Contains("_shadowStyle == style && _shadowWall == wallSign"),
                "1.156.10: a bright word change keeps the existing room light and shadow mode instead of writing every renderer");
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var from = at + start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to > from ? text.Substring(from, to - from) : string.Empty;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
