using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>One usable piece of surface, with the text frame that sits on it.</summary>
    internal struct SurfaceHit
    {
        public Vector3 Point;
        public Vector3 SurfacePoint;
        public Vector3 Normal;
        public Vector3 Right;
        public Vector3 Up;
        public Quaternion Rotation;
        public int ColliderId;
        public float Distance;
        public float Along;
        public float Clear;
        public bool ClearLeft;
        public bool ClearRight;
        public double Width;
        public double Height;
        public int Rows;
        public float Score;
        public float ViewX;
        public float ViewY;
        public double FreeWidth;
        public double FreeHeight;
        public bool AnchorPreferred;
        public int AnchorPriority;
        public bool Fallback;
        public string FallbackReason;
        public bool Rescue;
        public bool TightSteep;
        public bool Floor;
        public bool StandingOnFloor;
        public double FloorY;

        /// <summary>Height of a capital letter here, from how far the surface stands.</summary>
        public float CapHeight;

        /// <summary>Height of one row here, capital height times the line spacing.</summary>
        public float RowHeight;

        /// <summary>The object's name, so one log line can say where the words went.</summary>
        public string Name;

        /// <summary>"wall", "floor" or "air".</summary>
        public string Kind;

        /// <summary>0..1: how squarely the surface faces the drone.</summary>
        public float Facing;

        /// <summary>True when the per-word check accepted this spot for the current word.</summary>
        public bool WordValid;
        public bool WordSplit;
        public WordSplitPlan SplitPlan;
        public CurveProfile Curve;
        public double WordScore;
        public double WordClear;
        public double WordSquareness;
        public double WordEyeLevel;
        public double WordOverlap;
        public bool HasRunnerUp;
        public Vec3 RunnerUpSpot;
        public double RunnerUpScore;
        public string RunnerUpReason;
        public bool HasLosingSpot;
        public Vec3 LosingSpot;
        public double LosingScore;
        public string LosingReason;
        public string PickReason;
    }

    /// <summary>
    /// The game's side of the surface search: it gives Unity's rays to
    /// <see cref="SurfaceSearch"/> and turns what the search finds into Unity points and
    /// rotations. The search itself lives in Core, so the offline flight test runs the same code
    /// with a stand-in level and no game.
    /// </summary>
    internal sealed class SurfaceScanner
    {
        private readonly Settings _settings;
        private SurfaceSearch _search;
        private StageCostProfiler _stageCosts;

        /// <summary>The shared stage meter for scan and letter scoring time.</summary>
        public StageCostProfiler StageCosts
        {
            get { return _stageCosts; }
            set
            {
                _stageCosts = value;
                if (_search != null)
                {
                    _search.StageCosts = value;
                }
            }
        }
        private readonly List<SurfaceHitData> _found = new List<SurfaceHitData>(4);
        private readonly List<Vec3> _takenCore = new List<Vec3>(12);
        // 1.156.38: one renderer lookup per collider for a whole frame, instead of a
        // GetComponentInChildren/GetComponentInParent walk for every ray hit.
        private readonly Dictionary<int, bool> _visibleCache = new Dictionary<int, bool>(128);

        public SurfaceScanner(Settings settings)
        {
            _settings = settings;
            ReloadSettings();
        }

        /// <summary>Rebuild the search when a size preset or word height changes.</summary>
        public void ReloadSettings()
        {
            var numbers = new ScanSettings
            {
                MinDistance = _settings.MinDistance.Value,
                MaxDistance = _settings.MaxDistance.Value,
                SurfaceMargin = _settings.SurfaceMargin.Value,
                MaxBlockWidth = _settings.ActiveMaxBlockWidth,
                MinBlockWidth = _settings.MinBlockWidth.Value,
                RowHeight = _settings.RowHeight,
                WordHeight = _settings.WordHeight.Value,
                LineSpacing = _settings.LineSpacing.Value,
                MaxRowsPerSurface = _settings.MaxRowsPerSurface.Value,
                ViewAngleDegrees = _settings.ViewAngleDegrees.Value,
                CurveFlatness = _settings.CurveFlatness.Value,
                RaysPerSecond = _settings.RaysPerSecond.Value,
                MaxSampleRays = RaysPerScan,
                KeptCandidates = KeptCandidates
            };

            _search = new SurfaceSearch(numbers);
            _search.StageCosts = _stageCosts;
        }

        /// <summary>Most samples one scan may cast, so a dense scan stays a frame's work.</summary>
        private const int RaysPerScan = 96;

        /// <summary>The best few surfaces a scan keeps: each costs corner and curve rays.</summary>
        private const int KeptCandidates = 10;

        /// <summary>Told once what the camera and the rays see, for the log.</summary>
        public System.Action<string> LogProbe { get; set; }

        private bool _loggedCamera;
        private bool _loggedProbe;

        /// <summary>How many bare colliders one ray steps past before it gives up.</summary>
        public const int ScanSteps = SurfaceSearch.ScanSteps;

        /// <summary>
        /// The layer mask the rays use: everything, so a level on any layer is found. Only the
        /// UI layer is left out, because a menu panel is not a surface.
        /// </summary>
        public int ScanMask
        {
            get
            {
                var mask = ~0;
                var ui = LayerMask.NameToLayer("UI");
                if (ui >= 0)
                {
                    mask &= ~(1 << ui);
                }

                // 1.143.0: layer 2 holds the Tricks mode text collision boxes; the scan must
                // see the wall behind a word, not the word box itself.
                mask &= ~(1 << TextModes.CollisionLayer);
                return mask;
            }
        }

        public int RaySampleCount
        {
            get { return _search.SampleCount; }
        }

        /// <summary>All valid word candidates from the last scan, for the line-spot choice.</summary>
        public IList<WordCandidate> LastWordCandidates
        {
            get { return _search.LastWordCandidates; }
        }

        /// <summary>Why the last scan painted nothing: behind, hidden, edge, collides, no surface.</summary>
        public string LastReason
        {
            get { return _search.LastReason; }
        }

        /// <summary>What the last scan spent: rays cast, and where each one was lost.</summary>
        public string CountLine
        {
            get { return _search.CountLine; }
        }

        /// <summary>True when the last scan found a surface for the words.</summary>
        public bool Accepted
        {
            get { return _search.Accepted; }
        }

        public string AcceptedName
        {
            get { return _search.AcceptedName; }
        }

        public string AcceptedKind
        {
            get { return _search.AcceptedKind; }
        }

        public float AcceptedDistance
        {
            get { return (float)_search.AcceptedDistance; }
        }

        public float AcceptedFacing
        {
            get { return (float)_search.AcceptedFacing; }
        }

        public int RaysAvailable(double now)
        {
            return _search.RaysAvailable(now);
        }

        /// <summary>
        /// 1.161.16: three short probes from the eye: left wall, right wall and ceiling.
        /// Only called when the companion switch is on and a placement is being chosen.
        /// </summary>
        public TightAreaResult ProbeTightArea(Camera cam)
        {
            var probe = new TightAreaProbe();
            if (cam == null)
            {
                return TightAreaRules.Detect(probe);
            }

            var origin = ToVec3(cam.transform.position);
            var right = ToVec3(cam.transform.right);
            right.Y = 0.0;
            if (right.SqrLength < 1e-6)
            {
                right = new Vec3(1.0, 0.0, 0.0);
            }

            right = Vec3.Normalize(right);
            var world = new UnityRayWorld(ScanMask, cam.transform.root, this);
            RayHit hit;
            if (world.Cast(origin, right * -1.0, TightAreaRules.SideWallMaxMetres, out hit) &&
                !hit.Own && hit.Distance > 0.05 && Math.Abs(hit.Normal.Y) < 0.5)
            {
                probe.LeftHit = true;
                probe.LeftDistance = hit.Distance;
            }

            if (world.Cast(origin, right, TightAreaRules.SideWallMaxMetres, out hit) &&
                !hit.Own && hit.Distance > 0.05 && Math.Abs(hit.Normal.Y) < 0.5)
            {
                probe.RightHit = true;
                probe.RightDistance = hit.Distance;
            }

            if (world.Cast(origin, Vec3.Up, TightAreaRules.ProbeCeilingMaxMetres, out hit) &&
                !hit.Own && hit.Distance > 0.05 && hit.Normal.Y < -0.2)
            {
                probe.CeilingHit = true;
                probe.CeilingHeight = hit.Distance;
            }

            return TightAreaRules.Detect(probe);
        }

        /// <summary>Drop every cached scan result and probe note when the scene changes.</summary>
        public void ResetForSceneChange()
        {
            _found.Clear();
            _takenCore.Clear();
            _visibleCache.Clear();
            _loggedCamera = false;
            _loggedProbe = false;
            _search.Reset();
        }

        /// <summary>Rays the last scan cast, for the cost report.</summary>
        public int LastRays
        {
            get { return _search.LastRays; }
        }

        /// <summary>
        /// Cast up to <paramref name="maxNew"/> pieces worth of rays, then fill
        /// <paramref name="results"/> with the surfaces worth painting, best first.
        /// </summary>
        public void Collect(Camera cam, List<Vector3> taken, LinePlacement last, PlacementRules rules,
            int lineNow, int maxNew, double now, List<SurfaceHit> results,
            System.Func<SurfaceHit, bool> usable = null, double speed = 0.0,
            Vector3? scanForward = null, Vector3? scanUp = null,
            System.Func<SurfaceHit, double> clearWidth = null,
            System.Func<SurfaceHit, double> clearHeight = null,
            WordQuery wordQuery = null)
        {
            results.Clear();
            if (cam == null || maxNew <= 0)
            {
                return;
            }

            var camTransform = cam.transform;
            var camPos = camTransform.position;

            // Everything, minus the UI layer. The level of this game is not on a layer we can
            // know in advance, so excluding layers is what made the old scan miss the walls.
            var mask = ScanMask;

            if (!_loggedCamera && LogProbe != null)
            {
                _loggedCamera = true;
                LogProbe("Scan: camera '" + cam.name + "' at " + Point(camPos) + ", forward " +
                         Point(camTransform.forward) + ", up " + Point(camTransform.up) + ", mask 0x" +
                         mask.ToString("X8") + ", " + _search.SampleCount + " sample(s) across the view, " +
                         _settings.MaxDistance.Value.ToString("0.0") + " m far.");
            }

            var forward = scanForward.HasValue ? scanForward.Value : camTransform.forward;
            var up = scanUp.HasValue ? scanUp.Value : camTransform.up;
            var view = ScanView.Make(ToVec3(camPos), ToVec3(forward), ToVec3(up),
                cam.fieldOfView, cam.aspect);

            _takenCore.Clear();
            if (taken != null)
            {
                for (var i = 0; i < taken.Count; i++)
                {
                    _takenCore.Add(ToVec3(taken[i]));
                }
            }

            var world = new CachedRayWorld(new UnityRayWorld(mask, camTransform.root, this));
            Func<SurfaceHitData, bool> veto = null;
            if (usable != null)
            {
                veto = delegate(SurfaceHitData data) { return usable(ToSurfaceHit(data)); };
            }

            Func<SurfaceHitData, double> widthCore = null;
            if (clearWidth != null)
            {
                widthCore = delegate(SurfaceHitData data) { return clearWidth(ToSurfaceHit(data)); };
            }

            Func<SurfaceHitData, double> heightCore = null;
            if (clearHeight != null)
            {
                heightCore = delegate(SurfaceHitData data) { return clearHeight(ToSurfaceHit(data)); };
            }

            _search.Collect(view, world, _takenCore, last, rules, lineNow, maxNew, now, _found, veto, speed,
                widthCore, heightCore, wordQuery);

            for (var i = 0; i < _found.Count; i++)
            {
                results.Add(ToSurfaceHit(_found[i]));
            }

            // A scan that sees nothing at all: say what the rays meet with no limits, once.
            if (!_loggedProbe && _search.LastRays > 0 && _search.LastHits == 0 && LogProbe != null)
            {
                _loggedProbe = true;
                LogProbe(Probe(cam, mask));
            }
        }

        /// <summary>
        /// Far visible-object rescue scan: cast a short fan out to the reference wall reach
        /// and score far surfaces for one word with the line area and reading order relaxed.
        /// Used only after the normal near scan found no place for a due word, so words still
        /// appear on buildings and walls ahead instead of staying only in the HUD.
        /// </summary>
        public void CollectRescue(Camera cam, List<Vector3> taken, PlacementRules rules, int lineNow,
            int maxNew, double now, List<SurfaceHit> results, System.Func<SurfaceHit, bool> usable,
            WordQuery wordQuery)
        {
            results.Clear();
            if (cam == null || maxNew <= 0 || wordQuery == null)
            {
                return;
            }

            var mask = ScanMask;
            var camTransform = cam.transform;
            var view = ScanView.Make(ToVec3(camTransform.position), ToVec3(camTransform.forward),
                ToVec3(camTransform.up), cam.fieldOfView, cam.aspect);

            _takenCore.Clear();
            if (taken != null)
            {
                for (var i = 0; i < taken.Count; i++)
                {
                    _takenCore.Add(ToVec3(taken[i]));
                }
            }

            var world = new CachedRayWorld(new UnityRayWorld(mask, camTransform.root, this));
            Func<SurfaceHitData, bool> veto = null;
            if (usable != null)
            {
                veto = delegate(SurfaceHitData data) { return usable(ToSurfaceHit(data)); };
            }

            _search.CollectRescue(view, world, _takenCore, rules, maxNew, now, _found, veto, wordQuery);
            for (var i = 0; i < _found.Count; i++)
            {
                results.Add(ToSurfaceHit(_found[i]));
            }
        }

        internal static SurfaceHit ToSurfaceHit(SurfaceHitData hit)
        {
            return new SurfaceHit
                {
                    Name = hit.Name,
                    Kind = hit.Kind,
                    Facing = (float)hit.Facing,
                    Point = ToVector3(hit.Point),
                    SurfacePoint = ToVector3(hit.SurfacePoint),
                    Normal = ToVector3(hit.Normal),
                    Right = ToVector3(hit.Right),
                    Up = ToVector3(hit.Up),
                    Rotation = Quaternion.LookRotation(ToVector3(hit.Away), ToVector3(hit.Up)),
                    ColliderId = hit.ColliderId,
                    Distance = (float)hit.Distance,
                    Along = (float)hit.Along,
                    Clear = (float)hit.Clear,
                    ClearLeft = hit.ClearLeft,
                    ClearRight = hit.ClearRight,
                    Width = hit.Width,
                    Height = hit.Height,
                    Rows = hit.Rows,
                    CapHeight = (float)hit.CapHeight,
                    RowHeight = (float)hit.RowHeight,
                    Score = (float)hit.Score,
                    ViewX = (float)hit.ViewX,
                    ViewY = (float)hit.ViewY,
                    FreeWidth = hit.FreeWidth,
                    FreeHeight = hit.FreeHeight,
                    AnchorPreferred = hit.AnchorPreferred,
                    AnchorPriority = hit.AnchorPriority,
                    Fallback = hit.Fallback,
                    FallbackReason = hit.FallbackReason,
                    Rescue = hit.Rescue,
                    TightSteep = hit.TightSteep,
                    Floor = hit.Floor,
                    StandingOnFloor = hit.StandingOnFloor,
                    FloorY = hit.FloorY,
                    WordValid = hit.WordValid,
                    WordSplit = hit.WordSplit,
                    SplitPlan = hit.SplitPlan,
                    Curve = hit.Curve,
                    WordScore = hit.WordScore,
                    WordClear = hit.WordClear,
                    WordSquareness = hit.WordSquareness,
                    WordEyeLevel = hit.WordEyeLevel,
                    WordOverlap = hit.WordOverlap,
                    HasRunnerUp = hit.HasRunnerUp,
                    RunnerUpSpot = hit.RunnerUpSpot,
                    RunnerUpScore = hit.RunnerUpScore,
                    RunnerUpReason = hit.RunnerUpReason,
                    HasLosingSpot = hit.HasLosingSpot,
                    LosingSpot = hit.LosingSpot,
                    LosingScore = hit.LosingScore,
                    LosingReason = hit.LosingReason,
                    PickReason = hit.PickReason
                };
        }

        /// <summary>
        /// Fit one word to the real free space on a wall at the given surface point. Short
        /// rays go back to the wall across the word, so a corner, doorway, window opening
        /// or another surface rejects the spot. The shared Core code also chooses the
        /// 60% scale floor and the wall standoff.
        /// </summary>
        /// <summary>
        /// Validate a stored prediction spot with the same per-letter rules as a normal scan.
        /// The ray to the spot resolves the current collider, so an old cache is still
        /// checked before any word is placed.
        /// </summary>
        public WordCandidate EvaluatePredicted(Camera cam, LineSpot spot, WordQuery query, PlacementRules rules)
        {
            if (cam == null || spot == null || query == null)
            {
                return new WordCandidate { Reason = "no predicted spot" };
            }

            var view = ScanView.Make(ToVec3(cam.transform.position), ToVec3(cam.transform.forward),
                ToVec3(cam.transform.up), cam.fieldOfView, cam.aspect);
            var world = new CachedRayWorld(new UnityRayWorld(ScanMask, cam.transform.root, this));
            return PredictionPlacement.Evaluate(world, view, spot, query, rules);
        }

        public WallFitResult FitWord(Vector3 surfacePoint, SurfaceHit hit, double needWidth,
            double needHeight, double capHeight, double rowHeight, WorldStyle style, double margin,
            out FreeSpace space)
        {
            var world = new CachedRayWorld(new UnityRayWorld(ScanMask, null, this));
            return WallFit.Fit(world, ToVec3(surfacePoint), ToVec3(hit.Normal), ToVec3(hit.Right),
                ToVec3(hit.Up), hit.ColliderId, needWidth, needHeight, capHeight, rowHeight, style, margin,
                out space);
        }

        /// <summary>
        /// Plan a split of one word around the blocker seen from the camera. The shared Core
        /// planner finds the blocker interval, picks a letter boundary and checks both pieces
        /// stay on the same surface plane and height.
        /// </summary>
        public WordSplitPlan PlanSplit(Camera cam, SurfaceHit hit, string word, IWordMeasure measure,
            WorldStyle style, double margin)
        {
            if (cam == null || measure == null || string.IsNullOrEmpty(word))
            {
                return new WordSplitPlan();
            }

            var world = new CachedRayWorld(new UnityRayWorld(ScanMask, cam.transform.root, this));
            return WordSplit.Plan(world, ToVec3(cam.transform.position), ToVec3(hit.SurfacePoint),
                ToVec3(hit.Normal), ToVec3(hit.Right), ToVec3(hit.Up), hit.ColliderId, word, measure,
                hit.CapHeight, hit.RowHeight, style, margin);
        }

        /// <summary>
        /// True when something is drawn where the ray landed: a Renderer anywhere above the
        /// collider, or a Terrain, whose ground has a collider and no Renderer of its own.
        /// </summary>
        public static bool IsVisible(Collider collider)
        {
            if (collider == null)
            {
                return false;
            }

            // A surface is drawn when a Renderer sits on the collider's own object, on a
            // parent, or on a child: the game puts the collider on a parent and the drawn
            // mesh on a child just as often. A hit with no Renderer anywhere is a blocker.
            if (collider.GetComponentInChildren<Renderer>() != null)
            {
                return true;
            }

            if (collider.GetComponentInParent<Renderer>() != null)
            {
                return true;
            }

            if (collider is TerrainCollider)
            {
                return true;
            }

            return collider.GetComponentInChildren<Terrain>() != null ||
                   collider.GetComponentInParent<Terrain>() != null;
        }

        /// <summary>
        /// 1.61.0: choose the line spot once from the valid candidates. The nearest valid spot
        /// to the centre of the view wins; awkward spots are rejected by the shared rules.
        /// </summary>
        public LineSpotDecision ChooseLineSpot(Camera cam, IList<LineSpotCandidate> candidates,
            double margin, WorldStyle style, IList<ScreenBox> blocked = null)
        {
            if (cam == null || candidates == null || candidates.Count == 0)
            {
                return new LineSpotDecision();
            }

            var view = ScanView.Make(ToVec3(cam.transform.position), ToVec3(cam.transform.forward),
                ToVec3(cam.transform.up), cam.fieldOfView, cam.aspect);
            var world = new CachedRayWorld(new UnityRayWorld(ScanMask, cam.transform, this));
            return LineSpotRules.Choose(view, candidates, margin, style, world, blocked);
        }

        /// <summary>
        /// 1.161.16: the same choice, with the optional keep-middle-clear pass. The off path
        /// calls the unchanged six-argument rule and does no extra work.
        /// </summary>
        public LineSpotDecision ChooseLineSpot(Camera cam, IList<LineSpotCandidate> candidates,
            double margin, WorldStyle style, IList<ScreenBox> blocked, bool keepCentreClear)
        {
            if (!keepCentreClear)
            {
                return ChooseLineSpot(cam, candidates, margin, style, blocked);
            }

            if (cam == null || candidates == null || candidates.Count == 0)
            {
                return new LineSpotDecision();
            }

            var view = ScanView.Make(ToVec3(cam.transform.position), ToVec3(cam.transform.forward),
                ToVec3(cam.transform.up), cam.fieldOfView, cam.aspect);
            var world = new CachedRayWorld(new UnityRayWorld(ScanMask, cam.transform, this));
            return LineSpotRules.Choose(view, candidates, margin, style, world, blocked, true);
        }

        /// <summary>The game's rays, for the air fallback's visibility check.</summary>
        internal IRayWorld WorldFor(Camera cam)
        {
            return new CachedRayWorld(new UnityRayWorld(ScanMask, cam.transform.root, this));
        }

        /// <summary>1.156.38: cache the drawn check per collider inside one scene.</summary>
        private bool VisibleCached(Collider collider)
        {
            if (collider == null)
            {
                return false;
            }

            var id = collider.GetInstanceID();
            bool visible;
            if (_visibleCache.TryGetValue(id, out visible))
            {
                return visible;
            }

            visible = IsVisible(collider);
            _visibleCache[id] = visible;
            return visible;
        }

        /// <summary>The game's rays, in the shape the shared search asks for.</summary>
        private sealed class UnityRayWorld : IRayWorld
        {
            private readonly int _mask;
            private readonly Transform _camRoot;
            private readonly SurfaceScanner _owner;

            public UnityRayWorld(int mask, Transform camRoot, SurfaceScanner owner)
            {
                _mask = mask;
                _camRoot = camRoot;
                _owner = owner;
            }

            public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
            {
                hit = new RayHit();
                if (maxDistance <= 0.0)
                {
                    return false;
                }

                var from = ToVector3(origin);
                var dir = ToVector3(direction);
                var reach = (float)maxDistance;
                RaycastHit found;
                if (!Physics.Raycast(from, dir, out found, reach, _mask, QueryTriggerInteraction.Ignore))
                {
                    return false;
                }

                var collider = found.collider;
                if (collider == null || collider.isTrigger)
                {
                    return false;
                }

                var bounds = collider.bounds;
                var gameObject = collider.gameObject;
                hit = new RayHit
                {
                    Point = ToVec3(found.point),
                    Normal = ToVec3(found.normal),
                    Distance = found.distance,
                    Id = collider.GetInstanceID(),
                    Name = gameObject != null ? gameObject.name : "a surface",
                    Drawn = _owner != null ? _owner.VisibleCached(collider) : IsVisible(collider),
                    Own = _camRoot != null && collider.transform.IsChildOf(_camRoot),
                    HalfExtents = new Vec3(bounds.extents.x, bounds.extents.y, bounds.extents.z)
                };
                return true;
            }
        }

        /// <summary>
        /// Five long rays with every layer, so a log can say whether the level is there at all
        /// and on which layer. Only used when a scan found nothing.
        /// </summary>
        private static string Probe(Camera cam, int mask)
        {
            var sb = new System.Text.StringBuilder(320);
            sb.Append("Scan probe: 5 rays of 400 m, every layer, triggers ignored. ");
            var origin = cam.transform.position;
            var spots = new[]
            {
                new Vector3(0.50f, 0.50f, 0f), new Vector3(0.50f, 0.28f, 0f),
                new Vector3(0.50f, 0.72f, 0f), new Vector3(0.20f, 0.50f, 0f),
                new Vector3(0.80f, 0.50f, 0f)
            };
            var found = 0;
            for (var i = 0; i < spots.Length; i++)
            {
                var ray = cam.ViewportPointToRay(spots[i]);
                RaycastHit hit;
                if (!Physics.Raycast(origin, ray.direction, out hit, 400f, ~0, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                found++;
                if (found > 6)
                {
                    continue;
                }

                var layer = hit.collider.gameObject.layer;
                sb.Append("hit '").Append(hit.collider.gameObject.name).Append("' on layer ").Append(layer)
                    .Append(" ('").Append(LayerMask.LayerToName(layer)).Append("') at ")
                    .Append(hit.distance.ToString("0.0")).Append(" m; ");
            }

            if (found == 0)
            {
                sb.Append("nothing within 400 m in any of the five directions: this camera sees no level, " +
                          "so the words cannot use a surface from it.");
            }

            sb.Append(" The scan mask was 0x").Append(mask.ToString("X8")).Append('.');
            return sb.ToString();
        }

        private static string Point(Vector3 value)
        {
            return "(" + value.x.ToString("0.0") + ", " + value.y.ToString("0.0") + ", " +
                   value.z.ToString("0.0") + ")";
        }

        private static Vec3 ToVec3(Vector3 value)
        {
            return new Vec3(value.x, value.y, value.z);
        }

        internal static SurfaceHitData ToCoreHit(SurfaceHit hit)
        {
            return new SurfaceHitData
            {
                Name = hit.Name,
                Kind = hit.Kind,
                SurfaceType = hit.StandingOnFloor || hit.Floor
                    ? SurfaceType.Floor
                    : SurfaceRules.Classify(ToVec3(hit.Normal), hit.Name,
                        new Vec3(hit.Width * 0.5, hit.Height * 0.5, 0.05), ToVec3(hit.Right),
                        ToVec3(hit.Up), false),
                Floor = hit.Floor,
                StandingOnFloor = hit.StandingOnFloor,
                FloorY = hit.FloorY,
                Facing = hit.Facing,
                Point = ToVec3(hit.Point),
                SurfacePoint = ToVec3(hit.SurfacePoint),
                Normal = ToVec3(hit.Normal),
                Right = ToVec3(hit.Right),
                Up = ToVec3(hit.Up),
                Away = ToVec3(hit.Normal) * -1.0,
                ColliderId = hit.ColliderId,
                Distance = hit.Distance,
                Along = hit.Along,
                Width = hit.Width,
                Height = hit.Height,
                FreeWidth = hit.FreeWidth,
                FreeHeight = hit.FreeHeight,
                Rows = hit.Rows,
                CapHeight = hit.CapHeight,
                RowHeight = hit.RowHeight,
                Score = hit.Score,
                Clear = hit.Clear,
                Curve = hit.Curve,
                Fallback = hit.Fallback,
                FallbackReason = hit.FallbackReason,
                Rescue = hit.Rescue,
                TightSteep = hit.TightSteep
            };
        }

        private static Vector3 ToVector3(Vec3 value)
        {
            return new Vector3((float)value.X, (float)value.Y, (float)value.Z);
        }
    }
}
