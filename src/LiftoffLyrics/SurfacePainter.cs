using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// Paints the words of the current lyric line onto surfaces in front of the drone.
    /// A line is cut into cues of a few words; each surface takes the cues that fit, and the
    /// phrase builds on that surface cue by cue, so the words already up stay put.
    /// Nothing here is parented to the camera, so a turn never drags the words along.
    /// </summary>
    internal sealed class SurfacePainter
    {
        private readonly Settings _settings;
        private readonly TextRig _rig;
        private readonly SurfaceScanner _scanner;
        private readonly Transform _holder;
        private readonly NeonWorkshop _workshop;
        private readonly List<PaintPatch> _patches = new List<PaintPatch>(12);
        private readonly List<PaintPatch> _spare = new List<PaintPatch>(12);
        private readonly WordWindow _window = new WordWindow();
        private int _wordSerial = -1;
        private readonly List<SurfaceHit> _hits = new List<SurfaceHit>(4);
        private readonly List<SurfaceHit> _cacheHits = new List<SurfaceHit>(4);
        private readonly ScanSchedule _schedule = new ScanSchedule();
        private readonly SceneCacheStamp _cacheScene = new SceneCacheStamp();
        private int _sceneHandle = -1;
        private Vector3 _smoothedForward;
        private Vector3 _smoothedUp;
        private bool _hasSmoothed;
        private readonly List<Vector3> _taken = new List<Vector3>(12);
        private readonly List<ScreenBox> _boxes = new List<ScreenBox>(12);
        private readonly List<PlacedWordShape> _wordShapes = new List<PlacedWordShape>(12);
        private bool _hasGhost;
        private Vector3 _ghostCentre;
        private Vector3 _ghostRight = Vector3.right;
        private Vector3 _ghostUp = Vector3.up;
        private float _ghostWidth = 0.4f;
        private float _ghostHeight = 0.2f;
        private ScreenBox _ghostBox;
        private readonly WordLodBudget _lodBudget = new WordLodBudget();
        private readonly WordMeshBuildBudget _meshBudget = new WordMeshBuildBudget();
        private readonly SurfaceHitCache<SurfaceHit> _hitCache = new SurfaceHitCache<SurfaceHit>();
        /// <summary>1.143.0: far rescue hits, used when the near 15 m scan finds no word spot.</summary>
        private readonly List<SurfaceHit> _rescueHits = new List<SurfaceHit>(4);
        private double _nextRescueAt;
        private StageCostProfiler _stageCosts;
        private int _lodFrame;
        private Camera _frameCamera;
        private float _hudViewHeight;
        private float _hudTanHalfY = 0.5773503f;
        private float _hudAspect = 1.7777778f;
        private float _hudPlanAspect;
        private float _hudPlanViewHeight;
        private Vector3 _hudForward = Vector3.forward;
        private Vector3 _hudRight = Vector3.right;
        private Vector3 _hudUp = Vector3.up;
        private Quaternion _hudRotation = Quaternion.identity;

        /// <summary>Shared stage meter, set by the runtime so scan, score and build costs land in one place.</summary>
        public StageCostProfiler StageCosts
        {
            get { return _stageCosts; }
            set
            {
                _stageCosts = value;
                if (_scanner != null)
                {
                    _scanner.StageCosts = value;
                }
            }
        }

        public int MeshBuildsThisFrame
        {
            get { return _meshBudget.UsedThisFrame; }
        }

        /// <summary>One placed letter box, so a new letter never lands on an old one.</summary>
        private struct LetterCell
        {
            public Vector3 Point;
            public float HalfWidth;
            public float HalfHeight;
            public PaintPatch Owner;
        }

        private readonly List<LetterCell> _letters = new List<LetterCell>(128);
        private readonly List<LetterSlot> _layout = new List<LetterSlot>(16);

        // The writing pen on the current wall: words continue left to right after the last one.
        private int _penSurface;
        private Vector3 _penOrigin;
        private Vector3 _penRight;
        private Vector3 _penUp;
        private float _penWidth;
        private float _penCap;
        private float _penRowHeight;
        private int _penRows;
        private float _penX;
        private int _penRow;

        private int _lineHeldIndex = -1;
        private double _lineHeldSince = -1.0;
        private LineAnchorState _lineAnchor;
        private bool _hasLineOrigin;
        private Vector3 _lineOrigin;
        private int _fallbackCount;
        private PaintPatch _lastPlacedPatch;
        // 1.113.0: the old piece a replacement placement is allowed to take over.
        private PaintPatch _replacementSource;
        // 1.84.0: the previous phrase's lyric-page anchor while it is still in view.
        private PhrasePageAnchor _pageAnchor;
        private PaintPatch _pageAnchorPatch;
        private int _colourSerial;
        private PaintPatch _mostRecentPatch;
        private readonly List<WordGrade> _grades = new List<WordGrade>(4);
        private readonly List<GradeInput> _gradeInputs = new List<GradeInput>(8);
        private readonly List<string> _gradeLines = new List<string>(16);
        private double _gradeRequestedAt = double.NegativeInfinity;
        private readonly List<PaintPatch> _dockOrder = new List<PaintPatch>(4);
        private static readonly Comparison<PaintPatch> DockCompare = CompareDockOrder;
        private static readonly float[] FitScales = { 1.0f, 0.65f, 0.40f };
        private readonly List<string> _chorusWordScratch = new List<string>(8);
        private readonly List<HudLineItem> _hudLineItems = new List<HudLineItem>(8);
        private readonly List<PaintPatch> _hudLinePatches = new List<PaintPatch>(8);
        private int _hudLineCount;
        private readonly HudLinePlan _hudPlan = new HudLinePlan();
        private IWordMeasure _scaledBase;
        private float _scaledCap = float.NaN;
        private ScaledWordMeasure _scaledMeasure;
        private WordQueue _frontQueue;
        private int _frontVersion = -1;
        private int _frontCursor = -1;
        private int _frontLine = -1;
        private bool _frontTricks;
        private int _frontPhraseCount;
        private string _frontPhraseText = string.Empty;
        private string _frontWord = string.Empty;
        private string _frontKey = string.Empty;
        private TextPage _frontPage;
        private LyricTrack _prefetchedTrack;
        private int _prefetchedThroughLine = -1;
        private WordQuery _wordQuery;
        private WordQuery _previewQuery;
        private System.Func<SurfaceHit, bool> _usableHit;
        private int _chorusCursor = -2;
        private int _chorusLine = -2;
        private int _chorusWords;
        private int _frontCueMaxWords = -1;
        private int _frontCueMaxChars = -1;
        private bool _frontCueGroup;
        private bool _frontCueEmphasis;
        private double _nextGradeAt;
        /// <summary>How a line is cut, and how long a piece stays. Set from the config at start.</summary>
        public CueRules Cues = CueRules.Defaults();

        /// <summary>1.146.0: Tricks mode places words in groups of 3 (or 1 at line end),
        /// even when the lyric line has exact word times or a small character cap.</summary>
        private CueRules ActiveCues
        {
            get
            {
                var rules = TricksMode ? CueRules.Tricks() : Cues;
                rules.Emphasis = _settings == null || _settings.ActiveEmphasis;
                return rules;
            }
        }
        public DwellRules DwellRules = DwellRules.Defaults();
        private readonly ArrivalMeter _arrivals = new ArrivalMeter(4.0);

        // The reference shortens a piece's life to 65% while the skater stands still. The
        // painter has the camera, not the skater, so it reads the camera's own speed: a drone
        // hovering still is a good stand-in for a skater standing still.
        private Vector3 _lastCamPosition;
        private Vector3 _camVelocity;
        private double _lastCamAt;
        private double _camSpeed;
        private bool _still;

        private double _nextScan;
        private double _lastRepaint;
        private double _lastPaintAt;
        private double _resumeAt;
        private double _nextHoldLog;
        private int _created;
        private int _placedLine = -1;
        private int _recordedLine = -1;
        private int _currentLine = -1;
        private string _currentLineText = string.Empty;
        private bool _lineFirstWordPending;
        private int _longLineBreakAt = -1;
        private string _longLineBreakWord = string.Empty;
        private bool _longLineSplitComputed;
        private bool _longLineSecondStarted;
        private bool _longLineSecondPlaced;
        private double _lineFirstShowAt = -1.0;
        private double _lineFirstSongShowAt = -1.0;

        // 1.61.0 smooth spawn: one line spot, picked once and never moved or re-picked.
        // 1.62.0: a long line also locks a second spot for its wrap part, and a new line
        // waits for the fading old line instead of landing on top of it.
        private bool _lineSpotLocked;
        private bool _lineSpotInvalid;
        private SurfaceHit _lineSpotHit;
        private double _lineSpotWidth;
        private double _lineSpotHeight;
        private Vector3 _lineSpotCentre;
        private Vector3 _lineSpotRight;
        private Vector3 _lineSpotUp;
        private int _lineSpotPicks;
        private int _lineSpotChanges;
        private bool _lineSpotWaitingForOld;
        // 1.161.16: the current line spot and the total nudge from this session.
        private LineSpot _lineSpot;
        private double _nudgeSlide;
        private double _nudgeTurn;
        private Vec3 _nudgeUpright;
        private bool _lineSpotTightSteep;
        private string _tightAreaKind = string.Empty;
        private readonly LineGate _lineGate = new LineGate();
        private int _seenLine = -1;
        private int _smoothOverlapFrames;
        private double _worstFrameMs;
        private double _lastFrameAt = double.NaN;
        private double _lastDockNow;
        private double _frameNow;
        /// <summary>The chosen most-recent-word colour in force, read from settings on each use.</summary>
        private Color _recentColour
        {
            get
            {
                var hex = _settings != null ? _settings.RecentColourHexNow : PaletteCheck.MostRecentColour;
                return Settings.ParseColour(hex) ?? Color.white;
            }
        }
        private readonly List<PaintPatch> _dockTargets = new List<PaintPatch>(4);
        private LyricTrack _dockTrack;
        private readonly List<HudDockItem> _hudItems = new List<HudDockItem>(16);
        private readonly List<HudDockItem> _hudChain = new List<HudDockItem>(4);
        private readonly RayHudOcclusion _hudOcclusionWorld = new RayHudOcclusion();
        private bool _hitchFrame;
        private double _frameSeconds;
        private int _hitchFrames;
        private bool _wrapSpotLocked;
        private SurfaceHit _wrapSpotHit;
        private double _wrapSpotWidth;
        private double _wrapSpotHeight;
        private Vector3 _wrapSpotCentre;
        private Vector3 _wrapSpotRight;
        private Vector3 _wrapSpotUp;
        private readonly WordRunStats _wordStats = new WordRunStats();

        /// <summary>The letter height of the last surface painted, to prefetch the next signs at.</summary>
        private double _prefetchCap = -1.0;
        private LinePlacement _lastPlacement;
        private WorldStyle _style = WorldStyle.Neon;

        /// <summary>1.161.1: true while the Rooftop style is selected; its signs stand on the floor only.</summary>
        private bool RooftopOnly
        {
            get { return _settings != null && RooftopPlacement.IsFloorOnly(_settings.SignStyleNow); }
        }
        private IWordMeasure _neonMeasure;

        public SurfacePainter(Settings settings, TextRig rig, Transform holder, NeonWorkshop workshop)
        {
            _settings = settings;
            _rig = rig;
            _holder = holder;
            _workshop = workshop;
            _scanner = new SurfaceScanner(settings);
            _usableHit = GateUsable;
            _window.Fade = entry => RetireSoonPatch(entry.Mesh as PaintPatch, entry.FadeStart,
                _settings.FadeSeconds.Value);
            _window.Dispose = entry => RetirePatchWhenDue(entry.Mesh as PaintPatch, entry.DisposeAt);
            _window.CanFade = (entry, songTime) =>
            {
                var patch = entry.Mesh as PaintPatch;
                return patch == null || !LineLife.InOwnTime(patch.Timing, songTime);
            };
            _scanner.LogProbe = line =>
            {
                if (LogProbe != null)
                {
                    LogProbe(line);
                }
            };
        }

        /// <summary>Told once what the camera and the rays see, for the log.</summary>
        public System.Action<string> LogProbe { get; set; }

        public bool Enabled { get; set; }

        /// <summary>
        /// The gates, so a wall behind a gate is skipped: when a gate is ahead the words go on
        /// the gate, where he is already looking.
        /// </summary>
        public MidairView Gates { get; set; }

        public LinePlacement LastPlacement
        {
            get { return _lastPlacement; }
        }

        /// <summary>Told once in a while why a line is waiting, for the log.</summary>
        public System.Action<string> LogHold { get; set; }

        /// <summary>The small counter model, when predictive placement is on.</summary>
        public PredictionEngine Prediction { get; set; }

        /// <summary>1.161.7: remembered line spots for this song and map, when the feature is on.</summary>
        public ISavedSpotSource Spots { get; set; }

        /// <summary>Told once when the first good word of a line lands on a wall.</summary>
        public System.Action<int, string, SurfaceHit> LinePlaced { get; set; }

        /// <summary>Told once when the words land on a surface, with the counts that found it.</summary>
        public System.Action<string> LogAccept { get; set; }

        /// <summary>One line per word placed, with its text and its spot.</summary>
        public System.Action<string> LogWord { get; set; }

        /// <summary>Short plain events for the fault report, such as a refused or dropped word.</summary>
        public System.Action<string> LogEvent { get; set; }

        /// <summary>Counts of placed, refused, split, faded and dropped words this run.</summary>
        public WordRunStats WordStats
        {
            get { return _wordStats; }
        }

        private readonly List<PlacementDebugWord> _debugWords = new List<PlacementDebugWord>(16);

        /// <summary>
        /// The placed word nearest the view centre, for the F9 overlay. Only called while the
        /// overlay is on, so the off state costs one bool check and no work.
        /// </summary>
        public PlacementDebugPick NearestPlacementDebug(Vector3 eye, Vector3 forward)
        {
            _debugWords.Clear();
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null || !patch.Active || patch.Fading)
                {
                    continue;
                }

                var word = new PlacementDebugWord();
                word.Text = patch.Text;
                word.SurfaceType = patch.SurfaceType;
                word.Spot = ToCore(patch.Position);
                word.Score = patch.WordScore;
                word.HasRunnerUp = patch.HasRunnerUp;
                word.RunnerUpScore = patch.RunnerUpScore;
                word.Clear = patch.WordClear;
                _debugWords.Add(word);
            }

            return PlacementDebug.PickNearest(ToCore(eye), ToCore(forward), _debugWords);
        }

        private bool GateUsable(SurfaceHit hit)
        {
            return Gates == null || !Gates.Enabled || _frameCamera == null ||
                   !Gates.HasGateBetween(_frameCamera.transform.position, hit.Point);
        }

        private static int CompareDockOrder(PaintPatch a, PaintPatch b)
        {
            var byWord = a.LineWordStart.CompareTo(b.LineWordStart);
            if (byWord != 0)
            {
                return byWord;
            }

            var byFirst = a.FirstWord.CompareTo(b.FirstWord);
            return byFirst != 0 ? byFirst : a.SongShowAt.CompareTo(b.SongShowAt);
        }

        private void LogShortenedWords(PhrasePlan phrase)
        {
            if (phrase == null || phrase.Cues == null || LogWord == null)
            {
                return;
            }

            var words = phrase.Cues.ShortenedWords;
            for (var i = 0; i < words.Count; i++)
            {
                var word = words[i] ?? string.Empty;
                LogWord("Word shortened: '" + word + "' has " + word.Length +
                        " characters, over the maximum characters per cue; a word over " +
                        LyricTrack.MaxWordCharacters + " characters is cut short with the mark " +
                        LyricTrack.CutMark + ", a shorter word stays whole.");
            }
        }

        private void NoteEvent(string line)
        {
            if (LogEvent == null || string.IsNullOrEmpty(line))
            {
                return;
            }

            try
            {
                LogEvent(line);
            }
            catch (Exception)
            {
                // An event line must never stop a placement.
            }
        }

        private string _loggedSurface = string.Empty;

        /// <summary>Which cues are up, so one cue is never painted twice.</summary>
        private readonly PlacedCues _placed = new PlacedCues();

        /// <summary>The wall the current page is being filled on, or 0.</summary>
        private int _pageSurface;

        /// <summary>True while a piece stands on that wall.</summary>
        private bool PageAlive(int surface)
        {
            for (var i = 0; i < _patches.Count; i++)
            {
                if (_patches[i].ColliderId == surface)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Block, Neon or LED. The words are fitted with the measure of the style, so a neon sign
        /// never grows past the wall it was fitted to; an old block goes when the style changes.
        /// </summary>
        public WorldStyle Style
        {
            get { return _style; }
            set
            {
                if (_style == value)
                {
                    return;
                }

                _style = value;
                // 1.156.17: keep the palette position across a style switch. Clear() resets
                // the serial for a new song or seek; a style switch must not restart the
                // song's palette or wipe the colour that is already set.
                var colourSerial = _colourSerial;
                _neonMeasure = WorldStyles.IsSign(value) && _workshop != null && _workshop.Ready
                    ? _workshop.MeasureFor(_settings.WordHeight.Value)
                    : null;
                Clear();
                _colourSerial = colourSerial;
            }
        }

        private IWordMeasure Measure
        {
            get { return _neonMeasure ?? _rig.Measure; }
        }

        public int ActiveCount
        {
            get { return _patches.Count; }
        }

        /// <summary>1.101.0: live phrases and wall, air and HUD word counts for logs\\report.txt.</summary>
        public void ReportCounts(out int livePhrases, out int wallWords, out int airWords, out int hudWords)
        {
            livePhrases = 0;
            wallWords = 0;
            airWords = 0;
            hudWords = 0;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null || !patch.Active || patch.Fading)
                {
                    continue;
                }

                livePhrases++;
                var words = patch.WordsHeld > 0 ? patch.WordsHeld : 1;
                if (patch.Docked)
                {
                    hudWords += words;
                }
                else if (string.Equals(patch.SurfaceType, "air", StringComparison.OrdinalIgnoreCase))
                {
                    airWords += words;
                }
                else
                {
                    wallWords += words;
                }
            }
        }

        /// <summary>True when a wall piece for this lyric line is up right now.</summary>
        public bool ShowsLine(int lineIndex)
        {
            if (lineIndex < 0)
            {
                return false;
            }

            for (var i = 0; i < _patches.Count; i++)
            {
                if (_patches[i] != null && _patches[i].LineIndex == lineIndex && _patches[i].IsShowing)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The shader and material of the nearest live piece, for the state file.</summary>
        public bool TryActiveLook(out string shaderName, out string materialName)
        {
            shaderName = string.Empty;
            materialName = string.Empty;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (!patch.Active || string.IsNullOrEmpty(patch.Text))
                {
                    continue;
                }

                shaderName = patch.ActiveShaderName;
                materialName = patch.ActiveMaterialName;
                return true;
            }

            return false;
        }

        /// <summary>Distance in metres to the nearest live piece, or -1 when none.</summary>
        public double NearestDistance(Vector3 point)
        {
            var best = -1.0;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (!patch.Active)
                {
                    continue;
                }

                var distance = Vector3.Distance(point, patch.Position);
                if (best < 0.0 || distance < best)
                {
                    best = distance;
                }
            }

            return best;
        }

        public int MaxSurfaces
        {
            get
            {
                // 1.143.0: Tricks mode holds words for 10 s, so more pieces may stand at once.
                var set = Mathf.Max(1, _settings.MaxActiveSurfaces.Value);
                return TricksMode ? Mathf.Max(24, set) : set;
            }
        }

        /// <summary>1.143.0: true in Tricks mode: fixed words, collision, no HUD, 10 s hold.</summary>
        private bool TricksMode
        {
            get { return _settings != null && TextModes.IsTricks(_settings.TextMode.Value); }
        }

        private static bool AnyWordHit(List<SurfaceHit> hits)
        {
            for (var i = 0; i < hits.Count; i++)
            {
                if (hits[i].WordValid && hits[i].Clear > 0.01f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>1.143.0: keep Tricks collision boxes on while a word shows, off otherwise.</summary>
        private void UpdateCollision()
        {
            var tricks = TricksMode;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null)
                {
                    continue;
                }

                if (tricks || patch.HasCollider)
                {
                    patch.SetCollision(tricks && patch.ShowsCollision);
                }
            }
        }

        /// <summary>
        /// Most words that may stand at once: the setting, or the current line's own word
        /// count when that is smaller. A three-word line keeps three words, not twelve.
        /// </summary>
        private int WordLimit(int lineIndex, LyricTrack track)
        {
            var set = Mathf.Clamp(_settings.MaxVisibleWords.Value, 1, 24);
            if (TricksMode)
            {
                // 1.143.0: Tricks words stay for 10 s, so the word window keeps up to 24.
                return 24;
            }
            if (track == null || lineIndex < 0 || lineIndex >= track.Lines.Count)
            {
                return set;
            }

            var words = track.Lines[lineIndex].Words;
            var lineWords = words != null ? words.Length : 0;
            return lineWords > 0 ? Mathf.Min(set, lineWords) : set;
        }

        private int NonFadingCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _patches.Count; i++)
                {
                    if (!_patches[i].Fading)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>Words, triangles and draw calls that are visible this frame, for the profiler.</summary>
        public void VisibleStats(out int words, out int triangles, out int drawCalls)
        {
            words = 0;
            triangles = 0;
            drawCalls = 0;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (!patch.IsVisible)
                {
                    continue;
                }

                words++;
                triangles += patch.Triangles;
                drawCalls += patch.DrawCalls;
            }
        }

        private void RetireSoonPatch(PaintPatch patch, double songTime, double seconds)
        {
            if (patch == null)
            {
                return;
            }

            var index = _patches.IndexOf(patch);
            if (index >= 0)
            {
                RetireSoon(index, songTime, seconds);
            }
        }

        private void RetirePatch(PaintPatch patch)
        {
            if (patch == null)
            {
                return;
            }

            var index = _patches.IndexOf(patch);
            if (index >= 0)
            {
                Retire(index);
            }
        }

        /// <summary>
        /// 1.86.0: the word window may ask to dispose a word when its own fade ends. Never
        /// remove a live word before its own time and fade have ended.
        /// </summary>
        private void RetirePatchWhenDue(PaintPatch patch, double at)
        {
            if (patch == null || !LineLife.CanRetire(patch.Timing, at))
            {
                return;
            }

            RetirePatch(patch);
        }

        /// <summary>
        /// Where the live pieces are, for the support report: "(1.2, 0.4, 3.5), ...". The
        /// count stays short on purpose, so one report line stays one line.
        /// </summary>
        public string ReportPositions(int most)
        {
            var text = new StringBuilder(96);
            var shown = 0;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (!patch.Active || string.IsNullOrEmpty(patch.Text))
                {
                    continue;
                }

                if (shown >= most)
                {
                    text.Append(", ...");
                    break;
                }

                if (shown > 0)
                {
                    text.Append(", ");
                }

                text.AppendFormat(CultureInfo.InvariantCulture, "({0:0.0}, {1:0.0}, {2:0.0})",
                    patch.Position.x, patch.Position.y, patch.Position.z);
                shown++;
            }

            return text.Length > 0 ? text.ToString() : "none";
        }

        /// <summary>How early a page may be placed before its first cue, in seconds.</summary>
        private const double AheadSeconds = 0.35;

        /// <summary>One colour for every line, when the song has its own. Null uses the palette.</summary>
        public Color? SongColour { get; set; }

        /// <summary>Pieces arriving per second, measured over the last four seconds.</summary>
        public double ArrivalsPerSecond { get; private set; }

        /// <summary>Shortest time a piece may stay right now, from the measured pressure.</summary>
        public double DwellSeconds { get; private set; }

        private static Vec3 ToCore(Vector3 v)
        {
            return new Vec3(v.x, v.y, v.z);
        }

        private static Vector3 ToUnity(Vec3 v)
        {
            return new Vector3((float)v.X, (float)v.Y, (float)v.Z);
        }

        public void Clear()
        {
            _scanner.ReloadSettings();
            _neonMeasure = WorldStyles.IsSign(_style) && _workshop != null && _workshop.Ready
                ? _workshop.MeasureFor(_settings.WordHeight.Value)
                : null;
            _lastCamAt = 0.0;
            _camVelocity = Vector3.zero;
            _camSpeed = 0.0;
            _still = false;
            _hasSmoothed = false;
            _schedule.Invalidate();
            _cacheHits.Clear();
            _cacheScene.Clear();
            for (var i = _patches.Count - 1; i >= 0; i--)
            {
                Retire(i);
            }

            TrimSpare();

            _lastPlacement = new LinePlacement();
            _placedLine = -1;
            _recordedLine = -1;
            _currentLine = -1;
            _currentLineText = string.Empty;
            _lineFirstWordPending = false;
            _longLineBreakAt = -1;
            _longLineBreakWord = string.Empty;
            _longLineSplitComputed = false;
            _longLineSecondStarted = false;
            _longLineSecondPlaced = false;
            _lineFirstShowAt = -1.0;
            _lineFirstSongShowAt = -1.0;
            _lineGate.Clear();
            _seenLine = -1;
            _smoothOverlapFrames = 0;
            _worstFrameMs = 0.0;
            _lastFrameAt = double.NaN;
            _lastDockNow = 0.0;
            _dockTargets.Clear();
            _hudChain.Clear();
            _hudItems.Clear();
            _hitchFrame = false;
            _frameSeconds = 0.0;
            _hitchFrames = 0;
            ResetLineSpot();
            _tightAreaKind = string.Empty;
            _arrivals.Clear();
            _placed.Clear();
            _pageSurface = 0;
            _letters.Clear();
            _lineAnchor = new LineAnchorState();
            _hasLineOrigin = false;
            _lineOrigin = Vector3.zero;
            _fallbackCount = 0;
            _lastPlacedPatch = null;
            _pageAnchor = new PhrasePageAnchor();
            _pageAnchorPatch = null;
            _mostRecentPatch = null;
            _colourSerial = 0;
            _penSurface = 0;
            _penRow = 0;
            _penX = 0f;
            _lineHeldIndex = -1;
            _lineHeldSince = -1.0;
            _wordSerial = -1;
            _nextScan = 0.0;
            _lastRepaint = 0.0;
            _lastPaintAt = 0.0;
            _resumeAt = 0.0;
            _nextHoldLog = 0.0;
            _prefetchCap = -1.0;
            _prefetchedTrack = null;
            _prefetchedThroughLine = -1;
            _frontQueue = null;
            _frontVersion = -1;
            _frontCursor = -1;
            _frontLine = -1;
            _frontTricks = false;
            _frontCueMaxWords = -1;
            _frontCueMaxChars = -1;
            _frontCueGroup = false;
            _frontCueEmphasis = false;
            _frontPhraseCount = 0;
            _frontPhraseText = string.Empty;
            _frontWord = string.Empty;
            _frontKey = string.Empty;
            _frontPage = null;
            _gradeRequestedAt = double.NegativeInfinity;
            _gradeLines.Clear();
            _grades.Clear();
            _hudLineCount = 0;
            _scaledBase = null;
            _scaledMeasure = null;
            ClearGhostOutline();
            _window.Reset(Mathf.Clamp(_settings.MaxVisibleWords.Value, 1, 24),
                Mathf.Max(0.01f, _settings.FadeSeconds.Value));
        }

        /// <summary>
        /// Finish any half-written base word when the song pauses. The full phrase stays on
        /// the wall and the bright sung prefix stays where the song stopped.
        /// </summary>
        public void FinishHalfPlaced()
        {
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch != null && patch.Active)
                {
                    patch.FinishBaseWrite();
                }
            }
        }

        /// <summary>How many line spots were picked and how many changed after placement.</summary>
        public int LineSpotPicks
        {
            get { return _lineSpotPicks; }
        }

        public int LineSpotChanges
        {
            get { return _lineSpotChanges; }
        }

        /// <summary>1.64.0: the smoothness numbers for the F10 self-test file.</summary>
        public SmoothnessFacts Smoothness()
        {
            return new SmoothnessFacts
            {
                SpotChanges = _lineSpotChanges,
                OverlapFrames = _smoothOverlapFrames,
                DroppedLines = _wordStats.Dropped + _lineGate.Dropped,
                WorstFrameMs = _worstFrameMs,
                LongestQueueWaitSeconds = _lineGate.LongestWait
            };
        }

        /// <summary>Count placed words whose base is only partly written (used by checks).</summary>
        public int HalfPlacedCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    if (patch == null || !patch.Active || patch.Phrase == null || patch.ShownChars <= 0)
                    {
                        continue;
                    }

                    // 1.111.0: compare against the full phrase, not the partial Text.
                    var full = patch.Phrase.TextAt(patch.Phrase.TotalWords).Length;
                    if (patch.ShownChars < full)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>Forget placed words from the new playhead on, so they can be placed again.</summary>
        /// <summary>Free every patch and spare patch owned by this painter.</summary>
        public void Dispose()
        {
            for (var i = _patches.Count - 1; i >= 0; i--)
            {
                try
                {
                    _patches[i].Dispose();
                }
                catch (Exception)
                {
                    // A stuck patch must not stop the rest.
                }
            }

            _patches.Clear();
            for (var i = _spare.Count - 1; i >= 0; i--)
            {
                try
                {
                    _spare[i].Dispose();
                }
                catch (Exception)
                {
                    // A stuck patch must not stop the rest.
                }
            }

            _spare.Clear();
            _hits.Clear();
            _cacheHits.Clear();
            _cacheScene.Clear();
            _schedule.Invalidate();
            _taken.Clear();
            _boxes.Clear();
            _layout.Clear();
            _placed.Clear();
            _letters.Clear();
            _arrivals.Clear();
            _lineAnchor = new LineAnchorState();
            _hasLineOrigin = false;
            _lineOrigin = Vector3.zero;
            _fallbackCount = 0;
            _lastPlacedPatch = null;
            _pageAnchor = new PhrasePageAnchor();
            _pageAnchorPatch = null;
            _colourSerial = 0;
            _window.Reset(Mathf.Clamp(_settings.MaxVisibleWords.Value, 1, 24),
                Mathf.Max(0.01f, _settings.FadeSeconds.Value));
            _sceneHandle = -1;
            _lastCamAt = 0.0;
            _camVelocity = Vector3.zero;
            _camSpeed = 0.0;
            _still = false;
            _hasSmoothed = false;
            _lastPlacement = new LinePlacement();
            _placedLine = -1;
            _recordedLine = -1;
            _currentLine = -1;
            _currentLineText = string.Empty;
            _lineFirstWordPending = false;
            _longLineBreakAt = -1;
            _longLineBreakWord = string.Empty;
            _longLineSplitComputed = false;
            _longLineSecondStarted = false;
            _longLineSecondPlaced = false;
            _lineFirstShowAt = -1.0;
            _lineFirstSongShowAt = -1.0;
            _lineGate.Clear();
            _seenLine = -1;
            _smoothOverlapFrames = 0;
            _worstFrameMs = 0.0;
            _lastFrameAt = double.NaN;
            _lastDockNow = 0.0;
            _dockTargets.Clear();
            _hudChain.Clear();
            _hudItems.Clear();
            _hitchFrame = false;
            _frameSeconds = 0.0;
            _hitchFrames = 0;
            ResetLineSpot();
            _tightAreaKind = string.Empty;
            _pageSurface = 0;
            _penSurface = 0;
            _penOrigin = Vector3.zero;
            _penRight = Vector3.zero;
            _penUp = Vector3.zero;
            _penWidth = 0f;
            _penCap = 0f;
            _penRowHeight = 0f;
            _penRows = 0;
            _penX = 0f;
            _penRow = 0;
            _lineHeldIndex = -1;
            _lineHeldSince = -1.0;
            _wordSerial = -1;
            _loggedSurface = string.Empty;
            _prefetchCap = -1.0;
            _created = 0;
            _nextScan = 0.0;
            _lastRepaint = 0.0;
            _lastPaintAt = 0.0;
            _resumeAt = 0.0;
            _nextHoldLog = 0.0;
        }

        /// <summary>Name the scene that owns the wall cache, without touching live words.</summary>
        public void EnterScene(int sceneHandle)
        {
            _sceneHandle = sceneHandle;
            _cacheScene.Begin(sceneHandle);
        }

        /// <summary>Destroy every sign, mesh, material and halo, then start in a new scene.</summary>
        /// <summary>1.156.21: a camera change drops the cached HUD view so the next pose is fresh.</summary>
        public void ForgetHudPose()
        {
            _hudViewHeight = 0f;
            _lastDockNow = 0.0;
        }

        public void ResetForSceneChange(int sceneHandle)
        {
            Dispose();
            _sceneHandle = sceneHandle;
            _cacheScene.Begin(sceneHandle);
            _scanner.ResetForSceneChange();
        }

        public void ForgetPlacedAfter(int line, int wordInLine)
        {
            _placed.ForgetAfter(line, wordInLine);
        }

        /// <summary>True when this line has had no wall piece for at least this long.</summary>
        public bool LineUnplacedFor(int lineIndex, double now, double seconds)
        {
            return _lineHeldIndex == lineIndex && _lineHeldSince >= 0.0 && now - _lineHeldSince >= seconds;
        }

        /// <summary>
        /// Fade every block out over <paramref name="seconds"/> and hold off new paint until
        /// the fade is done. Used when the song changes or the player seeked: the old words
        /// leave quietly instead of snapping away.
        /// </summary>
        public void FadeOut(double now, double seconds)
        {
            var fade = Mathf.Max(0.05f, (float)seconds);
            _lastPlacement = new LinePlacement();
            _lineAnchor = new LineAnchorState();
            _hasLineOrigin = false;
            _lineOrigin = Vector3.zero;
            ResetLineSpot();
            _tightAreaKind = string.Empty;
            // 1.96.0: no waiting line, ghost line or HUD box may survive a fade out.
            _seenLine = -1;
            _placedLine = -1;
            _currentLine = -1;
            _currentLineText = string.Empty;
            _lineGate.Clear();
            _pageAnchor = new PhrasePageAnchor();
            _pageAnchorPatch = null;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                patch.Timing = new PatchTiming { ShowAt = 0.0, FadeStart = now, HideAt = now + fade };
                patch.ShowAt = now - 10.0;
                patch.FadeOutByGame = true;
            }

            _resumeAt = now + fade;
        }

        /// <param name="now">Game clock (Time.time), used for fading.</param>
        /// <param name="songTime">Song clock, used for the lyric times and the cues.</param>
        public void Update(double now, double songTime, bool playing, Camera cam, WordQueue queue, LyricTrack track,
            int lineIndex)
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            // 1.65.0: clamp the frame step and mark a hitch. A hitch holds the fade and
            // word fade for this frame instead of jumping them forward.
            var frameStep = SmoothFrameClock.Measure(_lastFrameAt, now);
            _lastFrameAt = now;
            _hitchFrames = frameStep.Hitch ? _hitchFrames + 1 : 0;
            _hitchFrame = SmoothFrameClock.HoldsFade(frameStep.Hitch, _hitchFrames);
            _frameSeconds = frameStep.ClampedSeconds;
            try
            {
                try
                {
                    UpdateCore(now, songTime, playing, cam, queue, track, lineIndex);
                }
                catch (Exception)
                {
                    // 1.156.31: one bad paint frame clears every touched word before the
                    // guarded step logs it, so nothing half-built or stuck stays on screen.
                    ResetAfterFault();
                    throw;
                }
            }
            finally
            {
                var ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 /
                         System.Diagnostics.Stopwatch.Frequency;
                if (ms > _worstFrameMs)
                {
                    _worstFrameMs = ms;
                }
            }
        }

        /// <summary>
        /// 1.156.31: safe recovery after a fault in one frame. Clears all placed words, the
        /// line gate, ghost and docking state, and never throws. Used by the painter itself
        /// and by the runtime after the guarded step logs the fault.
        /// </summary>
        public void ResetAfterFault()
        {
            try
            {
                Clear();
            }
            catch (Exception)
            {
                // Fall through to the minimal cleanup below.
            }

            try
            {
                for (var i = _patches.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        Retire(i);
                    }
                    catch (Exception)
                    {
                    }
                }

                _placed.Clear();
                _lineGate.Clear();
                _letters.Clear();
                _arrivals.Clear();
                _dockTargets.Clear();
                _hudChain.Clear();
                _hudItems.Clear();
                _cacheHits.Clear();
                _cacheScene.Clear();
                _lastPlacement = new LinePlacement();
                _placedLine = -1;
                _recordedLine = -1;
                _currentLine = -1;
                _currentLineText = string.Empty;
                _seenLine = -1;
                _pageAnchor = new PhrasePageAnchor();
                _pageAnchorPatch = null;
                _lastPlacedPatch = null;
                _mostRecentPatch = null;
                _lineHeldIndex = -1;
                _lineHeldSince = -1.0;
                ClearGhostOutline();
                _window.Reset(Mathf.Clamp(_settings.MaxVisibleWords.Value, 1, 24),
                    Mathf.Max(0.01f, _settings.FadeSeconds.Value));
            }
            catch (Exception)
            {
                // Fault cleanup never becomes a fault of its own.
            }
        }

        private void UpdateCore(double now, double songTime, bool playing, Camera cam, WordQueue queue, LyricTrack track,
            int lineIndex)
        {
            if (!Enabled || cam == null)
            {
                if (_patches.Count > 0)
                {
                    Clear();
                }

                return;
            }

            _frameCamera = cam;
            _frameNow = now;
            _lodBudget.BeginFrame(++_lodFrame);
            _meshBudget.BeginFrame(Time.frameCount);
            TrackCamera(cam, now);
            AgePatches(now, songTime, _hitchFrame);
            var limit = WordLimit(lineIndex, track);
            _window.SetLimit(limit);
            _window.Update(songTime);
            RevealPatches(songTime);
            if (playing)
            {
                for (var i = 0; i < _patches.Count; i++)
                {
                    _patches[i].UpdateEmphasis(songTime, _hitchFrame, _frameSeconds);
                }
            }
            else
            {
                // 1.161.16: a paused song sends every emphasis effect back to rest, so
                // no swell, bulge or ghost copy can stay stuck on screen.
                for (var i = 0; i < _patches.Count; i++)
                {
                    _patches[i].SettleEmphasis();
                }
            }

            _dockTrack = track;
            UpdateDock(cam, now, songTime);
            UpdateBillboard(cam);

            // A piece behind the camera or off the screen is hidden, not retired: it comes
            // back when the camera turns to it. The reference does the same in `wsh_alpha`.
            UpdateVisibility(cam, now, songTime);
            FadeInvalidLines(cam, now);
            UpdateWordLod(cam);
            // 1.143.4: after visibility, line fades and LOD mesh swaps, so collision matches
            // what is really drawn this frame: on while drawn, off while hidden.
            UpdateCollision();

            if (now < _resumeAt)
            {
                return;
            }

            if (track == null)
            {
                return;
            }

            if (lineIndex < 0 || lineIndex >= track.Count || queue == null)
            {
                return;
            }

            // A paused song keeps the current line and every fade exactly as it is.
            // Nothing new starts, and the line gate does not move while the clock is stopped.
            if (!playing)
            {
                return;
            }

            // 1.64.0: lines arrive through the 0.6 s gate in order. A waiting line keeps
            // its lyric cue time so the catch-up rule can drop stale lines that are more
            // than the limit behind their cue. The line currently due is never dropped.
            if (lineIndex != _seenLine)
            {
                if (_seenLine < 0 || lineIndex < _seenLine)
                {
                    _seenLine = lineIndex;
                    _lineGate.ResetTo(lineIndex,
                        LineGate.CueAt(now, songTime, track.Lines[lineIndex].Start), now);
                }
                else
                {
                    for (var l = _seenLine + 1; l <= lineIndex; l++)
                    {
                        // Give each skipped line its real late time from the song clock so
                        // the 1.5 s catch-up rule drops old lines instead of replaying them.
                        _lineGate.EnqueueLine(l, track.Lines[l].Start, songTime, now);
                    }

                    _seenLine = lineIndex;
                }
            }

            int startLine;
            double queueWait;
            var catchUp = _settings.LineCatchUpSeconds.Value;
            if (_lineGate.TryStart(now, catchUp, lineIndex, out startLine, out queueWait) && startLine != _placedLine)
            {
                // A new line is a new place: the last line no longer holds a wall, and the
                // next line's signs are built while this one is still being read.
                _placedLine = startLine;
                _recordedLine = -1;
                _currentLine = startLine;
                _currentLineText = track.Lines[startLine].Text ?? string.Empty;
                _lineFirstWordPending = true;
                _longLineBreakAt = -1;
                _longLineBreakWord = string.Empty;
                _longLineSplitComputed = false;
                _longLineSecondStarted = false;
                _longLineSecondPlaced = false;
                _lineFirstShowAt = -1.0;
                _lineFirstSongShowAt = -1.0;
                ResetLineSpot();
                _lastPlacement = new LinePlacement();
                _lineAnchor = new LineAnchorState();
                _hasLineOrigin = false;
                _lineOrigin = Vector3.zero;
                _fallbackCount = 0;
                _pageAnchor = new PhrasePageAnchor();
                _pageAnchorPatch = null;
                _pageSurface = 0;
                _penSurface = 0;
                _penRow = 0;
                _penX = 0f;
                _lineHeldIndex = startLine;
                _lineHeldSince = now;
                queue.SplitDepth = 0;
                if (queueWait > 0.001)
                {
                    NoteEvent("Line waited in queue: " + (startLine + 1) + " for " +
                              queueWait.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s");
                }

                // The new line's words go into the queue here, and the old line's words go
                // out of it. Without this the queue kept the last line (so the same words
                // were painted again) or stayed empty (so nothing was painted at all).
                var ahead = Mathf.Max(1, (int)_settings.LookaheadLines.Value);
                var fresh = track.BuildWindow(startLine, ahead);

                // A line change moves the queue to the new line; a pending cue of the old
                // line would otherwise be painted late on the new line's wall. The late-cue
                // rule still protects a seek or a lyric set loaded mid-line.
                queue.SkipTo(startLine);
                if (queue.Remaining == 0)
                {
                    queue.Reset(fresh);
                }
                _lastRepaint = now;
            }

            var activeLine = _placedLine;
            if (activeLine < 0 || activeLine >= track.Count)
            {
                return;
            }

            limit = WordLimit(activeLine, track);
            _window.SetLimit(limit);

            // Never drop a due word. A late word goes up at the near-player fallback.
            // 1.60.0: when the line could not fit inside the 4 m line area, the second part
            // starts on the next valid spot with its own line origin. The text keeps the
            // user's size; nothing is shrunk to force a fit.
            if (!RooftopOnly)
            {
                StartLongLineSecondPart(queue, activeLine);
            }

            if (_lineSpotInvalid)
            {
                if (RooftopOnly)
                {
                    // Rooftop has no locked wall line spot to wait for.
                    ResetLineSpot();
                }
                else if (_lineFirstWordPending)
                {
                    // No word has landed yet: drop the stale lock and look for a new spot.
                    ResetLineSpot();
                }
                else
                {
                    // The camera moved so the locked spot is invalid. The line fades in place;
                    // no later word is placed on a spot that is no longer valid.
                    MeasurePressure(now);
                    return;
                }
            }

            // A line is painted once, when it is sung. When the drone passes the words, the
            // next line takes the wall: painting the same line again is what made the words
            // appear twice, late, on another wall.

            if (queue.Remaining <= 0 || now < _nextScan)
            {
                // A full wall still takes the pressure reading: the dwell follows the song.
                MeasurePressure(now);
                return;
            }

            // A surface has to be measured before the words can be fitted to it. With no text
            // library and the Block style there is no measure, and a scan would only throw.
            var measure = Measure;
            if (measure == null)
            {
                MeasurePressure(now);
                if (now >= _nextHoldLog)
                {
                    _nextHoldLog = now + 2.0;
                    if (LogHold != null)
                    {
                        LogHold("no text library to measure the words");
                    }
                }

                return;
            }

            // The cached surfaces need no rays; only a fresh scan asks the budget.
            var scanPos = ToCore(cam.transform.position);
            var scanForward = ToCore(_smoothedForward);
            var pending = NextPieceReady(queue, track, songTime);
            // 1.95.0: the front phrase only changes when the queue or line changes. Cache its
            // count, text, key and page instead of rebuilding strings and lists on every scan.
            var activeCues = ActiveCues;
            if (!ReferenceEquals(_frontQueue, queue) || _frontVersion != queue.Version ||
                _frontCursor != queue.Cursor || _frontLine != activeLine ||
                _frontTricks != TricksMode || _frontCueMaxWords != activeCues.MaxWords ||
                _frontCueMaxChars != activeCues.MaxChars || _frontCueGroup != activeCues.GroupWordTimedLines ||
                _frontCueEmphasis != activeCues.Emphasis)
            {
                _frontQueue = queue;
                _frontVersion = queue.Version;
                _frontCursor = queue.Cursor;
                _frontLine = activeLine;
                _frontTricks = TricksMode;
                _frontCueMaxWords = activeCues.MaxWords;
                _frontCueMaxChars = activeCues.MaxChars;
                _frontCueGroup = activeCues.GroupWordTimedLines;
                _frontCueEmphasis = activeCues.Emphasis;
                _frontPhraseCount = queue.Remaining > 0 && queue.Cursor >= 0 &&
                                    queue.Cursor < queue.Window.Count
                    ? PhrasePlacement.CueCount(queue.Window, queue.Cursor, track, ActiveCues)
                    : 0;
                _frontPhraseText = _frontPhraseCount > 0
                    ? PhrasePlacement.Text(queue.Window, queue.Cursor, _frontPhraseCount)
                    : string.Empty;
                _frontWord = queue.Remaining > 0 && queue.Cursor >= 0 &&
                             queue.Cursor < queue.Window.Count
                    ? (queue.Window[queue.Cursor].Text ?? string.Empty)
                    : string.Empty;
                _frontKey = _frontPhraseText.Length > 0 ? _frontPhraseText : _frontWord;
                _frontPage = _frontPhraseCount > 0 && _frontPhraseText.Length > 0
                    ? PhrasePlacement.Page(queue.Window, queue.Cursor, _frontPhraseCount)
                    : null;
            }

            var phraseCount = _frontPhraseCount;
            var phraseText = _frontPhraseText;
            var frontWord = _frontWord;
            var frontKey = _frontKey;
            var phrasePage = _frontPage;
            var needScan = _schedule.NeedsScan(scanPos, scanForward, now, activeLine, queue.Cursor, pending);
            if (_lineFirstWordPending && !_lineSpotLocked)
            {
                // The line spot is chosen once from a fresh scan, never from an old word's cache.
                needScan = true;
            }

            if (!needScan && !_cacheScene.Accept(_sceneHandle))
            {
                // The cached wall hits belong to another scene: scan again.
                _schedule.Invalidate();
                needScan = true;
            }

            // Same point and word for 0.5 s reuses the scored hits; older hits are rescanned.
            if (!needScan && !_hitCache.TryGet(scanPos, scanForward, frontKey, now, _cacheHits))
            {
                _schedule.Invalidate();
                needScan = true;
            }

            if (needScan && _scanner.RaysAvailable(now) < 4)
            {
                MeasurePressure(now);
                return;
            }

            _nextScan = now + 0.10;
            MeasurePressure(now);

            // The word window keeps the last few words up. A full window fades its oldest
            // word, whatever line it came from, so a long line scrolls instead of stopping.
            MakeRoom(songTime, activeLine, limit);

            // The new line could not find a clear part of the screen: the words of an older
            // line have been up long enough and make way, so the line being sung shows now.
            MakeRoomForLine(now, songTime, activeLine);
            if (NonFadingCount >= limit)
            {
                return;
            }

            _taken.Clear();
            for (var i = 0; i < _patches.Count; i++)
            {
                _taken.Add(_patches[i].Position);
            }

            CollectBoxes(cam);
            // 1.84.0: follow the previous phrase only while it is still in view. After a
            // turn that puts it out of view, this is null and the fresh centre scan runs.
            var followAnchor = PageAnchorFor(cam);
            if (RooftopOnly)
            {
                // Rooftop places on the floor only: never follow a wall phrase page.
                followAnchor = null;
            }

            var maxNew = Mathf.Clamp((int)_settings.MaxPaintPerScan.Value, 1, 3);
            // The reference scales reach by fx.closing(cam.forward): the part of the camera's
            // speed along the way it looks, not its sideways drift (main.lua:2865).
            var closing = Vector3.Dot(_camVelocity, cam.transform.forward);
            WordQuery wordQuery = null;
            if (frontWord.Length > 0)
            {
                if (_wordQuery == null)
                {
                    _wordQuery = new WordQuery();
                }

                wordQuery = _wordQuery;
                // 1.82.0: the scan measures the whole cue phrase, so only a spot that fits
                // all its words on one surface is offered.
                wordQuery.Word = phraseText.Length > 0 ? phraseText : frontWord;
                wordQuery.Measure = measure;
                wordQuery.BaseWordHeight = _settings.WordHeight.Value > 0.0001f
                    ? _settings.WordHeight.Value
                    : LetterHeight.Reference;
                wordQuery.Style = _style;
                wordQuery.SignStyle = _settings != null ? _settings.SignStyleNow : SignStyle.Neon;
                wordQuery.MarginShare = 0.10;
                wordQuery.MinMargin = SurfaceGuard.AroundWordGapMetres;
                wordQuery.PlacedBoxes = _boxes;
                wordQuery.PlacedWords = _wordShapes;
                wordQuery.HasGhost = _hasGhost;
                wordQuery.GhostBox = _ghostBox;
                wordQuery.GhostWord = _hasGhost ? GhostShape() : null;
                // A multi-word phrase is never split: another spot is chosen instead.
                wordQuery.AllowSplit = phraseCount <= 1 && !RooftopOnly;
                wordQuery.MinReadableCapShare = 0.018;
                wordQuery.EyeLevelRange = 2.0;
                // 1.81.0: the scan picks the free spot nearest the centre of the view.
                // Right of the previous piece is only a tie-break inside one view angle.
                wordQuery.HasLineOrigin = RooftopOnly ? false : _hasLineOrigin;
                wordQuery.LineOrigin = ToCore(_lineOrigin);
                wordQuery.LineAreaRadius = _settings.LineAreaRadius.Value;
                wordQuery.NoShrink = true;
                wordQuery.PageAnchor = followAnchor;
            }

            var usable = _usableHit;
            var scanRays = 0;
            if (needScan)
            {
                // 1.161.16: only while a placement scan is being chosen and the companion
                // switch is on, three short probes tell a tight area from an open room.
                // Nothing runs per frame and the switch off keeps normal placement exact.
                var tightSteep = false;
                if (wordQuery != null && _settings != null && _settings.SteepTightWalls.Value)
                {
                    var tight = _scanner.ProbeTightArea(cam);
                    tightSteep = tight.Tight;
                    if (tightSteep)
                    {
                        if (_tightAreaKind != tight.Kind)
                        {
                            _tightAreaKind = tight.Kind;
                            var invTight = CultureInfo.InvariantCulture;
                            NoteEvent("Tight area: " + tight.Kind + " (" +
                                      tight.Width.ToString("0.0", invTight) + " m wide, " +
                                      tight.CeilingHeight.ToString("0.0", invTight) + " m ceiling)");
                        }
                    }
                    else
                    {
                        _tightAreaKind = string.Empty;
                    }
                }

                if (wordQuery != null)
                {
                    wordQuery.TightSteep = tightSteep;
                }

                // 1.81.0: local placement only. The scan is capped at 15 m and its nearest
                // free surface in view wins; there is no far rescue fan.
                _scanner.Collect(cam, _taken, _lastPlacement, Rules(), activeLine, maxNew, now, _hits,
                    usable, Mathf.Max(0f, closing), _smoothedForward, _smoothedUp, null, null, wordQuery);
                scanRays = _scanner.LastRays;
                // 1.143.0: surface placement for far walls. When the near 15 m scan found no
                // usable word spot, the rescue fan looks further ahead to 300 m so the word
                // still lands on a visible wall or building instead of only in the HUD.
                if (!RooftopOnly && wordQuery != null && !AnyWordHit(_hits) && now >= _nextRescueAt)
                {
                    _nextRescueAt = now + 0.4;
                    _scanner.CollectRescue(cam, _taken, Rules(), activeLine, 1, now, _rescueHits,
                        usable, wordQuery);
                    scanRays += _scanner.LastRays;
                    for (var r = 0; r < _rescueHits.Count; r++)
                    {
                        if (_rescueHits[r].WordValid && _rescueHits[r].Clear > 0.01f)
                        {
                            _hits.Add(_rescueHits[r]);
                        }
                    }
                }

                _hitCache.Store(scanPos, scanForward, frontKey, now, _hits);
                _cacheHits.Clear();
                _cacheHits.AddRange(_hits);
                if (_hits.Count > 0)
                {
                    _cacheScene.Store(_sceneHandle);
                }
                else
                {
                    _cacheScene.Clear();
                }
            }
            else
            {
                // Same camera and same word: reuse the cached scored spots and cast no rays.
                _hits.Clear();
                _hits.AddRange(_cacheHits);
                for (var i = _hits.Count - 1; i >= 0; i--)
                {
                    if (!usable(_hits[i]))
                    {
                        _hits.RemoveAt(i);
                    }
                }
                if (_cacheHits.Count > 0 && _hits.Count == 0)
                {
                    // The cached spots no longer fit this view: ask for a fresh scan next time.
                    _schedule.Invalidate();
                }
            }

            // 1.144.0: floor spots use the real camera direction, not the smoothed scan gaze
            // or a cached hit, so a floor word never appears while looking level or up.
            var actualForward = ToCore(cam.transform.forward);
            var actualStyle = _settings != null ? _settings.SignStyleNow : SignStyle.Neon;
            for (var i = _hits.Count - 1; i >= 0; i--)
            {
                if (!SurfaceRules.HitAllowedForView(_hits[i].Kind, actualForward, actualStyle))
                {
                    _hits.RemoveAt(i);
                }
            }

            RankHitsForPrevious(cam);
            UpdateGrades(cam, queue, track, measure, now);

            // 1.143.1: Tricks mode places words in the air, so it does not lock a wall spot
            // or wait for an old wall line to fade.
            if (!TricksMode && !RooftopOnly && _lineFirstWordPending && !_lineSpotLocked &&
                !_lineSpotInvalid && followAnchor == null)
            {
                TryLockLineSpot(cam, track, activeLine, now, songTime);
            }

            if (_lineSpotWaitingForOld && !TricksMode && !RooftopOnly)
            {
                // 1.62.0: the old line is fading faster so the new line can take its place.
                // Keep the new line in the queue; it is never dropped and never shrinks.
                MeasurePressure(now);
                return;
            }

            var camPos = cam.transform.position;
            var painted = 0;
            var duplicates = 0;
            var chorusPlaced = false;
            if (queue.Cursor != _chorusCursor || activeLine != _chorusLine)
            {
                _chorusCursor = queue.Cursor;
                _chorusLine = activeLine;
                _chorusWords = ChorusPhrases.MatchAt(track, queue.Window, queue.Cursor);
            }

            if (!TricksMode && !RooftopOnly && _chorusWords >= ChorusPhrases.MinWords &&
                queue.Cursor >= 0 && queue.Cursor < queue.Window.Count)
            {
                var chorusTime = CueSheet.WordTime(queue.Window, queue.Cursor, track);
                if (chorusTime - songTime <= AheadSeconds)
                {
                    MakeRoom(songTime, activeLine, limit);
                    if (NonFadingCount < limit)
                    {
                        // 1.112.0: a chorus phrase advances the queue past the cached front
                        // page. Do not run normal placement with that stale page in this frame;
                        // it placed a second, overlapping copy of the same words. The next scan
                        // rebuilds the front page from the new cursor.
                        chorusPlaced = TryPlaceChorusPhrase(cam, queue, track, activeLine, now,
                            songTime, measure, ref painted);
                    }
                }
            }

            // 1.161.5: the once-a-second "Diag: painted=..." line built a long string and
            // wrote it to the log and event ring during play. Removed: it added timer garbage
            // and disk log work every second and no look or timing depended on it.

            if (!chorusPlaced && queue.Remaining > 0 && queue.Cursor >= 0 &&
                queue.Cursor < queue.Window.Count)
            {
                var token = queue.Window[queue.Cursor];
                var word = token.Text ?? string.Empty;
                if (word.Length == 0)
                {
                    queue.Advance(1);
                }
                else
                {
                    // One word only: the front word gets its own scored spot. The next word is
                    // scanned and fitted on its own turn, never placed from this spot.
                    var wordTime = CueSheet.WordTime(queue.Window, queue.Cursor, track);
                    if (wordTime - songTime <= AheadSeconds)
                    {
                        MakeRoom(songTime, activeLine, limit);
                        if (NonFadingCount < limit)
                        {
                            // 1.143.1: Tricks mode puts the words in the air first, farthest
                            // away, so the player can fly tricks around them. A wall spot is
                            // only a backup when no clear air spot exists.
                            if (painted == 0 && TricksMode && !RooftopOnly && queue.Remaining > 0 &&
                                queue.Cursor >= 0 && queue.Cursor < queue.Window.Count &&
                                _lodBudget.CanReserve(1))
                            {
                                var airWord = phraseText.Length > 0
                                    ? phraseText
                                    : (queue.Window[queue.Cursor].Text ?? string.Empty);
                                if (airWord.Length > 0 &&
                                    TryPlaceFallbackWord(cam, queue.Window[queue.Cursor], airWord,
                                        queue, track, now, songTime, measure, ref painted, phrasePage,
                                        true))
                                {
                                    NoteEvent("Tricks air word: " + (word ?? string.Empty).Length + " chars");
                                }
                            }

                            // 1.113.0: an old live word more than three words ago whose spot
                            // is a good placement for this next word may be replaced by it.
                            // 1.145.0: Tricks mode may replace an older air word too, so a
                            // full screen still shows the due word at an older clear spot.
                            if (painted == 0 && TryReplaceOldWord(cam, queue, track, now,
                                    songTime, phraseCount, phraseText, phrasePage, ref painted))
                            {
                                // The next phrase is up at that spot; no normal placement this frame.
                            }

                            // 1.161.7: when the remember-spots feature is on and this line has
                            // a recorded spot on this map, try it first. Any refusal falls
                            // through to prediction and the normal scan below. With the feature
                            // off Spots is inactive and this block does no work.
                            if (painted == 0 && !TricksMode && !RooftopOnly && Spots != null &&
                                Spots.HasSavedSpots && _lineFirstWordPending && !_lineSpotInvalid &&
                                !_lineSpotWaitingForOld && followAnchor == null && wordQuery != null &&
                                _lodBudget.CanReserve(1))
                            {
                                LineSpot savedSpot;
                                if (Spots.TryGetSavedSpot(_currentLine, _currentLineText, out savedSpot))
                                {
                                    string savedReason;
                                    SurfaceHit savedHit;
                                    if (EvaluateSaved(cam, savedSpot, wordQuery, out savedHit, out savedReason) &&
                                        TryPlaceWholeWord(cam, savedHit, token,
                                            phraseText.Length > 0 ? phraseText : word, queue, track, now,
                                            songTime, ref painted, false, phrasePage))
                                    {
                                        // Keep the line lock on the saved place so later words and
                                        // the fade check use the same spot as the recorded line.
                                        double lineWidth, lineHeight;
                                        var savedCore = SurfaceScanner.ToCoreHit(savedHit);
                                        if (!LineExtentFor(savedCore, track, _currentLine, out lineWidth,
                                                out lineHeight))
                                        {
                                            lineWidth = savedHit.Width;
                                            lineHeight = savedHit.Height;
                                        }

                                        _lineSpotLocked = true;
                                        _lineSpotInvalid = false;
                                        _lineSpotWaitingForOld = false;
                                        _lineSpotPicks++;
                                        _lineSpotTightSteep = savedHit.TightSteep;
                                        _lineSpotHit = savedHit;
                                        _lineSpotWidth = lineWidth;
                                        _lineSpotHeight = lineHeight;
                                        _lineSpotCentre = ToUnity(LineSpotRules.LineCentre(savedCore, lineWidth));
                                        _lineSpotRight = savedHit.Right;
                                        _lineSpotUp = savedHit.Up;
                                        _lineSpot = savedSpot.Clone();
                                        _nudgeSlide = 0.0;
                                        _nudgeTurn = 0.0;
                                        _nudgeUpright = _lineSpot.Up;
                                        NoteEvent("Saved spot used: line " + (_currentLine + 1) + ", " +
                                                  (savedSpot.SurfaceType == SurfaceType.Floor ? "floor" : "surface"));
                                    }
                                }
                            }

                            // Predictive placement: when the counter model is sure, the stored
                            // spot is validated with the same per-letter rules and tried first.
                            // Any refusal falls through to the normal scan and fallback below.
                            if (painted == 0 && !TricksMode && !RooftopOnly && _lineFirstWordPending &&
                                !_lineSpotLocked && followAnchor == null && Prediction != null &&
                                wordQuery != null && _lodBudget.CanReserve(1))
                            {
                                var decision = Prediction.Predict(_currentLineText);
                                if (decision.Enabled && decision.Confident && decision.HasSpot &&
                                    decision.Spot != null)
                                {
                                    string predictedReason;
                                    SurfaceHit predictedHit;
                                    if (EvaluatePredicted(cam, decision.Spot, wordQuery,
                                            out predictedHit, out predictedReason) &&
                                        TryPlaceWholeWord(cam, predictedHit, token,
                                            phraseText.Length > 0 ? phraseText : word, queue, track, now,
                                            songTime, ref painted, false, phrasePage))
                                    {
                                        Prediction.MarkOutcome(true, "predicted spot used");
                                        NoteEvent("Prediction used: " + decision.Cell.CellText() + " dir " +
                                                  decision.Direction + " confidence " +
                                                  (decision.Confidence * 100.0).ToString("0",
                                                      System.Globalization.CultureInfo.InvariantCulture) + "%");
                                    }
                                    else
                                    {
                                        Prediction.MarkOutcome(false, "predicted spot refused (" +
                                            (string.IsNullOrEmpty(predictedReason) ? "did not fit" : predictedReason) +
                                            "); normal placement used");
                                        NoteEvent("Prediction wrong: " + decision.Cell.CellText() + " dir " +
                                                  decision.Direction + "; normal placement used");
                                    }
                                }
                            }

                            var lockedFirst = _lineFirstWordPending && _lineSpotLocked &&
                                              followAnchor == null;
                            var candidateCount = lockedFirst ? _hits.Count + 1 : _hits.Count;
                            for (var i = 0; i < candidateCount && painted == 0 &&
                                _patches.Count < MaxSurfaces && _meshBudget.CanBuild;
                                i++)
                            {
                                var hit = lockedFirst && i == 0
                                    ? _lineSpotHit
                                    : _hits[lockedFirst ? i - 1 : i];
                                if (!hit.WordValid || hit.Clear <= 0.01f)
                                {
                                    continue;
                                }

                                var hitMeasure = MeasureFor(hit);
                                if (hitMeasure == null)
                                {
                                    continue;
                                }

                                if (Gates != null && Gates.Enabled && Gates.HasGateBetween(camPos, hit.Point))
                                {
                                    continue;
                                }

                                if (!_lodBudget.CanReserve(1))
                                {
                                    break;
                                }

                                if (RooftopOnly &&
                                    (hit.WordSplit || Occlusion.Blocked(hit.Clear)))
                                {
                                    // A Rooftop word is one board per word on one floor spot;
                                    // it never splits around a blocker or goes on a wall.
                                    continue;
                                }

                                if (!RooftopOnly && (hit.WordSplit ||
                                    (Occlusion.Blocked(hit.Clear) && Occlusion.CanSplit(queue.SplitDepth))))
                                {
                                    // A multi-word cue phrase never splits. The scan moves on
                                    // to the next valid spot that can hold the whole phrase.
                                    if (phraseCount > 1)
                                    {
                                        continue;
                                    }

                                    if (!_lodBudget.CanReserve(2))
                                    {
                                        break;
                                    }

                                    if (!TryPlaceSplitWord(cam, hit, token, word, queue, track, hitMeasure,
                                            now, songTime, ref painted, ref duplicates))
                                    {
                                        _wordStats.Refused++;
                                        NoteEvent("Word refused: had no clear split on this spot");
                                    }

                                    continue;
                                }

                                if (TryPlaceWholeWord(cam, hit, token,
                                        phraseText.Length > 0 ? phraseText : word, queue, track, now,
                                        songTime, ref painted, false, phrasePage))
                                {
                                    break;
                                }
                            }

                            // 1.161.1: a Rooftop sign may only stand on the floor. When no
                            // valid floor spot came back for this due cue, skip that cue
                            // with one plain log line instead of forcing a wall or air spot.
                            if (painted == 0 && RooftopOnly)
                            {
                                SkipRooftopCue(queue, phraseCount, word, now);
                            }

                            // No normal spot scored well enough, or the wall was out of
                            // reach. The due word still goes up at the guaranteed fallback
                            // near the player so the screen is never left with no line.
                            // 1.143.2: in Tricks mode this is also the last resort when the far
                            // air panel and every wall spot failed, so a due word is never stuck.
                            // 1.143.3: Tricks mode uses the far air list here too, so a last-resort
                            // word is never placed inside the near-hide zone.
                            if (painted == 0 && !RooftopOnly && queue.Remaining > 0 &&
                                queue.Cursor >= 0 && queue.Cursor < queue.Window.Count &&
                                _lodBudget.CanReserve(1))
                            {
                                var fallbackWord = phraseText.Length > 0
                                    ? phraseText
                                    : (queue.Window[queue.Cursor].Text ?? string.Empty);
                                if (fallbackWord.Length > 0 &&
                                    TryPlaceFallbackWord(cam, queue.Window[queue.Cursor], fallbackWord,
                                        queue, track, now, songTime, measure, ref painted, phrasePage,
                                        TricksMode))
                                {
                                    NoteEvent((TricksMode ? "Tricks air word fallback: " :
                                              "Fallback near player: ") + (word ?? string.Empty).Length +
                                              " chars (no normal spot scored well enough)");
                                }
                            }
                        }
                    }
                }
            }

            // 1.62.0: a long line's wrap part is placed in the same frame as its first part,
            // so both parts share one smooth fade-in and the second never pops in later.
            if (!RooftopOnly && _wrapSpotLocked && !_longLineSecondPlaced && _longLineBreakAt > 0)
            {
                TryPlaceLongLineSecondPart(cam, track, activeLine, now, songTime);
            }

            // Record the key after painting: the words just placed are no longer new, and a
            // still-ready next cue is the only reason to ask for another fresh scan at once.
            var pendingAfter = NextPieceReady(queue, track, songTime);
            if (needScan)
            {
                _schedule.Record(scanPos, scanForward, now, activeLine, queue.Cursor, scanRays, pendingAfter);
            }
            else
            {
                _schedule.RememberKey(activeLine, queue.Cursor, pendingAfter);
            }

            // 1.83.0: after any placement, scan fresh for the next phrase. This keeps old
            // spots from a cached scan out of play and lets a freed spot be reused at once.
            if (painted > 0)
            {
                _schedule.Invalidate();
            }

            // Prefetch works only in a frame that did not build a word, and at most one
            // queued sign is built through the same one-build-per-frame budget.
            if (_workshop != null && painted == 0)
            {
                _workshop.TickPrefetch(now, _meshBudget);
            }

            if (painted > 0)
            {
                _lastPaintAt = now;
            }
            else if (_pageSurface != 0 && now - _lastPaintAt > 1.0)
            {
                // The page wall has no room left: the next page may go on another wall.
                _pageSurface = 0;
            }

            // One line, the first time the words land on a new surface: what it was, how far,
            // and what the scan spent to find it.
            if (painted > 0 && LogAccept != null && _scanner.Accepted &&
                !string.Equals(_scanner.AcceptedName, _loggedSurface, System.StringComparison.Ordinal))
            {
                _loggedSurface = _scanner.AcceptedName;
                LogAccept("Placement: the words are on '" + _scanner.AcceptedName + "' (" +
                          _scanner.AcceptedKind + ") at " +
                          _scanner.AcceptedDistance.ToString("0.0") + " m, facing " +
                          _scanner.AcceptedFacing.ToString("0.00") + " (" + _scanner.CountLine + ").");
            }

            // Nothing was painted: the line waits in the queue for a surface he can read.
            if (painted == 0 && duplicates > 0 && now >= _nextHoldLog)
            {
                _nextHoldLog = now + 2.0;
                if (LogHold != null)
                {
                    LogHold("the words are already up (" + duplicates + " cue(s) held)");
                }
            }
            else if (!RooftopOnly && painted == 0 && _hits.Count == 0 && now >= _nextHoldLog)
            {
                _nextHoldLog = now + 2.0;
                if (LogHold != null)
                {
                    LogHold(_scanner.LastReason);
                }
            }
        }

        /// <summary>
        /// 1.161.1: skip one due Rooftop cue when no valid floor spot exists near the player.
        /// The cue moves on so it is not retried every frame, and one plain log line says so.
        /// No wall or air spot is forced in its place.
        /// </summary>
        private void SkipRooftopCue(WordQueue queue, int phraseCount, string word, double now)
        {
            if (queue == null || queue.Remaining <= 0)
            {
                return;
            }

            var count = Mathf.Clamp(phraseCount, 1, queue.Remaining);
            queue.Advance(count);
            _schedule.Invalidate();
            _nextHoldLog = now + 2.0;
            _wordStats.Refused++;
            NoteEvent(RooftopPlacement.NoFloorLogLine);
        }

        /// <summary>True when the queue's front word is within the ahead window and can be placed now.</summary>
        private static bool NextPieceReady(WordQueue queue, LyricTrack track, double songTime)
        {
            if (queue == null || queue.Remaining <= 0)
            {
                return false;
            }

            if (track == null || queue.Cursor < 0 || queue.Cursor >= queue.Window.Count)
            {
                return true;
            }

            return CueSheet.WordTime(queue.Window, queue.Cursor, track) - songTime <= AheadSeconds;
        }

        /// <summary>Arrival rate and dwell for right now. The dwell shortens under pressure.</summary>
        private void MeasurePressure(double now)
        {
            ArrivalsPerSecond = _arrivals.Rate(now);
            // This is the early-removal window (1.2 to 4 s), not the nominal lifetime.
            DwellSeconds = Dwell.EarlySeconds(ArrivalsPerSecond, MaxSurfaces - _patches.Count, MaxSurfaces,
                DwellRules);
        }

        private static float MarginFor(float capHeight)
        {
            return Mathf.Max((float)SurfaceGuard.AroundWordGapMetres, capHeight * 0.1f);
        }

        private void StartPen(SurfaceHit hit, double usableWidth)
        {
            _penSurface = hit.ColliderId;
            _penOrigin = hit.Point - hit.Right * (float)(hit.Width * 0.5);
            _penRight = hit.Right;
            _penUp = hit.Up;
            _penWidth = (float)System.Math.Max(0.05, usableWidth);
            _penCap = Mathf.Max(0.02f, hit.CapHeight);
            _penRowHeight = Mathf.Max(0.01f, hit.RowHeight);
            _penRows = Mathf.Max(1, hit.Rows);
            _penRow = 0;
            _penX = MarginFor(hit.CapHeight);
        }

        private Vector3 PenPoint(float x, int row)
        {
            return _penOrigin + _penRight * x - _penUp * (row * _penRowHeight);
        }

        /// <summary>The raw wall point under a pen point, before the wall standoff.</summary>
        private static Vector3 SurfacePointAt(SurfaceHit hit, Vector3 penPoint)
        {
            return hit.SurfacePoint + (penPoint - hit.Point);
        }

        /// <summary>
        /// True when every letter of the row is clear: inside the wall width, not on an old
        /// letter, and not hidden behind something in front of the wall.
        /// </summary>
        private bool LetterViable(Camera cam, List<LetterSlot> layout, int row, float capHeight)
        {
            var camPos = cam.transform.position;
            var mask = ~0;
            var ui = LayerMask.NameToLayer("UI");
            if (ui >= 0)
            {
                mask &= ~(1 << ui);
            }

            // 1.143.0: Tricks collision boxes sit on layer 2; rays must not see the text itself.
            mask &= ~(1 << TextModes.CollisionLayer);

            var gap = capHeight * (float)LetterRow.ClearGapShare;
            for (var i = 0; i < layout.Count; i++)
            {
                var slot = layout[i];
                if (slot.Left < -0.001 || slot.Right > _penWidth + 0.001)
                {
                    return false;
                }

                var point = PenPoint((float)slot.CentreX, row);
                var half = (float)slot.HalfWidth;
                var halfH = capHeight * 0.5f;
                for (var l = 0; l < _letters.Count; l++)
                {
                    var cell = _letters[l];
                    var d = point - cell.Point;
                    var dx = Mathf.Abs(Vector3.Dot(d, _penRight));
                    var dy = Mathf.Abs(Vector3.Dot(d, _penUp));
                    if (dx < half + cell.HalfWidth + gap && dy < halfH + cell.HalfHeight + gap)
                    {
                        return false;
                    }
                }

                var to = point - camPos;
                var dist = to.magnitude;
                if (dist > 0.5f)
                {
                    RaycastHit blocker;
                    if (Physics.Raycast(camPos, to / dist, out blocker, dist - 0.25f, mask,
                            QueryTriggerInteraction.Ignore))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void RegisterLetters(PaintPatch owner, List<LetterSlot> layout, int row, float capHeight)
        {
            for (var i = 0; i < layout.Count; i++)
            {
                var slot = layout[i];
                _letters.Add(new LetterCell
                {
                    Point = PenPoint((float)slot.CentreX, row),
                    HalfWidth = (float)slot.HalfWidth,
                    HalfHeight = capHeight * 0.5f,
                    Owner = owner
                });
            }
        }

        private static TextPage SingleWordPage(int firstWord, string word, float width, int line)
        {
            var page = new TextPage
            {
                FirstWord = firstWord,
                WordCount = 1,
                FirstLine = line,
                LastLine = line
            };
            page.Rows.Add(word);
            page.RowWords.Add(1);
            page.RowWidths.Add(width);
            return page;
        }

        /// <summary>
        /// 1.113.0: try the word replacement rule for the next phrase. An old live phrase
        /// more than three words ago (from this line or an earlier line) is taken only when
        /// its own box is a good placement for the next phrase, it fits at the same size and
        /// facing, is clear of other live words, and beats the best free spot. Docked/HUD
        /// words, fading words and the word being sung are never taken.
        /// </summary>
        private bool TryReplaceOldWord(Camera cam, WordQueue queue, LyricTrack track, double now,
            double songTime, int phraseCount, string phraseText, TextPage phrasePage, ref int painted)
        {
            if (RooftopOnly)
            {
                // Rooftop never replaces an older word; a cue with no floor spot is skipped.
                return false;
            }

            if (cam == null || queue == null || track == null || phraseCount <= 0 ||
                string.IsNullOrEmpty(phraseText) || phrasePage == null || phrasePage.IsEmpty ||
                queue.Cursor < 0 || queue.Cursor >= queue.Window.Count)
            {
                return false;
            }

            if (!_meshBudget.CanBuild || !_lodBudget.CanReserve(1) || _patches.Count >= MaxSurfaces)
            {
                return false;
            }

            var hasNewSpot = false;
            var bestNewScore = double.NegativeInfinity;
            for (var i = 0; i < _hits.Count; i++)
            {
                var hit = _hits[i];
                if (!hit.WordValid || hit.Clear <= 0.01f)
                {
                    continue;
                }

                hasNewSpot = true;
                if (hit.WordScore > bestNewScore)
                {
                    bestNewScore = hit.WordScore;
                }
            }

            CollectBoxes(cam);
            PaintPatch best = null;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                var currentToken = queue.Window[queue.Cursor];
                var oldLineWords = patch.LineIndex >= 0 && patch.LineIndex < track.Count
                    ? track.Lines[patch.LineIndex].Words.Length
                    : 0;
                // 1.145.0: Tricks words live for 10 s and can be several lines old, so count
                // words through the whole track there. Normal mode keeps its cross-line rule.
                var oldEnough = TricksMode
                    ? WordReplacementRules.IsOldEnoughInTrack(track, currentToken.Line,
                        currentToken.WordInLine, patch.LineIndex, patch.LineWordStart, patch.WordsHeld)
                    : WordReplacementRules.IsOldEnoughAcrossLines(currentToken.Line, currentToken.WordInLine,
                        patch.LineIndex, patch.LineWordStart, patch.WordsHeld, oldLineWords);
                if (!patch.Active || patch.Phrase == null || patch.Fading || patch.FadingGhost ||
                    patch.Docked || patch.HudPlaced || patch.Hud.Docked || !oldEnough)
                {
                    continue;
                }

                // 1.156.6: a split word is two halves of one word. Never replace just one
                // half and leave the other half of the old word on screen.
                if (patch.SplitCount != 0)
                {
                    continue;
                }

                if (!WordReplacementRules.SameLineReplaceAllowed(track, TricksMode,
                        currentToken.Line, patch.LineIndex))
                {
                    continue;
                }

                if (patch.ColliderId <= -1000)
                {
                    continue;
                }

                if (patch.Curve != null && patch.Curve.HasCurve)
                {
                    continue;
                }

                var holdsSungWord = false;
                var phraseTimes = patch.Phrase.WordTimes ?? new double[0];
                for (var k = 0; k < patch.WordsHeld; k++)
                {
                    if (k >= phraseTimes.Length)
                    {
                        holdsSungWord = true;
                        break;
                    }

                    // 1.125.0: use this patch's own word times, not the current line window.
                    var cue = phraseTimes[k];
                    double nextCue;
                    if (k + 1 < phraseTimes.Length)
                    {
                        nextCue = phraseTimes[k + 1];
                    }
                    else
                    {
                        var nextInLine = patch.LineWordStart + k + 1;
                        if (patch.LineIndex >= 0 && patch.LineIndex < track.Count &&
                            nextInLine < track.Lines[patch.LineIndex].Words.Length)
                        {
                            nextCue = CueTiming.WordTime(track.Lines[patch.LineIndex], nextInLine);
                        }
                        else if (patch.LineIndex >= 0 && patch.LineIndex < track.Count)
                        {
                            var oldLine = track.Lines[patch.LineIndex];
                            nextCue = WordReplacementRules.LineEndForLastWord(oldLine, cue);
                            if (currentToken.Line > patch.LineIndex && oldLine.End > oldLine.Start &&
                                oldLine.End < nextCue)
                            {
                                nextCue = oldLine.End;
                            }
                        }
                        else
                        {
                            nextCue = cue + 0.3;
                        }
                    }

                    if (WordReplacementRules.HoldsSungWord(songTime, cue, nextCue))
                    {
                        holdsSungWord = true;
                        break;
                    }
                }

                var protectedWord = WordReplacementRules.IsProtected(patch.Active, patch.IsShowing,
                    patch.Docked, patch.Hud.Docked, patch.HudPlaced, patch.Fading, patch.FadeOutByGame,
                    patch.FadingGhost, holdsSungWord);
                if (protectedWord)
                {
                    continue;
                }

                var hitMeasure = MeasureFor(patch.CapHeight);
                if (hitMeasure == null)
                {
                    continue;
                }

                double endX;
                if (!LetterRow.Place(phraseText, 0.0, patch.PlacementBoxWidth, hitMeasure,
                        patch.CapHeight, _layout, out endX) ||
                    endX > patch.PlacementBoxWidth + 0.001)
                {
                    continue;
                }

                var newHeight = Mathf.Max(patch.RowHeight, patch.CapHeight * 1.25f);
                var oldHeight = Mathf.Max(patch.PlacementBoxHeight, patch.RowHeight);
                if (!WordReplacementRules.SpotFits(patch.PlacementBoxWidth, oldHeight, endX, newHeight))
                {
                    continue;
                }

                var newRows = Mathf.Max(1, phrasePage.Rows.Count);
                var scale = Mathf.Max(0.0001f, patch.RootScale);
                var newBox = BoxFor(cam, patch.Position, patch.Rotation,
                    Mathf.Max(0.05f, (float)endX) * 0.5f * scale,
                    Mathf.Max(0.05f, patch.RowHeight) * newRows * 0.5f * scale);
                // 1.145.0: an off-screen or behind old spot is not a good placement; skip it
                // so another on-screen old word can still take the due word.
                if (newBox.IsEmpty || !ScreenBox.Fits(newBox, 0.02))
                {
                    continue;
                }

                var conflicts = false;
                for (var b = 0; b < _boxes.Count && b < _patches.Count; b++)
                {
                    if (ReferenceEquals(_patches[b], patch))
                    {
                        continue;
                    }

                    if (ScreenBox.Overlaps(newBox, _boxes[b], 0.02))
                    {
                        conflicts = true;
                        break;
                    }
                }

                if (!conflicts && _hasGhost && ScreenBox.Overlaps(newBox, _ghostBox, 0.02))
                {
                    conflicts = true;
                }

                if (!WordReplacementRules.IsGoodSpot(true, conflicts, hasNewSpot, patch.WordScore,
                        bestNewScore))
                {
                    continue;
                }

                if (best == null || patch.WordScore > best.WordScore)
                {
                    best = patch;
                }
            }

            if (best == null)
            {
                return false;
            }

            var replacementHit = new SurfaceHit
            {
                Name = "replacement spot",
                Kind = best.SurfaceType,
                Facing = 1f,
                Point = best.Position,
                SurfacePoint = best.PlacementSurfacePoint,
                Normal = -(best.Rotation * Vector3.forward),
                Right = best.Rotation * Vector3.right,
                Up = best.Rotation * Vector3.up,
                Rotation = best.Rotation,
                ColliderId = best.ColliderId,
                Distance = Vector3.Distance(cam.transform.position, best.Position),
                Width = best.PlacementBoxWidth,
                Height = best.PlacementBoxHeight,
                FreeWidth = best.PlacementBoxWidth,
                FreeHeight = best.PlacementBoxHeight,
                Rows = Mathf.Max(1, best.PlacementBoxRows),
                CapHeight = best.CapHeight,
                RowHeight = best.RowHeight,
                Score = 1f,
                Clear = 1f,
                ViewX = 0.5f,
                ViewY = 0.5f,
                WordValid = true,
                WordScore = best.WordScore,
                WordClear = best.WordClear,
                WordSquareness = 1f,
                WordEyeLevel = 1f,
                WordOverlap = 0f,
                PickReason = "replacement of an older word"
            };

            var beforeCount = _patches.Count;
            var oldAnchor = _pageAnchor;
            var oldAnchorPatch = _pageAnchorPatch;
            var oldLast = _lastPlacedPatch;
            _replacementSource = best;
            CollectBoxes(cam, best);
            bool placed;
            try
            {
                placed = TryPlaceWholeWord(cam, replacementHit, queue.Window[queue.Cursor], phraseText,
                    queue, track, now, songTime, ref painted, true, phrasePage);
            }
            finally
            {
                _replacementSource = null;
            }

            if (!placed)
            {
                _pageAnchor = oldAnchor;
                _pageAnchorPatch = oldAnchorPatch;
                _lastPlacedPatch = oldLast;
                CollectBoxes(cam);
                return false;
            }

            var newPatch = _patches.Count > beforeCount ? _patches[_patches.Count - 1] : null;
            if (newPatch == null)
            {
                CollectBoxes(cam);
                return false;
            }

            if (TricksMode)
            {
                // 1.151.0: a Tricks word stays drawn while it fades, so the old word must
                // retire in the same frame as the replacement lands instead of sharing its
                // old rectangle with the new word during a cross-fade.
                var oldIndex = _patches.IndexOf(best);
                if (oldIndex >= 0)
                {
                    Retire(oldIndex);
                }

                if (ReferenceEquals(oldAnchorPatch, best))
                {
                    oldAnchor = new PhrasePageAnchor();
                    oldAnchorPatch = null;
                }
            }
            else
            {
                best.Fading = true;
                best.FadeOutByGame = false;
                var fadeSeconds = _settings != null
                    ? (double)_settings.FadeInSeconds.Value
                    : SmoothArrivalRules.WordFadeInSeconds;
                best.Timing = WordReplacementRules.FadeTiming(songTime, newPatch.SongShowAt,
                    fadeSeconds);
                best.Hud.Fading = true;
            }

            _pageAnchor = oldAnchor;
            _pageAnchorPatch = oldAnchorPatch;
            NoteEvent("Word replaced: new cue replaced old word");
            return true;
        }

        /// <summary>
        /// Place one whole word (or a group of up to the configured Words per cue) on its own scored spot. The
        /// spot was fitted, checked for clear letters and checked for overlap by the shared
        /// per-word planner before it got here. The piece keeps its place and size after this call.
        /// </summary>
        private bool TryPlaceWholeWord(Camera cam, SurfaceHit hit, WordToken token, string word,
            WordQueue queue, LyricTrack track, double now, double songTime, ref int painted,
            bool force = false, TextPage predefinedPage = null, bool heightAlreadyScaled = false)
        {
            var surfaceTemplate = SurfaceScanner.ToCoreHit(hit);
            var eye = ToCore(cam.transform.position);
            var rooftopOnly = RooftopOnly;
            if (rooftopOnly && !RooftopPlacement.IsValidMount(surfaceTemplate))
            {
                // A Rooftop sign never goes on a wall, ceiling or in the air. The cue-level
                // skip below logs one plain line; a bad candidate is just refused here.
                _wordStats.Refused++;
                return false;
            }

            if (!SurfaceRules.HitAllowedForView(hit.Kind, ToCore(cam.transform.forward), _settings.SignStyleNow))
            {
                _wordStats.Refused++;
                NoteEvent("Word refused: floor needs look down");
                return false;
            }
            var maxDistance = hit.Rescue
                ? System.Math.Max(_settings.MaxDistance.Value, SurfaceSearch.RescueReachMetres)
                : LocalPlacement.Reach(_settings.MaxDistance.Value);
            if (!force && !CalmPlacement.DistanceInRange(eye, ToCore(hit.SurfacePoint),
                    _settings.MinDistance.Value, maxDistance))
            {
                _wordStats.Refused++;
                NoteEvent("Word refused: is outside the allowed distance");
                return false;
            }

            if (!force && SurfaceGuard.InFace(eye, ToCore(cam.transform.forward), ToCore(hit.SurfacePoint)))
            {
                _wordStats.Refused++;
                NoteEvent("Word refused: is in face");
                return false;
            }

            if (!force && !rooftopOnly && _currentLine == token.Line && _hasLineOrigin &&
                !CalmPlacement.WithinLineArea(ToCore(_lineOrigin), ToCore(hit.SurfacePoint),
                    LineRadiusFor(hit.CapHeight)))
            {
                _wordStats.Refused++;
                NoteEvent("Word refused: is outside the line area");
                return false;
            }

            // The spot to the right of the previous piece gets a scoring bonus during the
            // scan, but a word does not have to go there: when the right side is full or
            // hidden it may take another valid spot instead of being refused as
            // "would break the line order".
            var width = (float)System.Math.Max(0.02, hit.Width);
            var height = (float)System.Math.Max(0.02, hit.Height);
            var cap = Mathf.Max(0.02f, hit.CapHeight);
            var row = Mathf.Max(0.01f, hit.RowHeight);
            // Strong letters are taller. The choice happens here, before the fit box and the
            // letter layout are fixed, so a placed letter never has to move later.
            var emphasis = EmphasisFor(track, token);
            var heightScale = (float)emphasis.HeightScale;
            if (!heightAlreadyScaled && heightScale > 1.0001f)
            {
                cap *= heightScale;
                row *= heightScale;
                height = Mathf.Max(height * heightScale, Mathf.Max(row, cap * 1.25f));
                width = Mathf.Max(width, width * heightScale);
            }

            var hitMeasure = MeasureFor(cap);
            if (hitMeasure == null)
            {
                return false;
            }
            if (hit.ColliderId > 0 && !hit.Fallback &&
                !SurfaceGuard.SurfaceOffsetClear(ToCore(hit.Point), ToCore(hit.SurfacePoint),
                    ToCore(hit.Normal), _style, cap))
            {
                _wordStats.Refused++;
                NoteEvent("Word refused: is not off its surface");
                return false;
            }
            // 1.82.0: a cue phrase, a single word and a chorus phrase all arrive as one
            // prebuilt page. The whole row is laid out here on one surface and one baseline.
            var page = predefinedPage ?? SingleWordPage(queue.Cursor, word, width, token.Line);
            var layoutText = page.Rows.Count > 0 ? page.Rows[0] : word;
            if (string.IsNullOrEmpty(layoutText))
            {
                layoutText = word;
            }

            double endX;
            if (!LetterRow.Place(layoutText, 0.0, width, hitMeasure, cap, _layout, out endX) ||
                endX > width + 0.001)
            {
                _wordStats.Refused++;
                NoteEvent("Word refused: did not fit its spot");
                return false;
            }

            if (page.Rows.Count == 1)
            {
                page.RowWidths.Clear();
                page.RowWidths.Add(endX);
            }

            var laidOutWidth = (float)System.Math.Max(0.02, endX);
            if (!force && !WordLettersClear(cam, _layout, hit.SurfacePoint, hit, laidOutWidth, cap))
            {
                _wordStats.Refused++;
                NoteEvent("Word refused: had a hidden letter");
                return false;
            }

            float pageWidth = laidOutWidth;
            float pageHeight = height;

            for (var attempt = 0; attempt < 2; attempt++)
            {
                pageWidth = laidOutWidth;
                for (var r = 0; r < page.RowWidths.Count; r++)
                {
                    pageWidth = Mathf.Max(pageWidth, (float)page.RowWidths[r]);
                }

                pageHeight = Mathf.Max(height, Mathf.Max(1, page.Rows.Count) * row);
                var box = BoxFor(cam, hit.Point, hit.Rotation, Mathf.Max(0.02f, pageWidth * 0.5f),
                    Mathf.Max(0.02f, pageHeight * 0.5f));
                var candidateShape = new PlacedWordShape
                {
                    ColliderId = hit.ColliderId, Centre = ToCore(hit.Point), Right = ToCore(hit.Right),
                    Up = ToCore(hit.Up), Normal = ToCore(hit.Normal), Width = pageWidth, Height = pageHeight
                };
                var view = ScanView.Make(eye, ToCore(cam.transform.forward),
                    ToCore(cam.transform.up), cam.fieldOfView, cam.aspect);
                // 1.156.15: every placed word, in every mode, keeps its whole rectangle at
                // least the near comfort distance from both eyes and past the near plane.
                // Normal fallback slots down to 0.8 m no longer skip this guard.
                var clearanceClear = string.IsNullOrEmpty(SurfaceGuard.PlayerClearanceError(eye,
                    view.Forward, view.Right, cam.nearClipPlane, ToCore(hit.Point),
                    ToCore(hit.Normal), ToCore(hit.Right), ToCore(hit.Up),
                    pageWidth, pageHeight));
                var cameraClear = clearanceClear;
                if (TricksMode)
                {
                    // 1.151.0: close backups keep their in-face exception, but every Tricks
                    // piece, including a replacement or fallback, must be in front, clear of
                    // the near plane and far enough from both eyes.
                    var allowInFace = hit.Fallback ||
                                      string.Equals(hit.Kind, "fallback", StringComparison.Ordinal);
                    cameraClear = clearanceClear && string.IsNullOrEmpty(LineSpotRules.CheckCamera(view,
                        ToCore(hit.Point), ToCore(hit.Right), ToCore(hit.Up),
                        pageWidth, pageHeight, allowInFace));
                }

                var fits = cameraClear && !box.IsEmpty && ScreenBox.Fits(box, 0.02) && !Conflicts(box) &&
                           SurfaceGuard.ClearOfWords(candidateShape, _wordShapes) &&
                           (force || hit.Rescue || !_hasGhost ||
                            (!ScreenBox.Overlaps(box, _ghostBox, 0.02) &&
                             SurfaceGuard.WordsClear(candidateShape, GhostShape())));
                if (fits)
                {
                    break;
                }

                if (page.WordCount <= 1 || predefinedPage != null)
                {
                    return false;
                }

                page = SingleWordPage(queue.Cursor, word, width, token.Line);
            }

            // 1.112.0: the ledger keys always name the words the page really holds.
            // A stale predefined page must not reserve the new cursor's words instead.
            var keys = PlacedCues.Keys(queue.Window, page.FirstWord, page.WordCount);
            if (KeysLive(keys) || !_placed.TryPlace(keys))
            {
                return false;
            }

            var phrase = PhrasePlan.Build(queue.Window, page, track, ActiveCues);
            if (phrase.IsEmpty)
            {
                _placed.Forget(keys);
                return false;
            }

            if (!_meshBudget.CanBuild || !_lodBudget.CanReserve(1))
            {
                _placed.Forget(keys);
                return false;
            }

            _meshBudget.TryBeginBuild();
            _lodBudget.TryReserve(1);

            var wordHit = hit;
            wordHit.CapHeight = cap;
            wordHit.RowHeight = row;
            wordHit.Width = pageWidth;
            wordHit.Height = pageHeight;
            wordHit.Rows = Mathf.Max(1, page.Rows.Count);
            wordHit.Clear = 1f;
            var patch = AddPatch(wordHit, page, phrase, track, now, songTime);
            if (patch == null)
            {
                _placed.Forget(keys);
                return false;
            }
            if (predefinedPage == null && _currentLine == token.Line && !_longLineSplitComputed)
            {
                PrepareLongLineSplit(track, token.Line, patch.CapHeight, patch.RowHeight,
                    Vector3.Distance(cam.transform.position, patch.Position));
            }
            patch.SplitCount = 0;
            patch.WordKeys = keys;
            StorePick(patch, hit);
            var nextWord = _wordSerial + 1;
            patch.WordKey = keys[0];
            if (!_window.Add(nextWord, patch.WordKey, songTime, patch))
            {
                _placed.Forget(keys);
                Retire(_patches.Count - 1);
                return false;
            }

            // Advance only once the piece is really up, so a refused word is retried and
            // the current cue is always placed before the next one.
            queue.Advance(page.WordCount);
            _wordSerial = nextWord;
            patch.InWindow = true;
            _lastPlacedPatch = patch;
            // 1.84.0: start the next phrase from this phrase's left edge, cap size and
            // row pitch on the same wall. The anchor is used only while this patch is in view.
            if (predefinedPage != null)
            {
                if (!force && !hit.Fallback && !hit.Rescue && hit.ColliderId > 0 &&
                    page.Rows.Count == 1)
                {
                    surfaceTemplate.CapHeight = cap;
                    surfaceTemplate.RowHeight = row;
                    _pageAnchor = PhrasePagePlacement.AnchorFor(surfaceTemplate, pageWidth);
                    _pageAnchorPatch = patch;
                }
                else
                {
                    _pageAnchor = new PhrasePageAnchor();
                    _pageAnchorPatch = patch;
                }
            }

            _wordStats.Placed += Mathf.Max(1, page.WordCount);
            if (_currentLine == token.Line)
            {
                _lineFirstWordPending = false;
                _lineSpot = SpotCache.ToLineSpot(_currentLineText, SurfaceScanner.ToCoreHit(hit));
                _nudgeSlide = 0.0;
                _nudgeTurn = 0.0;
                _nudgeUpright = _lineSpot.Up;
                if (LinePlaced != null && _recordedLine != token.Line)
                {
                    _recordedLine = token.Line;
                    try
                    {
                        LinePlaced(token.Line, _currentLineText, hit);
                    }
                    catch (Exception)
                    {
                        // Recording a line spot must never stop a placement.
                    }
                }
            }

            if (predefinedPage == null)
            {
                _pageSurface = hit.ColliderId;
                _penSurface = 0;
                UpdateLineAnchor(hit, pageWidth);
            }

            // The first placed piece of a line fixes the line origin for every cue kind,
            // including phrase pages. A force or rescue placement later in the same line
            // never moves that origin, so the line stays in one 4 m area.
            if (_currentLine == token.Line && !_hasLineOrigin)
            {
                _lineOrigin = hit.SurfacePoint;
                _hasLineOrigin = true;
            }
            RegisterWordLetters(patch, _layout, hit.SurfacePoint, hit, width, cap);
            _taken.Add(patch.Position);
            painted++;
            if (LogWord != null)
            {
                var spot = patch.Position;
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                LogWord((hit.Fallback ? "Fallback word: " : "Placed word: ") +
                        (word ?? string.Empty).Length + " chars at " +
                        spot.x.ToString("0.00", inv) + ", " +
                        spot.y.ToString("0.00", inv) + ", " +
                        spot.z.ToString("0.00", inv) + " on " + hit.Kind + " score " +
                        hit.WordScore.ToString("0.000", inv) + " clear " +
                        hit.WordClear.ToString("0.000", inv) + "; " + hit.PickReason);
            }

            return true;
        }

        /// <summary>
        /// True when every letter of one word is inside the fitted box, clear of old letters
        /// and seen by the camera. Each letter is checked at its centre and four corners.
        /// </summary>
        private bool WordLettersClear(Camera cam, List<LetterSlot> layout, Vector3 surfaceCentre,
            SurfaceHit hit, double width, float capHeight)
        {
            var camPos = cam.transform.position;
            var mask = ~0;
            var ui = LayerMask.NameToLayer("UI");
            if (ui >= 0)
            {
                mask &= ~(1 << ui);
            }

            // 1.143.0: Tricks collision boxes sit on layer 2; rays must not see the text itself.
            mask &= ~(1 << TextModes.CollisionLayer);

            var gap = capHeight * (float)LetterRow.ClearGapShare;
            var origin = surfaceCentre + hit.Normal * (float)PiecePlacement.LiftMetres;
            var halfW = Mathf.Max(0.02f, (float)width * 0.5f);
            var halfH = Mathf.Max(0.01f, capHeight * 0.5f);
            for (var i = 0; i < layout.Count; i++)
            {
                var slot = layout[i];
                if (slot.Left < -0.001 || slot.Right > width + 0.001)
                {
                    return false;
                }

                var point = origin + hit.Right * (float)(slot.CentreX - width * 0.5);
                var half = (float)slot.HalfWidth;
                for (var l = 0; l < _letters.Count; l++)
                {
                    var cell = _letters[l];
                    if (ReferenceEquals(cell.Owner, _replacementSource))
                    {
                        continue;
                    }

                    var d = point - cell.Point;
                    var dx = Mathf.Abs(Vector3.Dot(d, hit.Right));
                    var dy = Mathf.Abs(Vector3.Dot(d, hit.Up));
                    if (dx < half + cell.HalfWidth + gap && dy < halfH + cell.HalfHeight + gap)
                    {
                        return false;
                    }
                }

                for (var p = 0; p < 5; p++)
                {
                    var dx = p == 0 ? 0f : (p == 1 || p == 4 ? -1f : 1f);
                    var dy = p == 0 ? 0f : (p <= 2 ? -1f : 1f);
                    var probe = point + hit.Right * (dx * half * 0.95f) + hit.Up * (dy * halfH * 0.90f);
                    var to = probe - camPos;
                    var dist = to.magnitude;
                    if (dist <= 0.5f)
                    {
                        continue;
                    }

                    RaycastHit blocker;
                    if (Physics.Raycast(camPos, to / dist, out blocker, dist - 0.25f, mask,
                            QueryTriggerInteraction.Ignore))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void RegisterWordLetters(PaintPatch owner, List<LetterSlot> layout, Vector3 surfaceCentre,
            SurfaceHit hit, double width, float capHeight)
        {
            var origin = surfaceCentre + hit.Normal * (float)PiecePlacement.LiftMetres;
            for (var i = 0; i < layout.Count; i++)
            {
                var slot = layout[i];
                _letters.Add(new LetterCell
                {
                    Point = origin + hit.Right * (float)(slot.CentreX - width * 0.5),
                    HalfWidth = (float)slot.HalfWidth,
                    HalfHeight = capHeight * 0.5f,
                    Owner = owner
                });
            }
        }

        /// <summary>
        /// Place one word as two fixed pieces on the same surface plane and height, with the
        /// blocker's own shadow left empty between them. Both pieces keep the original letter
        /// size and letter order. After placement neither piece is moved or scaled.
        /// </summary>
        private bool TryPlaceSplitWord(Camera cam, SurfaceHit hit, WordToken token, string word,
            WordQueue queue, LyricTrack track, IWordMeasure measure, double now, double songTime,
            ref int painted, ref int duplicates)
        {
            // A Strong word keeps its taller letters in one piece: never split it across two
            // fit boxes.
            if (EmphasisFor(track, token).IsStrong)
            {
                return false;
            }

            var eye = ToCore(cam.transform.position);
            if (!SurfaceRules.HitAllowedForView(hit.Kind, ToCore(cam.transform.forward)))
            {
                _wordStats.Refused++;
                NoteEvent("Word refused: floor needs look down");
                return false;
            }
            var maxDistance = hit.Rescue
                ? System.Math.Max(_settings.MaxDistance.Value, SurfaceSearch.RescueReachMetres)
                : LocalPlacement.Reach(_settings.MaxDistance.Value);
            if (!CalmPlacement.DistanceInRange(eye, ToCore(hit.SurfacePoint),
                    _settings.MinDistance.Value, maxDistance) ||
                SurfaceGuard.InFace(eye, ToCore(cam.transform.forward), ToCore(hit.SurfacePoint)) ||
                (_currentLine == token.Line && _hasLineOrigin &&
                 !CalmPlacement.WithinLineArea(ToCore(_lineOrigin), ToCore(hit.SurfacePoint),
                     LineRadiusFor(hit.CapHeight))) ||
                (_currentLine == token.Line && _lineAnchor.Valid &&
                 (hit.ColliderId != _lineAnchor.SurfaceId || !hit.AnchorPreferred)))
            {
                _wordStats.Refused++;
                NoteEvent("Word refused: is outside the calm placement limits");
                return false;
            }

            var plan = _scanner.PlanSplit(cam, hit, word, measure, _style, MarginFor(hit.CapHeight));
            if (!plan.Valid || plan.LeftText.Length == 0 || plan.RightText.Length == 0)
            {
                return false;
            }

            var cap = Mathf.Max(0.02f, hit.CapHeight);
            var row = Mathf.Max(0.01f, hit.RowHeight);
            var height = Mathf.Max(row, cap * 1.25f);
            var leftLayout = new List<LetterSlot>(16);
            var rightLayout = new List<LetterSlot>(16);
            double endX;
            if (!LetterRow.Place(plan.LeftText, 0.0, plan.LeftWidth, measure, cap, leftLayout, out endX) ||
                !LetterRow.Place(plan.RightText, 0.0, plan.RightWidth, measure, cap, rightLayout, out endX))
            {
                return false;
            }

            var leftSurface = ToUnity(plan.LeftCentre);
            var rightSurface = ToUnity(plan.RightCentre);
            if (!SplitLettersClear(cam, leftLayout, leftSurface, hit, plan.LeftWidth, cap) ||
                !SplitLettersClear(cam, rightLayout, rightSurface, hit, plan.RightWidth, cap))
            {
                return false;
            }

            var leftHit = SplitPieceHit(hit, leftSurface, plan.LeftWidth, height, cap, row);
            var rightHit = SplitPieceHit(hit, rightSurface, plan.RightWidth, height, cap, row);
            var leftBox = BoxFor(cam, leftHit.Point, leftHit.Rotation,
                Mathf.Max(0.02f, (float)plan.LeftWidth * 0.5f), row * 0.5f);
            var rightBox = BoxFor(cam, rightHit.Point, rightHit.Rotation,
                Mathf.Max(0.02f, (float)plan.RightWidth * 0.5f), row * 0.5f);
            if (leftBox.IsEmpty || rightBox.IsEmpty ||
                !ScreenBox.Fits(leftBox, 0.02) || !ScreenBox.Fits(rightBox, 0.02) ||
                Conflicts(leftBox) || Conflicts(rightBox) ||
                ScreenBox.Overlaps(leftBox, rightBox, 0.02))
            {
                return false;
            }

            var keys = PlacedCues.Keys(queue.Window, queue.Cursor, 1);
            if (KeysLive(keys) || !_placed.TryPlace(keys))
            {
                duplicates++;
                return false;
            }

            var page = new TextPage
            {
                FirstWord = queue.Cursor,
                WordCount = 1,
                FirstLine = token.Line,
                LastLine = token.Line
            };
            page.Rows.Add(word);
            page.RowWords.Add(1);
            page.RowWidths.Add((float)plan.OriginalWidth);
            var phrase = PhrasePlan.Build(queue.Window, page, track, ActiveCues);
            if (phrase.IsEmpty)
            {
                _placed.Forget(keys);
                return false;
            }

            if (!_lodBudget.TryReserve(2) || !_meshBudget.TryBeginBuild())
            {
                _placed.Forget(keys);
                return false;
            }

            var splitCount = Occlusion.NextSplit(queue.SplitDepth);

            var leftPage = new TextPage
            {
                FirstWord = page.FirstWord,
                WordCount = 1,
                FirstLine = token.Line,
                LastLine = token.Line
            };
            leftPage.Rows.Add(plan.LeftText);
            leftPage.RowWords.Add(1);
            leftPage.RowWidths.Add((float)plan.LeftWidth);
            var rightPage = new TextPage
            {
                FirstWord = page.FirstWord,
                WordCount = 1,
                FirstLine = token.Line,
                LastLine = token.Line
            };
            rightPage.Rows.Add(plan.RightText);
            rightPage.RowWords.Add(1);
            rightPage.RowWidths.Add((float)plan.RightWidth);

            var splitColour = ColourFor(_colourSerial++, hit.Normal);
            var leftIndex = _patches.Count;
            var leftPatch = AddPatch(leftHit, leftPage, PiecePhrase(phrase, plan.LeftText), track, now,
                songTime, splitColour);
            var rightIndex = _patches.Count;
            var rightPatch = AddPatch(rightHit, rightPage, PiecePhrase(phrase, plan.RightText), track, now,
                songTime, splitColour);
            if (leftPatch == null || rightPatch == null)
            {
                if (_patches.Count > rightIndex)
                {
                    Retire(rightIndex);
                }

                if (_patches.Count > leftIndex)
                {
                    Retire(leftIndex);
                }

                _placed.Forget(keys);
                return false;
            }

            if (_currentLine == token.Line && !_longLineSplitComputed)
            {
                PrepareLongLineSplit(track, token.Line, leftPatch.CapHeight, leftPatch.RowHeight,
                    Vector3.Distance(cam.transform.position, leftPatch.Position));
            }
            leftPatch.SplitCount = splitCount;
            rightPatch.SplitCount = splitCount;
            StorePick(leftPatch, hit);
            StorePick(rightPatch, hit);
            leftPatch.WordKeys = keys;
            rightPatch.WordKeys = keys;
            leftPatch.WordKey = keys[0];
            rightPatch.WordKey = ~keys[0];
            var nextWord = _wordSerial + 1;
            if (!_window.Add(nextWord, leftPatch.WordKey, songTime, leftPatch))
            {
                Retire(rightIndex);
                Retire(leftIndex);
                _placed.Forget(keys);
                return false;
            }

            leftPatch.InWindow = true;
            if (!_window.Add(nextWord + 1, rightPatch.WordKey, songTime, rightPatch))
            {
                Retire(rightIndex);
                Retire(leftIndex);
                _placed.Forget(keys);
                return false;
            }

            // Advance only after both split halves are up; a refused split must not skip
            // the current word or leave the queue waiting on the next one.
            queue.Advance(1);
            queue.SplitDepth = 0;
            rightPatch.InWindow = true;
            _wordSerial = nextWord + 1;
            _lastPlacedPatch = rightPatch;
            _wordStats.Placed++;
            _wordStats.Split++;
            if (_currentLine == token.Line)
            {
                _lineFirstWordPending = false;
            }
            _pageSurface = hit.ColliderId;
            _penSurface = 0;
            if (_currentLine == token.Line && !_hasLineOrigin)
            {
                _lineOrigin = hit.SurfacePoint;
                _hasLineOrigin = true;
            }

            UpdateLineAnchor(hit, plan.OriginalWidth);
            RegisterSplitLetters(leftPatch, leftLayout, leftSurface, hit, plan.LeftWidth, cap);
            RegisterSplitLetters(rightPatch, rightLayout, rightSurface, hit, plan.RightWidth, cap);
            _taken.Add(leftPatch.Position);
            _taken.Add(rightPatch.Position);
            painted++;
            if (LogWord != null)
            {
                LogWord("Split word: " + (word ?? string.Empty).Length + " chars -> " +
                        plan.LeftText.Length + " | " + plan.RightText.Length +
                        " (gap " + plan.Gap.ToString("0.00", CultureInfo.InvariantCulture) +
                        " m) on " + hit.Kind + "; " + hit.PickReason);
            }

            return true;
        }

        /// <summary>
        /// Keep a line in one area: a word on the anchored spot advances the pen or wraps
        /// to the next row; a word on a new surface starts a new anchor there.
        /// </summary>
        private void UpdateLineAnchor(SurfaceHit hit, double wordWidth)
        {
            var core = SurfaceScanner.ToCoreHit(hit);
            // The line area is the width limit, not the free box of the first word: the
            // anchor keeps trying to the right and checks each spot against the real wall
            // edge. When the wall ends, the planned spot below at the left is tried next.
            var maxWidth = Math.Max(wordWidth, LineRadiusFor(hit.CapHeight) + wordWidth);
            // Up to four rows, as the reference wrap does. Each row is still fitted and
            // checked against the wall, the screen and the 4 m line area before it is used.
            var maxRows = 4;

            // Keep enough clear screen space that neighbours never touch the 2% overlap
            // guard, even when the first word is far away.
            var gap = Math.Max(SurfaceGuard.BetweenWordsGapMetres,
                Math.Max(ReferencePlacement.WrapGap(hit.CapHeight), hit.Distance * 0.05f));
            if (_lineAnchor.Valid && _lineAnchor.SurfaceId == hit.ColliderId &&
                hit.AnchorPreferred && _lineAnchor.RowHeight > 0.001)
            {
                var local = core.SurfacePoint - _lineAnchor.Left;
                var down = Vec3.Dot(local, _lineAnchor.Up * -1.0);
                var targetRow = (int)System.Math.Round(down / _lineAnchor.RowHeight);
                if (targetRow < _lineAnchor.Row)
                {
                    targetRow = _lineAnchor.Row;
                }

                _lineAnchor.Advance(targetRow, wordWidth);
            }
            else
            {
                _lineAnchor = LineAnchorState.Begin(core, wordWidth, maxWidth, maxRows, gap);
            }
        }

        /// <summary>
        /// Last-resort placement near the player. Used only when no normal spot scored
        /// well enough. The word is forced onto an upright camera-facing panel, so a due
        /// line is never left off screen and no word is dropped.
        /// </summary>
        private bool TryPlaceFallbackWord(Camera cam, WordToken token, string word, WordQueue queue,
            LyricTrack track, double now, double songTime, IWordMeasure measure, ref int painted,
            TextPage phrasePage = null, bool farAir = false)
        {
            if (RooftopOnly)
            {
                // Rooftop signs never use the open-air fallback panel.
                return false;
            }

            var normalHeight = _settings.WordHeight.Value > 0.0001f
                ? _settings.WordHeight.Value
                : LetterHeight.Reference;
            var emphasis = EmphasisFor(track, token);
            var heightScale = (float)emphasis.HeightScale;
            var baseHeight = heightScale > 1.0001f ? normalHeight * heightScale : normalHeight;
            // 1.156.21: the normal fallback stays inside the configured placement distance.
            // 1.156.33: always filter the near fallback list, so a minimum distance above
            // the backup slots never lets a word land closer than the setting allows.
            double[] airDistances = farAir ? FallbackPlacement.TricksDistances : null;
            if (!farAir)
            {
                var reach = LocalPlacement.Reach(_settings.MaxDistance.Value);
                airDistances = FallbackPlacement.NearDistancesWithin(_settings.MinDistance.Value, reach);
            }

            for (var tryIndex = 0; tryIndex < 4; tryIndex++)
            {
                var view = ScanView.Make(ToCore(cam.transform.position), ToCore(cam.transform.forward),
                    ToCore(cam.transform.up), cam.fieldOfView, cam.aspect);
                // 1.82.0: the whole phrase goes on one centre-first in-view air panel.
                // No previous-piece right preference: the panel nearest the view centre wins.
                // 1.86.0: if every in-view spot is busy, the word waits in the queue. No live
                // word is retired early to make room; a spot frees only after its word has
                // fully faded and retired.
                var data = FallbackPlacement.NearPlayer(view, word, measure, baseHeight,
                    _settings.LineSpacing.Value, tryIndex, "no good spot", _boxes,
                    _wordShapes, _scanner.WorldFor(cam), default(ScreenBox),
                    airDistances,
                    farAir ? double.MaxValue : PhrasePagePlacement.ReadableBandMetres,
                    farAir ? FallbackPlacement.TricksMaxElevationDegrees : 0.0,
                    farAir ? FallbackPlacement.CloseAirPullback : FallbackPlacement.DefaultAirPullback);
                var fallbackReason = string.Empty;
                if (data.WordValid && !string.IsNullOrEmpty(data.Kind))
                {
                    // 1.152.0: only a Tricks far-air fallback may skip the in-face rule so the
                    // close backup slots can still show a due word. Normal keeps the in-face
                    // rule, and both modes keep behind and off-view checks.
                    fallbackReason = LineSpotRules.CheckCamera(view, data.SurfacePoint, data.Right,
                        data.Up, data.Width, data.Height, farAir);
                }
                else
                {
                    fallbackReason = "no clear air spot";
                }

                if (!data.WordValid || string.IsNullOrEmpty(data.Kind))
                {
                    _wordStats.Refused++;
                    NoteEvent("Word waits: fallback spot is no clear air spot" +
                              "; no live word retired early");
                    return false;
                }

                if (!string.IsNullOrEmpty(fallbackReason))
                {
                    // This slot was rejected by the camera check; rotate to the next slot.
                    _wordStats.Refused++;
                    NoteEvent("Word waits: fallback spot is " + fallbackReason +
                              "; no live word retired early");
                    continue;
                }

                var hit = SurfaceScanner.ToSurfaceHit(data);
                if (LogAccept != null)
                {
                    LogAccept("Diag: fallback try " + tryIndex + " word=" +
                              (word ?? string.Empty).Length + " chars kind=" + data.Kind +
                              " at " + data.SurfacePoint.X.ToString("0.0", CultureInfo.InvariantCulture) + "," +
                              data.SurfacePoint.Y.ToString("0.0", CultureInfo.InvariantCulture) + "," +
                              data.SurfacePoint.Z.ToString("0.0", CultureInfo.InvariantCulture) +
                              " w=" + data.Width.ToString("0.00", CultureInfo.InvariantCulture) +
                              " h=" + data.Height.ToString("0.00", CultureInfo.InvariantCulture) +
                              " cap=" + data.CapHeight.ToString("0.00", CultureInfo.InvariantCulture));
                }

                if (TryPlaceWholeWord(cam, hit, token, word, queue, track, now, songTime,
                        ref painted, true, phrasePage, true))
                {
                    _fallbackCount++;
                    // 1.143.2: a Tricks air word is relative to the camera at its own moment.
                    // It must not become the locked wall spot of the line.
                    if (_lineFirstWordPending && !farAir)
                    {
                        _lineSpotLocked = true;
                        _lineSpotInvalid = false;
                        _lineSpotPicks++;
                        _lineSpotHit = hit;
                        _lineSpotWidth = data.Width;
                        _lineSpotHeight = data.Height;
                        _lineSpotCentre = ToUnity(data.SurfacePoint);
                        _lineSpotRight = ToUnity(data.Right);
                        _lineSpotUp = ToUnity(data.Up);
                        NoteEvent("Line spot picked: fallback in air");
                    }

                    return true;
                }

                // The chosen air slot was refused (for example it touched a word already
                // up): move to the next slot and try again.
                _fallbackCount++;
            }

            return false;
        }

        /// <summary>The last piece still up, as a screen box, for the right-of-previous preference.</summary>
        private ScreenBox PreviousPlacedBox(Camera cam)
        {
            var patch = _lastPlacedPatch;
            if (cam == null || patch == null || !patch.Active || patch.Fading || patch.FadeOutByGame)
            {
                return new ScreenBox();
            }

            var box = BoxFor(patch, cam);
            if (box.IsEmpty || box.X1 <= 0.0 || box.X0 >= 1.0 || box.Y1 <= 0.0 || box.Y0 >= 1.0)
            {
                return new ScreenBox();
            }

            return box;
        }

        /// <summary>
        /// 1.84.0: the lyric-page anchor is used only while the previous phrase patch is
        /// still active and part of its screen box is in view. A turn away clears it so the
        /// next phrase starts fresh at the new view centre.
        /// 1.85.0: the anchor is also ignored after a move when the previous phrase is
        /// outside the 15 m / 60 deg limit or in the face cone, or when the next row would
        /// sit above the readable band. A row below the band still uses the anchor to start
        /// a new column on the same wall.
        /// </summary>
        private PhrasePageAnchor PageAnchorFor(Camera cam)
        {
            if (cam == null || _pageAnchor == null || !_pageAnchor.Valid || _pageAnchorPatch == null)
            {
                return null;
            }

            if (!_pageAnchorPatch.Active || _pageAnchorPatch.Docked ||
                _patches.IndexOf(_pageAnchorPatch) < 0)
            {
                return null;
            }

            var box = BoxFor(_pageAnchorPatch, cam);
            if (!PhrasePagePlacement.IsOnScreen(box))
            {
                return null;
            }

            var view = ScanView.Make(ToCore(cam.transform.position), ToCore(cam.transform.forward),
                ToCore(cam.transform.up), cam.fieldOfView, cam.aspect);
            return PhrasePagePlacement.FollowMode(view, _pageAnchor) != PageFollowMode.None
                ? _pageAnchor
                : null;
        }

        /// <summary>
        /// 1.81.0: the spot nearest the centre of the view stays first. Anchor spots keep
        /// their priority; inside one view angle, a spot right of the previous piece on the
        /// same row gets the tie-break bonus. It never overrides nearest-centre choice.
        /// </summary>
        private void RankHitsForPrevious(Camera cam)
        {
            if (cam == null || _hits.Count <= 1)
            {
                return;
            }

            var previous = PreviousPlacedBox(cam);
            if (previous.IsEmpty)
            {
                return;
            }

            var prevX = (previous.X0 + previous.X1) * 0.5;
            var prevY = (previous.Y0 + previous.Y1) * 0.5;
            var prevHeight = Math.Max(0.05, previous.Height);
            for (var i = 1; i < _hits.Count; i++)
            {
                var item = _hits[i];
                var j = i - 1;
                while (j >= 0 && HitComesBefore(cam, item, _hits[j], previous, prevX, prevY, prevHeight))
                {
                    _hits[j + 1] = _hits[j];
                    j--;
                }

                _hits[j + 1] = item;
            }
        }

        private static bool HitComesBefore(Camera cam, SurfaceHit a, SurfaceHit b, ScreenBox previous,
            double prevX, double prevY, double prevHeight)
        {
            if (a.AnchorPriority != b.AnchorPriority)
            {
                return a.AnchorPriority > b.AnchorPriority;
            }

            var eye = ToCore(cam.transform.position);
            var forward = ToCore(cam.transform.forward);
            var angleA = LineSpotRules.AngleDegrees(eye, forward, ToCore(a.Point));
            var angleB = LineSpotRules.AngleDegrees(eye, forward, ToCore(b.Point));
            if (Math.Abs(angleA - angleB) > 1e-4)
            {
                return angleA < angleB;
            }

            var scoreA = a.WordScore + RightBonus(cam, a.Point, previous, prevX, prevY, prevHeight);
            var scoreB = b.WordScore + RightBonus(cam, b.Point, previous, prevX, prevY, prevHeight);
            if (Math.Abs(scoreA - scoreB) > 0.02)
            {
                return scoreA > scoreB;
            }

            return a.Distance < b.Distance;
        }

        private static double RightBonus(Camera cam, Vector3 point, ScreenBox previous,
            double prevX, double prevY, double prevHeight)
        {
            var view = cam.WorldToViewportPoint(point);
            if (view.z <= 0.01f || view.x <= prevX + 0.015f)
            {
                return 0.0;
            }

            var sameRow = Math.Abs(view.y - prevY) <= Math.Max(prevHeight * 0.65, 0.09);
            var gap = Math.Max(0.0, view.x - previous.X1);
            var near = Math.Max(0.0, 1.0 - gap * 3.0);
            return (sameRow ? 0.42 : 0.15) + near * 0.18;
        }

        private bool EvaluatePredicted(Camera cam, LineSpot spot, WordQuery query, out SurfaceHit hit,
            out string reason)
        {
            hit = new SurfaceHit();
            reason = string.Empty;
            var candidate = _scanner.EvaluatePredicted(cam, spot, query, Rules());
            if (!candidate.Valid)
            {
                reason = string.IsNullOrEmpty(candidate.Reason) ? "rejected" : candidate.Reason;
                return false;
            }

            hit = SurfaceScanner.ToSurfaceHit(candidate.Hit);
            if (!hit.WordValid || hit.Clear <= 0.01f)
            {
                reason = "word refused on the predicted spot";
                return false;
            }

            hit.PickReason = (hit.PickReason ?? string.Empty) +
                             (string.IsNullOrEmpty(hit.PickReason) ? string.Empty : "; ") +
                             "predicted spot validated";
            reason = "ok";
            return true;
        }

        /// <summary>
        /// 1.161.7: validate a remembered spot with the same per-letter rules as the scan
        /// and the predictive path. The ray resolves the current scene, so a moved wall,
        /// a gap or something in front of the spot refuses it and normal placement runs.
        /// A floor spot still needs the player looking down. Rooftop never uses this path.
        /// </summary>
        /// <summary>
        /// 1.161.16: check the next line's planned spot for the faint preview with the same
        /// per-letter safety rules as a real placement, and copy its world box. The preview
        /// never adds a box to placement, never blocks a live word and never enters emphasis.
        /// Called only at a line or camera cell change while the preview feature is on.
        /// </summary>
        public bool ValidatePreviewSpot(Camera cam, string previewText, LineSpot spot,
            PreviewGeometry geometry, out string reason)
        {
            reason = string.Empty;
            if (cam == null || spot == null || string.IsNullOrEmpty(previewText) || geometry == null)
            {
                reason = "no preview spot";
                return false;
            }

            if (_previewQuery == null)
            {
                _previewQuery = new WordQuery();
            }

            var wordQuery = _previewQuery;
            wordQuery.Word = previewText;
            wordQuery.Measure = Measure;
            wordQuery.BaseWordHeight = _settings.WordHeight.Value > 0.0001f
                ? _settings.WordHeight.Value
                : LetterHeight.Reference;
            wordQuery.Style = _style;
            wordQuery.SignStyle = _settings != null ? _settings.SignStyleNow : SignStyle.Neon;
            wordQuery.MarginShare = 0.10;
            wordQuery.MinMargin = SurfaceGuard.AroundWordGapMetres;
            wordQuery.PlacedBoxes = _boxes;
            wordQuery.PlacedWords = _wordShapes;
            wordQuery.HasGhost = false;
            wordQuery.GhostBox = default(ScreenBox);
            wordQuery.GhostWord = null;
            wordQuery.AllowSplit = false;
            wordQuery.MinReadableCapShare = 0.018;
            wordQuery.EyeLevelRange = 2.0;
            wordQuery.HasLineOrigin = false;
            wordQuery.LineOrigin = Vec3.Zero;
            wordQuery.LineAreaRadius = _settings.LineAreaRadius.Value;
            wordQuery.NoShrink = true;
            wordQuery.PageAnchor = null;

            SurfaceHit hit;
            if (!EvaluateSaved(cam, spot, wordQuery, out hit, out reason))
            {
                return false;
            }

            if (Gates != null && Gates.Enabled && Gates.HasGateBetween(cam.transform.position, hit.Point))
            {
                reason = "gate blocks the preview spot";
                return false;
            }

            geometry.Centre = ToCore(hit.Point);
            geometry.Right = Vec3.Normalize(ToCore(hit.Right));
            geometry.Up = Vec3.Normalize(ToCore(hit.Up));
            geometry.Width = Math.Max(0.20, hit.Width);
            geometry.Height = Math.Max(0.10, hit.RowHeight);
            reason = "ok";
            return true;
        }

        /// <summary>
        /// 1.161.16: true when the preview box touches any live word box on screen. The
        /// runtime skips the preview draw then, so it never covers or overlaps live words.
        /// Only called while the preview is active; no list or box is allocated here.
        /// </summary>
        public bool OverlapsLiveWord(ScreenBox box, Camera cam)
        {
            if (cam == null || box.IsEmpty)
            {
                return false;
            }

            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null || !patch.Active || patch.FadingGhost)
                {
                    continue;
                }

                var live = BoxFor(patch, cam);
                if (!live.IsEmpty && ScreenBox.Overlaps(box, live, 0.02))
                {
                    return true;
                }
            }

            return false;
        }

        private bool EvaluateSaved(Camera cam, LineSpot spot, WordQuery query, out SurfaceHit hit,
            out string reason)
        {
            hit = new SurfaceHit();
            reason = string.Empty;
            if (spot == null)
            {
                reason = "no saved spot";
                return false;
            }

            var candidate = _scanner.EvaluatePredicted(cam, spot, query, Rules());
            if (!candidate.Valid)
            {
                reason = string.IsNullOrEmpty(candidate.Reason) ? "rejected" : candidate.Reason;
                return false;
            }

            hit = SurfaceScanner.ToSurfaceHit(candidate.Hit);
            if (!hit.WordValid || hit.Clear <= 0.01f)
            {
                reason = "word refused on the saved spot";
                return false;
            }

            if (!SurfaceRules.HitAllowedForView(hit.Kind, ToCore(cam.transform.forward)))
            {
                reason = "floor needs look down";
                return false;
            }

            hit.PickReason = (hit.PickReason ?? string.Empty) +
                             (string.IsNullOrEmpty(hit.PickReason) ? string.Empty : "; ") +
                             "saved spot validated";
            reason = "ok";
            return true;
        }

        private static void StorePick(PaintPatch patch, SurfaceHit hit)
        {
            if (patch == null)
            {
                return;
            }

            patch.WordScore = hit.WordScore;
            patch.HasRunnerUp = hit.HasRunnerUp;
            patch.RunnerUpScore = hit.RunnerUpScore;
            patch.WordClear = hit.WordClear;
            patch.SpotHeight = hit.SurfacePoint.y;
            patch.SurfaceType = string.IsNullOrEmpty(hit.Kind) ? "surface" : hit.Kind;
            patch.PickReason = hit.PickReason ?? string.Empty;
        }

        private SurfaceHit SplitPieceHit(SurfaceHit hit, Vector3 surfaceCentre, double width, double height,
            float capHeight, float rowHeight)
        {
            var piece = hit;
            piece.SurfacePoint = surfaceCentre;
            piece.Point = surfaceCentre + hit.Normal * (float)WallFit.Standoff(_style, capHeight);
            piece.CapHeight = capHeight;
            piece.RowHeight = rowHeight;
            piece.Width = width;
            piece.Height = height;
            piece.Rows = 1;
            piece.Clear = 1f;
            return piece;
        }

        private static PhrasePlan PiecePhrase(PhrasePlan source, string text)
        {
            var piece = new PhrasePlan();
            piece.Words = new[] { text };
            piece.RowWords = new[] { 1 };
            // 1.156.6: keep the word's emphasis mark, so an Accent split word keeps its
            // colour and swell. A Strong word is never split.
            piece.Marks = source.Marks;
            piece.Cues = source.Cues;
            piece.WordTimes = source.WordTimes != null && source.WordTimes.Length > 0
                ? new[] { source.WordTimes[0] }
                : new double[0];
            piece.TotalWords = 1;
            piece.FirstWord = source.FirstWord;
            piece.FirstWordInLine = source.FirstWordInLine;
            piece.FirstLine = source.FirstLine;
            piece.LastLine = source.LastLine;
            piece.EndTime = source.EndTime;
            return piece;
        }

        private bool SplitLettersClear(Camera cam, List<LetterSlot> layout, Vector3 surfaceCentre,
            SurfaceHit hit, double width, float capHeight)
        {
            var camPos = cam.transform.position;
            var mask = ~0;
            var ui = LayerMask.NameToLayer("UI");
            if (ui >= 0)
            {
                mask &= ~(1 << ui);
            }

            // 1.143.0: Tricks collision boxes sit on layer 2; rays must not see the text itself.
            mask &= ~(1 << TextModes.CollisionLayer);

            var gap = capHeight * (float)LetterRow.ClearGapShare;
            var origin = surfaceCentre + hit.Normal * (float)PiecePlacement.LiftMetres;
            for (var i = 0; i < layout.Count; i++)
            {
                var slot = layout[i];
                if (slot.Left < -0.001 || slot.Right > width + 0.001)
                {
                    return false;
                }

                var point = origin + hit.Right * (float)(slot.CentreX - width * 0.5);
                var half = (float)slot.HalfWidth;
                var halfH = capHeight * 0.5f;
                for (var l = 0; l < _letters.Count; l++)
                {
                    var cell = _letters[l];
                    var d = point - cell.Point;
                    var dx = Mathf.Abs(Vector3.Dot(d, hit.Right));
                    var dy = Mathf.Abs(Vector3.Dot(d, hit.Up));
                    if (dx < half + cell.HalfWidth + gap && dy < halfH + cell.HalfHeight + gap)
                    {
                        return false;
                    }
                }

                var to = point - camPos;
                var dist = to.magnitude;
                if (dist > 0.5f)
                {
                    RaycastHit blocker;
                    if (Physics.Raycast(camPos, to / dist, out blocker, dist - 0.25f, mask,
                            QueryTriggerInteraction.Ignore))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void RegisterSplitLetters(PaintPatch owner, List<LetterSlot> layout, Vector3 surfaceCentre,
            SurfaceHit hit, double width, float capHeight)
        {
            var origin = surfaceCentre + hit.Normal * (float)PiecePlacement.LiftMetres;
            for (var i = 0; i < layout.Count; i++)
            {
                var slot = layout[i];
                _letters.Add(new LetterCell
                {
                    Point = origin + hit.Right * (float)(slot.CentreX - width * 0.5),
                    HalfWidth = (float)slot.HalfWidth,
                    HalfHeight = capHeight * 0.5f,
                    Owner = owner
                });
            }
        }

        /// <summary>
        /// The camera's speed over the last frame, smoothed a little. Below 1.5 m/s counts as
        /// standing still, as the reference uses the skater's speed (`still`).
        /// </summary>
        private void TrackCamera(Camera cam, double now)
        {
            var position = cam.transform.position;
            var dt = _lastCamAt > 0.0 ? now - _lastCamAt : 0.0;
            if (dt > 0.002 && dt < 0.25)
            {
                var velocity = (position - _lastCamPosition) / (float)dt;
                _camVelocity = _camVelocity.sqrMagnitude <= 0.000001f
                    ? velocity
                    : _camVelocity * 0.8f + velocity * 0.2f;
                _camSpeed = _camVelocity.magnitude;
                _still = _camSpeed < 1.5;
            }

            // The scan gaze is smoothed with the fixed 0.08 s time constant so a fast head turn
            // does not make a newly placed piece jump between surfaces. The pieces themselves
            // stay fixed in the world; this only smooths which way the search looks.
            var rawForward = cam.transform.forward;
            var rawUp = cam.transform.up;
            if (!_hasSmoothed)
            {
                _smoothedForward = rawForward;
                _smoothedUp = rawUp;
                _hasSmoothed = true;
            }
            else
            {
                // SmoothDirection caps a long frame at SmoothingMaxStepSeconds (0.10 s), so a
                // hitch still takes one bounded step instead of snapping the scan gaze.
                _smoothedForward = ToUnity(VrRules.SmoothDirection(ToCore(_smoothedForward), ToCore(rawForward), dt));
                _smoothedUp = ToUnity(VrRules.SmoothDirection(ToCore(_smoothedUp), ToCore(rawUp), dt));
            }

            _lastCamPosition = position;
            _lastCamAt = now;
        }

        /// <summary>
        /// 1.60.0: measure the whole line once at the placed size and distance. If it cannot
        /// fit inside the line area, remember the best word boundary for the second part.
        /// </summary>
        private void PrepareLongLineSplit(LyricTrack track, int lineIndex, float capHeight,
            float rowHeight, double distance)
        {
            _longLineSplitComputed = true;
            if (track == null || lineIndex < 0 || lineIndex >= track.Count)
            {
                return;
            }

            var measure = MeasureFor(capHeight);
            if (measure == null)
            {
                return;
            }

            var tokens = track.BuildWindow(lineIndex, 1);
            var gap = Math.Max(SurfaceGuard.BetweenWordsGapMetres,
                Math.Max(ReferencePlacement.WrapGap(capHeight), distance * 0.05));
            var plan = LongLine.Plan(tokens, lineIndex, measure, capHeight,
                LineRadiusFor(capHeight), gap);
            if (!plan.NeedsBreak)
            {
                return;
            }

            _longLineBreakAt = plan.BreakIndex;
            _longLineBreakWord = plan.BreakWord;
            NoteEvent("Long line break: line " + (lineIndex + 1) + " at word " + plan.BreakIndex +
                      " (" + plan.TotalWidth.ToString("0.00", CultureInfo.InvariantCulture) +
                      " m over " + plan.MaxWidth.ToString("0.00", CultureInfo.InvariantCulture) +
                      " m area, size kept " + capHeight.ToString("0.00", CultureInfo.InvariantCulture) + " m)");
        }

        /// <summary>
        /// Start the second part of a long line on the next valid spot: drop the old line
        /// origin and anchor so the search can pick any clear place, at the same text size.
        /// </summary>
        private void StartLongLineSecondPart(WordQueue queue, int lineIndex)
        {
            if (_longLineSecondStarted || _longLineBreakAt <= 0 || queue == null || queue.Remaining <= 0 ||
                queue.Cursor < 0 || queue.Cursor >= queue.Window.Count)
            {
                return;
            }

            var token = queue.Window[queue.Cursor];
            if (token.Line != lineIndex || token.WordInLine < _longLineBreakAt)
            {
                return;
            }

            if (_longLineSecondPlaced)
            {
                // 1.62.0: the wrap part was placed with the first part so both share one
                // fade-in. Skip its words now that the song reaches the break.
                _longLineSecondStarted = true;
                while (queue.Remaining > 0 && queue.Cursor >= 0 &&
                       queue.Cursor < queue.Window.Count &&
                       queue.Window[queue.Cursor].Line == lineIndex)
                {
                    queue.Advance(1);
                }

                return;
            }

            _longLineSecondStarted = true;
            ResetLineSpot();
            _hasLineOrigin = false;
            _lineOrigin = Vector3.zero;
            _lineAnchor = new LineAnchorState();
            _lastPlacement = new LinePlacement();
            _pageSurface = 0;
            _pageAnchor = new PhrasePageAnchor();
            _pageAnchorPatch = null;
            _penSurface = 0;
            NoteEvent("Long line second part placed on the next valid spot (break at word " +
                      _longLineBreakAt + ")");
        }

        /// <summary>
        /// 1.62.0: place the wrap part of a long line in the same frame as the first part.
        /// Both parts then share one smooth fade-in; the second never pops in later.
        /// </summary>
        private bool TryPlaceLongLineSecondPart(Camera cam, LyricTrack track, int lineIndex,
            double now, double songTime)
        {
            if (!_wrapSpotLocked || _longLineSecondPlaced || _longLineBreakAt <= 0 ||
                cam == null || track == null || _patches.Count >= MaxSurfaces ||
                !_meshBudget.CanBuild || !_lodBudget.CanReserve(1))
            {
                return false;
            }

            var tokens = track.BuildWindow(lineIndex, 1);
            var start = -1;
            for (var i = 0; i < tokens.Count; i++)
            {
                if (tokens[i].Line == lineIndex && tokens[i].WordInLine == _longLineBreakAt)
                {
                    start = i;
                    break;
                }
            }

            if (start < 0)
            {
                return false;
            }

            var measure = MeasureFor((float)_wrapSpotHit.CapHeight);
            if (measure == null)
            {
                return false;
            }

            var capacity = new SurfaceCapacity(_wrapSpotWidth, _wrapSpotHeight,
                _wrapSpotHit.RowHeight, 1);
            var page = SurfaceFitter.Fit(tokens, start, capacity, measure);
            if (page == null || page.IsEmpty)
            {
                return false;
            }

            var phrase = PhrasePlan.Build(tokens, page, track, ActiveCues);
            if (phrase.IsEmpty)
            {
                return false;
            }

            var keys = PlacedCues.Keys(tokens, page.FirstWord, page.WordCount);
            if (KeysLive(keys) || !_placed.TryPlace(keys))
            {
                return false;
            }

            var patch = AddPatch(_wrapSpotHit, page, phrase, track, now, songTime);
            if (patch == null)
            {
                _placed.Forget(keys);
                return false;
            }

            patch.SplitCount = 0;
            patch.WordKeys = keys;
            var nextWord = _wordSerial + 1;
            patch.WordKey = keys[0];
            if (!_window.Add(nextWord, patch.WordKey, songTime, patch))
            {
                _placed.Forget(keys);
                Retire(_patches.Count - 1);
                return false;
            }

            _wordSerial = nextWord;
            patch.InWindow = true;
            _lastPlacedPatch = patch;
            _pageAnchor = new PhrasePageAnchor();
            _pageAnchorPatch = patch;
            _wordStats.Placed += Mathf.Max(1, page.WordCount);
            if (_lineFirstShowAt >= 0.0 && now - _lineFirstShowAt <= LineSpotRules.WrapFadeSkewSeconds)
            {
                patch.ShowAt = _lineFirstShowAt;
            }

            if (_lineFirstSongShowAt >= 0.0 &&
                songTime - _lineFirstSongShowAt <= LineSpotRules.WrapFadeSkewSeconds)
            {
                patch.SongShowAt = _lineFirstSongShowAt;
            }

            _longLineSecondPlaced = true;
            _taken.Add(patch.Position);
            _lastPaintAt = now;
            NoteEvent("Long line second part placed with the first part (break at word " +
                      _longLineBreakAt + ")");
            return true;
        }


        private void ResetLineSpot()
        {
            _lineSpotLocked = false;
            _lineSpotInvalid = false;
            _lineSpotChanges = 0;
            _lineSpotWaitingForOld = false;
            _lineSpotHit = default(SurfaceHit);
            _lineSpotWidth = 0.0;
            _lineSpotHeight = 0.0;
            _lineSpotCentre = Vector3.zero;
            _lineSpotRight = Vector3.zero;
            _lineSpotUp = Vector3.zero;
            _lineSpot = null;
            _lineSpotTightSteep = false;
            _nudgeSlide = 0.0;
            _nudgeTurn = 0.0;
            _nudgeUpright = Vec3.Zero;
            _wrapSpotLocked = false;
            _wrapSpotHit = default(SurfaceHit);
            _wrapSpotWidth = 0.0;
            _wrapSpotHeight = 0.0;
            _wrapSpotCentre = Vector3.zero;
            _wrapSpotRight = Vector3.zero;
            _wrapSpotUp = Vector3.zero;
        }

        /// <summary>
        /// 1.61.0: measure the full line at one candidate's size and distance. A long line
        /// uses its first part width, because 1.60.0 breaks the second part to its own spot.
        /// </summary>
        private bool LineExtentFor(SurfaceHitData hit, LyricTrack track, int lineIndex,
            out double width, out double height)
        {
            width = 0.0;
            height = 0.0;
            if (hit.CapHeight <= 0.0001 || string.IsNullOrEmpty(hit.Kind) || track == null ||
                lineIndex < 0 || lineIndex >= track.Count)
            {
                return false;
            }

            var cap = (float)hit.CapHeight;
            var row = hit.RowHeight;
            var lineScale = (float)Emphasis.LineHeightScale(Emphasis.For(track), lineIndex);
            if (lineScale > 1.0001f)
            {
                cap *= lineScale;
                row *= lineScale;
            }

            var measure = MeasureFor(cap);
            if (measure == null)
            {
                return false;
            }

            var tokens = track.BuildWindow(lineIndex, 1);
            var gap = Math.Max(SurfaceGuard.BetweenWordsGapMetres,
                Math.Max(ReferencePlacement.WrapGap(cap), hit.Distance * 0.05));
            var plan = LongLine.Plan(tokens, lineIndex, measure, cap,
                LineRadiusFor(cap), gap);
            width = plan.NeedsBreak ? plan.FirstWidth : plan.TotalWidth;
            height = Math.Max(row, cap * 1.25);
            return width > 0.001;
        }

        /// <summary>
        /// Pick the line spot once when the line becomes due. Valid candidates are filtered by
        /// the smooth-spawn rules and the one nearest the centre of the view wins. The chosen
        /// spot is locked; later frames never re-pick it.
        /// </summary>
        /// <summary>
        /// 1.161.16: move the showing line one small step left or right along its surface, or
        /// turn it a few degrees around the surface normal. The moved spot must pass the same
        /// per-letter placement rules as a saved spot before it moves, is saved to the same spot
        /// memory through the background writer, and never touches the camera or the player.
        /// </summary>
        public bool NudgeCurrentLine(LineNudgeAction action, SpotMemory memory, out string message)
        {
            message = string.Empty;
            if (_frameCamera == null || !_lineSpotLocked || _lineSpotInvalid || _currentLine < 0 ||
                _lineSpot == null || _lineSpotHit.ColliderId <= 0 || _lineSpotHit.Fallback ||
                string.Equals(_lineSpotHit.Kind, "air", StringComparison.OrdinalIgnoreCase))
            {
                message = "no line is showing on a surface";
                return false;
            }

            if (TricksMode || RooftopOnly)
            {
                message = "nudge is for normal surface lines";
                return false;
            }

            var normal = Vec3.Normalize(ToCore(_lineSpotHit.Normal));
            var oldRight = Vec3.Normalize(ToCore(_lineSpotRight));
            var oldUp = Vec3.Normalize(ToCore(_lineSpotUp));
            var oldCentre = ToCore(_lineSpotCentre);
            if (!LineNudgeRules.ValidFrame(normal, oldRight, oldUp))
            {
                message = "line frame is not valid";
                return false;
            }

            LineSpot candidate;
            double nextSlide, nextTurn;
            string reason;
            var reference = _nudgeUpright.SqrLength > 0.5 ? _nudgeUpright : oldUp;
            if (!LineNudgeRules.TryStep(_lineSpot, _nudgeSlide, _nudgeTurn, action, reference,
                    out candidate, out nextSlide, out nextTurn, out reason))
            {
                message = string.IsNullOrEmpty(reason) ? "nudge limit reached" : reason;
                NoteEvent("Nudge refused: " + message);
                return false;
            }

            var newRight = Vec3.Normalize(candidate.Right);
            var newUp = Vec3.Normalize(candidate.Up);
            var shift = action == LineNudgeAction.Left || action == LineNudgeAction.Right
                ? nextSlide - _nudgeSlide
                : 0.0;
            var slideOffset = newRight * shift;
            var newCentre = action == LineNudgeAction.TurnLeft || action == LineNudgeAction.TurnRight
                ? oldCentre
                : oldCentre + slideOffset;

            if (action == LineNudgeAction.TurnLeft || action == LineNudgeAction.TurnRight)
            {
                candidate.SurfacePoint = LineNudgeRules.MovePoint(candidate.SurfacePoint, oldCentre,
                    oldRight, oldUp, newRight, newUp, normal, Vec3.Zero);
                candidate.Point = LineNudgeRules.MovePoint(candidate.Point, oldCentre, oldRight, oldUp,
                    newRight, newUp, normal, Vec3.Zero);
            }

            // Check the whole line rectangle at the moved place with the normal fit rays. The
            // free-space shortcut is off, so a ledge, corner or blocker is always probed.
            var probe = candidate.Clone();
            var standoff = _lineSpot.Point - _lineSpot.SurfacePoint;
            probe.SurfacePoint = newCentre;
            probe.Point = newCentre + standoff;
            probe.Width = Math.Max(_lineSpotWidth, _lineSpot.Width);
            probe.Height = Math.Max(_lineSpotHeight, _lineSpot.Height);
            probe.FreeWidth = 0.0;
            probe.FreeHeight = 0.0;
            var measure = MeasureFor((float)probe.CapHeight);
            if (measure == null)
            {
                message = "no word measure";
                return false;
            }

            var wordQuery = new WordQuery
            {
                Word = _currentLineText,
                Measure = measure,
                BaseWordHeight = _settings.WordHeight.Value > 0.0001f
                    ? _settings.WordHeight.Value
                    : LetterHeight.Reference,
                Style = _style,
                MarginShare = 0.10,
                MinMargin = SurfaceGuard.AroundWordGapMetres,
                PlacedBoxes = null,
                PlacedWords = null,
                HasGhost = false,
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                HasLineOrigin = false,
                LineAreaRadius = LineRadiusFor(probe.CapHeight),
                NoShrink = true,
                PageAnchor = null
            };
            wordQuery.SignStyle = _settings.SignStyleNow;
            var query = wordQuery;
            var check = _scanner.EvaluatePredicted(_frameCamera, probe, query, Rules());
            if (!check.Valid)
            {
                message = string.IsNullOrEmpty(check.Reason) ? "blocked" : check.Reason;
                NoteEvent("Nudge refused: " + message);
                return false;
            }

            var newRotation = Quaternion.LookRotation(ToUnity(normal * -1.0), ToUnity(newUp));
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null || !patch.Active || patch.Docked || patch.Fading ||
                    patch.LineIndex != _currentLine)
                {
                    continue;
                }

                var newPosition = ToUnity(LineNudgeRules.MovePoint(ToCore(patch.Position), oldCentre,
                    oldRight, oldUp, newRight, newUp, normal, slideOffset));
                var newTextCentre = ToUnity(LineNudgeRules.MovePoint(ToCore(patch.TextCentre), oldCentre,
                    oldRight, oldUp, newRight, newUp, normal, slideOffset));
                var newCurveCentre = ToUnity(LineNudgeRules.MovePoint(ToCore(patch.CurveSurfaceCentre),
                    oldCentre, oldRight, oldUp, newRight, newUp, normal, slideOffset));
                patch.MoveRigid(newPosition, newTextCentre, newCurveCentre, newRotation,
                    ToUnity(newRight), ToUnity(newUp), ToUnity(normal));
            }

            for (var i = 0; i < _letters.Count; i++)
            {
                var cell = _letters[i];
                if (cell.Owner == null || cell.Owner.LineIndex != _currentLine)
                {
                    continue;
                }

                cell.Point = ToUnity(LineNudgeRules.MovePoint(ToCore(cell.Point), oldCentre, oldRight,
                    oldUp, newRight, newUp, normal, slideOffset));
                _letters[i] = cell;
            }

            if (_hasLineOrigin)
            {
                _lineOrigin = ToUnity(LineNudgeRules.MovePoint(ToCore(_lineOrigin), oldCentre, oldRight,
                    oldUp, newRight, newUp, normal, slideOffset));
            }

            if (_lineAnchor.Valid)
            {
                var anchor = _lineAnchor;
                anchor.Left = LineNudgeRules.MovePoint(anchor.Left, oldCentre, oldRight, oldUp,
                    newRight, newUp, normal, slideOffset);
                anchor.Template.SurfacePoint = LineNudgeRules.MovePoint(anchor.Template.SurfacePoint,
                    oldCentre, oldRight, oldUp, newRight, newUp, normal, slideOffset);
                anchor.Template.Point = LineNudgeRules.MovePoint(anchor.Template.Point, oldCentre,
                    oldRight, oldUp, newRight, newUp, normal, slideOffset);
                anchor.Template.Right = newRight;
                anchor.Template.Up = newUp;
                anchor.Right = newRight;
                anchor.Up = newUp;
                _lineAnchor = anchor;
            }

            _lineSpot = candidate;
            _nudgeSlide = nextSlide;
            _nudgeTurn = nextTurn;
            _lineSpotCentre = ToUnity(newCentre);
            _lineSpotRight = ToUnity(newRight);
            _lineSpotUp = ToUnity(newUp);
            var movedHit = _lineSpotHit;
            movedHit.SurfacePoint = ToUnity(candidate.SurfacePoint);
            movedHit.Point = ToUnity(candidate.Point);
            movedHit.Right = ToUnity(newRight);
            movedHit.Up = ToUnity(newUp);
            movedHit.Normal = ToUnity(normal);
            movedHit.Rotation = newRotation;
            _lineSpotHit = movedHit;
            _lineSpotLocked = true;
            _lineSpotInvalid = false;
            _pageAnchor = new PhrasePageAnchor();
            _pageAnchorPatch = null;

            if (memory != null)
            {
                memory.NoteLinePlaced(_currentLine, _currentLineText, candidate);
                memory.SaveNow();
            }

            message = "Line nudged.";
            NoteEvent("Line nudged: line " + (_currentLine + 1) + ", " + action +
                      ", slide " + nextSlide.ToString("0.00", CultureInfo.InvariantCulture) +
                      " m, turn " + nextTurn.ToString("0", CultureInfo.InvariantCulture) + " deg");
            return true;
        }

        /// <summary>
        /// 1.161.16: put the current line, or the whole song's saved spots, back to fresh
        /// placement. The current line is retired and restarts through the normal scan; the
        /// saved spot is removed first, so no nudged memory is reused.
        /// </summary>
        public bool ResetNudge(Camera cam, double now, double songTime, WordQueue queue, LyricTrack track,
            SpotMemory memory, bool wholeSong, out string message)
        {
            message = string.Empty;
            if (_currentLine < 0 || track == null || queue == null || _currentLine >= track.Count)
            {
                message = "no line is showing";
                return false;
            }

            var line = _currentLine;
            var text = _currentLineText;
            var changed = false;
            if (memory != null)
            {
                changed = wholeSong ? memory.ClearCurrentSongSpots() : memory.RemoveSpot(line, text);
                if (changed)
                {
                    memory.SaveNow();
                }
            }

            for (var i = _patches.Count - 1; i >= 0; i--)
            {
                var patch = _patches[i];
                if (patch != null && patch.LineIndex == line)
                {
                    Retire(i);
                }
            }

            _placed.Clear();
            _letters.Clear();
            _arrivals.Clear();
            _boxes.Clear();
            _wordShapes.Clear();
            _taken.Clear();
            _dockTargets.Clear();
            _hudChain.Clear();
            _hudItems.Clear();
            _pageAnchor = new PhrasePageAnchor();
            _pageAnchorPatch = null;
            _lastPlacedPatch = null;
            _mostRecentPatch = null;
            _lastPlacement = new LinePlacement();
            _placedLine = -1;
            _recordedLine = -1;
            _currentLine = -1;
            _currentLineText = string.Empty;
            _lineFirstWordPending = false;
            _longLineBreakAt = -1;
            _longLineBreakWord = string.Empty;
            _longLineSplitComputed = false;
            _longLineSecondStarted = false;
            _longLineSecondPlaced = false;
            _lineFirstShowAt = -1.0;
            _lineFirstSongShowAt = -1.0;
            _lineAnchor = new LineAnchorState();
            _hasLineOrigin = false;
            _lineOrigin = Vector3.zero;
            _fallbackCount = 0;
            _pageSurface = 0;
            _penSurface = 0;
            _penRow = 0;
            _penX = 0f;
            _seenLine = line;
            _lineHeldIndex = line;
            _lineHeldSince = now;
            ResetLineSpot();
            _lineGate.ResetTo(line, LineGate.CueAt(now, songTime, track.Lines[line].Start), now);
            queue.SplitDepth = 0;
            queue.Reset(track.BuildWindow(line, Mathf.Max(1, (int)_settings.LookaheadLines.Value)));
            message = wholeSong
                ? "Song spots reset to fresh placement."
                : "Line reset to fresh placement.";
            NoteEvent("Reset: " + message);
            return true;
        }

        private bool TryLockLineSpot(Camera cam, LyricTrack track, int lineIndex, double now, double songTime)
        {
            if (_lineSpotLocked)
            {
                return true;
            }

            if (_lineSpotInvalid || cam == null || track == null)
            {
                return false;
            }

            _lineSpotWaitingForOld = false;
            var candidates = new List<LineSpotCandidate>();
            if (_scanner.LastWordCandidates.Count > 0)
            {
                for (var i = 0; i < _scanner.LastWordCandidates.Count; i++)
                {
                    var candidate = _scanner.LastWordCandidates[i];
                    if (!candidate.Valid || candidate.Hit.CapHeight <= 0.0001 ||
                        string.IsNullOrEmpty(candidate.Hit.Kind))
                    {
                        continue;
                    }

                    double width, height;
                    if (!LineExtentFor(candidate.Hit, track, lineIndex, out width, out height))
                    {
                        continue;
                    }

                    candidates.Add(new LineSpotCandidate
                    {
                        Hit = candidate.Hit,
                        Width = width,
                        Height = height
                    });
                }
            }
            else
            {
                for (var i = 0; i < _hits.Count; i++)
                {
                    var hit = _hits[i];
                    if (!hit.WordValid || hit.Clear <= 0.01f)
                    {
                        continue;
                    }

                    var core = SurfaceScanner.ToCoreHit(hit);
                    double width, height;
                    if (!LineExtentFor(core, track, lineIndex, out width, out height))
                    {
                        continue;
                    }

                    candidates.Add(new LineSpotCandidate
                    {
                        Hit = core,
                        Width = width,
                        Height = height
                    });
                }
            }

            if (candidates.Count == 0)
            {
                HandleNoLineSpot(now, songTime, lineIndex, "no spot");
                return false;
            }

            var margin = MarginFor((float)candidates[0].Hit.CapHeight);
            var keepCentreClear = _settings != null && _settings.KeepCentreClear.Value;
            // 1.62.0: every existing line rectangle, including a line that is fading out,
            // is a blocked area for the new line's spot pick.
            var decision = keepCentreClear
                ? _scanner.ChooseLineSpot(cam, candidates, margin, _style, _boxes, true)
                : _scanner.ChooseLineSpot(cam, candidates, margin, _style, _boxes);
            if (!decision.Valid || decision.Hit.CapHeight <= 0.0001 ||
                string.IsNullOrEmpty(decision.Hit.Kind))
            {
                HandleNoLineSpot(now, songTime, lineIndex, decision.Reason);
                return false;
            }

            // A long line locks a second spot now, so both wrap parts can fade in together.
            var plan = LongLinePlanFor(decision.Hit, track, lineIndex);
            if (plan != null && plan.NeedsBreak && plan.SecondWidth > 0.001)
            {
                var secondCandidates = new List<LineSpotCandidate>(candidates.Count);
                for (var i = 0; i < candidates.Count; i++)
                {
                    secondCandidates.Add(new LineSpotCandidate
                    {
                        Hit = candidates[i].Hit,
                        Width = plan.SecondWidth,
                        Height = decision.Height
                    });
                }

                var blocked = new List<ScreenBox>(_boxes.Count + 1);
                for (var i = 0; i < _boxes.Count; i++)
                {
                    blocked.Add(_boxes[i]);
                }

                var view = ScanView.Make(ToCore(cam.transform.position), ToCore(cam.transform.forward),
                    ToCore(cam.transform.up), cam.fieldOfView, cam.aspect);
                var firstCentre = LineSpotRules.LineCentre(decision.Hit, decision.Width);
                blocked.Add(LineSpotRules.ScreenRect(view, firstCentre, decision.Hit.Right,
                    decision.Hit.Up, decision.Width, decision.Height));
                var second = keepCentreClear
                    ? _scanner.ChooseLineSpot(cam, secondCandidates, margin, _style, blocked, true)
                    : _scanner.ChooseLineSpot(cam, secondCandidates, margin, _style, blocked);
                if (!second.Valid || second.Hit.CapHeight <= 0.0001 ||
                    string.IsNullOrEmpty(second.Hit.Kind))
                {
                    HandleNoLineSpot(now, songTime, lineIndex, second.Reason);
                    return false;
                }

                _wrapSpotLocked = true;
                _wrapSpotHit = SurfaceScanner.ToSurfaceHit(second.Hit);
                _wrapSpotWidth = second.Width;
                _wrapSpotHeight = second.Height;
                _wrapSpotCentre = ToUnity(LineSpotRules.LineCentre(second.Hit, second.Width));
                _wrapSpotRight = ToUnity(second.Hit.Right);
                _wrapSpotUp = ToUnity(second.Hit.Up);
            }

            _lineSpotLocked = true;
            _lineSpotWaitingForOld = false;
            _lineSpotPicks++;
            _lineSpotTightSteep = decision.Hit.TightSteep;
            _lineSpotHit = SurfaceScanner.ToSurfaceHit(decision.Hit);
            _lineSpotWidth = decision.Width;
            _lineSpotHeight = decision.Height;
            _lineSpotCentre = ToUnity(LineSpotRules.LineCentre(decision.Hit, decision.Width));
            _lineSpotRight = ToUnity(decision.Hit.Right);
            _lineSpotUp = ToUnity(decision.Hit.Up);
            _lineSpot = SpotCache.ToLineSpot(_currentLineText, decision.Hit);
            _nudgeSlide = 0.0;
            _nudgeTurn = 0.0;
            _nudgeUpright = _lineSpot.Up;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            NoteEvent("Line spot picked: " + decision.ViewAngle.ToString("0.0", inv) +
                      " deg from view centre, " + decision.Width.ToString("0.00", inv) +
                      " m wide, " + decision.Height.ToString("0.00", inv) + " m high");
            return true;
        }

        private LongLinePlan LongLinePlanFor(SurfaceHitData hit, LyricTrack track, int lineIndex)
        {
            if (hit.CapHeight <= 0.0001 || string.IsNullOrEmpty(hit.Kind) || track == null ||
                lineIndex < 0 || lineIndex >= track.Count)
            {
                return null;
            }

            var measure = MeasureFor((float)hit.CapHeight);
            if (measure == null)
            {
                return null;
            }

            var tokens = track.BuildWindow(lineIndex, 1);
            var gap = Math.Max(SurfaceGuard.BetweenWordsGapMetres,
                Math.Max(ReferencePlacement.WrapGap(hit.CapHeight), hit.Distance * 0.05));
            return LongLine.Plan(tokens, lineIndex, measure, hit.CapHeight,
                LineRadiusFor(hit.CapHeight), gap);
        }

        private bool HasOldLinePatches(int lineIndex)
        {
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch != null && patch.Active && patch.LineIndex != lineIndex)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 1.62.0: no clean spot for the new line. The old line fades faster over 0.35 s so
        /// the new line can take its place; the new line waits and is never dropped or shrunk.
        /// </summary>
        private bool AccelerateOldLineFade(double now, double songTime, int lineIndex)
        {
            var any = false;
            var end = now + LineSpotRules.OldLineFadeSeconds;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null || !patch.Active || patch.LineIndex == lineIndex)
                {
                    continue;
                }

                if (!patch.Fading && LineLife.InOwnTime(patch.Timing, songTime))
                {
                    continue;
                }

                if (patch.Fading && patch.FadeOutByGame && patch.Timing.HideAt > 0.0 &&
                    patch.Timing.HideAt <= end)
                {
                    any = true;
                    continue;
                }

                patch.Fading = true;
                patch.FadeOutByGame = true;
                patch.ShowAt = now - 10.0;
                patch.Timing = new PatchTiming
                {
                    ShowAt = 0.0,
                    FadeStart = now,
                    HideAt = end
                };
                any = true;
            }

            return any;
        }

        private void HandleNoLineSpot(double now, double songTime, int lineIndex, string reason)
        {
            NoteEvent("Line spot rejected: " + reason);
            if (AccelerateOldLineFade(now, songTime, lineIndex))
            {
                _lineSpotWaitingForOld = true;
                NoteEvent("Old line fades faster: " + LineSpotRules.OldLineFadeSeconds.ToString("0.00",
                    System.Globalization.CultureInfo.InvariantCulture) + " s for line " + (lineIndex + 1));
            }
            else if (HasOldLinePatches(lineIndex))
            {
                _lineSpotWaitingForOld = true;
            }
        }

        /// <summary>
        /// 1.61.0: once placed, a line never moves. If the camera moves so the spot becomes
        /// invalid (behind, in face or more than 60 degrees off view), keep every piece where
        /// it is and fade the line out.
        /// </summary>
        private void FadeInvalidLines(Camera cam, double now)
        {
            if (cam == null || TricksMode)
            {
                return;
            }

            var view = ScanView.Make(ToCore(cam.transform.position), ToCore(cam.transform.forward),
                ToCore(cam.transform.up), cam.fieldOfView, cam.aspect);
            if (_lineSpotLocked && !_lineSpotInvalid && _currentLine >= 0)
            {
                var lineMaxView = _lineSpotTightSteep
                    ? TightAreaRules.SteepMaxViewAngleDegrees
                    : LineSpotRules.MaxViewAngleDegrees;
                var reason = LineSpotRules.CheckPlaced(view, ToCore(_lineSpotCentre),
                    ToCore(_lineSpotRight), ToCore(_lineSpotUp), _lineSpotWidth, _lineSpotHeight, lineMaxView);
                if (!string.IsNullOrEmpty(reason))
                {
                    // The current line is not faded when the camera passes its spot: its
                    // words stay in the world and dock to the camera-left HUD pose.
                    _lineSpotInvalid = true;
                }
            }

            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch.Fading || patch.Phrase == null || patch.Docked ||
                    patch.LineIndex == _currentLine)
                {
                    continue;
                }

                var centre = ToCore(patch.TextCentre);
                var right = ToCore(patch.Rotation * Vector3.right);
                var up = ToCore(patch.Rotation * Vector3.up);
                var width = Math.Max(0.05, patch.PhraseWidth * patch.RootScale);
                var height = Math.Max(0.05, patch.RowHeight * Math.Max(1, patch.PhraseRows) * patch.RootScale);
                var patchMaxView = patch.TightSteep
                    ? TightAreaRules.SteepMaxViewAngleDegrees
                    : LineSpotRules.MaxViewAngleDegrees;
                var reason = LineSpotRules.CheckPlaced(view, centre, right, up, width, height, patchMaxView);
                if (!string.IsNullOrEmpty(reason))
                {
                    FadeLineOut(patch.LineIndex, now, reason);
                }
            }
        }

        private void FadeLineOut(int lineIndex, double now, string reason)
        {
            var fade = Mathf.Max(0.05f, _settings.FadeSeconds.Value);
            var any = false;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch.LineIndex != lineIndex || patch.Fading)
                {
                    continue;
                }

                patch.Fading = true;
                patch.FadeOutByGame = true;
                patch.ShowAt = now - 10.0;
                _wordStats.Faded++;
                var end = now + fade;
                if (patch.Timing.HideAt <= 0.0 || end < patch.Timing.HideAt)
                {
                    patch.Timing = new PatchTiming
                    {
                        ShowAt = 0.0,
                        FadeStart = now,
                        HideAt = end
                    };
                }

                any = true;
            }

            if (any)
            {
                NoteEvent("Line faded: spot invalid (" + reason + ")");
            }
        }

        /// <summary>Keep every due cue: old late-cue dropping is gone on purpose.</summary>
        private void DropLateCues(WordQueue queue, LyricTrack track, double songTime)
        {
            // 1.153.0: old cue dropping is gone on purpose. Every due word must go up,
            // and _wordStats.Dropped stays at zero, so no cue sheet is built here.
        }

        /// <summary>
        /// A full wall lets its oldest piece go, but only when that piece has been up long
        /// enough and belongs to another line: the line being read never loses its words.
        /// </summary>
        private void MakeRoom(double songTime, int lineIndex, int limit)
        {
            if (NonFadingCount < limit)
            {
                return;
            }

            var least = (float)Math.Max(0.0, DwellSeconds);
            var oldest = -1;
            var oldestShown = double.MaxValue;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch.Fading || LineLife.InOwnTime(patch.Timing, songTime) ||
                    songTime - patch.SongShowAt < least || patch.SongShowAt >= oldestShown)
                {
                    continue;
                }

                oldestShown = patch.SongShowAt;
                oldest = i;
            }

            if (oldest >= 0)
            {
                RetireSoon(oldest, songTime, _settings.FadeSeconds.Value);
            }
        }

        /// <summary>
        /// Take down the oldest piece of an earlier line when the new line has waited too long
        /// for a clear place. Only a piece that has been up for a while goes.
        /// </summary>
        private void MakeRoomForLine(double now, double songTime, int lineIndex)
        {
            if (now - _lastPaintAt < 0.6)
            {
                return;
            }

            var least = (float)Math.Max(0.0, DwellSeconds);
            var oldest = -1;
            var oldestShown = double.MaxValue;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch.Fading || patch.LineIndex == lineIndex ||
                    LineLife.InOwnTime(patch.Timing, songTime) || songTime - patch.SongShowAt < least)
                {
                    continue;
                }

                if (patch.SongShowAt < oldestShown)
                {
                    oldestShown = patch.SongShowAt;
                    oldest = i;
                }
            }

            if (oldest >= 0)
            {
                RetireSoon(oldest, songTime, _settings.FadeSeconds.Value);
            }
        }

        /// <summary>
        /// Light the words that are due. The dim base is the whole phrase and stays still; only
        /// the separate bright object changes, and only when the next character is due.
        /// </summary>
        private void RevealPatches(double songTime)
        {
            var recentOn = _settings != null && _settings.ActiveRecent;
            var brightOn = _settings.BrightCurrentWord.Value;
            PaintPatch latestPatch = null;
            var latestWord = -1;
            if (recentOn)
            {
                FindLatestWord(songTime, out latestPatch, out latestWord);
            }

            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch.Phrase == null)
                {
                    if (patch.MostRecent)
                    {
                        patch.SetMostRecent(false, Color.white);
                    }

                    continue;
                }

                // 1.142.0: every piece shows its whole base text at once. Rebuilding the word
                // mesh for every letter was a large stutter. At most one word mesh is built
                // in one frame, for the base or for the bright word.
                var singleWord = patch.WordsHeld <= 1;
                if (!patch.Docked)
                {
                    // 1.156.15: read the cached full-text length instead of building a
                    // substring for every live word on every frame.
                    var baseChars = patch.FullChars;
                    if (baseChars != patch.ShownChars && _meshBudget.CanBuild &&
                        _meshBudget.TryBeginBuild())
                    {
                        patch.SetBase(baseChars);
                        patch.SetWriteProgress(1f);
                    }
                }

                // A cue can land after the write has already reached its last letter.
                // Keep the revealed count on the song clock even when the bright character
                // count does not change.
                patch.Revealed = patch.Phrase.RevealedAt(songTime);
                var brightStart = 0;
                var brightCount = 0;
                if (brightOn || recentOn)
                {
                    patch.Phrase.CurrentWordCharsAt(songTime, out brightStart, out brightCount);
                }

                var isLatestPatch = recentOn && ReferenceEquals(patch, latestPatch);
                // The recent-colour setting uses the bright layer even when the bright
                // current-word setting is off, so the latest word always gets its colour.
                var wantBright = brightCount > 0 &&
                                 (brightOn ? (!singleWord || isLatestPatch) : isLatestPatch);
                if (wantBright)
                {
                    if ((brightStart != patch.BrightStart || brightCount != patch.BrightCount) &&
                        _meshBudget.CanBuild && _meshBudget.TryBeginBuild())
                    {
                        // The next frame takes the build if this frame already used its one.
                        patch.SetBrightRange(brightStart, brightCount);
                    }
                }
                else if (patch.BrightCount != 0 || patch.BrightStart != 0)
                {
                    // Off keeps the whole line even: no bright layer at all.
                    patch.SetBrightRange(0, 0);
                }

                var rangeReady = wantBright && patch.BrightCount > 0 &&
                                 patch.BrightStart == brightStart && patch.BrightCount == brightCount;
                // Only the single latest word takes the recent colour, and only on the bright
                // layer. Older words and the base phrase keep their normal colour.
                patch.SetMostRecent(isLatestPatch && rangeReady && latestWord >= 0 &&
                    !patch.EmphasisMarkInUse.IsEmphasised,
                    _recentColour);
            }

            _mostRecentPatch = recentOn && latestPatch != null && latestPatch.MostRecent
                ? latestPatch
                : null;
        }

        /// <summary>
        /// The single word whose start has passed most recently, with the latest text order
        /// breaking an exact cue tie. Used so only that one word gets the recent colour.
        /// </summary>
        private void FindLatestWord(double songTime, out PaintPatch latestPatch, out int latestWord)
        {
            latestPatch = null;
            latestWord = -1;
            var latestTime = double.NegativeInfinity;
            var latestLine = int.MinValue;
            var latestOrder = int.MinValue;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null || !patch.Active || patch.FadingGhost || patch.Phrase == null)
                {
                    continue;
                }

                var times = patch.Phrase.WordTimes;
                if (times == null)
                {
                    continue;
                }

                var count = Math.Min(times.Length, patch.Phrase.TotalWords);
                for (var w = 0; w < count; w++)
                {
                    var start = times[w];
                    if (start > songTime || start < latestTime)
                    {
                        continue;
                    }

                    var order = patch.LineWordStart + w;
                    var later = start > latestTime ||
                                (start == latestTime &&
                                 (patch.LineIndex > latestLine ||
                                  (patch.LineIndex == latestLine && order >= latestOrder)));
                    if (!later)
                    {
                        continue;
                    }

                    latestTime = start;
                    latestLine = patch.LineIndex;
                    latestOrder = order;
                    latestPatch = patch;
                    latestWord = w;
                }
            }
        }

        /// <summary>The measure for a surface: the same words, at the size that surface carries.</summary>
        /// <summary>Push the current text look into every piece already on a wall.</summary>
        public void RefreshTextLook()
        {
            // 1.161.80: a preset, a per-song look or a remembered word height changes the fit
            // box and word height. The search reads its numbers once in ReloadSettings, so
            // reload them here too; otherwise new words are searched at the old size.
            _scanner.ReloadSettings();
            var emphasisOn = _settings == null || _settings.ActiveEmphasis;
            var recentOn = _settings != null && _settings.ActiveRecent;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (!emphasisOn)
                {
                    patch.ClearEmphasis();
                }
                else if (patch.Active && !patch.FadingGhost &&
                         !patch.EmphasisMarkInUse.IsEmphasised && patch.Phrase != null &&
                         patch.Phrase.Marks != null)
                {
                    int emphasisLocalWord;
                    var emphasis = EffectiveEmphasis(patch.Phrase, out emphasisLocalWord);
                    if (emphasis.IsEmphasised)
                    {
                        patch.RestoreEmphasis(emphasis, emphasisLocalWord);
                    }
                }
                else if (patch.Active && !patch.FadingGhost &&
                         patch.EmphasisMarkInUse.IsEmphasised)
                {
                    // A chosen accent colour change updates a word already emphasised.
                    patch.RefreshEmphasisColour();
                }

                if (!recentOn && patch.MostRecent)
                {
                    patch.SetMostRecent(false, Color.white);
                }

                patch.RefreshTextLook();
            }

            if (!recentOn)
            {
                _mostRecentPatch = null;
            }
            else
            {
                var live = false;
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    if (ReferenceEquals(patch, _mostRecentPatch) && patch.Active &&
                        !patch.FadingGhost && !patch.Fading)
                    {
                        live = true;
                        break;
                    }
                }

                if (!live)
                {
                    if (_mostRecentPatch != null)
                    {
                        _mostRecentPatch.SetMostRecent(false, Color.white);
                    }

                    _mostRecentPatch = null;
                    for (var i = _patches.Count - 1; i >= 0; i--)
                    {
                        var patch = _patches[i];
                        if (patch.Active && !patch.FadingGhost && !patch.Fading)
                        {
                            _mostRecentPatch = patch;
                            break;
                        }
                    }
                }

                if (_mostRecentPatch != null)
                {
                    MarkMostRecent(_mostRecentPatch);
                }
            }
        }

        private EmphasisMark EmphasisFor(LyricTrack track, WordToken token)
        {
            if (_settings != null && !_settings.ActiveEmphasis)
            {
                return default(EmphasisMark);
            }

            return Emphasis.For(track).At(token.Line, token.WordInLine);
        }

        private EmphasisMark EffectiveEmphasis(PhrasePlan phrase, out int localWord)
        {
            localWord = -1;
            if (phrase == null || phrase.Marks == null ||
                (_settings != null && !_settings.ActiveEmphasis))
            {
                return default(EmphasisMark);
            }

            var best = default(EmphasisMark);
            for (var i = 0; i < phrase.Marks.Length; i++)
            {
                var mark = phrase.Marks[i];
                if (!mark.IsEmphasised)
                {
                    continue;
                }

                if (!best.IsEmphasised || mark.Score > best.Score)
                {
                    best = mark;
                    localWord = i;
                }
            }

            return best;
        }

        private void MarkMostRecent(PaintPatch patch)
        {
            if (patch == null || _settings == null || !_settings.ActiveRecent)
            {
                return;
            }

            if (_mostRecentPatch != null && !ReferenceEquals(_mostRecentPatch, patch))
            {
                _mostRecentPatch.SetMostRecent(false, Color.white);
            }

            _mostRecentPatch = patch;
            patch.SetMostRecent(true, _recentColour);
        }

        private IWordMeasure MeasureFor(SurfaceHit hit)
        {
            return MeasureFor(hit.CapHeight);
        }

        private IWordMeasure MeasureFor(float capHeight)
        {
            var baseMeasure = Measure;
            if (baseMeasure == null || _settings.WordHeight.Value <= 0.0001f)
            {
                return baseMeasure;
            }

            // 1.95.0: reuse the scaled measure while the base and cap height stay the same.
            if (ReferenceEquals(_scaledBase, baseMeasure) && _scaledCap == capHeight &&
                _scaledMeasure != null)
            {
                return _scaledMeasure;
            }

            _scaledBase = baseMeasure;
            _scaledCap = capHeight;
            _scaledMeasure = new ScaledWordMeasure(baseMeasure, capHeight / _settings.WordHeight.Value);
            return _scaledMeasure;
        }

        /// <summary>The line area grows with the word size, so far lines keep their words together.</summary>
        private double LineRadiusFor(double capHeight)
        {
            return System.Math.Max(_settings.LineAreaRadius.Value, capHeight * 8.0);
        }

        /// <summary>
        /// True when the next page of words can go on this surface: it fits the view and it
        /// does not cover a block already up. The scan asks this before it picks a place.
        /// </summary>
        private bool CanUse(SurfaceHit hit, Camera cam, WordQueue queue, IWordMeasure measure)
        {
            var hitMeasure = MeasureFor(hit);
            if (hitMeasure == null)
            {
                return false;
            }

            // A blocked spot that may still split keeps its full box for the screen test;
            // the split planner then checks both free parts of the wall.
            var capacityWidth = hit.Width;
            if (Occlusion.Blocked(hit.Clear) && !Occlusion.CanSplit(queue.SplitDepth))
            {
                capacityWidth = Occlusion.UsableWidth(hit.Width, hit.Clear);
            }

            var capacity = new SurfaceCapacity(capacityWidth,
                hit.Height, hit.RowHeight, hit.Rows);
            ScreenBox box;
            SurfaceCapacity used;
            var page = FitOnScreen(cam, hit, capacity, queue, hitMeasure, out used, out box);
            return page != null && !page.IsEmpty && !Conflicts(box);
        }

        /// <summary>
        /// The words of the next page that fit the screen. A wide page on a wall near the edge
        /// is tried again with fewer words, so the block is whole in the view instead of cut.
        /// </summary>
        private TextPage FitOnScreen(Camera cam, SurfaceHit hit, SurfaceCapacity capacity, WordQueue queue,
            IWordMeasure measure, out SurfaceCapacity used, out ScreenBox box)
        {
            var width = capacity.Width;
            var rowHeight = capacity.RowHeight;
            var rows = Mathf.Max(1, capacity.MaxRows);

            // Narrower first, then one row fewer: a block near the top or bottom of the view is
            // too tall, and no width will help that.
            for (var attempt = 0; attempt < 5; attempt++)
            {
                var scale = FitScales[attempt < 3 ? attempt : attempt - 2];
                var rowCount = attempt < 3 ? rows : 1;
                if (attempt == 3 && rows == 1)
                {
                    continue;
                }

                var cap = new SurfaceCapacity(width * scale, rowHeight * rowCount, rowHeight, rowCount);
                var page = queue.Peek(cap, measure);
                if (page.IsEmpty)
                {
                    used = cap;
                    box = new ScreenBox();
                    return page;
                }

                var test = BoxFor(cam, hit, page);
                if (ScreenBox.Fits(test, 0.02) && !Conflicts(test))
                {
                    used = cap;
                    box = test;
                    return page;
                }
            }

            used = capacity;
            box = new ScreenBox();
            return null;
        }

        /// <summary>Where the words of the next line would go, so their sign meshes are ready.</summary>
        private void PrefetchAhead(LyricTrack track, int lineIndex)
        {
            if (!WorldStyles.IsSign(_style) || _workshop == null || !_workshop.Ready)
            {
                return;
            }

            var measure = Measure;
            if (measure == null)
            {
                return;
            }

            var rows = Mathf.Max(1, _settings.MaxRowsPerSurface.Value);
            var capacity = new SurfaceCapacity(_settings.ActiveMaxBlockWidth, _settings.RowHeight * rows,
                _settings.RowHeight, rows);

            // Signs are built at the height the last wall carried, so the prefetch matches the
            // size the next sign will ask for. Before any wall, assume the line-ahead distance.
            var capHeight = _prefetchCap > 0.0
                ? (float)_prefetchCap
                : (float)LetterHeight.At(_settings.LineAhead.Value, _settings.WordHeight.Value);

            if (!ReferenceEquals(_prefetchedTrack, track))
            {
                _prefetchedTrack = track;
                _prefetchedThroughLine = -1;
            }

            for (var ahead = 1; ahead <= 2; ahead++)
            {
                var index = lineIndex + ahead;
                if (index >= track.Count)
                {
                    break;
                }

                // 1.95.0: each line is prefetched once per track instead of again at every scan.
                if (index <= _prefetchedThroughLine)
                {
                    continue;
                }

                var tokens = track.BuildWindow(index, 1);
                if (tokens == null || tokens.Count == 0)
                {
                    continue;
                }

                var page = SurfaceFitter.Fit(tokens, 0, capacity, measure);
                if (page.IsEmpty)
                {
                    continue;
                }

                // Every step of the phrase is a sign of its own, so build each step ahead.
                var phrase = PhrasePlan.Build(tokens, page, track, ActiveCues);
                if (phrase.IsEmpty)
                {
                    continue;
                }

                for (var step = 0; step < phrase.Cues.Count; step++)
                {
                    var revealed = phrase.Cues.Bounds[step];
                    _workshop.Prefetch(phrase.TextAt(revealed), capHeight, false, _style);
                }

                if (phrase.Cues.WordCount > page.WordCount)
                {
                    _workshop.Prefetch(phrase.TextAt(phrase.TotalWords), capHeight, false, _style);
                }

                if (page.WordCount < tokens.Count)
                {
                    var rest = SurfaceFitter.Fit(tokens, page.WordCount, capacity, measure);
                    if (!rest.IsEmpty)
                    {
                        _workshop.Prefetch(Text(rest), capHeight, false, _style);
                    }
                }
            }

            var through = Math.Min(track.Count - 1, lineIndex + 2);
            if (through > _prefetchedThroughLine)
            {
                _prefetchedThroughLine = through;
            }
        }

        private static string Text(TextPage page)
        {
            var builder = new System.Text.StringBuilder(96);
            for (var r = 0; r < page.Rows.Count; r++)
            {
                if (r > 0)
                {
                    builder.Append('\n');
                }

                builder.Append(page.Rows[r]);
            }

            return builder.ToString();
        }

        private PlacementRules Rules()
        {
            var preset = Presets.Default;
            preset.LineAhead = _settings.LineAhead.Value;
            preset.LineGap = _settings.LineGap.Value;
            var maxDistance = LocalPlacement.Reach(_settings.MaxDistance.Value);
            var rules = PlacementRules.ForPreset(preset, _settings.MinDistance.Value, maxDistance,
                _settings.RowHeight);
            // Let partly blocked spots reach the painter so the split path can cut a word
            // around a pillar or prop. Fully hidden spots are still rejected by the planner.
            if (rules.MinClear > Occlusion.SplitMinClear)
            {
                rules.MinClear = Occlusion.SplitMinClear;
            }

            return rules;
        }

        /// <summary>Copy the live blocks for the flat test view. No allocation once the list is warm.</summary>
        public void CollectBlocks(List<BlockInfo> into)
        {
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (!patch.Active || string.IsNullOrEmpty(patch.Text))
                {
                    continue;
                }

                var rows = 1;
                for (var c = 0; c < patch.Text.Length; c++)
                {
                    if (patch.Text[c] == '\n')
                    {
                        rows++;
                    }
                }

                into.Add(new BlockInfo
                {
                    Position = patch.Position,
                    Rotation = patch.Rotation,
                    Colour = patch.Colour,
                    Text = patch.Text,
                    RowHeight = patch.RowHeight > 0.001f ? patch.RowHeight : _settings.RowHeight,
                    Rows = rows,
                    Alpha = 1f
                });
            }
        }

        private void AgePatches(double now, double songTime, bool hitch)
        {
            // 1.63.0: every word fades in over the configured fade (0.25 s shipped), starting at its own sung time.
            // 1.128.0: the shown alpha moves by the configured fade step (capped at 1/3
            // at very low frame rates), holds on one isolated hitch frame, and uses the
            // active fade span for fade-out so a short Fade out is not stretched.
            var fadeIn = _settings != null
                ? _settings.FadeInSeconds.Value
                : (float)SmoothArrivalRules.WordFadeInSeconds;
            for (var i = _patches.Count - 1; i >= 0; i--)
            {
                var patch = _patches[i];
                if (!patch.IsAlive)
                {
                    Retire(i);
                    continue;
                }

                // Song-time pieces freeze on a pause, as the reference's do. A fade asked
                // for by a song change or a seek runs on the game clock instead.
                var clock = patch.FadeOutByGame ? now : songTime;
                var shownAt = patch.FadeOutByGame ? patch.ShowAt : patch.SongShowAt;
                var target = CalmPlacement.Alpha(clock, shownAt, patch.Timing, fadeIn);
                if (target <= 0.002 && patch.Timing.HideAt > 0.0 && clock >= patch.Timing.HideAt &&
                    SmoothFrameClock.CanRetire(patch.FadeAlpha))
                {
                    // A word at the first instant of its fade-in is still alive: keep it so
                    // a pause or a slow frame cannot retire it before it appears. 1.92.0: a
                    // sleep gap can jump the clock past HideAt, so retire only after the
                    // shown alpha has also faded to zero.
                    if (!patch.Fading)
                    {
                        _wordStats.Faded++;
                    }

                    Retire(i);
                    continue;
                }

                var stepFade = target < patch.FadeAlpha
                    ? System.Math.Max(0.01, patch.Timing.HideAt - patch.Timing.FadeStart)
                    : fadeIn;
                var alpha = SmoothFrameClock.StepFade(patch.FadeAlpha, target, hitch, _frameSeconds, stepFade);
                patch.FadeAlpha = (float)alpha;
                patch.SetAlpha((float)alpha);
            }
        }

        /// <summary>
        /// Put the rest of a blocked phrase further along the same wall. The first piece used
        /// the clear share of the surface; this one starts past it, with the gap a blocker
        /// would leave, so the line reads as one run bent around the post. The queue still
        /// holds the rest, so no word can be painted twice.
        /// </summary>
        private void PlaceRest(Camera cam, SurfaceHit hit, PaintPatch first, WordQueue queue,
            LyricTrack track, double now, double songTime, int splitDepth)
        {
            var limit = first != null ? WordLimit(first.LineIndex, track) : 1;
            if (cam == null || first == null || NonFadingCount >= limit || queue.Remaining <= 0)
            {
                return;
            }

            // The reference's wrap numbers: gap = 0.55 * piece height beside the first piece,
            // and a new row 1.45 * piece height below it, at most 4 rows in one block
            // (main.lua:2010-2019, 3548). Occlusion splits still use the clear share first.
            var cap = Mathf.Max(0.05f, hit.CapHeight);
            var gap = (float)ReferencePlacement.WrapGap(cap);
            var firstWidth = Mathf.Max(0.05f, first.PhraseWidth);
            var offset = firstWidth * 0.5f + gap;
            var width = hit.Width - (firstWidth + gap);
            var wrapRow = false;
            if (width < 0.2f)
            {
                // The reference only starts a new row on a wall, not on a floor
                // (main.lua:2019), and caps a block at four rows.
                if (string.Equals(hit.Kind, "floor", System.StringComparison.Ordinal) ||
                    !ReferencePlacement.CanWrapRow(first.PhraseRows))
                {
                    return;
                }

                wrapRow = true;
                width = hit.Width;
            }

            // Put the rest on the side that stayed open. If the middle blocked both sides,
            // keep the old right-hand fallback; when no room is left on that row, wrap under.
            var side = hit.ClearLeft && !hit.ClearRight ? -1f : 1f;
            var rest = hit;
            if (wrapRow)
            {
                // 1.156.33: move the surface point with the wrapped row, so hit tests,
                // occlusion and the curve centre stay on the row that is really drawn.
                var wrapDown = hit.Up * (float)ReferencePlacement.WrapRowPitch(cap);
                rest.Point = hit.Point - wrapDown;
                rest.SurfacePoint = hit.SurfacePoint - wrapDown;
            }
            else
            {
                rest.Point = hit.Point + hit.Right * (offset * side);
            }

            rest.Width = width;
            // The wrapped continuation is one new row for this pass; the queue keeps any
            // further words for the next scan, up to the reference's four-row block.
            rest.Rows = wrapRow ? 1 : Mathf.Max(1, hit.Rows);
            rest.Clear = 1f;
            var measure = MeasureFor(rest);
            if (measure == null)
            {
                return;
            }

            var capacity = new SurfaceCapacity(rest.Width, rest.Height, rest.RowHeight, rest.Rows);
            ScreenBox box;
            SurfaceCapacity used;
            var page = FitOnScreen(cam, rest, capacity, queue, measure, out used, out box);
            if (page == null || page.IsEmpty)
            {
                return;
            }

            var phrase = PhrasePlan.Build(queue.Window, page, track, ActiveCues);
            if (phrase.IsEmpty)
            {
                return;
            }

            var keys = PlacedCues.Keys(queue.Window, page.FirstWord, page.WordCount);
            if (KeysLive(keys) || !_placed.TryPlace(keys))
            {
                return;
            }

            page = queue.Take(used, measure);
            if (page.IsEmpty)
            {
                _placed.Forget(keys);
                return;
            }

            var patch = AddPatch(rest, page, phrase, track, now, songTime);
            if (patch == null)
            {
                _placed.Forget(keys);
                return;
            }

            patch.SplitCount = splitDepth;
            patch.WordKeys = keys;
            var nextWord = _wordSerial + 1;
            patch.WordKey = keys[0];
            if (!_window.Add(nextWord, patch.WordKey, songTime, patch))
            {
                Retire(_patches.Count - 1);
                return;
            }

            _wordSerial = nextWord;
            patch.InWindow = true;
            _lastPlacedPatch = patch;
            _pageAnchor = new PhrasePageAnchor();
            _pageAnchorPatch = patch;
            _wordStats.Placed += Mathf.Max(1, page.WordCount);

            _taken.Add(patch.Position);
            _lastPaintAt = now;
        }

        /// <param name="now">Game clock, when the words appear.</param>
        /// <param name="dwell">Least time this piece must stay before it may be taken down.</param>
        private PaintPatch AddPatch(SurfaceHit hit, TextPage page, PhrasePlan phrase, LyricTrack track,
            double now, double songTime, Color? fixedColour = null)
        {
            var placeStart = _stageCosts != null ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            if (_lineFirstShowAt < 0.0)
            {
                _lineFirstShowAt = now;
            }

            // 1.63.0: each word fades in over the configured fade (0.25 s shipped) starting when it is sung. A word
            // placed ahead waits for its cue; a word placed late starts its fade now,
            // so it never pops on at full alpha.
            var wordShowAt = songTime;
            if (phrase.WordTimes != null && phrase.WordTimes.Length > 0 &&
                phrase.WordTimes[0] > wordShowAt)
            {
                wordShowAt = phrase.WordTimes[0];
            }

            if (_lineFirstSongShowAt < 0.0)
            {
                _lineFirstSongShowAt = wordShowAt;
            }

            var fade = Mathf.Max(0.01f, _settings.FadeSeconds.Value);

            // 1.60.0: a line stays fully up until the next line is due, then fades over 1.2 s.
            // Its own time is never cut short, even when the wall fills or the song is paused.
            // 1.63.0: a line held in the rate-limit queue shifts its timing so it is still
            // readable when its turn comes instead of expiring before it appears.
            // 1.143.0: in Tricks mode a word stays fixed in the world for 10 s, then fades.
            var timing = TricksMode
                ? new PatchTiming
                {
                    ShowAt = 0.0,
                    FadeStart = wordShowAt + TextModes.TricksHoldSeconds,
                    HideAt = wordShowAt + TextModes.TricksHoldSeconds + Mathf.Max(0.01f, fade)
                }
                : (_settings != null && _settings.HoldFinishedLines.Value
                    ? LineHold.ForLine(track, phrase.FirstLine, fade, true)
                    : LineLife.ForLine(track, phrase.FirstLine, fade));
            if (track != null && phrase.FirstLine >= 0 && phrase.FirstLine < track.Count)
            {
                var lineStart = track.Lines[phrase.FirstLine].Start;
                if (songTime > lineStart && timing.FadeStart < songTime)
                {
                    var delay = songTime - lineStart;
                    timing.FadeStart += delay;
                    timing.HideAt += delay;
                }
            }

            // Nothing up yet is allowed: the wall stands ready and the first cue fills it.
            var revealed = phrase.RevealedAt(songTime);
            if (revealed < 0)
            {
                revealed = 0;
            }

            // The letters grow with the distance, and so does the text mesh that draws them.
            var scale = _rig.ScaleForMetres((float)hit.RowHeight);
            _prefetchCap = hit.CapHeight;
            var fullText = phrase.TextAt(phrase.TotalWords);
            var patch = Rent();
            patch.Style = _style;
            patch.StageCosts = _stageCosts;
            var lod = LodFor(hit.Point, hit.CapHeight, hit.Rotation);
            int emphasisLocalWord;
            var emphasis = EffectiveEmphasis(phrase, out emphasisLocalWord);
            // 1.156.6: a split word passes one colour for both halves, so they match and
            // the palette advances once for the whole word.
            var normalColour = fixedColour.HasValue ? fixedColour.Value : ColourFor(_colourSerial++, hit.Normal);
            var accentHex = _settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold;
            var shownColour = emphasis.IsEmphasised
                ? (Settings.ParseColour(PaletteCheck.ResolveEmphasisColour(emphasis.ColourHex, accentHex)) ??
                   normalColour)
                : normalColour;
            patch.Place(hit.Point, hit.Rotation, scale, fullText,
                shownColour, timing, hit.ColliderId, phrase.FirstLine, now,
                hit.CapHeight, phrase, (float)System.Math.Max(0.05, PageWidth(page)),
                Mathf.Max(1, page.Rows.Count), hit.RowHeight, revealed, fullText.Length, lod,
                emphasis, emphasisLocalWord, normalColour);
            // 1.143.4: use the same nearest-eye distance to the real piece that the near
            // fade uses. A word placed inside the near zone skips that fade, so it is never
            // invisible when it appears, even when its centre distance is 5 m or more.
            double placementNear = hit.Distance;
            if (_frameCamera != null)
            {
                var placementScale = Mathf.Max(0.0001f, patch.RootScale);
                var placementHalfW = Mathf.Max(0.05f, patch.PhraseWidth) * 0.5f * placementScale;
                var placementHalfH = Mathf.Max(0.05f, patch.RowHeight *
                                                  Mathf.Max(1, patch.PhraseRows)) * 0.5f * placementScale;
                placementNear = VrRules.NearestEyeDistance(ToCore(_frameCamera.transform.position),
                    ToCore(_frameCamera.transform.right), ToCore(patch.TextCentre),
                    ToCore(patch.Rotation * Vector3.right), ToCore(patch.Rotation * Vector3.up),
                    placementHalfW, placementHalfH);
            }

            patch.TricksNearFade = TextModes.TricksNearFadeForPlacement(placementNear);
            patch.SongShowAt = wordShowAt;
            patch.FadeOutByGame = false;
            patch.PlacementSurfacePoint = hit.SurfacePoint;
            patch.TightSteep = hit.TightSteep;
            patch.PlacementBoxWidth = (float)hit.Width;
            patch.PlacementBoxHeight = (float)hit.Height;
            patch.PlacementBoxRows = Mathf.Max(1, hit.Rows);
            patch.Curve = hit.Curve != null && hit.Curve.HasCurve ? hit.Curve : null;
            patch.CurveSurfaceCentre = hit.SurfacePoint;
            patch.CurveNormal = hit.Normal;
            patch.CurveRight = hit.Right;
            patch.CurveUp = hit.Up;
            patch.CurveAway = -hit.Normal;
            patch.CurveLift = Vector3.Dot(hit.Point - hit.SurfacePoint, hit.Normal);
            patch.SetWriteProgress(1f);
            // 1.142.0: the whole base is built once at full length and the bright current word
            // is built on a later frame by RevealPatches, so one placement never pays two
            // word mesh builds in the same frame.
            var fullChars = phrase.TextAt(phrase.TotalWords).Length;
            patch.SetBase(fullChars);
            patch.SetBrightRange(0, 0);
            patch.SetAlpha(0f);
            _patches.Add(patch);
            MarkMostRecent(patch);
            _arrivals.Add(now);
            LogShortenedWords(phrase);

            // This piece counts for the rest of this scan too, so two pieces never double up.
            if (_boxCamera != null)
            {
                _boxes.Add(BoxFor(patch, _boxCamera));
                _wordShapes.Add(ShapeFor(patch));
            }

            if (_stageCosts != null)
            {
                _stageCosts.Add(StageCostProfiler.PlaceWord,
                    (System.Diagnostics.Stopwatch.GetTimestamp() - placeStart) * 1000.0 /
                    System.Diagnostics.Stopwatch.Frequency);
            }

            // Remember the place, so the next line moves on instead of fighting this wall.
            _lastPlacement = new LinePlacement
            {
                Valid = true,
                Line = phrase.FirstLine,
                Surface = hit.ColliderId,
                CentreX = hit.Point.x,
                CentreY = hit.Point.y,
                CentreZ = hit.Point.z,
                Width = hit.Width,
                Height = hit.Height,
                Along = hit.Along
            };

            // A word placed after a HUD word, inside the HUD span, docks at once.
            // 1.143.0: Tricks mode never docks words to the HUD.
            if (!TricksMode && _frameCamera != null && _currentLine == patch.LineIndex)
            {
                FillHudGaps(_frameCamera, songTime);
            }

            // 1.143.4: a new piece starts hidden at alpha 0, so its box starts off.
            // UpdateCollision turns the box on in the same frame the word is really drawn.
            patch.SetCollision(TricksMode && patch.ShowsCollision);

            return patch;
        }

        private Camera _boxCamera;


        private static double PageWidth(TextPage page)
        {
            var width = 0.0;
            for (var r = 0; r < page.RowWidths.Count; r++)
            {
                width = System.Math.Max(width, page.RowWidths[r]);
            }

            return width;
        }

        private void CollectBoxes(Camera cam)
        {
            CollectBoxes(cam, null);
        }

        private void CollectBoxes(Camera cam, PaintPatch except)
        {
            _boxCamera = cam;
            _boxes.Clear();
            _wordShapes.Clear();
            for (var i = 0; i < _patches.Count; i++)
            {
                if (ReferenceEquals(_patches[i], except))
                {
                    continue;
                }

                _boxes.Add(BoxFor(_patches[i], cam));
                _wordShapes.Add(ShapeFor(_patches[i]));
            }

            if (_hasGhost)
            {
                var right = Vec3.Normalize(ToCore(_ghostRight));
                var up = Vec3.Normalize(ToCore(_ghostUp));
                var away = Vec3.Normalize(Vec3.Cross(right, up));
                var rotation = Quaternion.LookRotation(ToUnity(away), _ghostUp);
                _ghostBox = BoxFor(cam, _ghostCentre, rotation,
                    Mathf.Max(0.05f, _ghostWidth) * 0.5f, Mathf.Max(0.05f, _ghostHeight) * 0.5f);
            }
        }

        /// <summary>
        /// 1.63.0: count any frame where two live lines share screen space. The F10
        /// self-test file reports this as the overlap-frame number.
        /// </summary>
        private void TrackOverlap(Camera cam)
        {
            if (cam == null || _patches.Count < 2)
            {
                return;
            }

            var count = _patches.Count;
            if (count > _trackBoxes.Length)
            {
                _trackBoxes = new ScreenBox[count + 4];
            }

            // 1.153.0: project each piece once per frame instead of once per pair.
            for (var i = 0; i < count; i++)
            {
                var patch = _patches[i];
                _trackBoxes[i] = patch != null ? BoxFor(patch, cam) : new ScreenBox();
            }

            var overlap = false;
            for (var i = 0; i < count && !overlap; i++)
            {
                var a = _patches[i];
                if (a == null || !a.Active || a.Phrase == null)
                {
                    continue;
                }

                var boxA = _trackBoxes[i];
                for (var j = i + 1; j < count; j++)
                {
                    var b = _patches[j];
                    if (b == null || !b.Active || b.Phrase == null || b.LineIndex == a.LineIndex)
                    {
                        continue;
                    }

                    if (ScreenBox.Overlaps(boxA, _trackBoxes[j], 0.02))
                    {
                        overlap = true;
                        break;
                    }
                }
            }

            if (overlap)
            {
                _smoothOverlapFrames++;
            }
        }

        /// <summary>Set the ghost outline box that no placed word may overlap.</summary>
        public void SetGhostOutline(Vector3 centre, Vector3 right, Vector3 up, float width, float height)
        {
            _hasGhost = true;
            _ghostCentre = centre;
            _ghostRight = right;
            _ghostUp = up;
            _ghostWidth = width;
            _ghostHeight = height;
        }

        public void ClearGhostOutline()
        {
            _hasGhost = false;
        }

        private PlacedWordShape GhostShape()
        {
            var right = Vec3.Normalize(ToCore(_ghostRight));
            var up = Vec3.Normalize(ToCore(_ghostUp));
            var away = Vec3.Normalize(Vec3.Cross(right, up));
            return new PlacedWordShape
            {
                ColliderId = 0,
                Centre = ToCore(_ghostCentre),
                Right = right,
                Up = up,
                Normal = away * -1.0,
                Width = _ghostWidth,
                Height = _ghostHeight
            };
        }

        private static PlacedWordShape ShapeFor(PaintPatch patch)
        {
            var rotation = patch.Rotation;
            var right = Vec3.Normalize(ToCore(rotation * Vector3.right));
            var up = Vec3.Normalize(ToCore(rotation * Vector3.up));
            var away = Vec3.Normalize(ToCore(rotation * Vector3.forward));
            var scale = Mathf.Max(0.0001f, patch.RootScale);
            // 1.153.0: update the patch-owned shape so a scan allocates no new rectangles.
            var shape = patch.Shape;
            shape.ColliderId = patch.ColliderId;
            shape.Centre = ToCore(patch.Position);
            shape.Right = right;
            shape.Up = up;
            shape.Normal = away * -1.0;
            shape.Width = Mathf.Max(0.05f, patch.PhraseWidth * scale);
            shape.Height = Mathf.Max(0.05f, Mathf.Max(patch.RowHeight, patch.CapHeight * 1.25f)) *
                           Mathf.Max(1, patch.PhraseRows) * scale;
            shape.WordCount = patch.Phrase != null ? Mathf.Max(1, patch.Phrase.TotalWords) : 1;
            return shape;
        }

        private bool Conflicts(ScreenBox box)
        {
            for (var i = 0; i < _boxes.Count; i++)
            {
                if (ScreenBox.Overlaps(box, _boxes[i], 0.02))
                {
                    return true;
                }
            }

            if (_hasGhost && ScreenBox.Overlaps(box, _ghostBox, 0.02))
            {
                return true;
            }

            return false;
        }

        private static ScreenBox BoxFor(PaintPatch patch, Camera cam)
        {
            var scale = Mathf.Max(0.0001f, patch.RootScale);
            return BoxFor(cam, patch.Position, patch.Rotation,
                Mathf.Max(0.05f, patch.PhraseWidth) * 0.5f * scale,
                Mathf.Max(0.05f, patch.RowHeight) * Mathf.Max(1, patch.PhraseRows) * 0.5f * scale);
        }

        private ScreenBox BoxFor(Camera cam, SurfaceHit hit, TextPage page)
        {
            var rows = Mathf.Max(1, page.Rows.Count);
            return BoxFor(cam, hit.Point, hit.Rotation,
                Mathf.Max(0.05f, (float)PageWidth(page)) * 0.5f,
                rows * hit.RowHeight * 0.5f);
        }

        /// <summary>
        /// The four corners of a piece, on the screen: the box two pieces must not share.
        /// A corner behind the camera leaves the box empty, and an empty box never fights.
        /// </summary>
        private static ScreenBox BoxFor(Camera cam, Vector3 point, Quaternion rotation, float halfWidth,
            float halfHeight)
        {
            if (cam == null)
            {
                return new ScreenBox();
            }

            var right = rotation * Vector3.right * halfWidth;
            var up = rotation * Vector3.up * halfHeight;
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var corner = 0; corner < 4; corner++)
            {
                var offset = ((corner & 1) == 0 ? -right : right) + ((corner & 2) == 0 ? -up : up);
                var view = cam.WorldToViewportPoint(point + offset);
                if (view.z <= 0.01f)
                {
                    return new ScreenBox();
                }

                minX = System.Math.Min(minX, view.x);
                maxX = System.Math.Max(maxX, view.x);
                minY = System.Math.Min(minY, view.y);
                maxY = System.Math.Max(maxY, view.y);
            }

            return ScreenBox.FromCorners(minX, minY, maxX, maxY);
        }

        /// <summary>Piece colour, cycled for each new group and toned by the room light.</summary>
        private Color ColourFor(int colourIndex, Vector3 normal)
        {
            var palette = _settings.ActivePaletteColors;
            var baseColour = SongColour.HasValue
                ? SongColour.Value
                : EmphasisPalette.Pick(palette, colourIndex,
                    _settings != null && _settings.ActiveEmphasis,
                    _settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold);
            baseColour.a = 1f;

            var brightness = 1f;
            var lightColour = Color.white;
            var sun = RenderSettings.sun;
            if (sun != null && sun.enabled)
            {
                lightColour = sun.color;
                brightness = Mathf.Clamp(0.75f + sun.intensity * 0.2f, 0.65f, 1.1f);
            }
            else
            {
                lightColour = RenderSettings.ambientLight;
                brightness = Mathf.Clamp(0.7f + RenderSettings.ambientLight.grayscale * 1.2f, 0.6f, 1.05f);
            }

            // Same maths as the offline preview, so the pictures match the game.
            var toned = ColourMath.Tint(
                new Rgb(baseColour.r, baseColour.g, baseColour.b),
                new Rgb(lightColour.r, lightColour.g, lightColour.b),
                _settings.SceneLightTint.Value, brightness, normal.y);
            return new Color((float)toned.R, (float)toned.G, (float)toned.B, 1f);
        }

        /// <summary>The split count of every piece up, for the first-run report.</summary>
        public string SplitReport()
        {
            var counts = new List<int>(_patches.Count);
            for (var i = 0; i < _patches.Count; i++)
            {
                counts.Add(_patches[i].SplitCount);
            }

            return Occlusion.Report(counts);
        }

        /// <summary>
        /// Keep every placed word alive in the world for its whole life. Turning the camera
        /// or flying past a word never hides the root or retires it: the word fades in once,
        /// stays exactly where it is, and fades out only at its window end or line end.
        /// The stereo near-plane and comfort guards stay, without toggling the word's view.
        /// </summary>
        private bool[] _overlapHidden = new bool[32];
        private ScreenBox[] _trackBoxes = new ScreenBox[32];

        /// <summary>
        /// A current-line word that leaves the view or goes behind the camera slides into the
        /// camera-left dock. It stays a world sign, scaled to a small HUD-like size, and stays
        /// there until the line is no longer needed.
        /// </summary>
        private void UpdateDock(Camera cam, double now, double songTime)
        {
            var dt = _lastDockNow > 0.0
                ? Mathf.Clamp((float)(now - _lastDockNow), 0f, 0.1f)
                : 0.016f;
            _lastDockNow = now;
            if (cam == null || _currentLine < 0)
            {
                _hudItems.Clear();
                _hudChain.Clear();
                _dockTargets.Clear();
                return;
            }

            // 1.144.0: Tricks mode has no HUD: never dock a word or move a docked word.
            if (TricksMode)
            {
                _hudItems.Clear();
                _hudChain.Clear();
                _dockTargets.Clear();
                return;
            }

            // 1.156.10: compute the HUD camera maths once for every docked word and let
            // FillHudGaps do the one SyncHudItems pass of the frame.
            PrepareHudView(cam);
            ReorderDocked(_currentLine);
            // 1.161.80: a new window aspect or field of view changes the HUD view size.
            // Re-fit the docked words for the new size, so their word height follows it
            // and no word is drawn past the safe edge at the old width.
            if (_dockOrder.Count > 0 &&
                (Mathf.Abs(_hudPlanAspect - Mathf.Max(0.1f, cam.aspect)) > 0.001f ||
                 Mathf.Abs(_hudPlanViewHeight - _hudViewHeight) > 0.0001f))
            {
                AssignHudPlacement(cam, _dockOrder[0]);
            }

            // 1.143.0: Tricks mode never docks a word to the HUD, off screen or hidden.
            var hudDocking = !TricksMode && (_settings == null || _settings.HudDocking.Value);
            var occlusionDocking = hudDocking &&
                                   (_settings == null || _settings.HudOcclusionDocking.Value);
            _dockTargets.Clear();
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null || !patch.Active || patch.Phrase == null || patch.FadingGhost)
                {
                    continue;
                }

                if (patch.Docked)
                {
                    if (!patch.HudPlaced)
                    {
                        AssignHudPlacement(cam, patch);
                    }

                    Vector3 targetPosition;
                    Quaternion targetRotation;
                    float targetScale;
                    HudPose(cam, patch, out targetPosition, out targetRotation, out targetScale);
                    patch.SetDockCamera(cam.transform.position, cam.transform.forward);
                    patch.UpdateDock(targetPosition, targetRotation, targetScale, dt);
                    continue;
                }

                if (patch.Fading || patch.LineIndex != _currentLine)
                {
                    continue;
                }

                var viewport = cam.WorldToViewportPoint(patch.Position);
                var behind = viewport.z <= 0.01f;
                var centreOnScreen = !behind && viewport.x >= -0.05f && viewport.x <= 1.05f &&
                                     viewport.y >= -0.05f && viewport.y <= 1.05f;
                // 1.123.0: a word that is showing counts as seen even behind or outside
                // the view, so a word never seen before it is due still docks to the HUD.
                if (patch.IsShowing)
                {
                    patch.WasSeen = true;
                }

                if (patch.SongShowAt > songTime + 0.05)
                {
                    continue;
                }

                var leftView = hudDocking && patch.WasSeen && !centreOnScreen;
                var tooFarOrSmall = false;
                if (hudDocking && patch.WasSeen)
                {
                    var readDistance = Vector3.Distance(cam.transform.position, patch.Position);
                    tooFarOrSmall = HudDockRules.TooFarToRead(readDistance, patch.ScreenShare(cam));
                }

                var hidden = false;
                if (hudDocking && patch.IsShowing && patch.Occlusion.Decided)
                {
                    hidden = patch.Occlusion.Docked;
                }
                else if (occlusionDocking && patch.IsShowing && now >= patch.NextOcclusionCheck)
                {
                    // 1.112.0: keep checking a word that is still clear. A word that is
                    // clear at first can be hidden later by an object in front of it, so
                    // only the dock decision is latched; once hidden it never goes back.
                    // The timer is per word, so the checks are spread over frames.
                    patch.NextOcclusionCheck = now + 0.15;
                    hidden = patch.Occlusion.Consider(TextOccluded(cam, patch));
                }

                if (leftView || hidden || tooFarOrSmall)
                {
                    _dockTargets.Add(patch);
                }
            }

            if (_dockTargets.Count > 0)
            {
                _dockTargets.Sort(DockCompare);
                for (var i = 0; i < _dockTargets.Count; i++)
                {
                    DockPatch(_dockTargets[i], cam, now, songTime);
                }

                _dockTargets.Clear();
            }

            // Always fill the HUD span, even when nothing docked this frame: a word placed
            // after a HUD word can land inside the span and must dock at once.
            FillHudGaps(cam, songTime);
        }

        /// <summary>
        /// Dock one word, and every current-line word between it and the words already on the
        /// HUD, in lyric order, so the HUD stack never has a gap.
        /// </summary>
        private void DockPatch(PaintPatch patch, Camera cam, double now, double songTime)
        {
            if (patch == null || !patch.Active || patch.Docked || !HudDockRules.CanDock(patch.WordsHeld))
            {
                return;
            }

            SyncHudItems();
            if (!HudDockBoard.DockOccurrence(_hudItems, patch.Hud, songTime, _hudChain))
            {
                return;
            }

            DockHudChain(cam, now);
            TrimDocked(patch.LineIndex, songTime, cam, now);
        }

        /// <summary>
        /// Keep the docked words of one line one unbroken block in lyric order. Any active word
        /// that lies between the first and last word on the HUD moves to the HUD too.
        /// </summary>
        private void FillHudGaps(Camera cam, double songTime)
        {
            if (cam == null || _currentLine < 0 || TricksMode)
            {
                return;
            }

            SyncHudItems();
            if (!HudDockBoard.FillGaps(_hudItems, _currentLine, songTime, _hudChain))
            {
                return;
            }

            DockHudChain(cam, _frameNow);
            TrimDocked(_currentLine, songTime, cam, _frameNow);
        }

        private void SyncHudItems()
        {
            _hudItems.Clear();
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null)
                {
                    continue;
                }

                var hud = patch.Hud;
                hud.Line = patch.LineIndex;
                hud.WordStart = patch.LineWordStart;
                hud.WordEnd = patch.LineWordEnd;
                hud.FirstWord = patch.FirstWord;
                hud.ShowAt = patch.SongShowAt;
                hud.Active = patch.Active && patch.Phrase != null && !patch.Fading;
                hud.Fading = patch.Fading;
                hud.Docked = patch.Docked;
                hud.Tag = patch;
                if (hud.Active)
                {
                    _hudItems.Add(hud);
                }
            }
        }

        private void DockHudChain(Camera cam, double now)
        {
            for (var i = 0; i < _hudChain.Count; i++)
            {
                var patch = _hudChain[i].Tag as PaintPatch;
                if (patch != null && patch.Active && !patch.Docked)
                {
                    DockNow(patch, cam, now);
                }
            }

            _hudChain.Clear();
        }

        private void DockNow(PaintPatch patch, Camera cam, double now)
        {
            if (patch == null || !patch.Active || patch.Docked || patch.Phrase == null ||
                !HudDockRules.CanDock(patch.WordsHeld))
            {
                return;
            }

            patch.HudSlot = 0;
            patch.HudRow = 0;
            // 1.108.0: keep the live word at its current alpha and slide it from its wall
            // spot to the HUD slot. The first UpdateDock call next frame moves it a step.
            // 1.109.0: a word behind the camera or too close starts from a visible screen
            // edge with the HUD scale, so the whole flight is seen.
            patch.PrepareHudMesh();

            Vector3 startPosition;
            Quaternion startRotation;
            float startScale;
            if (DockStart(cam, patch, out startPosition, out startRotation, out startScale))
            {
                patch.BeginDock(startPosition, startRotation, startScale);
            }
            else
            {
                patch.BeginDock();
            }
            ReorderDocked(patch.LineIndex);
            AssignHudPlacement(cam, patch);
            Vector3 targetPosition;
            Quaternion targetRotation;
            float targetScale;
            HudPose(cam, patch, out targetPosition, out targetRotation, out targetScale);
        }

        /// <summary>
        /// 1.109.0: a slide starts at the wall pose when that spot is safely in front of the
        /// camera. A spot behind the camera or too close starts at the screen edge, facing
        /// the camera at the HUD size, so the word flies in visibly instead of popping in.
        /// </summary>
        private bool DockStart(Camera cam, PaintPatch patch, out Vector3 position,
            out Quaternion rotation, out float scale)
        {
            position = patch.Position;
            rotation = patch.Rotation;
            scale = patch.RootScale;
            if (cam == null)
            {
                return false;
            }

            var view = cam.WorldToViewportPoint(patch.Position);
            if (!HudDockRules.NeedsEdgeStart(view.z))
            {
                return false;
            }

            var local = cam.transform.InverseTransformPoint(patch.Position);
            double viewportX;
            double viewportY;
            HudDockRules.ScreenEdgeStart(local.x, local.y, out viewportX, out viewportY);
            var distance = (float)HudDockRules.DistanceMetres;
            if (_hudViewHeight <= 0.0001f)
            {
                PrepareHudView(cam);
            }

            scale = (_hudViewHeight * (float)HudDockRules.CapShare) / Mathf.Max(0.02f, patch.CapHeight);
            position = ToUnity(VrRules.HudPoint(ToCore(cam.transform.position),
                ToCore(_hudForward), ToCore(_hudRight), ToCore(_hudUp), _hudTanHalfY, _hudAspect,
                viewportX, viewportY, HudDockRules.DistanceMetres));
            rotation = _hudRotation;
            return true;
        }

        /// <summary>
        /// Keep at most three docked words of one line. Fade the earliest in lyric order
        /// out in place, keep it out of the active HUD layout, then compact the survivors.
        /// </summary>
        private void TrimDocked(int line, double songTime, Camera cam, double now)
        {
            var trimmed = false;
            while (DockedCount(line) > HudDockRules.MaxDockedWordsPerLine)
            {
                var earliest = -1;
                var earliestWord = int.MaxValue;
                var earliestAt = double.MaxValue;
                for (var i = 0; i < _patches.Count; i++)
                {
                    var other = _patches[i];
                    if (other == null || !other.Active || !other.Docked || other.Fading ||
                        other.FadingGhost || other.LineIndex != line)
                    {
                        continue;
                    }

                    // 1.156.13: never trim the word being sung.
                    if (WordReplacementRules.PhraseHoldsSungWord(_dockTrack, line,
                            other.LineWordStart, other.WordsHeld, other.Phrase, songTime))
                    {
                        continue;
                    }

                    if (other.LineWordStart < earliestWord ||
                        (other.LineWordStart == earliestWord && other.SongShowAt < earliestAt))
                    {
                        earliest = i;
                        earliestWord = other.LineWordStart;
                        earliestAt = other.SongShowAt;
                    }
                }

                if (earliest < 0)
                {
                    break;
                }

                // 1.128.0: trim the earliest live docked cue now, without waiting for
                // the line to end, so the HUD never holds more than three words.
                // 1.130.0: fade it out smoothly in place on the game clock, never pop.
                var trim = _patches[earliest];
                trim.Fading = true;
                trim.FadeOutByGame = true;
                trim.ShowAt = now - 10.0;
                trim.Timing = new PatchTiming
                {
                    ShowAt = 0.0,
                    FadeStart = now,
                    HideAt = now + Mathf.Max(0.05f, (float)HudDockRules.TrimFadeSeconds)
                };
                _wordStats.Faded++;
                trimmed = true;
            }

            ReorderDocked(line);

            // 1.130.0: re-layout the remaining HUD words in lyric order with no gap.
            if (trimmed && cam != null && _dockOrder.Count > 0)
            {
                var first = _dockOrder[0];
                first.BeginDock();
                AssignHudPlacement(cam, first);
            }
        }

        /// <summary>
        /// True when more than 35% of the word's text box is hidden by world geometry in
        /// front of it. Sample a grid over the text and raycast from the camera to each point.
        /// </summary>
        private bool TextOccluded(Camera cam, PaintPatch patch)
        {
            var mask = ~0;
            var ui = LayerMask.NameToLayer("UI");
            if (ui >= 0)
            {
                mask &= ~(1 << ui);
            }

            // 1.143.0: Tricks collision boxes sit on layer 2; rays must not see the text itself.
            mask &= ~(1 << TextModes.CollisionLayer);

            _hudOcclusionWorld.Mask = mask;
            var scale = Mathf.Max(0.0001f, patch.RootScale);
            var right = ToCore(patch.Rotation * Vector3.right);
            var up = ToCore(patch.Rotation * Vector3.up);
            var centre = ToCore(patch.TextCentre);
            var width = Mathf.Max(0.05f, patch.PhraseWidth) * scale;
            var rows = Mathf.Max(1, patch.PhraseRows);
            var height = Mathf.Max(patch.CapHeight,
                patch.RowHeight * (rows - 1) + patch.CapHeight) * scale;
            int blocked, total;
            return HudOcclusion.TooOccluded(ToCore(cam.transform.position), centre, right, up,
                width, height, _hudOcclusionWorld, out blocked, out total);
        }

        private sealed class RayHudOcclusion : IHudOcclusion
        {
            public int Mask;

            public bool Blocked(Vec3 from, Vec3 direction, double maxDistance)
            {
                RaycastHit hit;
                return Physics.Raycast(ToUnity(from), ToUnity(direction), out hit,
                    (float)maxDistance, Mask, QueryTriggerInteraction.Ignore);
            }
        }

        /// <summary>
        /// 1.93.0: wrap the docked HUD line left to right inside the safe view margin.
        /// Existing docked words keep their fixed place; only the new word takes the next
        /// slot in the wrapped layout. A single word too wide for a row shrinks to fit.
        /// </summary>
        private void AssignHudPlacement(Camera cam, PaintPatch target)
        {
            if (cam == null || target == null)
            {
                return;
            }

            if (_hudViewHeight <= 0.0001f)
            {
                PrepareHudView(cam);
            }

            // 1.111.0: build the HUD line in lyric order, with the target in its own
            // lyric place. _dockOrder is sorted by lyric order and includes the target.
            _hudLineCount = 0;
            var targetIndex = -1;
            for (var i = 0; i < _dockOrder.Count; i++)
            {
                var patch = _dockOrder[i];
                if (patch == null || !patch.Active || !patch.Docked ||
                    patch.LineIndex != target.LineIndex)
                {
                    continue;
                }

                if (ReferenceEquals(patch, target))
                {
                    targetIndex = _hudLineCount;
                }

                AddHudLineItem(patch);
            }

            if (targetIndex < 0)
            {
                targetIndex = _hudLineCount;
                AddHudLineItem(target);
            }

            for (var i = _hudLineCount; i < _hudLineItems.Count; i++)
            {
                _hudLineItems[i].Text = string.Empty;
            }

            if (_hudLineCount == 0)
            {
                return;
            }

            var viewHeight = _hudViewHeight;
            var aspect = Mathf.Max(0.1f, cam.aspect);
            var plan = HudLineLayout.PlanGroups(_hudLineItems, viewHeight, aspect, _hudPlan);
            if (plan.Count == 0)
            {
                return;
            }

            // 1.161.80: remember the view size this placement was fitted for.
            _hudPlanAspect = aspect;
            _hudPlanViewHeight = viewHeight;

            if (targetIndex < 0 || targetIndex >= plan.Count)
            {
                targetIndex = plan.Count - 1;
            }

            var quad = plan.Items[targetIndex];
            target.HudViewportX = quad.CentreX;
            target.HudViewportY = quad.CentreY;
            target.HudCapShare = quad.CapShare;
            target.HudSlot = targetIndex;
            target.HudRow = quad.Row;
            target.HudPlaced = true;

            // 1.111.0: a late gap word takes its lyric place. Existing HUD words after it
            // move to their new lyric slot so the line reads in order; words before it
            // keep their fixed place.
            for (var i = targetIndex + 1; i < plan.Count && i < _hudLinePatches.Count; i++)
            {
                var patch = _hudLinePatches[i];
                if (patch == null || !patch.Active || !patch.Docked ||
                    patch.LineIndex != target.LineIndex || ReferenceEquals(patch, target))
                {
                    continue;
                }

                var moved = plan.Items[i];
                var changed = Math.Abs(patch.HudViewportX - moved.CentreX) > 1e-6 ||
                              Math.Abs(patch.HudViewportY - moved.CentreY) > 1e-6 ||
                              Math.Abs(patch.HudCapShare - moved.CapShare) > 1e-6;
                if (changed && patch.HudPlaced && patch.DockProgress >= 1f)
                {
                    // 1.115.0: a landed HUD word slides to its new slot instead of snapping.
                    patch.BeginDock();
                }

                patch.HudViewportX = moved.CentreX;
                patch.HudViewportY = moved.CentreY;
                patch.HudCapShare = moved.CapShare;
                patch.HudSlot = i;
                patch.HudRow = moved.Row;
                patch.HudPlaced = true;
            }
        }

        private void AddHudLineItem(PaintPatch patch)
        {
            var cap = Mathf.Max(0.02f, patch.CapHeight);
            var width = Mathf.Max(0.02f, patch.PhraseWidth);
            HudLineItem item;
            if (_hudLineCount < _hudLineItems.Count)
            {
                item = _hudLineItems[_hudLineCount];
            }
            else
            {
                item = new HudLineItem();
                _hudLineItems.Add(item);
            }

            if (_hudLineCount < _hudLinePatches.Count)
            {
                _hudLinePatches[_hudLineCount] = patch;
            }
            else
            {
                _hudLinePatches.Add(patch);
            }

            _hudLineCount++;
            item.Text = patch.Text ?? string.Empty;
            item.WidthPerCap = width / cap;
            item.WordCount = Mathf.Max(1, patch.WordsHeld);
        }

        // 1.156.10: one HUD camera frame per UpdateDock, shared by every docked word.
        // 1.156.15: keep the camera axes and view tangents once, so every HUD point is a
        // fixed world point at the same stereo depth for the left and the right eye.
        private void PrepareHudView(Camera cam)
        {
            var distance = (float)HudDockRules.DistanceMetres;
            var tanHalf = Mathf.Max(0.05f, Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            _hudForward = cam.transform.forward;
            _hudRight = cam.transform.right;
            _hudUp = cam.transform.up;
            _hudTanHalfY = tanHalf;
            _hudAspect = cam.aspect > 0.001f ? cam.aspect : 1f;
            _hudViewHeight = 2f * distance * tanHalf;
            _hudRotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
        }

        private void HudPose(Camera cam, PaintPatch patch, out Vector3 position,
            out Quaternion rotation, out float scale)
        {
            if (_hudViewHeight <= 0.0001f)
            {
                PrepareHudView(cam);
            }

            scale = (_hudViewHeight * (float)patch.HudCapShare) /
                    Mathf.Max(0.02f, patch.CapHeight);
            position = ToUnity(VrRules.HudPoint(ToCore(cam.transform.position),
                ToCore(_hudForward), ToCore(_hudRight), ToCore(_hudUp), _hudTanHalfY, _hudAspect,
                patch.HudViewportX, patch.HudViewportY, HudDockRules.DistanceMetres));
            rotation = _hudRotation;
        }

        /// <summary>
        /// 1.156.15: re-pose every landed HUD word just before the camera renders, after the
        /// headset has supplied this frame's head pose. The dock slide progress is not
        /// advanced here; only the world pose is synced, with no allocation and no material
        /// write. This removes the one-frame HUD lag and jitter in stereo.
        /// </summary>
        public void UpdateHudPose(Camera cam)
        {
            if (!Enabled || cam == null || TricksMode || _currentLine < 0)
            {
                return;
            }

            PrepareHudView(cam);
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null || !patch.Active || !patch.Docked || !patch.HudPlaced)
                {
                    continue;
                }

                Vector3 targetPosition;
                Quaternion targetRotation;
                float targetScale;
                HudPose(cam, patch, out targetPosition, out targetRotation, out targetScale);
                patch.SyncDockPose(targetPosition, targetRotation, targetScale);
            }
        }

        /// <summary>Number of docked words of one line, for the centred lyric-order stack.</summary>
        private int DockedCount(int line)
        {
            var count = 0;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch != null && patch.Docked && !patch.Fading && patch.LineIndex == line)
                {
                    // 1.125.0: count words held, not phrases, so three 3-word cues
                    // cannot fill the HUD with nine words.
                    count += patch.WordsHeld > 0 ? patch.WordsHeld : 1;
                }
            }

            return count;
        }

        /// <summary>Order docked words of a line by where they sit in the lyrics, not by when they left.</summary>
        private void ReorderDocked(int line)
        {
            _dockOrder.Clear();
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch != null && patch.Active && patch.Docked && !patch.Fading &&
                    patch.LineIndex == line)
                {
                    _dockOrder.Add(patch);
                }
            }

            if (_dockOrder.Count == 0)
            {
                return;
            }

            _dockOrder.Sort(DockCompare);
            for (var i = 0; i < _dockOrder.Count; i++)
            {
                if (!_dockOrder[i].HudPlaced)
                {
                    _dockOrder[i].HudSlot = i;
                }
            }
        }

        /// <summary>Turn every world word so its front faces the player. Position and size stay fixed.</summary>
        private void UpdateBillboard(Camera cam)
        {
            if (cam == null)
            {
                return;
            }

            // 1.143.0: Tricks mode keeps every word fixed in the world: nothing follows you.
            if (TricksMode)
            {
                return;
            }

            var camPos = cam.transform.position;
            var camForward = ToCore(cam.transform.forward);
            var camRight = ToCore(cam.transform.right);
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch == null || !patch.Active || patch.Docked || patch.FadingGhost)
                {
                    continue;
                }

                // 1.156.21: floor and ceiling text stays on its plane, the right pose for
                // looking down or up. Every other sign stands upright and faces the player.
                if (string.Equals(patch.SurfaceType, "floor", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(patch.SurfaceType, "ceiling", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // 1.161.16: follow the view's roll as well as its yaw. Keep the heading
                // horizontal and use the same view-up rule as placement, so an upright
                // view matches the old world-up look and an inverted view flips the sign
                // upside down with the view. Flat away keeps the back turned from the
                // player; a sign never shows its back.
                var away = patch.Position - camPos;
                var flatAway = new Vector3(away.x, 0f, away.z);
                if (flatAway.sqrMagnitude < 0.0004f)
                {
                    continue;
                }

                var frame = PlacementMath.Billboard(ToCore(flatAway), camForward, camRight);
                var target = Quaternion.LookRotation(flatAway, ToUnity(frame.Up));
                if (Quaternion.Angle(patch.Rotation, target) > 0.15f)
                {
                    patch.FacePlayer(target);
                }
            }
        }

        /// <summary>The current ranked spots for the next few words, for the control window.</summary>
        public List<string> GradeLines()
        {
            // 1.95.0: the control window calls this while it is open. Mark that it is wanted so
            // the scan only grades and builds grade strings while someone can see them.
            _gradeRequestedAt = _frameNow;
            return _gradeLines;
        }

        /// <summary>Rank every available candidate spot for the next few queued words.</summary>
        private void UpdateGrades(Camera cam, WordQueue queue, LyricTrack track, IWordMeasure measure,
            double now)
        {
            if (now < _nextGradeAt)
            {
                return;
            }

            if (double.IsNegativeInfinity(_gradeRequestedAt) || now - _gradeRequestedAt > 1.0)
            {
                if (_gradeLines.Count > 0)
                {
                    _gradeLines.Clear();
                }

                _grades.Clear();
                return;
            }

            _nextGradeAt = now + 0.25;
            _grades.Clear();
            _gradeLines.Clear();
            if (cam == null || queue == null || queue.Window == null || measure == null ||
                _hits.Count == 0 || queue.Cursor < 0 || queue.Cursor >= queue.Window.Count)
            {
                _gradeLines.Add("No candidate positions in view.");
                return;
            }

            var inputs = _gradeInputs;
            inputs.Clear();
            for (var i = 0; i < _hits.Count; i++)
            {
                var hit = _hits[i];
                var width = Mathf.Max(0.02f, (float)hit.Width);
                var height = Mathf.Max(0.01f, (float)hit.Height);
                var box = BoxFor(cam, hit.Point, hit.Rotation, width * 0.5f, height * 0.5f);
                var overlaps = box.IsEmpty || !ScreenBox.Fits(box, 0.02) || Conflicts(box);
                inputs.Add(new GradeInput
                {
                    Point = ToCore(hit.Point),
                    Score = hit.WordScore,
                    Clear = hit.WordClear,
                    Facing = hit.Facing,
                    Distance = hit.Distance,
                    Width = hit.Width,
                    FreeWidth = hit.FreeWidth > 0.01 ? hit.FreeWidth : hit.Width,
                    CapHeight = hit.CapHeight,
                    BaseHeight = _settings.WordHeight.Value > 0.0001f
                        ? _settings.WordHeight.Value
                        : LetterHeight.Reference,
                    Valid = hit.WordValid && hit.Clear > 0.01f,
                    Overlaps = overlaps,
                    Kind = hit.Kind
                });
            }

            var cursor = queue.Cursor;
            var graded = 0;
            while (cursor < queue.Window.Count && graded < 4)
            {
                var token = queue.Window[cursor];
                cursor++;
                if (string.IsNullOrEmpty(token.Text))
                {
                    continue;
                }

                _grades.Add(PositionGrader.Rank(token.Text, token.Line, measure, inputs, 4));
                graded++;
            }

            _gradeLines.Clear();
            if (_grades.Count > 0)
            {
                var lines = PositionGrader.Lines(_grades);
                for (var i = 0; i < lines.Count; i++)
                {
                    _gradeLines.Add(lines[i]);
                }
            }
        }

        /// <summary>
        /// Spawn a repeated chorus phrase, such as "Pumped Up Kicks", as one large piece in
        /// front of the player. It is fixed in the world; the billboard pass keeps it facing
        /// the player. If the centre is blocked, the phrase falls back to normal word pieces.
        /// </summary>
        private bool TryPlaceChorusPhrase(Camera cam, WordQueue queue, LyricTrack track, int activeLine,
            double now, double songTime, IWordMeasure measure, ref int painted)
        {
            if (RooftopOnly)
            {
                // Rooftop signs never use the air chorus panel; normal floor placement handles cues.
                return false;
            }

            if (cam == null || queue == null || queue.Window == null || measure == null ||
                _chorusWords < ChorusPhrases.MinWords || queue.Cursor < 0 ||
                queue.Cursor + _chorusWords > queue.Window.Count)
            {
                return false;
            }

            var cursor = queue.Cursor;
            var count = _chorusWords;
            var words = _chorusWordScratch;
            words.Clear();
            for (var i = 0; i < count; i++)
            {
                words.Add(queue.Window[cursor + i].Text ?? string.Empty);
            }

            var text = WordSplitter.Join(words, 0, words.Count);
            if (text.Length == 0)
            {
                return false;
            }

            var baseHeight = (float)(_settings.WordHeight.Value > 0.0001f
                ? _settings.WordHeight.Value
                : LetterHeight.Reference);
            var lineSpacing = Mathf.Max((float)LetterRow.MinRowSpacing, _settings.LineSpacing.Value);
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var factor = attempt == 0 ? 1.45f : (attempt == 1 ? 1.15f : 1.0f);
                var distance = attempt == 2 ? 6.0f : 4.5f;
                var cap = baseHeight * factor * (attempt == 2 ? 1.2f : 1.0f);
                var scaled = new ScaledWordMeasure(measure, cap / baseHeight);
                var width = scaled.Measure(text);
                var viewHeight = 2.0f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                var maxWidth = viewHeight * cam.aspect * 0.78;
                if (width > maxWidth && width > 0.001)
                {
                    cap *= (float)(maxWidth / width);
                    scaled = new ScaledWordMeasure(measure, cap / baseHeight);
                    width = scaled.Measure(text);
                }

                var rowHeight = cap * lineSpacing;
                var height = Mathf.Max(rowHeight, cap * 1.25f);
                var rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
                var centre = cam.transform.position + cam.transform.forward * distance +
                             cam.transform.up * (height * 0.15f);
                var page = new TextPage
                {
                    FirstWord = cursor,
                    WordCount = count,
                    FirstLine = queue.Window[cursor].Line,
                    LastLine = queue.Window[cursor].Line
                };
                page.Rows.Add(text);
                page.RowWords.Add(count);
                page.RowWidths.Add(width);
                var box = BoxFor(cam, centre, rotation, Mathf.Max(0.05f, (float)width * 0.5f),
                    Mathf.Max(0.05f, height * 0.5f));
                if (box.IsEmpty || !ScreenBox.Fits(box, 0.03) || Conflicts(box))
                {
                    continue;
                }

                // The chorus phrase sits in open air in front of the player. A wall or floor
                // between the eye and the phrase blocks it, so it falls through to the next
                // attempt or to normal word placement instead of drawing inside geometry.
                if (!LineSpotRules.SightClear(_scanner.WorldFor(cam), ToCore(cam.transform.position),
                        ToCore(centre), ToCore(rotation * Vector3.right),
                        ToCore(rotation * Vector3.up), width, height, 0.02))
                {
                    continue;
                }

                var hit = new SurfaceHit
                {
                    Name = "chorus front",
                    Kind = "chorus front",
                    Point = centre,
                    SurfacePoint = centre,
                    Normal = -cam.transform.forward,
                    Right = cam.transform.right,
                    Up = cam.transform.up,
                    Rotation = rotation,
                    ColliderId = -1200 - attempt,
                    Distance = distance,
                    Along = distance,
                    Facing = 1f,
                    Clear = 1f,
                    Width = width,
                    Height = height,
                    FreeWidth = width,
                    FreeHeight = height,
                    Rows = 1,
                    CapHeight = cap,
                    RowHeight = rowHeight,
                    Score = 1f,
                    ViewX = 0.5f,
                    ViewY = 0.5f,
                    WordValid = true,
                    WordScore = 1.0,
                    WordClear = 1.0,
                    WordSquareness = 1.0,
                    WordEyeLevel = 1.0,
                    WordOverlap = 0.0,
                    AnchorPreferred = true,
                    Fallback = true,
                    FallbackReason = "chorus phrase",
                    PickReason = "chorus phrase in front of the player"
                };
                if (TryPlaceWholeWord(cam, hit, queue.Window[cursor], words[0], queue, track,
                        now, songTime, ref painted, true, page))
                {
                    NoteEvent("Chorus phrase in front: " + (text ?? string.Empty).Length + " chars");
                    return true;
                }
            }

            return false;
        }

        private void UpdateVisibility(Camera cam, double now, double songTime)
        {
            var camPos = cam.transform.position;
            var forward = cam.transform.forward;
            var head = ToCore(camPos);
            var camRight = ToCore(cam.transform.right);
            var forwardCore = ToCore(forward);
            var tricks = TricksMode;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                // 1.156.10: a docked word skips the near-plane and comfort maths entirely.
                // 1.109.0: the near-plane and comfort guards must not fade it out on the
                // way and make it pop back in at the HUD.
                if (patch.Docked)
                {
                    patch.SetComfortAlpha(1f);
                    patch.SetDistanceAlpha(1f);
                    continue;
                }

                var pieceRight = patch.Rotation * Vector3.right;
                var pieceUp = patch.Rotation * Vector3.up;
                var pieceAway = patch.Rotation * Vector3.forward;
                var centre = ToCore(patch.TextCentre);
                var pieceRightCore = ToCore(pieceRight);
                var pieceUpCore = ToCore(pieceUp);
                var pieceAwayCore = ToCore(pieceAway);
                var rootScale = Mathf.Max(0.0001f, patch.RootScale);
                var halfW = Mathf.Max(0.05f, patch.PhraseWidth) * 0.5f * rootScale;
                var halfH = Mathf.Max(0.05f, patch.RowHeight * Mathf.Max(1, patch.PhraseRows)) * 0.5f * rootScale;

                // Stereo: the piece keeps one world transform for both eyes. This check uses the
                // two 32 mm eye offsets only to test clearance and comfort; it never moves or
                // turns the piece for either eye.

                var nearClear = VrRules.BothEyesClearNearPlane(head, forwardCore, camRight, cam.nearClipPlane,
                    centre, pieceRightCore, pieceUpCore, pieceAwayCore, halfW, halfH,
                    VrRules.PieceHalfThicknessMetres);
                double comfort;
                if (tricks)
                {
                    // 1.143.4: Tricks words placed outside the near zone fade away when the
                    // drone gets close from any direction, including from above or below, so
                    // they never block the flight path and you can do tricks through the spot.
                    // A close backup word arms once the drone has been outside the near zone.
                    var nearPiece = VrRules.NearestEyeDistance(head, camRight, centre,
                        pieceRightCore, pieceUpCore, halfW, halfH);
                    // 1.153.0: one nearest-eye distance serves both the comfort and near fade.
                    comfort = VrRules.ComfortAlpha(nearPiece);
                    patch.TricksNearFade = TextModes.TricksNearFadeArmed(patch.TricksNearFade, nearPiece);
                    var nearTarget = TextModes.TricksNearTargetAlpha(nearPiece, patch.TricksNearFade);
                    patch.TricksNearShown = (float)TextModes.TricksStepNearAlpha(patch.TricksNearShown,
                        nearTarget, _hitchFrame, _frameSeconds);
                    comfort = TextModes.TricksComfortAlpha(comfort, patch.TricksNearShown);
                }
                else
                {
                    comfort = VrRules.ComfortAlphaForEyes(head, camRight, centre, pieceRightCore,
                        pieceUpCore, halfW, halfH);
                    if (patch.TricksNearShown != 1f)
                    {
                        // 1.143.5: a word seen in Normal mode starts at full near alpha when the
                        // mode is switched back to Tricks, so it never appears from a stale fade.
                        patch.TricksNearShown = 1f;
                    }
                }

                patch.SetComfortAlpha((float)(nearClear ? comfort : 0.0));
                // Far words keep their brightness at every distance in reach.
                patch.SetDistanceAlpha(1f);
            }

            TrackOverlap(cam);
            ApplyOverlapGuard(cam);
        }

        /// <summary>Never show two pieces of text over each other. A newer piece wins.</summary>
        private void ApplyOverlapGuard(Camera cam)
        {
            var count = _patches.Count;
            if (cam == null || count == 0)
            {
                return;
            }

            if (count > _overlapHidden.Length)
            {
                _overlapHidden = new bool[count + 4];
            }

            // 1.156.10: reuse the once-per-frame projections from TrackOverlap instead of
            // projecting every piece a second time with BoxFor. Docked words are still
            // skipped here; their boxes can be ignored.
            for (var i = 0; i < count; i++)
            {
                _overlapHidden[i] = false;
            }

            for (var i = 0; i < count; i++)
            {
                var a = _patches[i];
                if (a == null || !a.Active || a.Docked || a.FadingGhost || _trackBoxes[i].IsEmpty)
                {
                    continue;
                }

                for (var j = i + 1; j < count; j++)
                {
                    var b = _patches[j];
                    if (b == null || !b.Active || b.Docked || b.FadingGhost || _trackBoxes[j].IsEmpty ||
                        !ScreenBox.Overlaps(_trackBoxes[i], _trackBoxes[j], 0.02))
                    {
                        continue;
                    }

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
                var patch = _patches[i];
                var target = patch.Docked ? 1f : (_overlapHidden[i] ? 0f : 1f);
                // 1.154.0: fade the overlap guard on the shared frame clock, so a hidden word
                // goes out quietly and a cleared overlap comes back, with no pop and no hitch jump.
                var shown = patch.Docked
                    ? 1f
                    : (float)SmoothFrameClock.StepFade(patch.OverlapShown, target, _hitchFrame,
                        _frameSeconds, OverlapGuardRules.FadeSeconds);
                patch.OverlapShown = shown;
                patch.SetOverlapAlpha(patch.Docked ? 1f : shown);
            }
        }

        /// <summary>Choose the starting level for a new piece from its spot and size.</summary>
        private WordLodLevel LodFor(Vector3 point, float capHeight, Quaternion rotation)
        {
            if (_frameCamera == null)
            {
                return WordLodLevel.Close;
            }

            var distance = Vector3.Distance(_frameCamera.transform.position, point);
            var share = ScreenShareFor(_frameCamera, point, capHeight, rotation);
            return WordLod.Choose(distance, share, WordLodLevel.Close);
        }

        private static double ScreenShareFor(Camera cam, Vector3 centre, float capHeight, Quaternion rotation)
        {
            if (cam == null)
            {
                return 0.0;
            }

            var up = rotation * Vector3.up * (Mathf.Max(0.02f, capHeight) * 0.5f);
            var a = cam.WorldToViewportPoint(centre - up);
            var b = cam.WorldToViewportPoint(centre + up);
            if (a.z <= 0.01f || b.z <= 0.01f)
            {
                return 0.0;
            }

            return System.Math.Abs(b.y - a.y);
        }

        /// <summary>
        /// 1.142.0: true when any of these words is still on screen, so it must not be placed
        /// a second time. The placed ledger alone can forget a word after a nudge or align
        /// while the old piece is still fading. The piece being replaced is not counted.
        /// </summary>
        private bool KeysLive(long[] keys)
        {
            if (keys == null || keys.Length == 0)
            {
                return false;
            }

            for (var p = 0; p < _patches.Count; p++)
            {
                var patch = _patches[p];
                if (patch == null || !patch.Active || ReferenceEquals(patch, _replacementSource))
                {
                    continue;
                }

                var held = patch.WordKeys;
                if (held == null)
                {
                    continue;
                }

                for (var i = 0; i < keys.Length; i++)
                {
                    for (var k = 0; k < held.Length; k++)
                    {
                        if (held[k] == keys[i])
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>Move a piece to its new level; at most two level builds run in one frame.</summary>
        private void UpdateWordLod(Camera cam)
        {
            var camPos = cam.transform.position;
            for (var i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (!patch.Active || !patch.IsVisible || patch.Docked || patch.FadingGhost ||
                    patch.Phrase == null)
                {
                    continue;
                }

                var distance = Vector3.Distance(camPos, patch.Position);
                patch.SetViewDistance(distance);
                if (!_meshBudget.CanBuild)
                {
                    continue;
                }

                // 1.156.10: gate on the fade inside TryUpdateLod before ScreenShare projects the word.
                if (patch.TryUpdateLod(cam, distance, _lodBudget))
                {
                    // 1.142.0: a level rebuild uses the one word mesh build slot of this frame.
                    _meshBudget.TryBeginBuild();
                }
            }
        }

        private PaintPatch Rent()
        {
            if (_spare.Count > 0)
            {
                var last = _spare.Count - 1;
                var patch = _spare[last];
                _spare.RemoveAt(last);
                return patch;
            }

            return new PaintPatch(_rig, _holder, "LiftoffLyrics.Patch" + _created++, _settings, _workshop);
        }

        /// <summary>1.150.0: keep the spare pool at the current mode's cap, not an old larger one.</summary>
        private void TrimSpare()
        {
            var cap = MaxSurfaces + 2;
            for (var i = _spare.Count - 1; i >= cap; i--)
            {
                var patch = _spare[i];
                _spare.RemoveAt(i);
                if (patch != null && patch.IsAlive)
                {
                    patch.Dispose();
                }
            }
        }

        /// <summary>
        /// Start the reference's early removal: a visible piece keeps its whole fade (1.2 s),
        /// and is retired when its alpha reaches zero. If its normal fade would end sooner,
        /// that sooner fade stays; Lyrical's `retire` only ever moves the end earlier.
        /// </summary>
        private void RetireSoon(int index, double songTime, double seconds)
        {
            // 1.143.0: Tricks mode words keep their full 10 s and fade only on their own timing.
            if (TricksMode)
            {
                return;
            }

            var patch = _patches[index];
            if (patch.Fading || LineLife.InOwnTime(patch.Timing, songTime))
            {
                // Never take a line down in the middle of its own time unless a new cue
                // needs the room.
                return;
            }

            patch.Fading = true;
            patch.FadeOutByGame = false;
            _wordStats.Faded++;
            var fade = Mathf.Max(0.05f, (float)seconds);
            var end = System.Math.Max(songTime, patch.SongShowAt) + fade;
            // 1.86.0: never move HideAt earlier than the word's own fade end. A word may
            // only be removed after its own time and fade have ended.
            if (patch.Timing.HideAt <= 0.0)
            {
                patch.Timing = new PatchTiming
                {
                    ShowAt = patch.Timing.ShowAt,
                    FadeStart = songTime,
                    HideAt = end
                };
            }
        }

        private void Retire(int index)
        {
            var patch = _patches[index];
            if (patch.InWindow)
            {
                _window.Remove(patch.WordKey);
                patch.InWindow = false;
            }

            _placed.Forget(patch.WordKeys);
            for (var l = _letters.Count - 1; l >= 0; l--)
            {
                if (ReferenceEquals(_letters[l].Owner, patch))
                {
                    _letters.RemoveAt(l);
                }
            }

            _patches.RemoveAt(index);
            if (ReferenceEquals(patch, _lastPlacedPatch))
            {
                _lastPlacedPatch = null;
            }

            if (ReferenceEquals(patch, _mostRecentPatch))
            {
                _mostRecentPatch = null;
            }

            // 1.84.0: a retired phrase cannot anchor the next one.
            if (ReferenceEquals(patch, _pageAnchorPatch))
            {
                _pageAnchor = new PhrasePageAnchor();
                _pageAnchorPatch = null;
            }

            // 1.83.0: a spot is free again only after its word has fully faded and retired.
            // Ask for a fresh scan so the freed spot can be chosen right away.
            _schedule.Invalidate();
            patch.Release();

            if (_penSurface != 0 && !PageAlive(_penSurface))
            {
                _penSurface = 0;
            }

            // The page wall is gone when no piece stands on it any more.
            if (_pageSurface != 0 && !PageAlive(_pageSurface))
            {
                _pageSurface = 0;
            }

            if (_spare.Count < MaxSurfaces + 2)
            {
                _spare.Add(patch);
            }
            else if (patch.IsAlive)
            {
                patch.Dispose();
            }

            // 1.150.0: if the mode changed and the cap is smaller than the old spare pool,
            // release the extra pooled patches and their signs now.
            TrimSpare();

            // 1.88.0: after the last phrase retires, no stale spot, box, HUD item or
            // last-patch reference may stay behind. The spare pool stays bounded.
            if (_patches.Count == 0)
            {
                ClearEmptyState();
            }
        }

        /// <summary>Clear per-song lists that only make sense while a phrase is up.</summary>
        private void ClearEmptyState()
        {
            _taken.Clear();
            _boxes.Clear();
            _wordShapes.Clear();
            _hudItems.Clear();
            _hudChain.Clear();
            _dockTargets.Clear();
            _lastPlacedPatch = null;
            _pageAnchor = new PhrasePageAnchor();
            _pageAnchorPatch = null;
        }
    }
}
