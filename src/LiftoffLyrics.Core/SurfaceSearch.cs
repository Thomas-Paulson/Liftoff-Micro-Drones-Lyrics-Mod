using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Finds where the words go in front of the drone. The first pass follows the reference's
    /// wall look rays (main.lua:2067) and the camera's own forward ray; a grid across the rest
    /// of the view follows so curved walls and side walls are not missed. A wall is tried before
    /// a floor, and only when nothing is in reach does the scan offer one open-air place at the
    /// reference reach (main.lua:2132-2255). Everything is shared with the offline tests.
    /// </summary>
    public sealed class SurfaceSearch
    {
        /// <summary>How many bare colliders one ray steps past before it gives up.</summary>
        public const int ScanSteps = 3;

        /// <summary>Clearance probes across one true-size word box: five columns and three rows.</summary>
        private const int ClearanceColumns = 5;
        private const int ClearanceRows = 3;
        private static readonly double[] ClearanceFractions = { -1.0, -0.5, 0.0, 0.5, 1.0 };
        private static readonly double[] ClearanceRowFractions = { -1.0, 0.0, 1.0 };

        private static readonly double[] CurveFractions = { 0.35, 0.70, 1.00 };

        private readonly ScanSettings _settings;
        private readonly RayBudget _budget;
        private readonly RayBudget _rescueBudget;
        private readonly List<PlacementCandidate> _candidates = new List<PlacementCandidate>(6);
        private readonly List<SurfaceHitData> _pending = new List<SurfaceHitData>(6);
        private readonly List<SurfaceHitData> _spots = new List<SurfaceHitData>(64);
        private readonly List<Vec3> _spotPoints = new List<Vec3>(64);
        private readonly List<int> _spotColliders = new List<int>(64);
        private readonly List<WordCandidate> _valid = new List<WordCandidate>(8);
        private readonly List<WordCandidate> _candidatePool = new List<WordCandidate>(16);
        private int _candidatePoolUsed;
        private WordCandidate _wordScratch = new WordCandidate();
        private readonly Comparison<int> _spotOrderCompare;
        private readonly List<int> _spotOrder = new List<int>(64);
        private readonly List<double> _spotOrderKeys = new List<double>(64);
        private static readonly double[] WordOffsetsX = { -2.0, -1.25, -1.0, 0.0, 1.0, 1.25, 2.0 };
        private static readonly double[] GridOffsetsX = { -2.0, -1.0, 0.0, 1.0, 2.0 };
        private static readonly double[] RescueXs = { 0.50, 0.35, 0.65, 0.20, 0.80 };
        private static readonly double[] RescueYs = { 0.42, 0.30, 0.18, 0.54, 0.62 };
        // 1.161.16: four extra side rays for steep walls in a tight area, two each side.
        private static readonly double[] SteepYaws = { 30.0, -30.0, 42.0, -42.0 };

        // 1.153.0: reusable scratch for curve fitting and candidate trimming.
        private readonly List<double> _curveFractions = new List<double>(CurveFractions.Length);
        private readonly List<double> _curveGaps = new List<double>(CurveFractions.Length);
        private readonly List<int> _trimOrder = new List<int>(16);
        private readonly List<SurfaceHitData> _trimHits = new List<SurfaceHitData>(8);
        private readonly List<PlacementCandidate> _trimCandidates = new List<PlacementCandidate>(8);
        private ScanView _trimCam;
        private readonly Comparison<int> _trimWordCompare;
        private readonly Comparison<int> _trimSurfaceCompare;
        private int _startIndex;
        private int _airSide = 1;
        private bool _wordMode;
        private bool _rescueMode;
        private bool _floorOnly;
        private bool _tightSteep;

        /// <summary>Optional stage meter: time spent finding surfaces and scoring letters.</summary>
        public StageCostProfiler StageCosts;

        public SurfaceSearch(ScanSettings settings)
        {
            _settings = settings;

            // A bigger burst lets one scan take its sample rays and its corner rays in the same
            // second; the long-run cost is still the same rays per second. One scan may take a
            // quarter second of rays at once (96 of 600), so a dense pass is never spread thin.
            var burst = (int)(settings.RaysPerSecond / 4.0);
            if (burst < 16)
            {
                burst = 16;
            }

            if (burst > 128)
            {
                burst = 128;
            }

            _budget = new RayBudget(settings.RaysPerSecond, burst, 0.0);
            // The rescue fan has its own burst so it can still cast all of its rays right
            // after a normal scan spent the main budget in the same frame.
            _rescueBudget = new RayBudget(settings.RaysPerSecond, 48, 0.0);
            _spotOrderCompare = CompareSpotOrder;
            _trimWordCompare = CompareWordTrim;
            _trimSurfaceCompare = CompareSurfaceTrim;
        }

        private int CompareSpotOrder(int a, int b)
        {
            // 1.153.0: sort light indices by a precomputed key, not big hit structs.
            return _spotOrderKeys[b].CompareTo(_spotOrderKeys[a]);
        }

        /// <summary>Why the last scan painted nothing: none, no surface, behind, hidden, edge, collides, open air.</summary>
        /// <summary>Far visible-object rescue reach: far enough for city buildings, still readable.</summary>
        public const double RescueReachMetres = 300.0;

        public string LastReason { get; private set; } = "none";

        /// <summary>What the last scan spent: rays cast, and where each one was lost.</summary>
        public string CountLine { get; private set; } = "no scan yet";

        /// <summary>Rays the last scan cast, and hits it got, for the log.</summary>
        public int LastRays { get; private set; }
        public int LastHits { get; private set; }

        /// <summary>True when the last scan found a place for the words (a surface or open air).</summary>
        public bool Accepted { get; private set; }

        public string AcceptedName { get; private set; } = string.Empty;
        public string AcceptedKind { get; private set; } = string.Empty;
        public double AcceptedDistance { get; private set; }
        public double AcceptedFacing { get; private set; }

        /// <summary>How many candidate spots had their whole word box measured for blockers.</summary>
        public int LastClearanceCandidates { get; private set; }

        /// <summary>How many clearance rays the last scan cast across those candidates.</summary>
        public int LastClearanceRays { get; private set; }

        /// <summary>Rails and thin posts skipped by the last scan because a word cannot sit flat on them.</summary>
        public int LastSkippedRails { get; private set; }
        public int LastSkippedPosts { get; private set; }

        /// <summary>Valid spots for the last per-word search, best score first.</summary>
        public List<WordCandidate> LastWordCandidates { get; private set; } = new List<WordCandidate>();

        /// <summary>How many sample points one pass of the view has.</summary>
        public int SampleCount
        {
            get { return ViewGrid.Count; }
        }

        public int RaysAvailable(double now)
        {
            return _budget.Available(now);
        }

        /// <summary>Forget every pending search result and its last report for a new scene.</summary>
        public void Reset()
        {
            _candidates.Clear();
            _pending.Clear();
            LastWordCandidates.Clear();
            LastSkippedRails = 0;
            LastSkippedPosts = 0;
            _startIndex = 0;
            _airSide = 1;
            _wordMode = false;
            _rescueMode = false;
            _floorOnly = false;
            _tightSteep = false;
            LastReason = "none";
            CountLine = "no scan yet";
            LastRays = 0;
            LastHits = 0;
            Accepted = false;
            AcceptedName = string.Empty;
            AcceptedKind = string.Empty;
            AcceptedDistance = 0.0;
            AcceptedFacing = 0.0;
        }

        private struct Counters
        {
            public int Rays;
            public int Hits;
            public double NearHit;
            public double FarHit;
            public int TooNear;
            public int Hidden;
            public int Grazing;
            public int TooSmall;
            public int Used;
            public int Own;
            public int Stepped;
            public int Curved;
            public int Rails;
            public int Posts;
            public int FloorsBlocked;
            public int RooftopNonFloor;
        }

        /// <summary>
        /// Cast up to <paramref name="maxNew"/> pieces worth of rays, then fill
        /// <paramref name="results"/> with the places worth painting, best first.
        /// <paramref name="last"/> is where the last line went, so the next one moves on.
        /// <paramref name="speed"/> is the camera speed along the flight line, for the
        /// reference's reach numbers; zero is standing still.
        /// </summary>
        public void Collect(ScanView cam, IRayWorld world, IList<Vec3> taken, LinePlacement last,
            PlacementRules rules, int lineNow, int maxNew, double now, List<SurfaceHitData> results,
            Func<SurfaceHitData, bool> usable = null, double speed = 0.0,
            Func<SurfaceHitData, double> clearWidth = null, Func<SurfaceHitData, double> clearHeight = null,
            WordQuery word = null)
        {
            var stageStart = StageCosts != null ? Stopwatch.GetTimestamp() : 0;
            results.Clear();
            LastWordCandidates.Clear();
            LastReason = "none";
            LastRays = 0;
            LastHits = 0;
            LastClearanceCandidates = 0;
            LastClearanceRays = 0;
            LastSkippedRails = 0;
            LastSkippedPosts = 0;
            Accepted = false;
            AcceptedKind = string.Empty;
            _wordMode = word != null;
            _rescueMode = false;
            _floorOnly = word != null && RooftopPlacement.IsFloorOnly(word.SignStyle);
            _tightSteep = word != null && word.TightSteep && !_floorOnly;
            if (world == null || maxNew <= 0)
            {
                _wordMode = false;
                _floorOnly = false;
                _tightSteep = false;
                return;
            }

            _candidates.Clear();
            _pending.Clear();

            var minDistance = _settings.MinDistance;
            var maxDistance = _settings.MaxDistance;
            // 1.81.0: a word only goes to a nearby surface in view, never to a far wall.
            if (word != null)
            {
                maxDistance = LocalPlacement.Reach(maxDistance);
            }

            var margin = _settings.SurfaceMargin;
            var minWidth = _settings.MinBlockWidth;
            var baseWidth = _settings.MaxBlockWidth;
            var maxRows = Math.Max(1, _settings.MaxRowsPerSurface);
            var wordHeight = _settings.WordHeight > 0.0 ? _settings.WordHeight : LetterHeight.Reference;
            var lineSpacing = _settings.LineSpacing > 0.0 ? _settings.LineSpacing : 1.15;
            var spread = ViewGrid.Spread(_settings.ViewAngleDegrees);
            var counts = new Counters { NearHit = double.MaxValue, FarHit = 0.0 };

            // First: the camera's own forward ray, then the reference's 15 look rays. These put
            // the piece on the real wall or ground the camera looks at before the wider grid.
            // The distance window is the reference's own: nearest = max(min_dist, 3.5 +
            // min(speed*0.7, 16)), furthest = max(55, nearest + 10) (main.lua:1908-1915).
            double wallMin;
            double wallMax;
            if (word != null)
            {
                // Word placement does not stretch its reach with speed or the old 55 m floor.
                wallMin = minDistance;
                wallMax = maxDistance;
            }
            else
            {
                double refNear;
                double refFar;
                ReferencePlacement.WallReach(speed, true, out refNear, out refFar);
                wallMin = Math.Max(minDistance, refNear);
                wallMax = Math.Max(maxDistance, refFar);
            }
            if (_budget.TryTake(now))
            {
                VectorHit(cam, world, cam.Forward, 0.5, 0.5, true, taken, wallMin, wallMax,
                    margin, minWidth, baseWidth, maxRows, wordHeight, lineSpacing, ref counts);
            }

            for (var k = 0; k < ReferencePlacement.LookCount; k++)
            {
                if (!_budget.TryTake(now))
                {
                    break;
                }

                VectorHit(cam, world, ReferencePlacement.LookDirection(cam.Forward, k), 0.5, 0.5, true,
                    taken, wallMin, wallMax, margin, minWidth, baseWidth, maxRows, wordHeight,
                    lineSpacing, ref counts);
            }

            // Then the dense view grid for curved walls, narrow targets and side walls.
            var samples = 0;
            var want = Math.Min(_settings.MaxSampleRays, _budget.Available(now));
            for (var i = 0; i < ViewGrid.Count && samples < want; i++)
            {
                var sample = (_startIndex + i) % ViewGrid.Count;
                if (!_budget.TryTake(now))
                {
                    break;
                }

                samples++;
                double sx;
                double sy;
                ViewGrid.Sample(sample, spread, out sx, out sy);
                VectorHit(cam, world, cam.Ray(sx, sy), sx, sy, false, taken, minDistance, maxDistance,
                    margin, minWidth, baseWidth, maxRows, wordHeight, lineSpacing, ref counts);
            }

            if (samples > 0)
            {
                _startIndex = (_startIndex + samples) % ViewGrid.Count;
            }

            // 1.161.16: only when the switch is on and the probes found a tight area, a few
            // extra side rays look for steep walls within readable reach of the player.
            if (_tightSteep)
            {
                CastSteepWalls(cam, world, taken, minDistance, maxDistance, margin, minWidth, baseWidth,
                    maxRows, wordHeight, lineSpacing, now, ref counts);
            }

            TrimCandidates(cam);
            MeasureFreeSpace(world, margin, maxRows);
            // 1.83.0: the nearest surface sample to the view centre is the focus surface.
            // It stays in play even when its centre spot is busy, so its next free spot is
            // tried before another surface.
            var focusCollider = word != null && _pending.Count > 0 ? _pending[0].ColliderId : 0;
            _wordMode = false;

            LastRays = counts.Rays;
            LastHits = counts.Hits;
            LastSkippedRails = counts.Rails;
            LastSkippedPosts = counts.Posts;
            CountLine = BuildCountLine(ref counts);

            if (StageCosts != null)
            {
                StageCosts.Add(StageCostProfiler.ScanSurfaces,
                    (Stopwatch.GetTimestamp() - stageStart) * 1000.0 / Stopwatch.Frequency);
            }

            // Nothing in reach: wait for a wall that carries a whole word. A Rooftop sign
            // has no wall or air fallback: with no floor in reach it simply does not fit.
            if (_pending.Count == 0)
            {
                LastReason = _floorOnly ? "no floor in reach" : "no wall in reach";
                return;
            }

            // Per-word mode: score every candidate spot for this word alone and return them
            // best first. The old page scorer is not used here.
            if (word != null)
            {
                var scoreStart = StageCosts != null ? Stopwatch.GetTimestamp() : 0;
                EvaluateWordCandidates(cam, world, LocalPlacement.Reach(rules), word, usable,
                    maxNew, results, taken, focusCollider);
                if (StageCosts != null)
                {
                    StageCosts.Add(StageCostProfiler.ScoreLetters,
                        (Stopwatch.GetTimestamp() - scoreStart) * 1000.0 / Stopwatch.Frequency);
                }

                return;
            }

            // Measure every candidate, not only the first two. The probes cover the
            // whole word box at the size the caller will place. A short word must not
            // reuse the wider block capacity, and a post behind the word must show up
            // as an occluded spot instead of a clear one.
            LastClearanceCandidates = _pending.Count;
            for (var i = 0; i < _pending.Count; i++)
            {
                var pending = _pending[i];
                var boxWidth = clearWidth != null ? clearWidth(pending) : pending.Width;
                var boxHeight = clearHeight != null ? clearHeight(pending) : pending.Height;
                if (boxWidth <= 0.001 || double.IsNaN(boxWidth))
                {
                    boxWidth = pending.Width;
                }

                if (boxHeight <= 0.001 || double.IsNaN(boxHeight))
                {
                    boxHeight = pending.Height;
                }

                bool leftOpen, rightOpen;
                var clear = Clearance(world, cam.Position, pending, boxWidth, boxHeight,
                    out leftOpen, out rightOpen);
                var candidate = _candidates[i];
                candidate.Clear = clear;
                candidate.ClearLeft = leftOpen;
                candidate.ClearRight = rightOpen;
                _candidates[i] = candidate;
                pending.Clear = clear;
                pending.ClearLeft = leftOpen;
                pending.ClearRight = rightOpen;
                _pending[i] = pending;
                LastClearanceRays += ClearanceColumns * ClearanceRows;
            }

            var pick = 0;
            while (pick < maxNew && _candidates.Count > 0)
            {
                var decision = PlacementChoice.Choose(_candidates, rules, last, lineNow);
                LastReason = decision.Reason;
                if (!decision.Paints)
                {
                    break;
                }

                var index = decision.Index;
                var chosen = _pending[index];

                // The painter knows if the words fit the view and clear the blocks already up.
                // A surface it cannot use is dropped here, so the scan offers the next best
                // place in the same pass instead of proposing the same one for ever.
                if (usable != null && !usable(chosen))
                {
                    _candidates.RemoveAt(index);
                    _pending.RemoveAt(index);
                    continue;
                }

                chosen.Score = decision.Score;

                // A second block of the same line also needs its own space.
                results.Add(chosen);
                last = new LinePlacement
                {
                    Valid = true,
                    Line = lineNow,
                    Surface = chosen.ColliderId,
                    CentreX = chosen.Point.X,
                    CentreY = chosen.Point.Y,
                    CentreZ = chosen.Point.Z,
                    Width = chosen.Width,
                    Height = chosen.Height,
                    Along = chosen.Along
                };

                _candidates.RemoveAt(index);
                _pending.RemoveAt(index);
                pick++;
            }

            if (results.Count == 0)
            {
                // Walls were found but held (edge, hidden, collides, too close): wait for a clear wall.
                LastReason = "walls held";
            }

            if (results.Count > 0)
            {
                Accepted = true;
                AcceptedName = results[0].Name;
                AcceptedKind = results[0].Kind;
                AcceptedDistance = results[0].Distance;
                AcceptedFacing = results[0].Facing;
            }
        }

        /// <summary>
        /// Far visible-object rescue: cast a small fan out to the reference wall reach (55 m)
        /// and score those surfaces for one word. The distance cap is lifted to the reference
        /// reach, and the line area and reading-order anchor are ignored so a word can land on
        /// a visible building or wall ahead when no near spot fits. The normal scan is not
        /// changed; only the painter calls this after a due word has waited.
        /// </summary>
        public void CollectRescue(ScanView cam, IRayWorld world, IList<Vec3> taken,
            PlacementRules rules, int maxNew, double now, List<SurfaceHitData> results,
            Func<SurfaceHitData, bool> usable, WordQuery word)
        {
            var stageStart = StageCosts != null ? Stopwatch.GetTimestamp() : 0;
            results.Clear();
            LastWordCandidates.Clear();
            LastReason = "none";
            LastRays = 0;
            LastHits = 0;
            LastClearanceCandidates = 0;
            LastClearanceRays = 0;
            LastSkippedRails = 0;
            LastSkippedPosts = 0;
            Accepted = false;
            AcceptedKind = string.Empty;
                        _wordMode = false;
            _rescueMode = true;
            _floorOnly = false;
            _tightSteep = word != null && word.TightSteep && !RooftopPlacement.IsFloorOnly(word.SignStyle);

            if (world == null || maxNew <= 0 || word == null)
            {
                _rescueMode = false;
                return;
            }

            if (RooftopPlacement.IsFloorOnly(word.SignStyle))
            {
                // A Rooftop sign never uses the far wall rescue fan; it needs a floor near
                // the player or the cue is skipped.
                LastReason = "rooftop needs floor";
                _rescueMode = false;
                return;
            }


            _candidates.Clear();
            _pending.Clear();

            var minDistance = _settings.MinDistance;
            var rescueMax = Math.Max(RescueReachMetres, rules.MaxDistance);
            var margin = _settings.SurfaceMargin;
            var minWidth = _settings.MinBlockWidth;
            var baseWidth = _settings.MaxBlockWidth;
            var maxRows = Math.Max(1, _settings.MaxRowsPerSurface);
            var wordHeight = _settings.WordHeight > 0.0 ? _settings.WordHeight : LetterHeight.Reference;
            var lineSpacing = _settings.LineSpacing > 0.0 ? _settings.LineSpacing : 1.15;
            var counts = new Counters { NearHit = double.MaxValue, FarHit = 0.0 };

            // Camera forward and the reference look rays first, then a modest fan across
            // the lower and middle view where walls, roofs and building faces sit.
            if (_rescueBudget.TryTake(now))
            {
                VectorHit(cam, world, cam.Forward, 0.5, 0.5, true, taken, minDistance, rescueMax,
                    margin, minWidth, baseWidth, maxRows, wordHeight, lineSpacing, ref counts);
            }

            // The fan across the lower and middle view comes first: the reference look rays
            // point up to 14 degrees above the view centre and can miss buildings at the horizon.
            var stop = false;
            for (var iy = 0; iy < RescueYs.Length && !stop; iy++)
            {
                for (var ix = 0; ix < RescueXs.Length; ix++)
                {
                    if (!_rescueBudget.TryTake(now))
                    {
                        stop = true;
                        break;
                    }

                    VectorHit(cam, world, cam.Ray(RescueXs[ix], RescueYs[iy]), RescueXs[ix], RescueYs[iy], false, taken,
                        minDistance, rescueMax, margin, minWidth, baseWidth, maxRows, wordHeight,
                        lineSpacing, ref counts);
                }
            }

            for (var k = 0; k < ReferencePlacement.LookCount; k++)
            {
                if (!_rescueBudget.TryTake(now))
                {
                    break;
                }

                VectorHit(cam, world, ReferencePlacement.LookDirection(cam.Forward, k), 0.5, 0.5,
                    true, taken, minDistance, rescueMax, margin, minWidth, baseWidth, maxRows,
                    wordHeight, lineSpacing, ref counts);
            }

            TrimCandidates(cam);
            MeasureFreeSpace(world, margin, maxRows);
            _wordMode = false;

            LastRays = counts.Rays;
            LastHits = counts.Hits;
            LastSkippedRails = counts.Rails;
            LastSkippedPosts = counts.Posts;
            CountLine = BuildCountLine(ref counts);

            if (StageCosts != null)
            {
                StageCosts.Add(StageCostProfiler.ScanSurfaces,
                    (Stopwatch.GetTimestamp() - stageStart) * 1000.0 / Stopwatch.Frequency);
            }

            if (_pending.Count == 0)
            {
                LastReason = "no visible object in reach";
                _rescueMode = false;
                return;
            }

            var rescueRules = rules;
            rescueRules.MinDistance = minDistance;
            rescueRules.MaxDistance = rescueMax;
            var rescueWord = CopyForRescue(word);
            var scoreStart = StageCosts != null ? Stopwatch.GetTimestamp() : 0;
            EvaluateWordCandidates(cam, world, rescueRules, rescueWord, usable, maxNew, results,
                taken, _pending.Count > 0 ? _pending[0].ColliderId : 0);
            if (StageCosts != null)
            {
                StageCosts.Add(StageCostProfiler.ScoreLetters,
                    (Stopwatch.GetTimestamp() - scoreStart) * 1000.0 / Stopwatch.Frequency);
            }

            for (var i = 0; i < results.Count; i++)
            {
                var hit = results[i];
                hit.Rescue = true;
                results[i] = hit;
            }

            for (var i = 0; i < LastWordCandidates.Count; i++)
            {
                var candidate = LastWordCandidates[i];
                var hit = candidate.Hit;
                hit.Rescue = true;
                candidate.Hit = hit;
            }

            if (results.Count > 0)
            {
                Accepted = true;
                AcceptedName = results[0].Name;
                AcceptedKind = results[0].Kind;
                AcceptedDistance = results[0].Distance;
                AcceptedFacing = results[0].Facing;
            }

            _rescueMode = false;
        }

        private static WordQuery CopyForRescue(WordQuery source)
        {
            return new WordQuery
            {
                Word = source.Word,
                Measure = source.Measure,
                BaseWordHeight = source.BaseWordHeight,
                Style = source.Style,
                SignStyle = source.SignStyle,
                MarginShare = source.MarginShare,
                MinMargin = source.MinMargin,
                PlacedBoxes = source.PlacedBoxes,
                PlacedWords = source.PlacedWords,
                HasGhost = source.HasGhost,
                GhostBox = source.GhostBox,
                GhostWord = source.GhostWord,
                AllowSplit = source.AllowSplit,
                TightSteep = source.TightSteep,
                MinReadableCapShare = Math.Min(source.MinReadableCapShare, 0.003),
                EyeLevelRange = source.EyeLevelRange,
                // A later word of a line keeps its line origin and anchor on the far rescue
                // path too, so a rescue word cannot jump to another wall or far outside the
                // line area. A line's first word still rescues freely.
                Anchor = source.Anchor,
                HasLineOrigin = source.HasLineOrigin,
                LineOrigin = source.LineOrigin,
                LineAreaRadius = source.LineAreaRadius,
                NoShrink = false,
                PageAnchor = null
            };
        }

        private string BuildCountLine(ref Counters c)
        {
            var text = c.Rays + " ray(s), " + c.Hits + " hit";
            if (c.Hits > 0)
            {
                text += " at " + c.NearHit.ToString("0.0") + "-" + c.FarHit.ToString("0.0") + " m";
            }

            if (c.TooNear > 0)
            {
                text += ", " + c.TooNear + " too near or far";
            }

            if (c.Hidden > 0)
            {
                text += ", " + c.Hidden + " with nothing drawn";
            }

            if (c.Grazing > 0)
            {
                text += ", " + c.Grazing + " at a grazing angle";
            }

            if (c.TooSmall > 0)
            {
                text += ", " + c.TooSmall + " too small";
            }

            if (c.Used > 0)
            {
                text += ", " + c.Used + " already used";
            }

            if (c.Own > 0)
            {
                text += ", " + c.Own + " the drone itself";
            }

            if (c.Stepped > 0)
            {
                text += ", " + c.Stepped + " stepped past bare collider(s)";
            }

            if (c.Curved > 0)
            {
                text += ", " + c.Curved + " sized to a curve";
            }

            if (c.Rails > 0)
            {
                text += ", " + c.Rails + " on a rail skipped";
            }

            if (c.Posts > 0)
            {
                text += ", " + c.Posts + " on a post skipped";
            }

            if (c.FloorsBlocked > 0)
            {
                text += ", " + c.FloorsBlocked + " on a floor skipped (look down 30 degrees)";
            }

            if (c.RooftopNonFloor > 0)
            {
                text += ", " + c.RooftopNonFloor + " non-floor skipped for Rooftop";
            }

            return text;
        }

        /// <summary>
        /// One ray from the camera, through the same tests for a wall, a floor or the reference
        /// pass. Adds the candidate to the pending lists when it is usable.
        /// </summary>
        private void VectorHit(ScanView cam, IRayWorld world, Vec3 direction, double x, double y, bool direct,
            IList<Vec3> taken, double minDistance, double maxDistance, double margin, double minWidth,
            double baseWidth, int maxRows, double wordHeight, double lineSpacing, ref Counters c)
        {
            c.Rays++;
            RayHit rayHit;
            if (!world.Cast(cam.Position, direction, maxDistance, out rayHit))
            {
                return;
            }

            c.Hits++;
            if (rayHit.Distance < c.NearHit)
            {
                c.NearHit = rayHit.Distance;
            }

            if (rayHit.Distance > c.FarHit)
            {
                c.FarHit = rayHit.Distance;
            }

            if (rayHit.Distance > maxDistance)
            {
                return;
            }

            if (rayHit.Own)
            {
                c.Own++;
                return;
            }

            // A level often has two things in the same place: a plain collider with nothing
            // drawn, and the wall he sees a little behind it. Step past a bare collider and
            // take the next one that has something drawn.
            var steppedThis = 0;
            var have = true;
            while (!rayHit.Drawn && steppedThis < ScanSteps)
            {
                steppedThis++;
                var restart = rayHit.Point + direction * 0.05;
                var left = maxDistance - (restart - cam.Position).Length;
                RayHit past;
                if (left <= 0.1 || !world.Cast(restart, direction, left, out past))
                {
                    have = false;
                    break;
                }

                rayHit = past;
                if (rayHit.Own)
                {
                    c.Own++;
                    have = false;
                    break;
                }
            }

            if (steppedThis > 0)
            {
                c.Stepped += steppedThis;
            }

            if (!have || !rayHit.Drawn)
            {
                c.Hidden++;
                return;
            }

            // Distance from the eye, counted from the first hit even when the ray stepped on.
            var hitDistance = (rayHit.Point - cam.Position).Length;
            if (hitDistance < minDistance || hitDistance > maxDistance)
            {
                c.TooNear++;
                return;
            }

            // Normal points from the surface towards the drone.
            var normal = rayHit.Normal;
            if (Vec3.Dot(normal, cam.Position - rayHit.Point) < 0.0)
            {
                normal = normal * -1.0;
            }

            var facing = Vec3.Dot(normal, direction * -1.0);
            if (!_floorOnly && facing < PlacementChoice.MinFacing &&
                !(_tightSteep && facing >= TightAreaRules.SteepMinFacing))
            {
                c.Grazing++;
                return;
            }

            // Classify the surface family before any fit. Rails and thin posts are skipped:
            // a word cannot sit flat on them. Ceilings get an upright frame and ramps keep
            // their uphill up axis in the ramp plane.
            var baseXform = PiecePlacement.For(rayHit.Point, normal, cam.Forward, cam.Right);
            var surfaceType = SurfaceRules.Classify(normal, rayHit.Name, rayHit.HalfExtents,
                baseXform.Right, baseXform.Up, false);
            if (surfaceType == SurfaceType.Rail)
            {
                c.Rails++;
                return;
            }

            if (surfaceType == SurfaceType.Post)
            {
                c.Posts++;
                return;
            }

            if (!SurfaceRules.CanHoldWord(surfaceType))
            {
                c.Grazing++;
                return;
            }

            // 1.161.16: a wall at a steep angle to the view direction in a tight area gets
            // the steep-wall readability and near-player rules. Off or open rooms never set it.
            var tightSteepHit = _tightSteep && surfaceType == SurfaceType.Wall &&
                                TightAreaRules.IsSteepWall(normal, cam.Forward);

            // The further away the words stand, the bigger the letters, so a letter keeps
            // about the same size on screen. The block width grows with the letters too.
            var capHeight = LetterHeight.At(hitDistance, wordHeight);
            var sizeFactor = capHeight / wordHeight;
            var rowHeight = capHeight * lineSpacing;
            var maxWidth = baseWidth * sizeFactor;

            SurfaceFrame frame;
            var standingSurfacePoint = rayHit.Point;
            if (_floorOnly)
            {
                // 1.161.1: Rooftop stands only on a floor. Walls, ceilings, ramps, curved
                // surfaces and air are skipped; the sign feet sit flat on the floor and its
                // letter faces stand at 90 degrees to the floor facing the player.
                if (surfaceType != SurfaceType.Floor)
                {
                    c.RooftopNonFloor++;
                    return;
                }

                Vec3 standUp, standNormal, standRight, standAway, standPoint;
                if (!RooftopPlacement.TryStandingFrame(rayHit.Point, normal, cam, capHeight,
                        out standUp, out standNormal, out standRight, out standAway, out standPoint))
                {
                    c.RooftopNonFloor++;
                    return;
                }

                normal = standNormal;
                facing = Vec3.Dot(normal, Vec3.Normalize(cam.Position - standPoint));
                frame = new SurfaceFrame
                {
                    Up = standUp,
                    Right = standRight,
                    Away = standAway
                };
                standingSurfacePoint = standPoint;
            }
            else
            {
                // A flat floor word is allowed only when the player looks down enough. The
                // chosen threshold is 30 degrees below level; a level or upward view never
                // gets one. A Rooftop floor sign is upright and uses its own floor rule.
                if (surfaceType == SurfaceType.Floor && !SurfaceRules.FloorAllowed(cam.Forward))
                {
                    c.FloorsBlocked++;
                    return;
                }

                frame = SurfaceRules.Frame(surfaceType, normal, cam.Forward, cam.Right, cam.Up);
            }

            var xform = baseXform;
            xform.Up = frame.Up;
            xform.Right = frame.Right;
            xform.Away = frame.Away;
            var floor = surfaceType == SurfaceType.Floor;

            double surfaceWidth;
            double surfaceHeight;
            CapacityResult capacity;
            if (_floorOnly)
            {
                surfaceWidth = PlacementMath.ExtentAlong(rayHit.HalfExtents, xform.Right) * 2.0;
                surfaceHeight = rowHeight;
                if (surfaceWidth <= 0.35)
                {
                    c.TooSmall++;
                    return;
                }

                capacity = new CapacityResult
                {
                    Width = Math.Max(0.05, Math.Min(surfaceWidth - margin, maxWidth)),
                    Rows = 1,
                    Height = rowHeight
                };
            }
            else
            {
                surfaceWidth = PlacementMath.ExtentAlong(rayHit.HalfExtents, xform.Right) * 2.0;
                surfaceHeight = PlacementMath.ExtentAlong(rayHit.HalfExtents, xform.Up) * 2.0;
                capacity = PlacementMath.Capacity(surfaceWidth, surfaceHeight, margin, minWidth, maxWidth,
                    rowHeight, maxRows);
                if (capacity.Rows <= 0 || capacity.Width <= 0.05)
                {
                    // A short or narrow surface may still hold one word at the 60% floor. Keep
                    // it for the free-space probe; the painter then scales the word or skips it.
                    var minRow = rowHeight * WallFit.MinScale;
                    if (surfaceWidth > 0.20 && surfaceHeight >= minRow)
                    {
                        capacity.Width = Math.Max(0.05,
                            Math.Min(surfaceWidth - margin * 0.5, maxWidth));
                        capacity.Rows = 1;
                        capacity.Height = Math.Max(minRow, Math.Min(rowHeight, surfaceHeight));
                    }
                }
            }

            if (capacity.Rows <= 0 || capacity.Width <= 0.05)
            {
                c.TooSmall++;
                return;
            }

            // 1.161.88: a ray that lands on the same wall within the least spacing the
            // repeat rule can use is a repeat of a kept sample. Drop it before the curve
            // probes run, instead of after them, so a heavy wall is not probed twice.
            if (!_floorOnly)
            {
                var floorSpacing = _wordMode ? 0.75 : 1.1;
                for (var k = 0; k < _pending.Count; k++)
                {
                    var other = _pending[k];
                    if (other.ColliderId == rayHit.Id &&
                        (other.SurfacePoint - rayHit.Point).Length < floorSpacing)
                    {
                        return;
                    }
                }
            }

            // Curves: a wall that falls away from the plane of the hit gets a narrower piece.
            // A standing Rooftop floor sign is flat by rule and uses the floor footprint probe.
            if (!_floorOnly)
            {
                var halfWanted = Math.Min(capacity.Width, maxWidth) * 0.5;
                bool hitEdge;
                var halfFlat = FlatHalfWidth(world, rayHit.Id, rayHit.Point, normal, xform.Right,
                    xform.Up, halfWanted, maxDistance, out hitEdge);
                var narrowed = halfFlat < halfWanted - 0.01;
                // Only a real curve may shrink the piece. A small flat wall object keeps the
                // capacity its own bounds gave it, and the free-space check limits the word.
                if (narrowed && !CurveFit.Room(halfFlat))
                {
                    c.TooSmall++;
                    return;
                }

                if (narrowed)
                {
                    capacity.Width = halfFlat * 2.0;
                    c.Curved++;
                    if (!hitEdge && surfaceType != SurfaceType.Ceiling && surfaceType != SurfaceType.Floor)
                    {
                        surfaceType = SurfaceType.Curved;
                    }
                }
            }

            // 1.83.0: in word mode keep the surface sample even when its centre point is
            // held by a live or fading word. The spot grid below can then find the next
            // free spot on the same surface before moving to another surface.
            if (!_wordMode && IsTaken(rayHit.Point, taken))
            {
                c.Used++;
                return;
            }

            var viewPoint = _floorOnly ? standingSurfacePoint : rayHit.Point;
            if (direct)
            {
                double px, py, pz;
                if (cam.Project(viewPoint, out px, out py, out pz))
                {
                    x = px;
                    y = py;
                }
            }

            // Two rays on the same wall close together are one place, not two candidates.
            for (var k = 0; k < _pending.Count; k++)
            {
                var spacing = _wordMode
                    ? Math.Max(0.75, Math.Min(1.8, capacity.Width * 0.35))
                    : Math.Max(1.1, capacity.Width * 0.8);
                if (_pending[k].ColliderId == rayHit.Id &&
                    (_pending[k].SurfacePoint - viewPoint).Length < spacing)
                {
                    return;
                }
            }

            var squareness = Math.Abs(Vec3.Dot(normal, cam.Forward));
            var vertical = 1.0 - Math.Abs(normal.Y);
            var distance = _floorOnly ? (standingSurfacePoint - cam.Position).Length : hitDistance;
            var along = _floorOnly
                ? Vec3.Dot(standingSurfacePoint - cam.Position, cam.Forward)
                : Vec3.Dot(rayHit.Point - cam.Position, cam.Forward);
            var score = PlacementMath.Score(facing, vertical, distance, x, y);
            if (vertical > 0.6)
            {
                score += 0.3;
            }

            var signPoint = _floorOnly
                ? standingSurfacePoint + normal * WallFit.Standoff(WorldStyle.Neon, capHeight)
                : xform.Position;
            var hit = new SurfaceHitData
            {
                Name = rayHit.Name,
                Kind = SurfaceRules.Label(surfaceType),
                SurfaceType = surfaceType,
                Floor = floor,
                StandingOnFloor = _floorOnly,
                TightSteep = tightSteepHit,
                FloorY = _floorOnly ? rayHit.Point.Y : 0.0,
                Facing = facing,
                Point = signPoint,
                SurfacePoint = viewPoint,
                Normal = normal,
                Right = xform.Right,
                Up = xform.Up,
                Away = xform.Away,
                ColliderId = rayHit.Id,
                Distance = distance,
                Along = along,
                Clear = 0.0,
                Width = capacity.Width,
                Height = capacity.Height,
                Rows = capacity.Rows,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                Score = score,
                ViewX = x,
                ViewY = y
            };

            _pending.Add(hit);
            _candidates.Add(new PlacementCandidate
            {
                Surface = hit.ColliderId,
                Floor = floor,
                Reference = direct,
                Facing = facing,
                Squareness = squareness,
                Vertical = vertical,
                Distance = hit.Distance,
                Along = hit.Along,
                ViewX = x,
                ViewY = y,
                Clear = 0.0,
                Width = capacity.Width,
                Height = capacity.Height,
                CentreX = hit.Point.X,
                CentreY = hit.Point.Y,
                CentreZ = hit.Point.Z
            });
        }

        /// <summary>
        /// Replace the collider-bounds size with the real free room around each kept hit.
        /// Short rays reject a corner, doorway, window opening or another surface. The
        /// painter then fits each word to that free room, with the 60% scale floor.
        /// </summary>
        private void MeasureFreeSpace(IRayWorld world, double margin, int maxRows)
        {
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                var hit = _pending[i];
                var maxHalfWidth = Math.Max(0.05, (hit.Width + margin) * 0.5);
                var maxHalfHeight = Math.Max(0.05, (hit.Height + margin) * 0.5);
                if (hit.StandingOnFloor)
                {
                    // A Rooftop floor sign probes the floor under its own footprint, not back
                    // to a wall plane behind an upright sign.
                    double floorWidth;
                    if (!RooftopPlacement.MeasureFloorFootprint(world, hit, Math.Max(0.20, hit.Width),
                            out floorWidth))
                    {
                        _pending.RemoveAt(i);
                        _candidates.RemoveAt(i);
                        continue;
                    }

                    var standingWidth = Math.Min(hit.Width, Math.Max(0.05, floorWidth - margin));
                    if (standingWidth <= 0.20)
                    {
                        _pending.RemoveAt(i);
                        _candidates.RemoveAt(i);
                        continue;
                    }

                    hit.Width = standingWidth;
                    hit.FreeWidth = floorWidth;
                    hit.FreeHeight = hit.RowHeight;
                    hit.FreeMeasured = true;
                    hit.FreeOffsetX = 0.0;
                    hit.FreeOffsetY = 0.0;
                    hit.Rows = 1;
                    hit.Height = hit.RowHeight;
                    _pending[i] = hit;
                    var standingCandidate = _candidates[i];
                    standingCandidate.Width = hit.Width;
                    standingCandidate.Height = hit.Height;
                    _candidates[i] = standingCandidate;
                    continue;
                }

                var space = WallFit.Measure(world, hit.SurfacePoint, hit.Normal, hit.Right, hit.Up,
                    hit.ColliderId, maxHalfWidth, maxHalfHeight);
                var keep = space.Valid;
                var usableWidth = 0.0;
                var usableHeight = 0.0;
                var blockHeight = 0.0;
                var rows = 0;
                if (keep)
                {
                    usableWidth = space.Width - margin;
                    usableHeight = space.Height - margin;
                    var minRow = hit.RowHeight * WallFit.MinScale;
                    if (usableWidth <= 0.05 || usableHeight < minRow)
                    {
                        keep = false;
                    }
                    else
                    {
                        rows = (int)Math.Floor(usableHeight / hit.RowHeight + 1e-6);
                        rows = Math.Max(1, Math.Min(maxRows, rows));
                        blockHeight = Math.Min(usableHeight, rows * hit.RowHeight);
                    }
                }

                if (!keep)
                {
                    _pending.RemoveAt(i);
                    _candidates.RemoveAt(i);
                    continue;
                }

                hit.FreeWidth = space.Width;
                hit.FreeHeight = space.Height;
                hit.FreeMeasured = true;
                hit.FreeOffsetX = 0.0;
                hit.FreeOffsetY = 0.0;
                hit.Width = usableWidth;
                hit.Rows = rows;
                hit.Height = blockHeight;
                _pending[i] = hit;
                var candidate = _candidates[i];
                candidate.Width = hit.Width;
                candidate.Height = hit.Height;
                _candidates[i] = candidate;
            }
        }

        /// <summary>
        /// Score every kept surface spot for one word, best first. A candidate with a hidden
        /// letter, a cut letter, too small a view size or an overlap is not valid and is not
        /// in the list. All valid spots stay in LastWordCandidates for the report and tests;
        /// the best few go into results.
        /// </summary>
        private void EvaluateWordCandidates(ScanView cam, IRayWorld world, PlacementRules rules,
            WordQuery word, Func<SurfaceHitData, bool> usable, int maxNew, List<SurfaceHitData> results,
            IList<Vec3> taken, int focusCollider)
        {
            var valid = _valid;
            valid.Clear();
            _candidatePoolUsed = 0;
            var reject = "no good spot";
            var haveLosing = false;
            var losingSpot = Vec3.Zero;
            var losingHeuristic = double.NegativeInfinity;
            var losingReason = string.Empty;

            // A small grid of test spots around every kept wall hit. One wall usually has
            // only one or two rays on it, and those points can sit near an edge, a corner or
            // the ceiling. The offsets give the word its own room beside the words already
            // up and below the ceiling, and every spot is still scored on its own fit.
            var baseHeight = word.BaseWordHeight > 0.0001 ? word.BaseWordHeight : LetterHeight.Reference;
            var spots = _spots;
            spots.Clear();
            if (word.WorkMeasure == null)
            {
                word.WorkMeasure = new ScaledWordMeasure(word.Measure, 1.0);
            }

            var workMeasure = word.WorkMeasure;
            var spacing = 0.50;
            var spacingSq = spacing * spacing;

            var floorOnly = _floorOnly || RooftopPlacement.IsFloorOnly(word.SignStyle);

            // 1.84.0: a phrase that follows a previous phrase in view gets its lyric-page
            // row below and nearby close spots first. A Rooftop floor sign stands on its own
            // floor spot, never at a wall page anchor.
            if (!floorOnly && word.PageAnchor != null && word.PageAnchor.Valid)
            {
                PhrasePagePlacement.AddSpots(spots, cam, word, rules);
            }

            // A word that continues a line gets its planned continuation spots first:
            // same row to the right if it fits, or the left of the next row below.
            if (!floorOnly && word.Anchor.Valid)
            {
                var anchor = word.Anchor;
                var template = anchor.Template;
                var anchorScale = template.CapHeight > 0.0001 ? template.CapHeight / baseHeight : 1.0;
                workMeasure.Set(word.Measure, anchorScale);
                var anchorWidth = word.Measure == null ? 0.0 : workMeasure.Measure(word.Word);
                if (anchorWidth > 0.001 && anchor.MaxWidth > 0.001 && anchorWidth <= anchor.MaxWidth + 1e-4)
                {
                    var row = anchor.Row;
                    var x = anchor.PenX < 0.0 ? 0.0 : anchor.PenX;
                    if (x > 1e-6 && x + anchorWidth > anchor.MaxWidth + 1e-4)
                    {
                        row++;
                        x = 0.0;
                    }

                    if (row < anchor.MaxRows)
                    {
                        AddAnchorSpot(spots, cam, anchor, template, x, anchorWidth, row,
                            row == anchor.Row ? 3 : 2, rules);
                    }

                    // Even when the current row fits, the next row below is the fallback
                    // wrap spot if the letters on the current row hit a bad spot.
                    if (row == anchor.Row && row + 1 < anchor.MaxRows)
                    {
                        AddAnchorSpot(spots, cam, anchor, template, 0.0, anchorWidth, row + 1, 1, rules);
                    }
                }
            }

            // 1.153.0: a light parallel list of spot points and collider ids keeps the
            // duplicate check from copying the whole large hit struct per comparison.
            _spotPoints.Clear();
            _spotColliders.Clear();
            for (var k = 0; k < spots.Count; k++)
            {
                _spotPoints.Add(spots[k].SurfacePoint);
                _spotColliders.Add(spots[k].ColliderId);
            }
            for (var b = 0; b < _pending.Count; b++)
            {
                var baseHit = _pending[b];
                var baseScale = baseHit.CapHeight / baseHeight;
                workMeasure.Set(word.Measure, baseScale);
                var wordWidth = word.Measure == null ? 0.0 : workMeasure.Measure(word.Word);
                if (wordWidth <= 0.001 || double.IsNaN(wordWidth))
                {
                    continue;
                }

                var wordHeight = Math.Max(baseHit.RowHeight, baseHit.CapHeight * 1.25);
                // 1.83.0: step past a word and the 0.5 m line gap. An extra step at 1.25x
                // covers the sideways growth in cap size, so the next free spot beside a
                // busy phrase is on the same test grid.
                var stepX = _wordMode
                    ? Math.Max(0.55, wordWidth + SurfaceGuard.BetweenWordsGapMetres)
                    : Math.Max(0.55, wordWidth * 1.2);
                var stepY = Math.Max(0.45, wordHeight * 1.1);
                // Far spots step in metres the size of a whole word. A 2-cell grid around a
                // 200 m wall would waste rays and produce spots nowhere near the surface; use
                // the hit itself there. The near grid stays for close walls.
                var farSpot = _rescueMode || baseHit.Distance > 28.0;
                var leastOffset = _rescueMode || floorOnly ? 0 : (farSpot ? 0 : -2);
                var mostOffset = _rescueMode || floorOnly ? 0 : (farSpot ? 0 : 2);
                var offsetsX = farSpot ? null : (_wordMode ? WordOffsetsX : GridOffsetsX);
                var offsetCount = offsetsX == null ? 1 : offsetsX.Length;
                for (var oy = leastOffset; oy <= mostOffset; oy++)
                {
                    for (var xi = 0; xi < offsetCount; xi++)
                    {
                        var shiftX = offsetsX == null ? 0.0 : offsetsX[xi] * stepX;
                        var shiftY = oy * stepY;
                        var spot = baseHit;
                        if (Math.Abs(shiftX) > 1e-12 || oy != 0)
                        {
                            spot.SurfacePoint = baseHit.SurfacePoint + baseHit.Right * shiftX +
                                                baseHit.Up * shiftY;
                            spot.Point = baseHit.Point + baseHit.Right * shiftX + baseHit.Up * shiftY;
                            spot.FreeOffsetX = baseHit.FreeOffsetX + shiftX;
                            spot.FreeOffsetY = baseHit.FreeOffsetY + shiftY;
                            var rel = spot.SurfacePoint - cam.Position;
                            spot.Distance = rel.Length;
                            spot.Along = Vec3.Dot(rel, cam.Forward);
                        }

                        if (spot.Distance < rules.MinDistance || spot.Distance > rules.MaxDistance ||
                            spot.Along < rules.MinAhead)
                        {
                            continue;
                        }

                        var duplicate = false;
                        var pointCount = _spotPoints.Count;
                        for (var k = 0; k < pointCount; k++)
                        {
                            if (_spotColliders[k] == spot.ColliderId &&
                                (_spotPoints[k] - spot.SurfacePoint).SqrLength < spacingSq)
                            {
                                duplicate = true;
                                break;
                            }
                        }

                        if (!duplicate)
                        {
                            if (Math.Abs(shiftX) > 1e-12 || oy != 0)
                            {
                                if (spot.Distance > 0.001)
                                {
                                    spot.CapHeight = LetterHeight.At(spot.Distance, baseHeight);
                                    var factor = spot.CapHeight / baseHeight;
                                    spot.RowHeight = baseHit.RowHeight * factor /
                                                      Math.Max(0.001, baseHit.CapHeight / baseHeight);
                                }

                                if (spot.StandingOnFloor)
                                {
                                    // Keep the feet at FloorY while the centre moves up or down
                                    // with the cap height. Horizontal shift stays on the floor.
                                    spot.SurfacePoint = new Vec3(
                                        baseHit.SurfacePoint.X + baseHit.Right.X * shiftX,
                                        spot.FloorY + spot.CapHeight * 0.5,
                                        baseHit.SurfacePoint.Z + baseHit.Right.Z * shiftX);
                                    spot.Point = spot.SurfacePoint +
                                                 spot.Normal * WallFit.Standoff(word.Style, spot.CapHeight);
                                    var shiftedRel = spot.SurfacePoint - cam.Position;
                                    spot.Distance = shiftedRel.Length;
                                    spot.Along = Vec3.Dot(shiftedRel, cam.Forward);
                                }
                            }

                            spots.Add(spot);
                            _spotPoints.Add(spot.SurfacePoint);
                            _spotColliders.Add(spot.ColliderId);
                        }
                    }
                }
            }

            if (spots.Count == 0)
            {
                LastReason = floorOnly ? "no floor spot near the player" : "no wall in reach";
                return;
            }

            // Test the spots nearest to eye level and squarest first. All fit spots are
            // scored for this word so the chosen spot is the best of them.
            _spotOrder.Clear();
            _spotOrderKeys.Clear();
            for (var si = 0; si < spots.Count; si++)
            {
                _spotOrder.Add(si);
                _spotOrderKeys.Add(Heuristic(cam, spots[si]));
            }
            _spotOrder.Sort(_spotOrderCompare);

            LastClearanceCandidates = spots.Count;
            for (var oi = 0; oi < _spotOrder.Count; oi++)
            {
                var spot = spots[_spotOrder[oi]];
                var candidate = WordPlacement.Evaluate(world, cam, spot, rules, word, _wordScratch);
                if (!candidate.Valid)
                {
                    if (reject == "no good spot")
                    {
                        reject = candidate.Reason;
                    }

                    var lostAt = Heuristic(cam, spot);
                    if (!haveLosing || lostAt > losingHeuristic)
                    {
                        haveLosing = true;
                        losingSpot = spot.SurfacePoint;
                        losingHeuristic = lostAt;
                        losingReason = candidate.Reason;
                    }

                    continue;
                }

                // Once a line has an anchor on a surface, a later word only takes a planned
                // continuation spot on that same surface. It never jumps to another wall or
                // back to the top of the same wall, so one line stays in one area and reads
                // left to right, then below from the left.
                if (!floorOnly && word.Anchor.Valid &&
                    (candidate.Hit.ColliderId != word.Anchor.SurfaceId || !candidate.Hit.AnchorPreferred))
                {
                    if (reject == "no good spot")
                    {
                        reject = "line surface full";
                    }

                    continue;
                }

                // A planned continuation spot sits a row below or beside the line on purpose;
                // the 0.5 m word gap and screen overlap checks keep it separate. Other free
                // spots never land inside a held spot while its word lives or fades.
                if (!candidate.Hit.AnchorPreferred &&
                    LocalPlacement.IsTaken(candidate.Hit.Point, taken))
                {
                    reject = "used spot";
                    continue;
                }

                if (usable != null && !usable(candidate.Hit))
                {
                    reject = "not usable";
                    var blockedAt = Heuristic(cam, candidate.Hit);
                    if (!haveLosing || blockedAt > losingHeuristic)
                    {
                        haveLosing = true;
                        losingSpot = candidate.Hit.SurfacePoint;
                        losingHeuristic = blockedAt;
                        losingReason = "not usable";
                    }

                    continue;
                }

                WordCandidate kept;
                if (_candidatePoolUsed < _candidatePool.Count)
                {
                    kept = _candidatePool[_candidatePoolUsed];
                }
                else
                {
                    kept = new WordCandidate();
                    _candidatePool.Add(kept);
                }

                _candidatePoolUsed++;
                kept.CopyFrom(candidate);
                valid.Add(kept);
                if (_rescueMode)
                {
                    // One clear far spot is enough for a due word; scoring every ray hit
                    // was a large frame hitch.
                    break;
                }
            }

            // 1.83.0: nearest free spot on the focus surface first, then a cleaner surface
            // at about the same distance, then the other nearby surfaces.
            LocalPlacement.SortWordCandidates(valid, cam, focusCollider, word.PlacedWords);
            // 1.84.0: keep consecutive phrases in one tidy lyric page while the previous
            // phrase is in view; close spots only, or leave empty for the centre-first air panel.
            if (!floorOnly && word.PageAnchor != null && word.PageAnchor.Valid)
            {
                PhrasePagePlacement.SortFollowOn(valid, cam, word.PageAnchor);
                if (valid.Count == 0 && reject == "no good spot")
                {
                    reject = "no close spot near previous phrase";
                }
            }

            for (var i = 0; i < valid.Count; i++)
            {
                var candidate = valid[i];
                var hit = candidate.Hit;
                if (i + 1 < valid.Count)
                {
                    var next = valid[i + 1];
                    hit.HasRunnerUp = true;
                    hit.RunnerUpSpot = next.Hit.SurfacePoint;
                    hit.RunnerUpScore = next.Score;
                    hit.RunnerUpReason = "runner-up";
                    hit.HasLosingSpot = true;
                    hit.LosingSpot = next.Hit.SurfacePoint;
                    hit.LosingScore = next.Score;
                    hit.LosingReason = "runner-up";
                }
                else if (haveLosing)
                {
                    hit.HasRunnerUp = false;
                    hit.HasLosingSpot = true;
                    hit.LosingSpot = losingSpot;
                    hit.LosingScore = -1.0;
                    hit.LosingReason = losingReason;
                }

                hit.PickReason = WordPlacement.FormatPickReason(word.Word, hit, hit.HasRunnerUp,
                    hit.RunnerUpSpot, hit.RunnerUpScore, hit.RunnerUpReason, hit.HasLosingSpot,
                    hit.LosingSpot, hit.LosingScore, hit.LosingReason);
                candidate.Hit = hit;
                candidate.SurfaceType = hit.SurfaceType;
                candidate.HasRunnerUp = hit.HasRunnerUp;
                candidate.RunnerUpSpot = hit.RunnerUpSpot;
                candidate.RunnerUpScore = hit.RunnerUpScore;
                candidate.RunnerUpReason = hit.RunnerUpReason;
                candidate.HasLosingSpot = hit.HasLosingSpot;
                candidate.LosingSpot = hit.LosingSpot;
                candidate.LosingScore = hit.LosingScore;
                candidate.LosingReason = hit.LosingReason;
                candidate.PickReason = hit.PickReason;
                valid[i] = candidate;
                LastWordCandidates.Add(candidate);
            }

            var take = Math.Min(maxNew, valid.Count);
            for (var i = 0; i < take; i++)
            {
                results.Add(valid[i].Hit);
            }

            if (results.Count > 0)
            {
                LastReason = "painted";
                Accepted = true;
                AcceptedName = results[0].Name;
                AcceptedKind = results[0].Kind;
                AcceptedDistance = results[0].Distance;
                AcceptedFacing = results[0].Facing;
            }
            else
            {
                LastReason = reject;
            }
        }

        private static void AddAnchorSpot(List<SurfaceHitData> spots, ScanView cam,
            LineAnchorState anchor, SurfaceHitData template, double x, double wordWidth, int row,
            int priority, PlacementRules rules)
        {
            var desired = anchor.PointFor(x, wordWidth, row);
            var rel = desired - cam.Position;
            var distance = rel.Length;
            var along = Vec3.Dot(rel, cam.Forward);
            if (distance < rules.MinDistance || distance > rules.MaxDistance || along < rules.MinAhead)
            {
                return;
            }

            for (var k = 0; k < spots.Count; k++)
            {
                if (spots[k].ColliderId == template.ColliderId &&
                    (spots[k].SurfacePoint - desired).SqrLength < 0.0025 && spots[k].AnchorPriority > 0)
                {
                    return;
                }
            }

            var spot = template;
            spot.SurfacePoint = desired;
            spot.Point = template.Point + (desired - template.SurfacePoint);
            spot.Distance = distance;
            spot.Along = along;
            spot.AnchorPreferred = true;
            spot.AnchorPriority = priority;
            spot.FreeMeasured = false;
            spots.Add(spot);
        }

        private static double Heuristic(ScanView cam, SurfaceHitData hit)
        {
            var toCam = Vec3.Normalize(cam.Position - hit.SurfacePoint);
            var square = Math.Abs(Vec3.Dot(Vec3.Normalize(hit.Normal), toCam));
            var eye = 1.0 - Math.Abs(hit.SurfacePoint.Y - cam.Position.Y) / 2.5;
            if (eye < 0.0)
            {
                eye = 0.0;
            }

            double vx, vy, vz;
            var centered = 0.0;
            if (cam.Project(hit.SurfacePoint, out vx, out vy, out vz))
            {
                var dx = (vx - 0.5) * 1.6;
                var dy = (vy - 0.5) * 1.0;
                centered = 1.0 - Math.Sqrt(dx * dx + dy * dy);
                if (centered < 0.0)
                {
                    centered = 0.0;
                }
            }

            return square * 0.45 + eye * 0.35 + centered * 0.20;
        }

        private void AddOpenAir(ScanView cam, IRayWorld world, IList<Vec3> taken, PlacementRules rules,
            double now, double speed, int maxRows, double wordHeight, double lineSpacing, double baseWidth,
            Func<SurfaceHitData, bool> usable, List<SurfaceHitData> results)
        {
            var reach = ReferencePlacement.OpenReach(speed, true);
            var capHeight = LetterHeight.At(reach, wordHeight);
            var sizeFactor = wordHeight > 0.0001 ? capHeight / wordHeight : 1.0;
            var width = Math.Min(baseWidth * sizeFactor, ReferencePlacement.OpenMaxWidth);
            var halfWidth = width * 0.5;
            var rows = maxRows;

            _airSide = -_airSide;
            var ahead = ReferencePlacement.Flat(cam.Forward);
            if (ahead.Length < 0.5)
            {
                ahead = new Vec3(0.0, 0.0, 1.0);
            }

            var across = Vec3.Cross(Vec3.Up, ahead);
            var aside = ReferencePlacement.AirAside(reach, halfWidth, _airSide);
            var footX = cam.Position.X + ahead.X * reach + across.X * aside;
            var footZ = cam.Position.Z + ahead.Z * reach + across.Z * aside;

            // The reference casts down from the foot to find the ground (main.lua:2170-2172).
            // If there is no ground in that window, the free-air fallback keeps the same eye
            // height above the camera so the piece still sits at the reference reach.
            var groundY = cam.Position.Y - 1.7;
            var foot = new Vec3(footX, cam.Position.Y + ReferencePlacement.OpenFootAboveEye, footZ);
            RayHit ground;
            if (world.Cast(foot, new Vec3(0.0, -1.0, 0.0), 30.0, out ground) &&
                ground.Point.Y < cam.Position.Y - 0.3 && ground.Point.Y > cam.Position.Y - 12.0)
            {
                groundY = ground.Point.Y;
            }

            var air = ReferencePlacement.Air(cam.Position, cam.Forward, cam.Right, reach, capHeight, halfWidth,
                groundY, _airSide, 0.0);
            var rowsCount = Math.Max(1, rows);
            var rowHeight = capHeight * lineSpacing;
            double vx = 0.5, vy = 0.5, vz;
            cam.Project(air.Centre, out vx, out vy, out vz);
            var toCamera = Vec3.Normalize(cam.Position - air.Centre);
            var hit = new SurfaceHitData
            {
                Name = "open air",
                Kind = "air",
                SurfaceType = SurfaceType.Air,
                Floor = false,
                Facing = Vec3.Dot(air.Normal, toCamera),
                Point = air.Xform.Position,
                SurfacePoint = air.Xform.Position,
                Normal = air.Normal,
                Right = air.Xform.Right,
                Up = air.Xform.Up,
                Away = air.Xform.Away,
                ColliderId = -1,
                Distance = reach,
                Along = reach,
                Clear = 1.0,
                Width = width,
                Height = rowHeight * rowsCount,
                Rows = rowsCount,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                Score = 0.0,
                ViewX = vx,
                ViewY = vy
            };

            LastReason = "open air";
            CountLine += ", open air at " + reach.ToString("0.0") + " m";
            if (usable != null && !usable(hit))
            {
                LastReason = "open air (not usable)";
                return;
            }

            results.Add(hit);
            Accepted = true;
            AcceptedName = "open air";
            AcceptedKind = "air";
            AcceptedDistance = reach;
            AcceptedFacing = hit.Facing;
        }

        /// <summary>
        /// How wide a piece may be before the surface falls away from it. Probes sit off the hit
        /// point along its right and up, then a ray comes back along the normal: the gap is how
        /// far the surface is from the flat plane there. The rule in <see cref="CurveFit"/> turns
        /// the gaps into the widest piece that still touches, so a curved wall carries words.
        /// </summary>
        private double FlatHalfWidth(IRayWorld world, int colliderId, Vec3 point, Vec3 normal, Vec3 right,
            Vec3 up, double halfWidth, double maxDistance, out bool hitEdge)
        {
            hitEdge = false;
            if (halfWidth <= 0.001)
            {
                return 0.0;
            }

            var fractions = _curveFractions;
            var gaps = _curveGaps;
            fractions.Clear();
            gaps.Clear();
            var tolerance = _settings.CurveFlatness;

            for (var i = 0; i < CurveFractions.Length; i++)
            {
                var fraction = CurveFractions[i];
                var out1 = fraction * halfWidth;
                var worst = 0.0;
                for (var side = 0; side < 4 && worst < 99.0; side++)
                {
                    var dx = side == 0 ? -out1 : side == 1 ? out1 : 0.0;
                    var dy = side == 2 ? -out1 : side == 3 ? out1 : 0.0;
                    var from = point + right * dx + up * dy + normal * 0.5;
                    RayHit back;
                    if (!world.Cast(from, normal * -1.0, 1.0, out back))
                    {
                        // Nothing there: the surface ended before this probe.
                        worst = 99.0;
                        hitEdge = true;
                        break;
                    }

                    if (back.Id != colliderId)
                    {
                        // Another collider behind the object (a wall behind a wall board, or the
                        // object in front of a wall) is an edge of this surface, not a curve.
                        // Only a probe on this same collider can show that it bends away.
                        hitEdge = true;
                        continue;
                    }

                    var gap = Math.Abs(back.Distance - 0.5);
                    if (gap > worst)
                    {
                        worst = gap;
                    }
                }

                fractions.Add(fraction);
                gaps.Add(worst);
            }

            return CurveFit.Fit(halfWidth, tolerance, fractions, gaps);
        }

        /// <summary>Keep the best few candidates: each one costs corner and curve rays.</summary>
        /// <summary>
        /// 1.161.16: a few extra rays to the left and right of the view centre for steep
        /// side walls in a tight area. Only called from Collect when the tight steep mode
        /// is on, so normal placement casts no extra ray.
        /// </summary>
        private void CastSteepWalls(ScanView cam, IRayWorld world, IList<Vec3> taken, double minDistance,
            double maxDistance, double margin, double minWidth, double baseWidth, int maxRows,
            double wordHeight, double lineSpacing, double now, ref Counters c)
        {
            var steepMax = Math.Min(maxDistance, TightAreaRules.SteepMaxDistanceMetres);
            for (var i = 0; i < SteepYaws.Length; i++)
            {
                if (!_budget.TryTake(now))
                {
                    break;
                }

                var yaw = SteepYaws[i] * Math.PI / 180.0;
                var direction = Vec3.Normalize(cam.Forward * Math.Cos(yaw) + cam.Right * Math.Sin(yaw));
                VectorHit(cam, world, direction, SteepYaws[i] < 0.0 ? 0.30 : 0.70, 0.5, false, taken,
                    minDistance, steepMax, margin, minWidth, baseWidth, maxRows, wordHeight, lineSpacing,
                    ref c);
            }
        }

        private void TrimCandidates(ScanView cam)
        {
            var keep = Math.Max(1, _settings.KeptCandidates);
            if (_wordMode && keep > LocalPlacement.MaxNearbySurfaces)
            {
                keep = LocalPlacement.MaxNearbySurfaces;
            }

            if (_tightSteep && keep < TightAreaRules.KeepCandidates)
            {
                keep = TightAreaRules.KeepCandidates;
            }

            if (_rescueMode && keep > 5)
            {
                keep = 5;
            }

            if (_pending.Count <= keep)
            {
                return;
            }

            var order = _trimOrder;
            order.Clear();
            for (var i = 0; i < _pending.Count; i++)
            {
                order.Add(i);
            }

            _trimCam = cam;
            if (_wordMode)
            {
                // 1.81.0: keep a small set of nearby surfaces nearest the view centre.
                order.Sort(_trimWordCompare);
            }
            else
            {
                // Walls before floors, reference rays before grid rays, then the score.
                order.Sort(_trimSurfaceCompare);
            }

            var keptHits = _trimHits;
            var keptCandidates = _trimCandidates;
            keptHits.Clear();
            keptCandidates.Clear();
            for (var i = 0; i < order.Count && keptHits.Count < keep; i++)
            {
                var candidate = _pending[order[i]];

                // Two samples of one wall are one choice, not two. Keeping the best few
                // spread out means a second page can go beside the first, not on top of it.
                var crowded = false;
                for (var k = 0; k < keptHits.Count; k++)
                {
                    var spacing = _wordMode
                        ? Math.Max(0.75, Math.Min(1.6, candidate.Width * 0.4))
                        : Math.Max(1.1, candidate.Width * 0.8);
                    if (keptHits[k].ColliderId == candidate.ColliderId &&
                        (keptHits[k].Point - candidate.Point).Length < spacing)
                    {
                        crowded = true;
                        break;
                    }
                }

                if (crowded)
                {
                    continue;
                }

                if (_wordMode && LocalPlacement.MaxSamplesPerSurface > 0)
                {
                    var onSurface = 0;
                    for (var k = 0; k < keptHits.Count; k++)
                    {
                        if (keptHits[k].ColliderId == candidate.ColliderId)
                        {
                            onSurface++;
                        }
                    }

                    if (onSurface >= LocalPlacement.MaxSamplesPerSurface)
                    {
                        continue;
                    }
                }

                keptHits.Add(candidate);
                keptCandidates.Add(_candidates[order[i]]);
            }

            _pending.Clear();
            _pending.AddRange(keptHits);
            _candidates.Clear();
            _candidates.AddRange(keptCandidates);
        }

        private int CompareWordTrim(int a, int b)
        {
            var pa = _pending[a];
            var pb = _pending[b];
            // 1.161.16: in a tight area, keep the near readable steep wall hits before far
            // side-wall samples, so the steep probes are not trimmed away by small angles.
            if (_tightSteep)
            {
                var nearA = TightAreaRules.SteepReject(_trimCam, pa.SurfacePoint, pa.Normal, 1.0, 0.0).Length == 0;
                var nearB = TightAreaRules.SteepReject(_trimCam, pb.SurfacePoint, pb.Normal, 1.0, 0.0).Length == 0;
                if (nearA != nearB)
                {
                    return nearA ? -1 : 1;
                }
            }

            var angleA = LocalPlacement.ViewAngle(_trimCam, pa.Point);
            var angleB = LocalPlacement.ViewAngle(_trimCam, pb.Point);
            if (Math.Abs(angleA - angleB) > 1e-6)
            {
                return angleA.CompareTo(angleB);
            }

            var byDistance = pa.Distance.CompareTo(pb.Distance);
            if (byDistance != 0)
            {
                return byDistance;
            }

            return pb.Score.CompareTo(pa.Score);
        }

        private int CompareSurfaceTrim(int a, int b)
        {
            var pa = _pending[a];
            var pb = _pending[b];
            if (pa.Floor != pb.Floor)
            {
                return pa.Floor ? 1 : -1;
            }

            var ra = _candidates[a].Reference;
            var rb = _candidates[b].Reference;
            if (ra != rb)
            {
                return ra ? -1 : 1;
            }

            return pb.Score.CompareTo(pa.Score);
        }

        /// <summary>
        /// A 5 x 3 probe grid across the true word box, just in front of the surface. The
        /// probes reach both side edges, the top and the bottom. The share that arrives
        /// without hitting anything first is the part he can read; the side that stayed
        /// open tells the split which way to go.
        /// </summary>
        private static double Clearance(IRayWorld world, Vec3 camPos, SurfaceHitData hit,
            double wordWidth, double wordHeight, out bool leftOpen, out bool rightOpen)
        {
            var visible = 0;
            var rays = 0;
            var halfWidth = Math.Max(0.005, wordWidth * 0.5);
            var halfHeight = Math.Max(0.005, wordHeight * 0.5);
            leftOpen = true;
            rightOpen = true;

            for (var ix = 0; ix < ClearanceColumns; ix++)
            {
                var fx = ClearanceFractions[ix];
                for (var iy = 0; iy < ClearanceRows; iy++)
                {
                    var fy = ClearanceRowFractions[iy];
                    var dx = fx * halfWidth;
                    var dy = fy * halfHeight;
                    var target = hit.Point + hit.Right * dx + hit.Up * dy - hit.Normal * 0.05;
                    var to = target - camPos;
                    var length = to.Length;

                    rays++;
                    if (length < 0.2)
                    {
                        visible++;
                        continue;
                    }

                    RayHit blocker;
                    var clear = !world.Cast(camPos, to * (1.0 / length), length - 0.15, out blocker);
                    if (clear)
                    {
                        visible++;
                        continue;
                    }

                    if (fx <= 0.0)
                    {
                        leftOpen = false;
                    }

                    if (fx >= 0.0)
                    {
                        rightOpen = false;
                    }
                }
            }

            return rays == 0 ? 1.0 : (double)visible / rays;
        }

        private static bool IsTaken(Vec3 point, IList<Vec3> taken)
        {
            return LocalPlacement.IsTaken(point, taken);
        }
    }
}
