using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Numbers from the Tricks max-live-words soak.</summary>
    public sealed class TricksSoakResult
    {
        public int Frames;
        public int MeasuredFrames;
        public int MaxLive;
        public int MaxLiveWords;
        public int MaxFading;
        public int MaxWallLive;
        public int MaxFloorLive;
        public int MaxAirLive;
        public int MaxLiveMixedFrames;
        public int MaxLiveWithFadingFrames;
        public int WorstFarAirFrames;
        public int Placed;
        public int WallPlaced;
        public int FloorPlaced;
        public int AirPlaced;
        public int FarAirPlaced;
        public int PlacementChecks;
        public int CollisionChecks;
        public int OverlapChecks;
        public double P99FrameMs;
        public double P999FrameMs;
        public double MeanFrameMs;
        public double WorstFrameMs;
        public double FirstQuarterMeanMs;
        public double LastQuarterMeanMs;
        public long UpdateAllocBytes;
        public long PlacementAllocBytes;
        public long FrameAllocBytes;
        public long MaxUpdateAllocBytes;
        public long MaxFrameAllocBytes;
        public long SearchAllocBytes;
        public long FallbackAllocBytes;
        public double SearchMs;
        public double MaxSearchMs;
        public double MaxFallbackMs;
        public double FallbackMs;
        public int SearchCalls;
        public int FallbackCalls;
        public int AfterLive;
        public int AfterTimers;
        public bool CleanupOk;
        public string SearchStageText = string.Empty;
        public int MaxSpots;
        public int MaxValidCandidates;
        public long TotalSpots;

        public bool TimingOk
        {
            get
            {
                return FirstQuarterMeanMs > 0.0 && LastQuarterMeanMs <= FirstQuarterMeanMs * 2.0 + 0.005;
            }
        }

        public bool MixedWorstCase
        {
            get
            {
                return MaxLive == TricksSoak.MaxLiveWords && MaxLiveWords == TricksSoak.MaxLiveWords &&
                       MaxLiveMixedFrames > 0 && MaxLiveWithFadingFrames > 0 && WorstFarAirFrames > 0 &&
                       MaxWallLive > 0 && MaxFloorLive > 0 && MaxAirLive > 0;
            }
        }

        public string ToText()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            text.AppendLine("Liftoff Lyrics 1.154.0 Tricks max-live-words soak");
            text.AppendLine("Frames: " + Frames + " at " + TricksSoak.FramesPerSecond + " fps, measured " +
                            MeasuredFrames);
            text.AppendLine("Max live words: " + MaxLiveWords + " (pieces " + MaxLive + ", limit " +
                            TricksSoak.MaxLiveWords + "), fading " + MaxFading);
            text.AppendLine("Max live by type: wall " + MaxWallLive + ", floor " + MaxFloorLive +
                            ", air " + MaxAirLive + " (far air placed " + FarAirPlaced + ")");
            text.AppendLine("Frames with live wall+floor+air at max live: " + MaxLiveMixedFrames +
                            ", with fade at max live: " + MaxLiveWithFadingFrames +
                            ", with far-air spawn + placement checks: " + WorstFarAirFrames);
            text.AppendLine("Placement: checks " + PlacementChecks + ", placed " + Placed +
                            " (wall " + WallPlaced + ", floor " + FloorPlaced + ", air " + AirPlaced +
                            "), collision checks " + CollisionChecks + ", overlap pairs " + OverlapChecks);
            text.AppendLine("Frame time: p99 " + P99FrameMs.ToString("0.0000", inv) +
                            " ms, p99.9 " + P999FrameMs.ToString("0.0000", inv) +
                            " ms, mean " + MeanFrameMs.ToString("0.0000", inv) +
                            " ms, worst " + WorstFrameMs.ToString("0.0000", inv) + " ms (budget " +
                            StageCostProfiler.FrameBudgetMs.ToString("0.00", inv) + " ms)");
            text.AppendLine("Frame time quarters: first " + FirstQuarterMeanMs.ToString("0.0000", inv) +
                            " ms, last " + LastQuarterMeanMs.ToString("0.0000", inv) + " ms (no growth " +
                            (TimingOk ? "yes" : "no") + ")");
            text.AppendLine("Allocation after warmup: frame " + FrameAllocBytes + " bytes (update " +
                            UpdateAllocBytes + ", placement " + PlacementAllocBytes +
                            "), max update frame " + MaxUpdateAllocBytes + " bytes, max frame " +
                            MaxFrameAllocBytes + " bytes");
            text.AppendLine("Max call ms: surface search " + MaxSearchMs.ToString("0.0000", inv) +
                            ", fallback " + MaxFallbackMs.ToString("0.0000", inv));
            text.AppendLine("Placement cost: surface search " + SearchCalls + " calls " +
                            SearchMs.ToString("0.0000", inv) + " ms, " + SearchAllocBytes +
                            " bytes; fallback " + FallbackCalls + " calls " +
                            FallbackMs.ToString("0.0000", inv) + " ms, " + FallbackAllocBytes +
                            " bytes");
            text.AppendLine("Surface stages: " + SearchStageText);
            text.AppendLine("Spots: max " + MaxSpots + ", valid candidates max " + MaxValidCandidates +
                            ", average spots " + TotalSpots + "/" + SearchCalls);
            text.AppendLine("After: live " + AfterLive + ", timers " + AfterTimers +
                            " (cleanup " + (CleanupOk ? "PASS" : "FAIL") + ")");
            text.AppendLine("Result: " + (Clean ? "PASS" : "FAIL"));
            return text.ToString();
        }

        public bool Clean
        {
            get
            {
                return MixedWorstCase && TimingOk && CleanupOk && AfterLive == 0 && AfterTimers == 0 &&
                       P99FrameMs < StageCostProfiler.FrameBudgetMs &&
                       P999FrameMs < StageCostProfiler.FrameBudgetMs;
            }
        }
    }

    /// <summary>
    /// 1.153.0 Tricks max-live-words soak: 90 fps, three real views that cycle every 3 s
    /// (wall, floor, open air), real surface search, word placement, far-air fallback,
    /// fade, view/comfort/overlap/collision checks and window updates. It fills the
    /// Tricks window to its real 24-piece cap and keeps it there, so every measured
    /// frame has live wall, floor and air words, some fading, and collision checks; the
    /// far-air placements run in the same frame as the placement and collision checks.
    /// </summary>
    public static class TricksSoak
    {
        public const int FramesPerSecond = 90;
        public const int MaxLiveWords = 24;
        public const double FadeSeconds = 1.2;
        public const double FadeInSeconds = SmoothArrivalRules.WordFadeInSeconds;
        public const double CueIntervalSeconds = 0.40;
        public const double SegmentSeconds = 3.0;
        public const double NearPlaneMetres = 0.3;
        public const double WarmupSeconds = 14.0;

        public static Func<long> AllocationProbe;

        private sealed class TrickPatch
        {
            public bool Active;
            public bool InWindow;
            public int WordIndex;
            public long WordKey;
            public PatchTiming Timing;
            public double SongShowAt;
            public double FadeAlpha = 1.0;
            public double TricksNearShown = 1.0;
            public bool TricksNearFade = true;
            public double ComfortAlpha = 1.0;
            public double DistanceAlpha = 1.0;
            public double OverlapAlpha = 1.0;
            public double OverlapShown = 1.0;
            public bool CollisionOn;
            public string Kind = string.Empty;
            public double Distance;
            public Vec3 Position;
            public Vec3 Right;
            public Vec3 Up;
            public Vec3 Away;
            public Vec3 Normal;
            public double Width;
            public double Height;
            public double CapHeight;
            public readonly PlacedWordShape Shape = new PlacedWordShape();

            public void Release()
            {
                Active = false;
                InWindow = false;
                WordIndex = 0;
                WordKey = 0;
                Timing = new PatchTiming();
                SongShowAt = 0.0;
                FadeAlpha = 1.0;
                TricksNearShown = 1.0;
                TricksNearFade = true;
                ComfortAlpha = 1.0;
                DistanceAlpha = 1.0;
                OverlapAlpha = 1.0;
                OverlapShown = 1.0;
                CollisionOn = false;
                Kind = string.Empty;
                Distance = 0.0;
                Position = Vec3.Zero;
                Right = Vec3.Zero;
                Up = Vec3.Zero;
                Away = Vec3.Zero;
                Normal = Vec3.Zero;
                Width = 0.0;
                Height = 0.0;
                CapHeight = 0.0;
            }
        }

        private sealed class Runner
        {
            private readonly ScanSettings _settings;
            private readonly PlacementRules _rules;
            private readonly IWordMeasure _measure;
            private readonly FakeSurfaceRoom _room;
            private readonly SurfaceSearch _search = new SurfaceSearch(CompileSettings());
            private readonly WordQuery _query = new WordQuery();
            private readonly WordWindow _window = new WordWindow();
            private readonly List<TrickPatch> _patches = new List<TrickPatch>(MaxLiveWords + 2);
            private readonly List<TrickPatch> _spare = new List<TrickPatch>(MaxLiveWords + 2);
            private readonly List<Vec3> _taken = new List<Vec3>(MaxLiveWords + 2);
            private readonly List<ScreenBox> _boxes = new List<ScreenBox>(MaxLiveWords + 2);
            private readonly List<PlacedWordShape> _shapes = new List<PlacedWordShape>(MaxLiveWords + 2);
            private readonly List<SurfaceHitData> _hits = new List<SurfaceHitData>(8);
            private readonly ScreenBox[] _frameBoxes = new ScreenBox[MaxLiveWords + 2];
            private readonly bool[] _overlapHidden = new bool[MaxLiveWords + 2];
            private LinePlacement _lastPlacement;
            private string[] _words;
            private long[] _cueTicks;
            private int _nextWord;
            private double _nextScanAt;
            private double _frameSeconds;
            private int _placed;
            private int _wallPlaced;
            private int _floorPlaced;
            private int _airPlaced;
            private int _farAirPlaced;
            private int _placementChecks;
            private int _collisionChecks;
            private int _overlapChecks;
            private int _searchCalls;
            private int _fallbackCalls;
            private int _maxSpots;
            private int _maxValidCandidates;
            private long _totalSpots;
            private long _searchAlloc;
            private long _fallbackAlloc;
            private long _searchTicks;
            private long _fallbackTicks;
            private long _maxSearchTicks;
            private long _maxFallbackTicks;

            public Runner(TrueTypeFont font)
            {
                _settings = BuildSettings();
                _rules = BuildRules(_settings);
                _search.StageCosts = new StageCostProfiler(1000);
                _measure = new FontWordMeasure(font, _settings.WordHeight);
                _room = BuildRoom();
                for (var i = 0; i < MaxLiveWords + 2; i++)
                {
                    _spare.Add(new TrickPatch());
                }

                _window.Reset(MaxLiveWords, FadeSeconds);
                _window.Fade = OnWindowFade;
                _window.Dispose = OnWindowDispose;
                _window.CanFade = OnWindowCanFade;
            }

            private static ScanSettings CompileSettings()
            {
                return BuildSettings();
            }

            public void Begin(int words)
            {
                _words = new string[words];
                _cueTicks = new long[words];
                var pool = new[] { "one", "two", "three", "four", "five", "six" };
                for (var i = 0; i < words; i++)
                {
                    _words[i] = pool[i % pool.Length];
                    _cueTicks[i] = (long)Math.Round(i * CueIntervalSeconds * FramesPerSecond);
                }

                _nextWord = 0;
                _nextScanAt = 0.0;
                _placed = 0;
                _wallPlaced = 0;
                _floorPlaced = 0;
                _airPlaced = 0;
                _farAirPlaced = 0;
                _placementChecks = 0;
                _collisionChecks = 0;
                _searchCalls = 0;
                _fallbackCalls = 0;
                _searchAlloc = 0;
                _fallbackAlloc = 0;
                _searchTicks = 0;
                _fallbackTicks = 0;
                _maxSpots = 0;
                _maxSearchTicks = 0;
                _maxFallbackTicks = 0;
                _maxValidCandidates = 0;
                _totalSpots = 0;
                _overlapChecks = 0;
                _lastPlacement = new LinePlacement();
            }

            public int PlacementChecks
            {
                get { return _placementChecks; }
            }

            public int Placed
            {
                get { return _placed; }
            }

            public int WallPlaced
            {
                get { return _wallPlaced; }
            }

            public int FloorPlaced
            {
                get { return _floorPlaced; }
            }

            public int AirPlaced
            {
                get { return _airPlaced; }
            }

            public int FarAirPlaced
            {
                get { return _farAirPlaced; }
            }

            public int CollisionChecks
            {
                get { return _collisionChecks; }
            }

            public int OverlapChecks
            {
                get { return _overlapChecks; }
            }

            public int SearchCalls { get { return _searchCalls; } }
            public int MaxSpots { get { return _maxSpots; } }
            public int MaxValidCandidates { get { return _maxValidCandidates; } }
            public long TotalSpots { get { return _totalSpots; } }
            public int FallbackCalls { get { return _fallbackCalls; } }
            public long SearchAlloc { get { return _searchAlloc; } }
            public long FallbackAlloc { get { return _fallbackAlloc; } }
            public double SearchMs { get { return _searchTicks * 1000.0 / Stopwatch.Frequency; } }
            public double FallbackMs { get { return _fallbackTicks * 1000.0 / Stopwatch.Frequency; } }
            public double MaxSearchMs { get { return _maxSearchTicks * 1000.0 / Stopwatch.Frequency; } }
            public double MaxFallbackMs { get { return _maxFallbackTicks * 1000.0 / Stopwatch.Frequency; } }
            public StageCostProfiler StageCosts { get { return _search.StageCosts; } }

            public int LiveCount
            {
                get { return _patches.Count; }
            }

            public int TimerCount
            {
                get { return _window.Count; }
            }

            private void OnWindowFade(WordWindow.Entry entry)
            {
                // In Tricks mode a word keeps its own 10 s hold and fade timing.
            }

            private void OnWindowDispose(WordWindow.Entry entry)
            {
                var patch = entry.Mesh as TrickPatch;
                if (patch != null && LineLife.CanRetire(patch.Timing, entry.DisposeAt))
                {
                    Retire(patch);
                }
            }

            private bool OnWindowCanFade(WordWindow.Entry entry, double songTime)
            {
                var patch = entry.Mesh as TrickPatch;
                return patch == null || !LineLife.InOwnTime(patch.Timing, songTime);
            }

            public void Step(double t, out int live, out int liveWords, out int fading,
                out int wall, out int floor, out int air, out bool placedThisFrame,
                out bool placedFarAir)
            {
                _frameSeconds = 1.0 / FramesPerSecond;
                var view = PoseAt(t);
                var frameStart = Stopwatch.GetTimestamp();
                var probe = AllocationProbe;
                var updateStart = probe != null ? probe() : 0L;
                UpdateFrame(t, view);
                var updateAlloc = probe != null ? probe() - updateStart : 0L;
                var placeStart = probe != null ? probe() : 0L;
                placedThisFrame = false;
                placedFarAir = false;
                var dueTick = (long)Math.Round(t * FramesPerSecond);
                if (_nextWord < _words.Length && dueTick >= _cueTicks[_nextWord] &&
                    _patches.Count < MaxLiveWords && t + 1e-9 >= _nextScanAt)
                {
                    _nextScanAt = t + 0.10;
                    _placementChecks++;
                    placedThisFrame = TryPlace(t, view, _nextWord);
                    if (placedThisFrame)
                    {
                        var patch = _patches[_patches.Count - 1];
                        placedFarAir = string.Equals(patch.Kind, "fallback", StringComparison.Ordinal) &&
                                       patch.Distance >= 5.0;
                        _nextWord++;
                    }
                }

                var placeAlloc = probe != null ? probe() - placeStart : 0L;
                var elapsed = (Stopwatch.GetTimestamp() - frameStart) * 1000.0 /
                              Stopwatch.Frequency;
                LastElapsedMs = elapsed;
                LastUpdateAlloc = updateAlloc;
                LastPlacementAlloc = placeAlloc;
                Count(out live, out liveWords, out fading, out wall, out floor, out air);
            }

            public double LastElapsedMs { get; private set; }
            public long LastUpdateAlloc { get; private set; }
            public long LastPlacementAlloc { get; private set; }

            public void StopCues()
            {
                _nextWord = _words.Length;
            }

            private static ScanView PoseAt(double t)
            {
                var cycle = t % (SegmentSeconds * 3.0);
                Vec3 forward;
                if (cycle < SegmentSeconds)
                {
                    forward = new Vec3(0.0, 0.0, 1.0);
                }
                else if (cycle < SegmentSeconds * 2.0)
                {
                    var pitch = 55.0 * Math.PI / 180.0;
                    forward = Vec3.Normalize(new Vec3(0.0, -Math.Sin(pitch), Math.Cos(pitch)));
                }
                else
                {
                    forward = new Vec3(0.0, 0.0, -1.0);
                }

                return ScanView.Make(new Vec3(0.0, 2.5, 0.0), forward, Vec3.Up, 60.0, 16.0 / 9.0);
            }

            private void UpdateFrame(double t, ScanView view)
            {
                AgePatches(t);
                _window.SetLimit(MaxLiveWords);
                _window.Update(t);
                UpdateVisibilityAndCollision(t, view);
                ApplyOverlapGuard(view);
            }

            private void AgePatches(double t)
            {
                for (var i = _patches.Count - 1; i >= 0; i--)
                {
                    var patch = _patches[i];
                    if (!patch.Active)
                    {
                        RetireAt(i);
                        continue;
                    }

                    var target = CalmPlacement.Alpha(t, patch.SongShowAt, patch.Timing, FadeInSeconds);
                    if (target <= 0.002 && patch.Timing.HideAt > 0.0 && t >= patch.Timing.HideAt &&
                        SmoothFrameClock.CanRetire(patch.FadeAlpha))
                    {
                        RetireAt(i);
                        continue;
                    }

                    var stepFade = target < patch.FadeAlpha
                        ? Math.Max(0.01, patch.Timing.HideAt - patch.Timing.FadeStart)
                        : FadeInSeconds;
                    patch.FadeAlpha = SmoothFrameClock.StepFade(patch.FadeAlpha, target, false,
                        _frameSeconds, stepFade);
                }
            }

            private void UpdateVisibilityAndCollision(double t, ScanView view)
            {
                var head = view.Position;
                var camRight = view.Right;
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    var halfW = Math.Max(0.05, patch.Width * 0.5);
                    var halfH = Math.Max(0.05, patch.Height * 0.5);
                    var nearClear = VrRules.BothEyesClearNearPlane(head, view.Forward, camRight,
                        NearPlaneMetres, patch.Position, patch.Right, patch.Up, patch.Away,
                        halfW, halfH, VrRules.PieceHalfThicknessMetres);
                    var nearPiece = VrRules.NearestEyeDistance(head, camRight, patch.Position,
                        patch.Right, patch.Up, halfW, halfH);
                    var comfort = VrRules.ComfortAlpha(nearPiece);
                    patch.TricksNearFade = TextModes.TricksNearFadeArmed(patch.TricksNearFade, nearPiece);
                    var target = TextModes.TricksNearTargetAlpha(nearPiece, patch.TricksNearFade);
                    patch.TricksNearShown = TextModes.TricksStepNearAlpha(patch.TricksNearShown,
                        target, false, _frameSeconds);
                    comfort = TextModes.TricksComfortAlpha(comfort, patch.TricksNearShown);
                    patch.ComfortAlpha = nearClear ? comfort : 0.0;
                    patch.DistanceAlpha = 1.0;
                    var shown = patch.FadeAlpha * patch.ComfortAlpha * patch.DistanceAlpha *
                                patch.OverlapAlpha;
                    patch.CollisionOn = TextModes.TricksCollisionOn(shown > 0.02, false);
                    _collisionChecks++;
                }
            }

            private void ApplyOverlapGuard(ScanView view)
            {
                var count = _patches.Count;
                for (var i = 0; i < count; i++)
                {
                    _frameBoxes[i] = BoxFor(view, _patches[i]);
                    _overlapHidden[i] = false;
                }

                for (var i = 0; i < count; i++)
                {
                    var a = _patches[i];
                    if (!a.Active || _frameBoxes[i].IsEmpty)
                    {
                        continue;
                    }

                    for (var j = i + 1; j < count; j++)
                    {
                        var b = _patches[j];
                        if (!b.Active || _frameBoxes[j].IsEmpty ||
                            !ScreenBox.Overlaps(_frameBoxes[i], _frameBoxes[j], 0.02))
                        {
                            continue;
                        }

                        _overlapChecks++;
                        if (b.SongShowAt >= a.SongShowAt)
                        {
                            _overlapHidden[i] = true;
                        }
                        else
                        {
                            _overlapHidden[j] = true;
                        }
                    }
                }

                for (var i = 0; i < count; i++)
                {
                    // 1.154.0: fade the overlap guard on the shared frame clock, as the game does.
                    var target = _overlapHidden[i] ? 0.0 : 1.0;
                    _patches[i].OverlapShown = SmoothFrameClock.StepFade(_patches[i].OverlapShown, target,
                        false, _frameSeconds, OverlapGuardRules.FadeSeconds);
                    _patches[i].OverlapAlpha = _patches[i].OverlapShown;
                }
            }

            private bool TryPlace(double t, ScanView view, int wordIndex)
            {
                _taken.Clear();
                _boxes.Clear();
                _shapes.Clear();
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    _taken.Add(patch.Position);
                    _boxes.Add(BoxFor(view, patch));
                    _shapes.Add(patch.Shape);
                }

                var word = _words[wordIndex];
                _query.Word = word;
                _query.Measure = _measure;
                _query.BaseWordHeight = _settings.WordHeight;
                _query.Style = WorldStyle.Neon;
                _query.MarginShare = 0.10;
                _query.MinMargin = SurfaceGuard.AroundWordGapMetres;
                _query.PlacedBoxes = _boxes;
                _query.PlacedWords = _shapes;
                _query.HasGhost = false;
                _query.GhostBox = default(ScreenBox);
                _query.GhostWord = null;
                _query.AllowSplit = true;
                _query.MinReadableCapShare = 0.018;
                _query.EyeLevelRange = 2.0;
                _query.HasLineOrigin = false;
                _query.LineOrigin = Vec3.Zero;
                _query.LineAreaRadius = 4.0;
                _query.NoShrink = true;
                _query.PageAnchor = null;
                _lastPlacement.Valid = false;

                _hits.Clear();
                var searchProbe = AllocationProbe;
                var searchAllocStart = searchProbe != null ? searchProbe() : 0L;
                var searchStart = Stopwatch.GetTimestamp();
                _search.Collect(view, _room, _taken, _lastPlacement, _rules, wordIndex, 1, t,
                    _hits, null, 0.0, null, null, _query);
                var dbgSearchTicks = Stopwatch.GetTimestamp() - searchStart;
                _searchTicks += dbgSearchTicks;
                if (dbgSearchTicks > _maxSearchTicks) _maxSearchTicks = dbgSearchTicks;
                if (searchProbe != null)
                {
                    _searchAlloc += searchProbe() - searchAllocStart;
                }

                _searchCalls++;
                if (_search.LastClearanceCandidates > _maxSpots)
                {
                    _maxSpots = _search.LastClearanceCandidates;
                }

                _totalSpots += _search.LastClearanceCandidates;
                if (_search.LastWordCandidates.Count > _maxValidCandidates)
                {
                    _maxValidCandidates = _search.LastWordCandidates.Count;
                }
                for (var i = 0; i < _hits.Count; i++)
                {
                    var hit = _hits[i];
                    if (!hit.WordValid || hit.Clear <= 0.01 ||
                        !SurfaceRules.HitAllowedForView(hit.Kind, view.Forward) ||
                        LineSpotRules.CheckCamera(view, hit.SurfacePoint, hit.Right, hit.Up,
                            hit.Width, hit.Height, false) != string.Empty)
                    {
                        continue;
                    }

                    Place(t, wordIndex, hit.Kind, hit.Distance, hit.Point, hit.Right, hit.Up,
                        hit.Normal, hit.Away, hit.Width, hit.Height, hit.CapHeight, view);
                    return true;
                }

                var fallbackProbe = AllocationProbe;
                var fallbackAllocStart = fallbackProbe != null ? fallbackProbe() : 0L;
                var fallbackStart = Stopwatch.GetTimestamp();
                var data = FallbackPlacement.NearPlayer(view, word, _measure, _settings.WordHeight,
                    _settings.LineSpacing, 0, "no good spot", _boxes, _shapes, _room,
                    default(ScreenBox), FallbackPlacement.TricksDistances, double.MaxValue,
                    FallbackPlacement.TricksMaxElevationDegrees, FallbackPlacement.CloseAirPullback);
                var dbgFallbackTicks = Stopwatch.GetTimestamp() - fallbackStart;
                _fallbackTicks += dbgFallbackTicks;
                if (dbgFallbackTicks > _maxFallbackTicks) _maxFallbackTicks = dbgFallbackTicks;
                if (fallbackProbe != null)
                {
                    _fallbackAlloc += fallbackProbe() - fallbackAllocStart;
                }

                _fallbackCalls++;
                if (!data.WordValid || string.IsNullOrEmpty(data.Kind) ||
                    LineSpotRules.CheckCamera(view, data.SurfacePoint, data.Right, data.Up,
                        data.Width, data.Height, true) != string.Empty)
                {
                    return false;
                }

                Place(t, wordIndex, data.Kind, data.Distance, data.Point, data.Right, data.Up,
                    data.Normal, data.Away, data.Width, data.Height, data.CapHeight, view);
                return true;
            }

            private void Place(double t, int wordIndex, string kind, double distance, Vec3 point,
                Vec3 right, Vec3 up, Vec3 normal, Vec3 away, double width, double height,
                double capHeight, ScanView view)
            {
                var patch = _spare.Count > 0
                    ? _spare[_spare.Count - 1]
                    : new TrickPatch();
                if (_spare.Count > 0)
                {
                    _spare.RemoveAt(_spare.Count - 1);
                }

                patch.Active = true;
                patch.WordIndex = wordIndex;
                patch.WordKey = wordIndex + 1;
                patch.SongShowAt = t;
                patch.Timing = new PatchTiming
                {
                    ShowAt = 0.0,
                    FadeStart = t + TextModes.TricksHoldSeconds,
                    HideAt = t + TextModes.TricksHoldSeconds + FadeSeconds
                };
                patch.FadeAlpha = 1.0;
                patch.Kind = string.IsNullOrEmpty(kind) ? "surface" : kind;
                patch.Distance = distance;
                patch.Position = point;
                patch.Right = right;
                patch.Up = up;
                patch.Normal = normal;
                patch.Away = away;
                patch.Width = width;
                patch.Height = height;
                patch.CapHeight = capHeight;
                patch.Shape.ColliderId = 0;
                patch.Shape.Centre = point;
                patch.Shape.Right = right;
                patch.Shape.Up = up;
                patch.Shape.Normal = normal;
                patch.Shape.Width = width;
                patch.Shape.Height = height;
                patch.Shape.WordCount = 1;

                var halfW = Math.Max(0.05, width * 0.5);
                var halfH = Math.Max(0.05, height * 0.5);
                var placementNear = VrRules.NearestEyeDistance(view.Position, view.Right, point,
                    right, up, halfW, halfH);
                patch.TricksNearFade = TextModes.TricksNearFadeForPlacement(placementNear);
                patch.TricksNearShown = 1.0;
                patch.CollisionOn = TextModes.TricksCollisionOn(true, false);
                _collisionChecks++;

                _patches.Add(patch);
                _window.Add(wordIndex, patch.WordKey, t, patch);
                patch.InWindow = true;
                _placed++;
                if (string.Equals(patch.Kind, "floor", StringComparison.Ordinal))
                {
                    _floorPlaced++;
                }
                else if (string.Equals(patch.Kind, "fallback", StringComparison.Ordinal))
                {
                    _airPlaced++;
                    if (distance >= 5.0)
                    {
                        _farAirPlaced++;
                    }
                }
                else
                {
                    _wallPlaced++;
                }
            }

            private void Retire(TrickPatch patch)
            {
                var index = _patches.IndexOf(patch);
                if (index < 0)
                {
                    return;
                }

                RetireAt(index);
            }

            private void RetireAt(int index)
            {
                var patch = _patches[index];
                if (patch.InWindow)
                {
                    _window.Remove(patch.WordKey);
                    patch.InWindow = false;
                }

                _patches.RemoveAt(index);
                patch.Release();
                if (_spare.Count < MaxLiveWords + 2)
                {
                    _spare.Add(patch);
                }
            }

            private void Count(out int live, out int liveWords, out int fading,
                out int wall, out int floor, out int air)
            {
                live = _patches.Count;
                liveWords = 0;
                fading = 0;
                wall = 0;
                floor = 0;
                air = 0;
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    liveWords++;
                    if (patch.Kind == "floor")
                    {
                        floor++;
                    }
                    else if (patch.Kind == "fallback" || patch.Kind == "air")
                    {
                        air++;
                    }
                    else
                    {
                        wall++;
                    }
                }
            }

            public int FadingCount(double t)
            {
                var fading = 0;
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    if (t >= patch.Timing.FadeStart && t < patch.Timing.HideAt &&
                        patch.FadeAlpha < 0.999)
                    {
                        fading++;
                    }
                }

                return fading;
            }

            public void CountTypes(out int live, out int liveWords, out int wall, out int floor,
                out int air)
            {
                live = _patches.Count;
                liveWords = 0;
                wall = 0;
                floor = 0;
                air = 0;
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    liveWords++;
                    if (patch.Kind == "floor")
                    {
                        floor++;
                    }
                    else if (patch.Kind == "fallback" || patch.Kind == "air")
                    {
                        air++;
                    }
                    else
                    {
                        wall++;
                    }
                }
            }

            public void AdvanceCleanup(double t)
            {
                UpdateFrame(t, PoseAt(t));
            }

            private static ScreenBox BoxFor(ScanView view, TrickPatch patch)
            {
                var right = patch.Right * (patch.Width * 0.5);
                var up = patch.Up * (patch.Height * 0.5);
                var minX = double.MaxValue;
                var minY = double.MaxValue;
                var maxX = double.MinValue;
                var maxY = double.MinValue;
                for (var corner = 0; corner < 4; corner++)
                {
                    var offset = ((corner & 1) == 0 ? right * -1.0 : right) +
                                 ((corner & 2) == 0 ? up * -1.0 : up);
                    double x, y, z;
                    if (!view.Project(patch.Position + offset, out x, out y, out z) || z <= 0.01)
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

            private static ScanSettings BuildSettings()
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
                var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                    settings.MaxDistance, settings.RowHeight);
                if (rules.MinClear > Occlusion.SplitMinClear)
                {
                    rules.MinClear = Occlusion.SplitMinClear;
                }

                return rules;
            }

            private static FakeSurfaceRoom BuildRoom()
            {
                var room = new FakeSurfaceRoom();
                room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1.0, 0.0, 0.0),
                    new Vec3(0.0, 1.0, 0.0), 10.0, 2.5, "front wall", "wall");
                room.Quad(new Vec3(0.0, 0.0, 0.0), new Vec3(1.0, 0.0, 0.0),
                    new Vec3(0.0, 0.0, 1.0), 20.0, 20.0, "floor", "floor");
                return room;
            }
        }

        public static TricksSoakResult Run(TrueTypeFont font, double runSeconds = 150.0)
        {
            if (font == null)
            {
                throw new ArgumentNullException("font");
            }

            var result = new TricksSoakResult();
            var runner = new Runner(font);
            var frames = (int)Math.Ceiling(runSeconds * FramesPerSecond);
            var warmup = (int)Math.Ceiling(WarmupSeconds * FramesPerSecond);
            var words = (int)Math.Ceiling(runSeconds / CueIntervalSeconds) + 2;
            var times = new double[Math.Max(1, frames - warmup + 1)];
            runner.Begin(words);
            var sampleCount = 0;
            var probe = AllocationProbe;
            var firstQuarterSum = 0.0;
            var lastQuarterSum = 0.0;
            var firstQuarterCount = 0;
            var lastQuarterCount = 0;
            var quarter = Math.Max(1, (frames - warmup) / 4);
            for (var frame = 0; frame < frames; frame++)
            {
                var t = frame / (double)FramesPerSecond;
                int live, liveWords, fading, wall, floor, air;
                bool placedThisFrame, placedFarAir;
                runner.Step(t, out live, out liveWords, out fading, out wall, out floor, out air,
                    out placedThisFrame, out placedFarAir);
                if (frame < warmup)
                {
                    continue;
                }

                times[sampleCount] = runner.LastElapsedMs;
                if (frame - warmup < quarter)
                {
                    firstQuarterSum += runner.LastElapsedMs;
                    firstQuarterCount++;
                }

                if (frame >= frames - quarter)
                {
                    lastQuarterSum += runner.LastElapsedMs;
                    lastQuarterCount++;
                }

                sampleCount++;
                result.UpdateAllocBytes += runner.LastUpdateAlloc;
                result.PlacementAllocBytes += runner.LastPlacementAlloc;
                result.FrameAllocBytes += runner.LastUpdateAlloc + runner.LastPlacementAlloc;
                if (runner.LastUpdateAlloc > result.MaxUpdateAllocBytes)
                {
                    result.MaxUpdateAllocBytes = runner.LastUpdateAlloc;
                }

                var frameAlloc = runner.LastUpdateAlloc + runner.LastPlacementAlloc;
                if (frameAlloc > result.MaxFrameAllocBytes)
                {
                    result.MaxFrameAllocBytes = frameAlloc;
                }

                var fadeNow = runner.FadingCount(t);
                if (live > result.MaxLive) result.MaxLive = live;
                if (liveWords > result.MaxLiveWords) result.MaxLiveWords = liveWords;
                if (fadeNow > result.MaxFading) result.MaxFading = fadeNow;
                if (wall > result.MaxWallLive) result.MaxWallLive = wall;
                if (floor > result.MaxFloorLive) result.MaxFloorLive = floor;
                if (air > result.MaxAirLive) result.MaxAirLive = air;
                if (live == MaxLiveWords && wall > 0 && floor > 0 && air > 0)
                {
                    result.MaxLiveMixedFrames++;
                }

                if (live == MaxLiveWords && fadeNow > 0)
                {
                    result.MaxLiveWithFadingFrames++;
                }

                if (live == MaxLiveWords && wall > 0 && floor > 0 && air > 0 && fadeNow > 0 &&
                    placedThisFrame && placedFarAir)
                {
                    result.WorstFarAirFrames++;
                }

                if (runner.LastElapsedMs > result.WorstFrameMs)
                {
                    result.WorstFrameMs = runner.LastElapsedMs;
                }
            }

            result.Frames = frames;
            result.MeasuredFrames = sampleCount;
            result.FirstQuarterMeanMs = firstQuarterCount > 0 ? firstQuarterSum / firstQuarterCount : 0.0;
            result.LastQuarterMeanMs = lastQuarterCount > 0 ? lastQuarterSum / lastQuarterCount : 0.0;
            var sum = 0.0;
            for (var i = 0; i < sampleCount; i++)
            {
                sum += times[i];
            }

            result.MeanFrameMs = sampleCount > 0 ? sum / sampleCount : 0.0;
            if (sampleCount > 0)
            {
                Array.Sort(times, 0, sampleCount);
                var p99 = Math.Max(0, (int)Math.Ceiling(sampleCount * 0.99) - 1);
                var p999 = Math.Max(0, (int)Math.Ceiling(sampleCount * 0.999) - 1);
                result.P99FrameMs = times[p99];
                result.P999FrameMs = times[p999];
            }

            result.Placed = runner.Placed;
            result.WallPlaced = runner.WallPlaced;
            result.FloorPlaced = runner.FloorPlaced;
            result.AirPlaced = runner.AirPlaced;
            result.FarAirPlaced = runner.FarAirPlaced;
            result.PlacementChecks = runner.PlacementChecks;
            result.CollisionChecks = runner.CollisionChecks;
            var scanStats = runner.StageCosts.Stats(StageCostProfiler.ScanSurfaces);
            var scoreStats = runner.StageCosts.Stats(StageCostProfiler.ScoreLetters);
            result.SearchStageText = "scan avg " + scanStats.AverageMs.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) +
                                     " ms worst " + scanStats.WorstMs.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) +
                                     ", score avg " + scoreStats.AverageMs.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) +
                                     " ms worst " + scoreStats.WorstMs.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture);
            result.OverlapChecks = runner.OverlapChecks;
            result.SearchCalls = runner.SearchCalls;
            result.MaxSpots = runner.MaxSpots;
            result.MaxValidCandidates = runner.MaxValidCandidates;
            result.TotalSpots = runner.TotalSpots;
            result.FallbackCalls = runner.FallbackCalls;
            result.SearchAllocBytes = runner.SearchAlloc;
            result.FallbackAllocBytes = runner.FallbackAlloc;
            result.SearchMs = runner.SearchMs;
            result.FallbackMs = runner.FallbackMs;
            result.MaxSearchMs = runner.MaxSearchMs;
            result.MaxFallbackMs = runner.MaxFallbackMs;

            runner.StopCues();
            var cleanupFrame = frames;
            var limit = frames + (int)Math.Ceiling((TextModes.TricksHoldSeconds + FadeSeconds + 2.0) *
                                                   FramesPerSecond);
            while (runner.LiveCount > 0 && cleanupFrame < limit)
            {
                var t = cleanupFrame / (double)FramesPerSecond;
                int live, liveWords, fading, wall, floor, air;
                bool placedThisFrame, placedFarAir;
                runner.Step(t, out live, out liveWords, out fading, out wall, out floor, out air,
                    out placedThisFrame, out placedFarAir);
                cleanupFrame++;
            }

            result.AfterLive = runner.LiveCount;
            result.AfterTimers = runner.TimerCount;
            result.CleanupOk = result.AfterLive == 0 && result.AfterTimers == 0;
            AllocationProbe = null;
            return result;
        }
    }
}
