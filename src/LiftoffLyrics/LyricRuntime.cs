using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using BepInEx.Logging;
using LiftoffLyrics.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiftoffLyrics
{
    /// <summary>
    /// The conductor's hands: reads the keys, polls the media watcher, hands the words to
    /// the surface painter, the on-screen view and the midair gates. One Update per frame,
    /// no allocation in the steady state. All the "which song, which time" logic lives in
    /// LyricConductor, so it can be tested without the game.
    /// </summary>
    public sealed class LyricRuntime : MonoBehaviour, SettingsMenu.IHost
    {
        private Settings _settings;
        private ManualLogSource _log;
        private LyricLibrary _library;
        private MediaSource _media;
        private LocalMusic _music;

        public LocalMusic Music
        {
            get { return _music; }
        }
        private LyricFetcher _fetcher;
        private TextRig _rig;
        private NeonWorkshop _workshop;
        private SurfacePainter _painter;
        private OsdView _osd;
        private MidairView _midair;
        private PresetController _presets;
        private FlatTagView _flat;
        private GameObject _holder;
        private Camera _cam;

        private readonly LyricConductor _conductor = new LyricConductor();

        private LyricTrack _manualTrack;
        private string _manualKey = string.Empty;
        private bool _manualLyricChoice;
        private NudgeFile _nudges;
        private bool _timingMemoryAttached;
        private string _alignedKey = string.Empty;
        private SongStore _songs;
        private Color? _songColour;
        private int _colourIndex = -1;
        private WorldStyle _normalStyle = WorldStyle.Led;
        private string _loggedMode = string.Empty;
        private string _loggedPositionNote = string.Empty;
        private string _lyricPath = string.Empty;
        private string _loggedSong = string.Empty;
        private bool _paintOn;
        private bool _osdOn;
        private bool _midairOn;
        private bool _placementDebugOn;
        private bool _wordsCut;

        // The meter counts only the mod's own work: Update (keys, placement math, material
        // and layer updates) and the OnGUI draw submission. Two meters keep the words-on
        // and words-off states apart so one report file can show both.
        private static readonly double CostMsPerTick = 1000.0 / Stopwatch.Frequency;
        private readonly FrameCostTracker _cost = new FrameCostTracker();
        private readonly FrameProfiler _profiler = new FrameProfiler();
        private readonly FrameRateMeter _frameRate = new FrameRateMeter();
        private readonly DiagnosticTimer _diagnostic = new DiagnosticTimer();
        private readonly StageCostProfiler _stages = new StageCostProfiler();
        private readonly ClosedUiCostMeter _closedUi = new ClosedUiCostMeter();
        private WorldStyle _style = WorldStyle.Led;

        /// <summary>1.158.0: the sign style the live words were built with, to catch a config edit.</summary>
        private string _appliedSignStyle = string.Empty;
        private bool _noCameraLogged;
        private bool _ready;
        private bool _failed;

        private readonly FaultGuard _guard = new FaultGuard();
        private readonly FaultIsolation _isolation = new FaultIsolation();
        private Action _stepScene;
        private Action _stepDiagnostic;
        private Action _stepProfile;
        private Action _stepReportKey;
        private Action _stepWindowCursor;
        private Action _stepProofKey;
        private Action _stepOffsets;
        private Action _stepDrawCount;
        private Action _stepNotices;
        private Action _stepControl;
        private AutoRefreshWatcher _autoRefresh;
        private Action _stepSongClock;
        private Action _stepMediaPoll;
        private Action<string> _controlNote;
        private Func<ControlStatus> _buildControlStatus;
        private Func<ControlCommand, bool> _applyControlCommand;
        private double _nextOffsetCheck;
        private double _nextLyricRetry;
        private string _lastQuietLyricWhy;
        private string _faultStack = string.Empty;
        private string _lastFaultPart = string.Empty;
        private string _lastFaultMessage = string.Empty;
        private ReportWriter _report;
        private RunReportWriter _runReport;
        private RunStateWriter _stateReport;
        private BugReportWriter _bugReport;
        private readonly ReportEventRing _events = new ReportEventRing();
        private bool _firstRunReportDone;
        private bool _quitReportDone;
        private string _lastProblem;
        private double _startedAt;
        private double _nextPanelCheck;
        private SettingsMenu _menu;
        private MouseWindow _mouseWindow;
        private ControlBridge _controlBridge;
        private bool _windowCursorSaved;
        private bool _windowCursorVisible;
        private CursorLockMode _windowLockState;
        private SongFinder _finder;
        private readonly SongPickerState _songPicker = new SongPickerState();
        private SongCatalogLoader _songCatalog;
        private List<SongInfo> _pickerAppliedSongs;
        private bool _pickerMemoryApplied;
        private bool _pickerStickUnavailable;
        private Action _stepSongPicker;
        private readonly List<PanelLine> _panelLines = new List<PanelLine>(PanelText.MaxLines);
        private double _nextPanelAt;
        private double _nextProblemAt;
        private string[] _placementDebugLines = new string[0];
        private readonly List<string> _placementDebugList = new List<string>(40);
        private double _nextPlacementDebugAt;
        private bool _keySeen;
        private bool _panelOn;
        private readonly StatusCardState _statusCard = new StatusCardState();
        private string[] _statusCardLines = new string[0];
        private readonly QuietSession _quietState = new QuietSession();
        private bool _quietWhilePausedOn;
        private bool _quietNow;
        private bool _holdFinishedLinesOn;
        private bool _probeRequested;
        private bool _panelChecked;
        private bool _panelStays;
        private double _panelFrom;
        private float _panelAlpha;
        private List<string> _configNotes = new List<string>(0);
        private string _lyricSource = string.Empty;
        private string _lyricFit = string.Empty;
        private string _lyricMatchReason = string.Empty;
        private readonly HashSet<string> _badLyricFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<LyricChoice> _lyricChoices = new List<LyricChoice>(8);
        private int _lyricChoiceIndex = -1;
        private string _bloomText = string.Empty;
        private Plugin _plugin;

        private double _now;
        private Action _stepKeys;
        private Action _stepMedia;
        private Action _stepLookups;
        private Action _stepNeon;
        private Action _stepOsd;
        private Action _stepCanvasWords;
        private Action _stepPaint;
        private Action _stepPrediction;
        private Action _stepPlace;
        private PredictionRuntime _prediction;
        private Action _stepSpotMemory;
        private SpotMemory _spots;
        private Action _stepSongLookMemory;
        private SongLookMemory _lookMemory;
        private bool _rememberSongLookOn;
        private string _appliedLookKey = string.Empty;
        private bool _lookPresetFromMemory;
        private bool _lookScaleFromMemory;
        private bool _lookDistanceFromMemory;
        private Action _stepNextLinePreview;
        private NextLinePreviewRuntime _nextLinePreview;
        private bool _nextLinePreviewOn;
        private bool _ghostOn;
        private Action _stepGates;
        private Action _stepReport;
        private Camera _preCullCamera;
        private bool _preCullHooked;
        private Action _stepCamera;
        private Action _stepShutdown;
        private bool _shutdownDone;
        private bool _configSaveWarned;
        private bool _settingsSaved = true;
        private string _settingsSaveError = string.Empty;

        private string _lastHold = string.Empty;
        private double _holdSince = -1.0;
        private double _emptySince = -1.0;
        private string _wordsWhere = string.Empty;
        private readonly WordsWhereState _wordsWhereState = new WordsWhereState();

        private double _nextCameraPoll;
        private double _nextMediaPoll;
        private double _fitDurationTried = -1.0;
        private double _nextResultPoll;
        private double _hintUntil;
        private double _lastDuration;
        private string _lyricsWhy;
        private string _lookupProblem;
        private bool _nextFileHeld;
        private bool _nextFileLongDone;
        private double _nextFileDownAt;
        private double _lastNextFileTapAt = -10.0;
        private double _paintStateAt;
        private bool _camerasLogged;
        private int _cueLine = -1;
        private double _cueSongTime;
        private string _hintText = string.Empty;
        private string _lastError = string.Empty;
        private string _noticeKey = string.Empty;
        private int _shownWatcherProblem;
        private bool _tapHintShown;
        private string _noMatchLoggedKey = string.Empty;
        private string _closestLyrics = string.Empty;

        // 1.39.0 optional parts and no-patch polling route.
        private GameHooks _hooks;
        private readonly List<HookCheckResult> _hookChecks = new List<HookCheckResult>();
        private bool _useCameraHook;
        private readonly PollingRoute<Camera> _pollCamera = new PollingRoute<Camera>(UsableCamera);
        private readonly FailsafeTimer _failsafe = new FailsafeTimer();
        private NowPlayingSnapshot _externalSnapshot = new NowPlayingSnapshot();
        private NowPlayingSnapshot _localSnapshot = new NowPlayingSnapshot();
        private bool _localReady;
        private bool _localPlaying;
        private double _nextMusicPoll;
        private double _nextSongPoll;
        private Action _stepMusic;
        private Action _stepSong;
        private Action _stepCameraPoll;
        private Action _stepFailsafe;
        private Action _stepSelfTest;
        private Action _stepPlacementSelfTest;
        private Action _stepProof;
        private readonly SceneWatch _sceneWatch = new SceneWatch();
        private bool _sceneResetBusy;

        // 1.41.0: one run tells us everything.
        private SelfTestView _selfTest;
        private readonly PlacementSelfTestScreen _placementSelfTest = new PlacementSelfTestScreen();
        private SelfTestReportWriter _placementSelfTestWriter;

        // 1.42.0: the Canvas fallback words and its own start guard.
        private CanvasWordsView _canvasWords;
        private bool _canvasWordsFailed;

        // 1.44.0: one key measures 120 idle frames, runs the demo and writes the nine-line proof.
        private ProofReportWriter _proofWriter;
        private readonly ProofSession _proofSession = new ProofSession();
        private readonly List<DemoWord> _demoDue = new List<DemoWord>(4);
        private DemoView _demoView;
        private bool _proofRunning;
        private string _proofResultLine = string.Empty;
        private double _proofResultUntil;
        private List<string> _lastProofLines = new List<string>(0);
        private string _lyricOrigin = StateLyricSources.None;
        private bool _onlineDeliveryActive;
        private int _drawLastFrame;
        private long _drawTotal;
        private double _lastDrawTime = -1.0;
        private double _lastDrawDistance = -1.0;
        private string _stallLine = string.Empty;

        /// <summary>One set that can carry the song, and how its length compares with the track.</summary>
        private sealed class LyricChoice
        {
            public LyricCandidate Record;
            public LyricTrack Track;
            public LyricFit Fit;
            public bool Local;
        }

        public void Initialise(Plugin plugin, Settings settings, ManualLogSource log)
        {
            _settings = settings;
            _log = log;
            _plugin = plugin;
            _appliedSignStyle = SignStyles.Name(_settings.SignStyleNow);
            if (_settings.SignStyleName != null)
            {
                // 1.158.0: an edit of the sign style in the config file or the BepInEx
                // config manager applies live, the same way sign_style from the companion
                // app and the F6 word style key do.
                _settings.SignStyleName.SettingChanged += OnSignStyleSettingChanged;
            }

            _guard.OnFault = OnFault;
            _guard.OnFaultDetail = OnFaultDetail;
            _isolation.OnWarning = line => SafeLogWarning(line);
            _isolation.OnFault = OnIsolationFault;
            _isolation.OnDisabled = OnIsolationDisabled;

            // Every setting is put back inside a sane range before anything uses it. A fault
            // in the config check must not stop the runtime from starting.
            try
            {
                _configNotes = SettingsCheck.Apply(settings, log);
            }
            catch (Exception exception)
            {
                _configNotes = new List<string>(0);
                _guard.Trip(Parts.Keys, "config check failed: " + OneLine(exception.Message));
            }

            // 1.156.19: write cleaned, clamped and migrated values back at once.
            SaveConfig();

            try
            {
                var reportFolder = string.IsNullOrEmpty(plugin.GameRoot)
                    ? plugin.PluginFolder
                    : plugin.GameRoot;
                _runReport = new RunReportWriter(reportFolder);
                _stateReport = new RunStateWriter(reportFolder);
                _proofWriter = new ProofReportWriter(reportFolder);
                _bugReport = new BugReportWriter(plugin.PluginFolder);
                _placementSelfTestWriter = new SelfTestReportWriter(plugin.PluginFolder);
            }
            catch (Exception exception)
            {
                _runReport = null;
                _stateReport = null;
                _proofWriter = null;
                _bugReport = null;
                _placementSelfTestWriter = null;
                _guard.Trip(Parts.Report, "run report folder failed: " + OneLine(exception.Message));
            }

            try
            {
                _report = new ReportWriter(plugin.PluginFolder,
                    Plugin.PluginName + " " + Plugin.PluginVersion +
                    " - first run report (written in place, once a second for the first ten seconds)",
                    "Rollback: delete this folder and unzip the last LiftoffLyrics zip in its place. " +
                    "To remove the mod, move the whole plugin folder out of BepInEx\\plugins.",
                    line => SafeLogWarning(line));
            }
            catch (Exception exception)
            {
                _report = null;
                _guard.Trip(Parts.Report, "first run report failed: " + OneLine(exception.Message));
            }

            try
            {
                _menu = new SettingsMenu(settings, this);
            }
            catch (Exception exception)
            {
                _menu = null;
                _guard.Trip(Parts.Panel, "settings menu failed: " + OneLine(exception.Message));
            }

            try
            {
                _mouseWindow = new MouseWindow(settings, this, this);
            }
            catch (Exception exception)
            {
                _mouseWindow = null;
                _guard.Trip(Parts.Panel, "mouse control window failed: " + OneLine(exception.Message));
            }

            try
            {
                _controlBridge = new ControlBridge(plugin.PluginFolder);
            }
            catch (Exception exception)
            {
                _controlBridge = null;
                SafeLogWarning("Control bridge could not start: " + OneLine(exception.Message));
            }

            try
            {
                // 1.161.16: one background worker watches the current song's files.
                // No file work runs on the game frame.
                _autoRefresh = new AutoRefreshWatcher();
                _autoRefresh.Start();
            }
            catch (Exception exception)
            {
                _autoRefresh = null;
                SafeLogWarning("Auto refresh could not start: " + OneLine(exception.Message));
            }

            _stepScene = StepScene;
            _stepDiagnostic = StepDiagnosticFrame;
            _stepProfile = RecordFrameProfile;
            _stepReportKey = StepReportKey;
            _stepWindowCursor = ApplyWindowCursor;
            _stepProofKey = StepProofKey;
            _stepOffsets = StepOffsets;
            _stepDrawCount = UpdateDrawCount;
            _stepNotices = StepNotices;
            _stepControl = StepControl;
            _stepSongClock = StepSongClock;
            _stepMediaPoll = StepMediaPoll;
            _controlNote = SafeLogWarning;
            _buildControlStatus = BuildControlStatus;
            _applyControlCommand = ApplyControlCommand;
            _stepKeys = StepKeys;
            _stepMedia = StepMedia;
            _stepMusic = StepMusic;
            _stepSongPicker = StepSongPicker;
            _stepSong = StepSong;
            _stepLookups = StepLookups;
            _stepNeon = StepNeon;
            _stepOsd = StepOsd;
            _stepCanvasWords = StepCanvasWords;
            _stepPaint = StepPaint;
            _stepPrediction = StepPrediction;
            _stepSpotMemory = StepSpotMemory;
            _stepSongLookMemory = StepSongLookMemory;
            _stepNextLinePreview = StepNextLinePreview;
            _stepPlace = StepPlace;
            _stepGates = StepGates;
            _stepReport = StepReport;
            _stepCamera = StepCamera;
            _stepCameraPoll = StepCameraPoll;
            _stepShutdown = Shutdown;
            _stepFailsafe = StepFailsafe;
            _stepSelfTest = StepSelfTest;
            _stepPlacementSelfTest = StepPlacementSelfTest;
            _stepProof = StepProof;

            // One fault in the start-up turns the start-up off and says so; the game runs.
            _guard.Run(Parts.Start, StartUp);
        }

        /// <summary>
        /// Each optional part starts in its own guard. A missing file, a missing shader or a
        /// throw in one part turns only that part off; the game, the panel and the other
        /// parts keep going.
        /// </summary>
        private void StartUp()
        {
            _startedAt = Time.time;
            _ready = true;
            _stepShutdown = Shutdown;

            _guard.Note(Parts.Keys, "on (keyboard; Numpad 5 panel)");
            _guard.Note(Parts.Panel, "on (Numpad 5 corner panel)");
            _guard.Note(Parts.Report, _runReport != null
                ? "on (" + _runReport.PathName + " and " + (_stateReport != null ? _stateReport.PathName : "no state writer") + ")"
                : "off: no report writer");
            _guard.Note(Parts.Cost, "on (600-frame own-work meter)");
            _guard.Note(Parts.Failsafe, "on (30 s after a song is detected)");
            _guard.Note(Parts.Proof, "ready (" + KeyName(_settings.KeyProof.Value) + " runs 120 idle frames and the 12 s demo)");

            MigrateLegacyLayout();
            InitHolder();
            InitHooks();
            InitShader();
            InitLibrary();
            InitLookup();
            InitNeon();
            ConfigureConductor();
            InitWorld();
            InitHudPreCull();
            HookSceneLoaded();
            InitSelfTest();
            InitMusic();
            InitMedia();
            InitMemory();
            LogStartup();

            _guard.Note(Parts.Start, "on (startup complete)");
            _guard.Note(Parts.Update, "on (frame loop; no throws)");
            _guard.Note(Parts.Song, "on (song poll at the poll rate; own clock each frame)");
            _guard.Note(Parts.Place, "on (words place each frame)");
            _guard.Note(Parts.Shutdown, "on (not shut down yet)");
            if (_plugin != null && !string.IsNullOrEmpty(_plugin.SettingsLoadNote))
            {
                RecordEvent(_plugin.SettingsLoadNote);
            }

            RecordEvent("Plugin started: style " + WorldStyles.Name(_style) +
                        ", size " + (_presets != null ? _presets.Label : "none"));
        }

        /// <summary>
        /// 1.156.39: move old default folders and old cache/emph names once before the
        /// library, lookup and song memory read them. A fault logs one line and never
        /// stops startup.
        /// </summary>
        private void MigrateLegacyLayout()
        {
            try
            {
                if (_plugin == null || _settings == null)
                {
                    return;
                }

                var result = LegacyLayout.Migrate(_plugin.PluginFolder, _settings.LyricsFolderPath,
                    _settings.CacheFolderPath, _settings.SongFolderPath);
                if (!string.IsNullOrEmpty(result.Message))
                {
                    SafeLogWarning(result.Message);
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Layout: old layout migration could not run (" + OneLine(exception.Message) +
                               "); no file was removed.");
            }
        }

        private void InitHolder()
        {
            try
            {
                _holder = new GameObject("LiftoffLyrics.World");
                DontDestroyOnLoad(_holder);
                _holder.hideFlags = HideFlags.HideAndDontSave;
            }
            catch (Exception exception)
            {
                _holder = null;
                _log.Warn("World holder could not be made: " + exception.Message);
            }
        }

        private void InitHooks()
        {
            _useCameraHook = false;
            _hookChecks.Clear();
            var requested = _settings != null && _settings.UseHarmonyHooks.Value;

            try
            {
                _hooks = new GameHooks(SafeLogInfo);
                _hooks.CameraSeen = OnHookedCamera;
                // Polling is the default. Harmony is only asked for when the config enables
                // it; Install still runs the self-check and patches only when every target
                // reports PASS, all or nothing.
                _hooks.Install(requested);
                if (_hooks.Checks != null && _hooks.Checks.Count > 0)
                {
                    _hookChecks.AddRange(_hooks.Checks);
                }

                _useCameraHook = _hooks.Patched;
                if (_hooks.Patched || !requested)
                {
                    _guard.Note(Parts.Hooks, _hooks.StatusLine);
                }
                else
                {
                    _guard.Trip(Parts.Hooks, _hooks.StatusLine);
                }
            }
            catch (Exception exception)
            {
                _useCameraHook = false;
                if (_hookChecks.Count == 0)
                {
                    try
                    {
                        _hookChecks.AddRange(SelfCheckHooks());
                        for (var i = 0; i < _hookChecks.Count; i++)
                        {
                            SafeLogInfo(_hookChecks[i].Line);
                        }
                    }
                    catch (Exception checkException)
                    {
                        SafeLogWarning("Hook self-check failed: " + checkException.Message);
                    }
                }

                if (requested)
                {
                    _guard.Trip(Parts.Hooks, "hook setup failed: " + OneLine(exception.Message) +
                                             "; polling path active");
                }
                else
                {
                    _guard.Note(Parts.Hooks, "polling path active (hook check failed: " +
                                             OneLine(exception.Message) + ")");
                }
            }

            _guard.Note(Parts.Camera, _useCameraHook
                ? "Harmony camera hook (pre-cull/pre-render)"
                : "polling Camera.main in Update (no patches)");
        }

        private static List<HookCheckResult> SelfCheckHooks()
        {
            var assemblies = new List<System.Reflection.Assembly>();
            try
            {
                var loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (var i = 0; i < loaded.Length; i++)
                {
                    if (loaded[i] != null && !assemblies.Contains(loaded[i]))
                    {
                        assemblies.Add(loaded[i]);
                    }
                }

                var cameraAssembly = typeof(Camera).Assembly;
                if (!assemblies.Contains(cameraAssembly))
                {
                    assemblies.Add(cameraAssembly);
                }
            }
            catch (Exception)
            {
                // The check looks at whatever assemblies are loaded.
            }

            return HookSelfCheck.Run(HookTargets.All(), assemblies);
        }

        private void InitShader()
        {
            _guard.Run(Parts.Shader, () =>
            {
                if (_holder == null)
                {
                    throw new InvalidOperationException("the world holder is not available");
                }

                var rig = new TextRig(_settings, _holder.transform, line => SafeLogInfo(line), _plugin.PluginFolder);
                _rig = rig;
                if (rig.Unavailable)
                {
                    _guard.Trip(Parts.Shader, "no usable text library: " + OneLine(rig.Fault) +
                                               "; neon letters are used");
                    return;
                }

                if (_settings.UseCustomShader.Value && rig.ShaderPath != "bundle")
                {
                    _guard.Trip(Parts.Shader, "custom shader bundle not loaded: " + OneLine(rig.ShaderDetail) +
                                               "; built-in TextMeshPro path keeps working");
                    return;
                }

                _guard.Note(Parts.Shader, rig.ShaderPath + " (" + rig.ShaderDetail + ")");
            });
        }

        private void InitLibrary()
        {
            try
            {
                try
                {
                    Directory.CreateDirectory(_settings.LyricsFolderPath);
                }
                catch (Exception exception)
                {
                    // A missing or read-only folder is retried. The library still starts and
                    // its next refresh or song retry picks the folder up when it is back.
                    _isolation.Report(Parts.Library, exception, _now);
                }

                var library = new LyricLibrary(_settings.LyricsFolderPath, _settings.SongFolderPath)
                {
                    PlainLineSeconds = _settings.PlainLineSeconds.Value,
                    Log = line => SafeLogWarning(line)
                };
                library.Refresh();
                _library = library;
                _guard.Note(Parts.Library, library.Files.Count + " file(s) in " + _settings.LyricsFolderPath);
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Library, exception, _now);
                SafeLogWarning("Lyric library could not start; the song poll will retry it.");
            }
        }

        private void InitLookup()
        {
            try
            {
                try
                {
                    Directory.CreateDirectory(_settings.CacheFolderPath);
                }
                catch (Exception exception)
                {
                    _isolation.Report(Parts.Lookups, exception, _now);
                }

                var fetcher = new LyricFetcher(_settings, _plugin.PluginFolder, _log);
                _fetcher = fetcher;
                if (fetcher.Enabled)
                {
                    _guard.Note(Parts.Lookups, "on (lrclib.net; " + fetcher.CacheFolder + ")");
                    return;
                }

                if (_settings.LookupOnline.Value)
                {
                    _guard.Note(Parts.Lookups, "off: online lookup could not start; local lyric files still work");
                    return;
                }

                _guard.Note(Parts.Lookups, "off by setting; local lyric files still work");
            }
            catch (Exception exception)
            {
                _fetcher = null;
                _isolation.Report(Parts.Lookups, exception, _now);
            }
        }

        private void InitNeon()
        {
            _guard.Run(Parts.Neon, () =>
            {
                if (_holder == null)
                {
                    throw new InvalidOperationException("the world holder is not available");
                }

                var workshop = new NeonWorkshop(_settings, _plugin.PluginFolder, _log);
                _workshop = workshop;
                _workshop.StageCosts = _stages;
                if (!workshop.Ready)
                {
                    _guard.Trip(Parts.Neon, "neon shaders or stroke table are not available; " +
                                           "other styles keep working");
                    return;
                }

                workshop.StartWarm();
                _guard.Note(Parts.Neon, workshop.Describe());
            });
        }

        private void ConfigureConductor()
        {
            try
            {
                var settings = _settings;
                _conductor.PlainLineSeconds = settings.PlainLineSeconds.Value;
                _conductor.LookaheadLines = Mathf.Max(1, settings.LookaheadLines.Value);
                _conductor.CueRules = CueRules.For(settings.CueWords.Value, settings.CueChars.Value);
                _conductor.Taps.Window = settings.TapWindow.Value;
                _conductor.Taps.Enabled = settings.TapSyncOnStart.Value;
                _conductor.FindLyrics = FindLyrics;
                _conductor.TryRequestLookup = RequestLookup;
            }
            catch (Exception exception)
            {
                _guard.Trip(Parts.Song, "conductor setup failed: " + OneLine(exception.Message));
            }
        }

        /// <summary>
        /// 1.156.15: sync docked HUD poses on the camera pre-cull callback, after the headset
        /// has supplied this frame's head pose. The callback is generic camera work, so the
        /// flat view uses the same fixed-depth pose and no VR-only path runs there.
        /// </summary>
        private void InitHudPreCull()
        {
            try
            {
                Camera.onPreCull -= OnCameraPreCull;
                Camera.onPreCull += OnCameraPreCull;
                _preCullHooked = true;
            }
            catch (Exception exception)
            {
                _preCullHooked = false;
                SafeLogWarning("HUD pre-cull pose hook: " + exception.Message);
            }
        }

        private void OnCameraPreCull(Camera camera)
        {
            if (!_ready || _quietNow || camera == null || _painter == null || _cam == null ||
                !ReferenceEquals(camera, _cam))
            {
                return;
            }

            try
            {
                _painter.UpdateHudPose(camera);
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Paint, exception, _now);
            }
        }

        private void InitWorld()
        {
            var settings = _settings;
            _paintOn = settings.PaintOnStart.Value;
            // HUD lyric text is removed. Words show only in the world.
            _osdOn = settings.OsdOnStart.Value;
            _midairOn = settings.MidairOnStart.Value;
            _placementDebugOn = settings.PlacementDebugOnStart.Value;
            _ghostOn = settings.GhostLineOn.Value;
            _nextLinePreviewOn = settings.NextLinePreview.Value;
            _nextLinePreview = new NextLinePreviewRuntime();
            _rememberSongLookOn = settings.RememberSongLook.Value;
            _quietWhilePausedOn = settings.QuietWhilePaused.Value;
            _holdFinishedLinesOn = settings.HoldFinishedLines.Value;

            WorldStyle startStyle;
            if (!WorldStyles.TryParse(settings.StartStyle.Value, out startStyle))
            {
                startStyle = WorldStyle.Led;
            }

            // 1.143.0: every saved word style is kept, LED is only the default.
            _style = startStyle;
            if (!CanShow(_style))
            {
                SafeLogWarning("No " + WorldStyles.Name(_style) + " sign can be drawn: " +
                               (_workshop != null ? _workshop.FontProblem : "the sign workshop is missing") +
                               ". Using Off.");
                _style = WorldStyle.Off;
            }

            // 1.161.89: the F6 old look (Off) is a real word style. Keep it as the normal
            // style so a new song or a restart does not bring the sign words back.
            _normalStyle = _style;

            try
            {
                _prediction = new PredictionRuntime(settings,
                    _plugin != null ? _plugin.PluginFolder : string.Empty);
                _prediction.Log = line => SafeLogInfo(line);
                _prediction.Event = line => RecordEvent(line);
            }
            catch (Exception exception)
            {
                _prediction = null;
                SafeLogWarning("Prediction: could not start: " + OneLine(exception.Message) +
                               ". Normal placement still runs.");
            }

            try
            {
                _spots = new SpotMemory(_plugin != null ? _plugin.PluginFolder : string.Empty,
                    line => SafeLogInfo(line));
            }
            catch (Exception exception)
            {
                _spots = null;
                SafeLogWarning("Spot cache: could not start: " + OneLine(exception.Message) +
                               ". Normal placement still runs.");
            }

            try
            {
                _lookMemory = new SongLookMemory(_plugin != null ? _plugin.PluginFolder : string.Empty,
                    line => SafeLogInfo(line));
            }
            catch (Exception exception)
            {
                _lookMemory = null;
                SafeLogWarning("Song look cache: could not start: " + OneLine(exception.Message) +
                               ". The normal look is used.");
            }

            _guard.Run(Parts.Paint, () =>
            {
                if (_holder == null)
                {
                    throw new InvalidOperationException("the world holder is not available");
                }

                var painter = new SurfacePainter(settings, _rig, _holder.transform, _workshop);
                painter.LogAccept = line => SafeLogInfo(line);
                painter.LogProbe = line => SafeLogInfo(line);
                painter.LogWord = line => SafeLogInfo(line);
                painter.LogEvent = line => RecordEvent(line);
                painter.LogHold = OnHold;
                painter.Prediction = _prediction != null ? _prediction.Engine : null;
                painter.Spots = _spots;
                painter.LinePlaced = (line, text, hit) =>
                {
                    if (_prediction != null)
                    {
                        _prediction.NoteLinePlaced(line, text, hit);
                    }

                    if (_spots != null)
                    {
                        _spots.NoteLinePlaced(line, text, SurfaceScanner.ToCoreHit(hit));
                    }
                };
                painter.StageCosts = _stages;
                painter.Style = _style;
                painter.Cues = _conductor.CueRules;
                var dwell = DwellRules.Defaults();
                dwell.MinSeconds = settings.DwellShortest.Value;
                dwell.MaxSeconds = settings.DwellLongest.Value;
                painter.DwellRules = dwell;
                if (_midair != null)
                {
                    painter.Gates = _midair;
                }

                _painter = painter;
                _guard.Note(Parts.Paint, "ready (" + WorldStyles.Name(_style) + ")");
            });

            _guard.Run(Parts.Gates, () =>
            {
                if (_holder == null || _rig == null)
                {
                    throw new InvalidOperationException("no world holder or text rig");
                }

                var midair = new MidairView(settings, _rig, _holder.transform, _workshop);
                midair.Style = _style;
                midair.Cues = _conductor.CueRules;
                _midair = midair;
                if (_painter != null)
                {
                    _painter.Gates = _midair;
                }

                _guard.Note(Parts.Gates, "ready (" + WorldStyles.Name(_style) + ")");
            });

            _guard.Run(Parts.Osd, () =>
            {
                if (_rig == null)
                {
                    throw new InvalidOperationException("no text rig for the on-screen line");
                }

                _osd = new OsdView(settings, _rig);
                _osd.SongColour = _songColour;
                _guard.Note(Parts.Osd, "ready (on-screen lyrics " + (_osdOn ? "on" : "off") + ")");
            });

            try
            {
                _presets = new PresetController(settings, _rig, _painter, _midair, _log);
                _presets.ApplyAtStart();
                _guard.Note(Parts.Preset, _presets.Label);
            }
            catch (Exception exception)
            {
                _presets = null;
                _guard.Trip(Parts.Preset, "preset setup failed: " + OneLine(exception.Message));
            }

            _guard.Note(Parts.CanvasWords, "ready (used only if the self-test picks the Canvas path)");

            if (_holder != null)
            {
                _guard.Run(Parts.FlatPanel, () =>
                {
                    var flat = _holder.AddComponent<FlatTagView>();
                    flat.Guard = _guard;
                    flat.Painter = _painter;
                    flat.Midair = _midair;
                    flat.Caption = (_presets != null ? _presets.Label : "Liftoff Lyrics") +
                                   " - " + WorldStyles.Name(_style);
                    flat.DrawCost = AddFrameCost;
                    _flat = flat;
                    _guard.Note(Parts.FlatPanel, "ready");
                });
            }
        }

        private void InitSelfTest()
        {
            _guard.Run(Parts.SelfTest, () =>
            {
                _selfTest = new SelfTestView(_rig,
                    _holder != null ? _holder.transform : null, line => SafeLogInfo(line));
                _selfTest.Begin(Time.time);
                _guard.Note(Parts.SelfTest, _selfTest.ReportLine);
            });
        }

        private void InitMusic()
        {
            _guard.Run(Parts.Music, () =>
            {
                var music = new LocalMusic(this, _settings.SongFolderPath, _log);
                // 1.156.31: the saved music setting decides whether the local song starts at load.
                music.Start(false);
                _music = music;
                if (!music.HasFiles && _library != null && _library.Files.Count == 0)
                {
                    // 1.156.25 first run: say once where the files go, and never leave an
                    // empty screen with no reason.
                    SafeLogInfo(FirstRunState.StartupLog(_settings.SongFolderPath,
                        _settings.LyricsFolderPath));
                    _hintText = FirstRunState.StartupHint;
                    _hintUntil = Time.time + 10.0;
                }
                _finder = new SongFinder(this, _settings.SongFolderPath, _log);
                _songCatalog = new SongCatalogLoader();
                _songCatalog.Begin(music.Folder);
                if (_menu != null)
                {
                    _menu.Add("Song Finder", () => _finder.StatusLine,
                        () =>
                        {
                            if (_menu != null && _menu.Open)
                            {
                                _menu.Close();
                            }

                            if (_finder != null)
                            {
                                _finder.OpenPage();
                            }
                        });
                }

                if (_menu != null)
                {
                    _menu.Add("Rescan music folder",
                        () => _music != null && _music.HasFiles ? _music.TrackCount + " song(s)" : "no songs",
                        () =>
                        {
                            if (_music != null)
                            {
                                _music.RequestRescan();
                            }

                            _pickerAppliedSongs = null;
                            if (_songCatalog != null && _music != null)
                            {
                                _songCatalog.Begin(_music.Folder);
                            }

                            Changed("Music folder rescanned in the background");
                        });
                }
                if (music.HasFiles)
                {
                    SafeLogInfo("Music: song folder " + music.Folder + ". " +
                                (music.Ready ? "Ready: " + music.FileName + " (not playing)." : "Loading the song."));
                    _guard.Note(Parts.Music, music.HasFiles ? "song files in " + music.Folder : music.Problem);
                }
                else
                {
                    SafeLogInfo("Music: " + music.Problem + ". The song comes from a player instead.");
                    _guard.Note(Parts.Music, "no song file; the song comes from a player instead");
                }
            });
        }

        private void InitMedia()
        {
            try
            {
                var media = new MediaSource(_settings, _plugin.PluginFolder, _log);
                _media = media;
                _isolation.Run(Parts.Media, _now, media.Start);
                _guard.Note(Parts.Media, "on (Windows media session thread, watcher file and window title fallback)");
            }
            catch (Exception exception)
            {
                _media = null;
                _isolation.Report(Parts.Media, exception, _now);
            }
        }

        private void InitMemory()
        {
            if (!_settings.RememberTiming.Value)
            {
                _timingMemoryAttached = false;
                return;
            }

            EnsureTimingMemory();
            _timingMemoryAttached = true;
        }

        private void EnsureTimingMemory()
        {
            if (_plugin == null || _conductor == null)
            {
                return;
            }

            _isolation.Run(Parts.Offsets, _now, delegate
            {
                if (_nudges == null)
                {
                    _nudges = new NudgeFile(Path.Combine(_plugin.PluginFolder, NudgeFile.FileName),
                        line => SafeLogWarning(line));
                    SafeLogInfo("Timing memory: " + _nudges.Count + " saved song(s) in " + _nudges.PathName);
                }

                _conductor.Nudges = _nudges;
            });
            _isolation.Run(Parts.Offsets, _now, delegate
            {
                if (_songs == null)
                {
                    _songs = new SongStore(Path.Combine(_plugin.PluginFolder, SongStore.FileName),
                        line => SafeLogWarning(line));
                    SafeLogInfo("Song memory: " + _songs.Count + " saved song(s) in " + _songs.PathName);
                }

                _conductor.Songs = _songs;
            });
        }

        private void ApplyTimingMemory()
        {
            if (_settings == null || _conductor == null)
            {
                return;
            }

            var on = _settings.RememberTiming.Value;
            if (on == _timingMemoryAttached)
            {
                return;
            }

            _timingMemoryAttached = on;
            if (on)
            {
                EnsureTimingMemory();
                if (_nudges != null)
                {
                    _nudges.ReloadIfChanged();
                }

                _conductor.Nudges = _nudges;
                _conductor.Songs = _songs;
                _conductor.ApplySavedTimingNow();
                SafeLogInfo("Timing memory: on. Saved timing is used for this song; saved offsets are kept.");
            }
            else
            {
                _conductor.Nudges = null;
                _conductor.Songs = null;
                _conductor.ClearLiveTimingNow();
                SafeLogInfo("Timing memory: off. Using the file timing; saved offsets are kept.");
            }
        }

        private void LogStartup()
        {
            try
            {
                var textRoute = _rig != null ? _rig.Route : "no text library";
                var libraryFiles = _library != null ? _library.Files.Count : 0;
                SafeLogInfo("Text: " + textRoute + ". Lyric files: " + libraryFiles +
                            " in " + _settings.LyricsFolderPath);
                SafeLogInfo("Style: " + WorldStyles.Name(_style) +
                            ". " + _settings.KeyStyle.Value + " steps the word style; Shift with it " +
                            "steps the colour.");
                if (_settings.KeysMigrated)
                {
                    SafeLogInfo("Keys: F6 is the word style now, so the 100 ms later nudge moved to F12.");
                }

                if (_style == WorldStyle.Neon && _workshop != null)
                {
                    SafeLogInfo(_workshop.Describe());
                }

                if (_fetcher != null && _fetcher.Enabled)
                {
                    SafeLogInfo("Online lyric lookup: on. Cache: " + _fetcher.CacheFolder);
                }

                if (_hooks != null)
                {
                    SafeLogInfo("Hooks: " + _hooks.StatusLine);
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Startup log line failed: " + exception.Message);
            }
        }

        public void Shutdown()
        {
            if (_shutdownDone)
            {
                return;
            }

            _shutdownDone = true;
            SaveConfig();
            try
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
            }
            catch (Exception)
            {
                // A scene event that cannot be removed must not stop shutdown.
            }

            _sceneWatch.Forget();
            CommitCost();
            try
            {
                if (_selfTest != null)
                {
                    _selfTest.CloseForShutdown();
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: self-test: " + exception.Message);
            }

            try
            {
                if (_placementSelfTest != null)
                {
                    _placementSelfTest.Close();
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: placement self-test: " + exception.Message);
            }

            // Save the spot cache and the prediction cache first, then write the final report.
            try
            {
                if (_spots != null)
                {
                    _spots.Shutdown();
                    _spots = null;
                }

                if (_lookMemory != null)
                {
                    _lookMemory.Shutdown();
                    _lookMemory = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: spot cache: " + exception.Message);
            }

            try
            {
                BackgroundFileWriter.Flush(1500);
                if (_prediction != null)
                {
                    _prediction.Save();
                    _prediction = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: prediction cache: " + exception.Message);
            }

            if (!_quitReportDone)
            {
                _quitReportDone = true;
                WriteRunReport("quit");
            }

            _ready = false;
            try
            {
                if (_autoRefresh != null)
                {
                    _autoRefresh.Dispose();
                    _autoRefresh = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: auto refresh: " + exception.Message);
            }

            try
            {
                if (_controlBridge != null)
                {
                    _controlBridge.Dispose();
                    _controlBridge = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: control bridge: " + exception.Message);
            }

            try
            {
                if (_mouseWindow != null)
                {
                    _mouseWindow.Dispose();
                    _mouseWindow = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: mouse window: " + exception.Message);
            }

            if (_preCullHooked)
            {
                try
                {
                    Camera.onPreCull -= OnCameraPreCull;
                }
                catch (Exception exception)
                {
                    SafeLogWarning("Shutdown: HUD pre-cull hook: " + exception.Message);
                }

                _preCullHooked = false;
            }

            // Every cleanup runs in its own catch: one stuck object never stops the rest of
            // the shutdown or the game's exit.
            try
            {
                if (_hooks != null)
                {
                    _hooks.Dispose();
                    _hooks = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: hooks: " + exception.Message);
            }

            try
            {
                if (_media != null)
                {
                    _media.Dispose();
                    _media = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: media: " + exception.Message);
            }

            try
            {
                if (_music != null)
                {
                    _music.Dispose();
                    _music = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: song file player: " + exception.Message);
            }

            try
            {
                if (_fetcher != null)
                {
                    _fetcher.Dispose();
                    _fetcher = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: lookup: " + exception.Message);
            }

            try
            {
                if (_finder != null)
                {
                    _finder.Dispose();
                    _finder = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: song finder: " + exception.Message);
            }

            try
            {
                if (_songCatalog != null)
                {
                    _songCatalog.Dispose();
                    _songCatalog = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: song scan: " + exception.Message);
            }

            try
            {
                DestroyDemoView();
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: demo proof: " + exception.Message);
            }

            try
            {
                if (_selfTest != null)
                {
                    _selfTest.Dispose();
                    _selfTest = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: self-test: " + exception.Message);
            }

            try
            {
                if (_canvasWords != null)
                {
                    _canvasWords.Destroy();
                    _canvasWords = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: Canvas words: " + exception.Message);
            }

            try
            {
                if (_osd != null)
                {
                    _osd.Destroy();
                    _osd = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: on-screen text: " + exception.Message);
            }

            try
            {
                if (_painter != null)
                {
                    _painter.Dispose();
                    _painter = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: wall paint: " + exception.Message);
            }

            try
            {
                if (_midair != null)
                {
                    _midair.Dispose();
                    _midair = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: gate words: " + exception.Message);
            }

            try
            {
                if (_settings != null && _settings.SignStyleName != null)
                {
                    _settings.SignStyleName.SettingChanged -= OnSignStyleSettingChanged;
                }

                if (_workshop != null)
                {
                    _workshop.Dispose();
                    _workshop = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: neon: " + exception.Message);
            }

            try
            {
                if (_rig != null)
                {
                    _rig.Dispose();
                    _rig = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: shader path: " + exception.Message);
            }

            try
            {
                if (_holder != null)
                {
                    Destroy(_holder);
                    _holder = null;
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: world holder: " + exception.Message);
            }

            try
            {
                BackgroundFileWriter.Shutdown(1500);
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: background file writer: " + exception.Message);
            }

            try
            {
                ModLog.Close();
            }
            catch (Exception exception)
            {
                SafeLogWarning("Shutdown: log file: " + exception.Message);
            }

            SafeLogInfo("Liftoff Lyrics shutdown: complete.");
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            try
            {
                if (_conductor != null)
                {
                    // 1.156.21: drop the first frame after a focus change so a long
                    // absence cannot dump a burst of late words when the game returns.
                    _conductor.NoteFocusGap();
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Focus handling: " + OneLine(exception.Message));
            }
        }

        private void OnApplicationPause(bool paused)
        {
            try
            {
                if (paused && _conductor != null)
                {
                    _conductor.NoteFocusGap();
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Pause handling: " + OneLine(exception.Message));
            }
        }

        private void OnDestroy()
        {
            _guard.Run(Parts.Shutdown, _stepShutdown);
        }

        /// <summary>The Harmony prefix calls this. It never throws into the render loop.</summary>
        private void OnHookedCamera(Camera camera)
        {
            try
            {
                if (_guard == null || _quietNow || camera == null || !camera.enabled)
                {
                    return;
                }

                var started = Stopwatch.GetTimestamp();
                try
                {
                    _preCullCamera = camera;
                    _isolation.Run(Parts.Camera, _now, _stepCamera);
                }
                finally
                {
                    AddFrameCost((Stopwatch.GetTimestamp() - started) * CostMsPerTick);
                }
            }
            catch (Exception exception)
            {
                // A camera hook is an entry point too: it never throws into the game.
                _isolation.Report(Parts.Camera, exception, _now);
            }
        }

        private static bool UsableCamera(Camera camera)
        {
            return camera != null && camera.enabled &&
                   camera.cameraType != CameraType.Reflection &&
                   camera.cameraType != CameraType.Preview &&
                   !CameraChoice.LooksLikeUi(camera.name);
        }

        private void StepCamera()
        {
            var camera = _preCullCamera;
            if (!UsableCamera(camera))
            {
                return;
            }

            SetCamera(camera);
        }

        /// <summary>
        /// Polling camera route: works with no Harmony patches at all. It reads Camera.main
        /// in Update, then uses the level-camera picker if the main camera is missing or is
        /// the interface camera.
        /// </summary>
        private void StepCameraPoll()
        {
            var picked = _pollCamera.ReadInUpdate(ReadMainCamera, PickCamera);
            if (picked != null)
            {
                SetCamera(picked);
            }
            else if (_cam != null && !UsableCamera(_cam))
            {
                // 1.156.21: when the headset or VR camera goes away, drop the stale
                // reference so no HUD pose or world word stays stuck to the old camera.
                SetCamera(null);
            }

            if (_cam == null && !_noCameraLogged && _now > 6f)
            {
                _noCameraLogged = true;
                SafeLogWarning("No game camera found yet. Words are painted from the drone camera, so they will start once you fly.");
            }
        }

        private static Camera ReadMainCamera()
        {
            return Camera.main;
        }

        private void SetCamera(Camera camera)
        {
            if (ReferenceEquals(_cam, camera))
            {
                return;
            }

            _cam = camera;
            if (_flat != null)
            {
                _flat.ViewCamera = camera;
            }

            if (_painter != null)
            {
                _painter.ForgetHudPose();
            }
        }

        /// <summary>
        /// The game's frame entry point. Nothing may leave this method. The guard catches every
        /// named part, and this catch covers the loop itself: the game gets its frame either way.
        /// </summary>
        private void Update()
        {
            try
            {
                _now = Time.time;
                if (ObserveQuiet())
                {
                    return;
                }

                _frameRate.Add(Time.unscaledDeltaTime);
                BeginFrameCost();
                var started = Stopwatch.GetTimestamp();
                try
                {
                    Tick();
                }
                finally
                {
                    AddFrameCost((Stopwatch.GetTimestamp() - started) * CostMsPerTick);
                    _isolation.Run(Parts.Cost, _now, _stepProfile);
                }
            }
            catch (Exception exception)
            {
                // The loop itself is the last entry point. It still writes its own line and
                // retries on the next frame; no part is turned off.
                _isolation.Report(Parts.Update, exception, _now);
            }
        }

        /// <summary>
        /// Record one frame while a wall word is visible. Off by default: when the setting is
        /// false this method returns after one bool check and does no other work.
        /// </summary>
        private void RecordFrameProfile()
        {
            if (_settings == null || !_settings.ProfileFrames.Value || _painter == null)
            {
                return;
            }

            int words;
            int triangles;
            int drawCalls;
            _painter.VisibleStats(out words, out triangles, out drawCalls);
            _profiler.Record(Time.unscaledDeltaTime * 1000.0, words, triangles, drawCalls);
        }

        private void BeginFrameCost()
        {
            if (_guard == null || _guard.IsOff(Parts.Cost))
            {
                return;
            }

            try
            {
                _cost.BeginFrame(Time.frameCount, _wordsCut);
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Cost, exception, _now);
            }
        }

        private void CommitCost()
        {
            if (_guard == null || _guard.IsOff(Parts.Cost))
            {
                return;
            }

            try
            {
                _cost.Commit();
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Cost, exception, _now);
            }
        }

        /// <summary>Add one measured piece of the mod's own work to this game frame.</summary>
        private void AddFrameCost(double milliseconds)
        {
            if (_guard == null || _guard.IsOff(Parts.Cost))
            {
                return;
            }

            try
            {
                _cost.Add(Time.frameCount, _wordsCut, milliseconds);
                _stages.AddTotal(milliseconds);
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Cost, exception, _now);
            }
        }

        /// <summary>
        /// 1.161.16: check the quiet switch. Off is one bool check and keeps the old path.
        /// On while paused or in a game menu, all per-frame work and drawing stay off.
        /// </summary>
        private bool ObserveQuiet()
        {
            if (!_ready || _settings == null)
            {
                return false;
            }

            var paused = QuietWhilePaused.IsGamePaused(Time.timeScale);
            var ownWindow = _mouseWindow != null && _mouseWindow.Open;
            var menuOpen = QuietWhilePaused.IsMenuOpen(Cursor.visible, ownWindow);
            var wasQuiet = _quietNow;
            var quiet = _quietState.Observe(_quietWhilePausedOn, paused, menuOpen);
            if (quiet && !wasQuiet)
            {
                _quietNow = true;
                EnterQuiet();
            }
            else if (!quiet && wasQuiet)
            {
                _quietNow = false;
                LeaveQuiet();
            }

            return quiet;
        }

        /// <summary>Hide every lyric view once, on the frame quiet starts.</summary>
        private void EnterQuiet()
        {
            try
            {
                _statusCard.Hide();
                _statusCardLines = new string[0];
            }
            catch (Exception exception)
            {
                SafeLogWarning("Quiet: status card: " + OneLine(exception.Message));
            }

            try
            {
                if (_painter != null)
                {
                    _painter.Clear();
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Quiet: wall words: " + OneLine(exception.Message));
            }

            try
            {
                if (_midair != null)
                {
                    _midair.HideGates();
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Quiet: gate words: " + OneLine(exception.Message));
            }

            try
            {
                if (_osd != null)
                {
                    _osd.Enabled = false;
                    _osd.Destroy();
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Quiet: on-screen line: " + OneLine(exception.Message));
            }

            try
            {
                if (_canvasWords != null)
                {
                    _canvasWords.Hide();
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Quiet: canvas words: " + OneLine(exception.Message));
            }

            try
            {
                if (_nextLinePreview != null)
                {
                    _nextLinePreview.Clear("quiet");
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Quiet: next line preview: " + OneLine(exception.Message));
            }

            try
            {
                if (_prediction != null)
                {
                    _prediction.ClearGhost();
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Quiet: ghost line: " + OneLine(exception.Message));
            }
        }

        /// <summary>
        /// Resuming after quiet drops the first frame of song time and delays the next
        /// media poll, so skipped time is not replayed and the line does not jump ahead.
        /// </summary>
        private void LeaveQuiet()
        {
            try
            {
                if (_conductor != null)
                {
                    _conductor.NoteFocusGap();
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Quiet resume: song clock: " + OneLine(exception.Message));
            }

            var pollSeconds = _settings != null ? _settings.MediaPollSeconds.Value : 0.5f;
            var wait = _now + Math.Max(0.5f, pollSeconds);
            _nextMediaPoll = wait;
            _nextMusicPoll = wait;
            _nextSongPoll = wait;
        }

        private void Tick()
        {
            if (!_ready || _settings == null)
            {
                return;
            }

            _now = Time.time;
            _isolation.Run(Parts.Diagnostic, _now, _stepDiagnostic);
            _isolation.Run(Parts.Scene, _now, _stepScene);

            // The report key works every frame, including when other parts are off: it
            // changes nothing and only writes one text file. While the F10 self-test screen
            // is open, Numpad Enter copies the self-test file instead.
            _isolation.Run(Parts.Report, _now, _stepReportKey);

            // 1.102.0: each independent step has its own recovery guard. A throw is logged
            // once with the part name (same error at most once per 10 s), the other steps
            // run in the same frame, and the failed step is tried again next frame.
            if (!_useCameraHook)
            {
                _isolation.Run(Parts.Camera, _now, _stepCameraPoll);
            }

            _isolation.Run(Parts.Keys, _now, _stepKeys);
            _isolation.Run(Parts.Panel, _now, _stepWindowCursor);
            _isolation.Run(Parts.Proof, _now, _stepProofKey);

            _isolation.Run(Parts.Media, _now, _stepMedia);
            _isolation.Run(Parts.Music, _now, _stepMusic);
            _isolation.Run(Parts.Music, _now, _stepSongPicker);
            _isolation.Run(Parts.Song, _now, _stepSong);
            _isolation.Run(Parts.Offsets, _now, _stepOffsets);
            _isolation.Run(Parts.Lookups, _now, _stepLookups);
            _isolation.Run(Parts.Neon, _now, _stepNeon);
            _isolation.Run(Parts.Osd, _now, _stepOsd);
            _isolation.Run(Parts.CanvasWords, _now, _stepCanvasWords);
            if (_rememberSongLookOn)
            {
                _isolation.Run(Parts.Paint, _now, _stepSongLookMemory);
            }

            _isolation.Run(Parts.Paint, _now, _stepSpotMemory);
            _isolation.Run(Parts.Paint, _now, _stepPrediction);
            _isolation.Run(Parts.Paint, _now, _stepNextLinePreview);
            _isolation.Run(Parts.Paint, _now, _stepPaint);
            _isolation.Run(Parts.Place, _now, _stepPlace);
            _isolation.Run(Parts.Gates, _now, _stepGates);
            _isolation.Run(Parts.SelfTest, _now, _stepSelfTest);
            _isolation.Run(Parts.SelfTest, _now, _stepPlacementSelfTest);
            _isolation.Run(Parts.Proof, _now, _stepProof);
            _isolation.Run(Parts.Failsafe, _now, _stepFailsafe);
            _isolation.Run(Parts.Update, _now, _stepDrawCount);
            _isolation.Run(Parts.Report, _now, _stepReport);
            _isolation.Run(Parts.Panel, _now, _stepNotices);
            _isolation.Run(Parts.Control, _now, _stepControl);
        }

        private void StepReportKey()
        {
            // F7 always writes the first run report, even while the F10 screen is open.
            // Numpad Enter does too, except on the open F10 screen where it copies the test.
            if (Input.GetKeyDown(KeyCode.F7) || Input.GetKeyDown(_settings.KeyReport.Value))
            {
                WriteRunReport("report key");
                WriteBugReport("report key");
            }
            else if (!(_placementSelfTest != null && _placementSelfTest.Open) &&
                     Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                WriteRunReport("report key");
                WriteBugReport("report key");
            }
        }

        private void StepProofKey()
        {
            if (_settings != null && Input.GetKeyDown(_settings.KeyProof.Value))
            {
                StartProof(_now);
            }
        }

        private void StepSongClock()
        {
            _conductor.Tick(SongFrameSeconds());
        }

        private void StepMediaPoll()
        {
            PollMedia(_now, UnixTime.Now());
        }

        /// <summary>The full stack of a fault goes to the log and to the report.</summary>
        private void OnFaultDetail(string part, string message, string stack)
        {
            _faultStack = stack ?? string.Empty;
            if (_log == null)
            {
                return;
            }

            _log.Error("Fault in '" + part + "': " + message + "\n" +
                          (string.IsNullOrEmpty(stack) ? "no stack was given" : stack));
        }

        /// <summary>
        /// One part turned off. One clear line goes to the log and the report; the Numpad 5
        /// panel opens and stays up. No other part is switched off and the game carries on.
        /// </summary>
        private void OnFault(string part, string message)
        {
            _lastFaultPart = part ?? string.Empty;
            var reason = message ?? string.Empty;
            RecordEvent("Fault in '" + _lastFaultPart + "': " + reason);
            while (reason.StartsWith("off: ", StringComparison.Ordinal))
            {
                reason = reason.Substring(5);
            }

            _lastFaultMessage = reason;
            if (_log != null)
            {
                try
                {
                    _log.Error("Part '" + part + "' is off: " + reason +
                                  ". The game and the other parts carry on. Restart the game or reload the level to try that part again.");
                }
                catch (Exception)
                {
                    // Logging a fault must not become a fault of its own.
                }
            }

            if (_report != null)
            {
                try
                {
                    _report.Fail("Part " + part, "off: " + reason);
                }
                catch (Exception)
                {
                    // The report is optional too.
                }
            }

            _panelOn = true;
            _panelStays = true;
            _panelAlpha = 1f;
            RecoverWordsAfterFault(part);
        }

        /// <summary>
        /// 1.156.31: each caught frame fault clears the words that step may have touched, so
        /// no half-built, stuck or forever word is left behind. It never throws.
        /// </summary>
        private void OnIsolationFault(string part)
        {
            RecoverWordsAfterFault(part);
        }

        private void RecoverWordsAfterFault(string part)
        {
            if (part == Parts.Paint || part == Parts.Place || part == Parts.Gates)
            {
                try
                {
                    if (_painter != null)
                    {
                        _painter.ResetAfterFault();
                    }
                }
                catch (Exception)
                {
                    // Fault cleanup never becomes a fault of its own.
                }

                if (part == Parts.Gates)
                {
                    try
                    {
                        if (_midair != null)
                        {
                            _midair.Clear();
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            else if (part == Parts.CanvasWords)
            {
                try
                {
                    if (_canvasWords != null)
                    {
                        _canvasWords.Hide();
                    }
                }
                catch (Exception)
                {
                }
            }
            else if (part == Parts.Osd)
            {
                try
                {
                    if (_osd != null)
                    {
                        _osd.Enabled = false;
                        _osd.SetHint(string.Empty, 0.0);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        /// <summary>
        /// 1.156.31: a subsystem hit three faults in a row. It is off for the rest of this
        /// level; one plain line goes to the log and the Numpad 5 panel opens and stays up.
        /// Nothing is written to disk here.
        /// </summary>
        private void OnIsolationDisabled(string part, string line)
        {
            _lastFaultPart = part ?? string.Empty;
            _lastFaultMessage = line ?? string.Empty;
            RecordEvent(line ?? string.Empty);
            if (!string.IsNullOrEmpty(line))
            {
                try
                {
                    if (_log != null)
                    {
                        _log.Error(line);
                    }
                }
                catch (Exception)
                {
                    // Logging a fault must not become a fault of its own.
                }

                try
                {
                    if (_report != null)
                    {
                        _report.Fail("Part " + part, line);
                    }
                }
                catch (Exception)
                {
                    // The report is optional too.
                }
            }

            _panelOn = true;
            _panelStays = true;
            _panelAlpha = 1f;
            RecoverWordsAfterFault(part);
        }

        private void StepKeys()
        {
            ReadKeys(_now);
        }

        /// <summary>Read the Windows media session. Its WinRT read runs on its own thread.</summary>
        private void StepMedia()
        {
            if (_media == null || _now < _nextMediaPoll)
            {
                return;
            }

            var pollSeconds = _settings != null ? _settings.MediaPollSeconds.Value : 0.5f;
            _nextMediaPoll = _now + Math.Max(0.5f, pollSeconds);
            _externalSnapshot = _media.Poll(_now, UnixTime.Now());
            if (_media.ModeLine != null && _media.ModeLine != _loggedMode)
            {
                _loggedMode = _media.ModeLine;
                SafeLogInfo(_loggedMode);
            }
        }

        /// <summary>Read the local song file clock. A missing or failed player leaves it empty.</summary>
        private void StepMusic()
        {
            if (_now < _nextMusicPoll)
            {
                return;
            }

            var pollSeconds = _settings != null ? _settings.MediaPollSeconds.Value : 0.5f;
            _nextMusicPoll = _now + Math.Max(0.5f, pollSeconds);
            if (_music == null)
            {
                _localReady = false;
                _localPlaying = false;
                _localSnapshot = new NowPlayingSnapshot();
                return;
            }

            // A finished song stops there. The user starts the next song.
            _music.Update();
            _localReady = _music.Ready;
            _localPlaying = _localReady && _music.IsPlaying;
            _localSnapshot = _localReady ? _music.Snapshot(UnixTime.Now()) : new NowPlayingSnapshot();
        }

        /// <summary>
        /// The song picker per frame: take the finished background catalog, keep the playing
        /// and loading marks in step, ease the scroll and read the stick. No file work here.
        /// </summary>
        private void StepSongPicker()
        {
            if (_songPicker == null)
            {
                return;
            }

            // Closed: only the timed bool check runs. Catalog, marks and scroll work start
            // again on the first open frame.
            var pickerStart = Stopwatch.GetTimestamp();
            if (!_songPicker.Open)
            {
                _closedUi.NotePicker(false, (Stopwatch.GetTimestamp() - pickerStart) * CostMsPerTick);
                return;
            }

            var ready = _songCatalog != null && _songCatalog.IsReady;
            var songs = _songCatalog != null ? _songCatalog.Songs : null;
            if (ready && !ReferenceEquals(songs, _pickerAppliedSongs))
            {
                _pickerAppliedSongs = songs;
                _songPicker.SetCatalog(songs);
                if (!_pickerMemoryApplied)
                {
                    _pickerMemoryApplied = true;
                    _songPicker.SetRecents(SongPickerPrefs.ParseRecent(
                        _settings != null ? _settings.RecentSongs.Value : string.Empty));
                    _songPicker.Restore(
                        _settings != null ? _settings.RememberedSong.Value : string.Empty,
                        _settings != null ? _settings.SongPickerScroll.Value : 0);
                }

                PruneSongPickerMemory(songs);
                PruneUnusedSongLooks(songs);
            }

            if (_songCatalog != null)
            {
                if (_songCatalog.IsLoading)
                {
                    _songPicker.Note = "Loading songs...";
                }
                else if (!string.IsNullOrEmpty(_songCatalog.Error))
                {
                    _songPicker.Note = "Could not read songs: " + _songCatalog.Error;
                }
                else if (ready && (songs == null || songs.Count == 0))
                {
                    _songPicker.Note = "No songs in the song folder.";
                }
                else
                {
                    _songPicker.Note = string.Empty;
                }
            }

            if (_music != null)
            {
                if (_music.Loading)
                {
                    _songPicker.MarkLoading(_music.LoadingPath);
                    _songPicker.MarkPlaying(string.Empty);
                }
                else if (_music.Ready)
                {
                    _songPicker.MarkLoading(string.Empty);
                    _songPicker.MarkPlaying(_music.IsPlaying ? _music.CurrentPath : string.Empty);
                }
                else
                {
                    _songPicker.MarkLoading(string.Empty);
                    _songPicker.MarkPlaying(string.Empty);
                }

                // The song clip finished loading: read it now instead of waiting for the poll.
                if ((_music.Ready && !_localReady) || (!_music.Ready && _localReady))
                {
                    RefreshLocalMusic();
                    if (_music.Ready)
                    {
                        _nextSongPoll = 0.0;
                    }
                }
            }

            var dt = Time.unscaledDeltaTime;
            _songPicker.Tick(dt);
            if (!_pickerStickUnavailable && !Input.GetKey(KeyCode.UpArrow) &&
                !Input.GetKey(KeyCode.DownArrow))
            {
                try
                {
                    _songPicker.Stick(Input.GetAxisRaw("Vertical"), dt);
                }
                catch (Exception)
                {
                    // A project without the Vertical axis keeps the keys only.
                    _pickerStickUnavailable = true;
                }
            }
        }

        /// <summary>
        /// 1.156.21: the song clock always uses unscaled frame seconds. Time scale changes
        /// no longer speed or slow the clock, and a sleep or focus gap is still seen.
        /// </summary>
        private static double SongFrameSeconds()
        {
            var unscaled = Time.unscaledDeltaTime;
            if (double.IsNaN(unscaled) || double.IsInfinity(unscaled) || unscaled <= 0.0)
            {
                return 0.0;
            }

            return unscaled;
        }

        /// <summary>Move the own clock and combine the two song sources at the poll rate.</summary>
        private void StepSong()
        {
            if (_conductor != null)
            {
                _isolation.Run(Parts.Song, _now, _stepSongClock);
            }

            if (_now < _nextSongPoll)
            {
                return;
            }

            var pollSeconds = _settings != null ? _settings.MediaPollSeconds.Value : 0.5f;
            _nextSongPoll = _now + Math.Max(0.5f, pollSeconds);
            _isolation.Run(Parts.Song, _now, _stepMediaPoll);
        }

        /// <summary>
        /// 1.102.0: pick up a fixed LyricOffsets.txt while the game runs. An empty or bad
        /// file gives defaults; once it is fixed the saved values and the current song
        /// offset recover on the next check, without a restart.
        /// </summary>
        private void StepOffsets()
        {
            if (_now < _nextOffsetCheck)
            {
                return;
            }

            _nextOffsetCheck = _now + 1.0;
            if (_settings == null || !_settings.RememberTiming.Value || _plugin == null)
            {
                return;
            }

            if (_nudges == null)
            {
                _nudges = new NudgeFile(Path.Combine(_plugin.PluginFolder, NudgeFile.FileName),
                    line => SafeLogWarning(line));
                if (_conductor != null)
                {
                    _conductor.Nudges = _nudges;
                }

                SafeLogInfo("Timing memory: " + _nudges.Count + " saved song(s) in " + _nudges.PathName);
                return;
            }

            if (!_nudges.ReloadIfChanged())
            {
                return;
            }

            SafeLogInfo("Timing: reloaded " + _nudges.PathName + " (" + _nudges.Count +
                        " saved song(s)" + (_nudges.UsedDefault ? ", default in use" : string.Empty) + ").");
            if (_conductor == null || string.IsNullOrEmpty(_conductor.SongKey) ||
                _conductor.Clock.HasTapShift)
            {
                return;
            }

            var saved = RecordingOffsets.Get(_nudges, _conductor.Artist, _conductor.Title,
                _conductor.AudioLength);
            var applied = _conductor.Clock.AppliedShift;
            if (Math.Abs(saved - applied) >= 0.005)
            {
                _conductor.Clock.Nudge(saved - applied);
                SafeLogInfo("Timing: offset for this song is now " + _conductor.Clock.OffsetLabel() + ".");
            }
        }

        /// <summary>Write the one-page diagnosis once, 30 s after a song with no piece drawn.</summary>
        private void StepFailsafe()
        {
            if (_proofRunning)
            {
                return;
            }

            if (_conductor == null)
            {
                return;
            }

            var hasSong = !string.IsNullOrEmpty(_conductor.SongKey);
            var drawn = false;
            if (_painter != null && _painter.ActiveCount > 0)
            {
                drawn = true;
            }

            if (!drawn && _midair != null && _midair.ActiveCount > 0)
            {
                drawn = true;
            }

            if (!drawn && _osd != null && _osd.Showing)
            {
                drawn = true;
            }

            if (!drawn && _canvasWords != null && _canvasWords.Showing)
            {
                drawn = true;
            }

            if (_failsafe.Observe(_now, _conductor.SongKey, hasSong, drawn))
            {
                var reason = PickStallReason();
                _stallLine = reason;
                _paintStateAt = _now + 1e9;
                _guard.Note(Parts.Failsafe, "fired (30 s, no piece drawn): " + reason);
                SafeLogWarning("Failsafe: 30 s after a song was detected no piece was drawn. Reason: " +
                               reason + ". The game and the other parts carry on.");
                WriteFailsafeDiagnosis();
                _panelOn = true;
                _panelStays = true;
                _panelAlpha = 1f;
            }
            else if (drawn && _stallLine.Length > 0)
            {
                _stallLine = string.Empty;
            }
        }

        /// <summary>One reason, from the five the big on-screen line can give.</summary>
        private string PickStallReason()
        {
            try
            {
                var track = _conductor != null ? _conductor.Track : null;
                var noLyrics = track == null || track.Count == 0;
                var bothMediaRoutesOff = _settings != null && !_settings.ReadMediaDirectly.Value &&
                                         !_settings.StartMediaWatcher.Value;
                var neonReady = _style == WorldStyle.Neon && _workshop != null && _workshop.Ready;
                var rigBroken = _rig == null || _rig.Unavailable;
                var selfTestNoShader = _selfTest != null && _selfTest.Failed &&
                                       !string.IsNullOrEmpty(_selfTest.Failure) &&
                                       _selfTest.Failure.IndexOf("shader", StringComparison.OrdinalIgnoreCase) >= 0;
                // Polling needs no patch, so it is usable by default. If Harmony was asked
                // for, every target must have passed for the camera route to count as usable.
                var hooksUsable = !_useCameraHook || DrawPaths.AllPass(_hookChecks);

                return StallReasonRules.Pick(_wordsCut, _style == WorldStyle.Off,
                    !_paintOn && !_osdOn && !_midairOn, rigBroken, neonReady, selfTestNoShader,
                    _guard.IsOff(Parts.Media), _media == null, bothMediaRoutesOff,
                    noLyrics, hooksUsable);
            }
            catch (Exception)
            {
                return StallReasons.DrawPathOff;
            }
        }

        private void StepSelfTest()
        {
            if (_selfTest == null || _proofRunning)
            {
                return;
            }

            _selfTest.Update(_now, _cam);
            _guard.Note(Parts.SelfTest, _selfTest.ReportLine);
        }

        /// <summary>
        /// Count the lyric pieces really drawn in the last frame and add them to the run
        /// total. The load self-test has its own result line and is not a lyric piece, so it
        /// is not counted here; the 30 s failsafe uses the same lyric-piece rule.
        /// </summary>
        private void UpdateDrawCount()
        {
            try
            {
                if (_wordsCut || _proofRunning)
                {
                    _drawLastFrame = 0;
                    return;
                }

                var pieces = 0;
                var nearest = -1.0;
                if (_painter != null && _painter.Enabled && _painter.ActiveCount > 0)
                {
                    pieces += _painter.ActiveCount;
                    if (_cam != null)
                    {
                        nearest = _painter.NearestDistance(_cam.transform.position);
                    }
                }

                if (_midair != null && _midair.Enabled && _midair.ActiveCount > 0)
                {
                    pieces += _midair.ActiveCount;
                    if (_cam != null)
                    {
                        var gateDistance = _midair.NearestDistance(_cam.transform.position);
                        if (gateDistance >= 0.0 && (nearest < 0.0 || gateDistance < nearest))
                        {
                            nearest = gateDistance;
                        }
                    }
                }

                if (_osd != null && _osd.Enabled && _osd.Showing)
                {
                    pieces++;
                    var osdDistance = _settings != null ? _settings.OsdDistance.Value : 0.5;
                    if (nearest < 0.0 || osdDistance < nearest)
                    {
                        nearest = osdDistance;
                    }
                }

                if (_canvasWords != null && _canvasWords.Showing)
                {
                    pieces++;
                    var canvasDistance = CanvasWordsView.DistanceMetres;
                    if (nearest < 0.0 || canvasDistance < nearest)
                    {
                        nearest = canvasDistance;
                    }
                }

                _drawLastFrame = pieces;
                if (pieces > 0)
                {
                    _drawTotal += pieces;
                    _lastDrawTime = _now;
                    if (nearest >= 0.0)
                    {
                        _lastDrawDistance = nearest;
                    }
                }
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Update, exception, _now);
            }
        }

        /// <summary>
        /// The camera the pilot looks through. Camera.main answered 'UIOverlayCamera' in Liftoff,
        /// a camera over the interface at a place of its own, so every ray started from the wrong
        /// eye and the words never landed where he looked. The game's screens are listed once in
        /// the log, with the one chosen marked.
        /// </summary>
        private Camera PickCamera()
        {
            var all = Camera.allCameras;
            var facts = new System.Collections.Generic.List<CameraFacts>(all.Length);
            var main = Camera.main;
            var mainIndex = -1;
            for (var i = 0; i < all.Length; i++)
            {
                var camera = all[i];
                if (camera == null)
                {
                    continue;
                }

                if (camera == main)
                {
                    mainIndex = facts.Count;
                }

                facts.Add(new CameraFacts
                {
                    Name = camera.name,
                    Tag = camera.tag,
                    Enabled = camera.isActiveAndEnabled,
                    Depth = camera.depth,
                    CullingMask = camera.cullingMask
                });
            }

            var chosen = CameraChoice.Pick(facts, mainIndex);
            if (_log != null && !_camerasLogged)
            {
                _camerasLogged = true;
                _log.Info("Cameras: " + facts.Count + " on, the one chosen is marked: " +
                             CameraChoice.Describe(facts, chosen) + ".");
            }

            if (chosen < 0 || chosen >= all.Length)
            {
                return null;
            }

            return all[chosen];
        }

        private void StepLookups()
        {
            if (_now >= _nextResultPoll)
            {
                _nextResultPoll = _now + 0.5;
                DrainLookups();
            }
        }

        private void StepNeon()
        {
            if (_workshop != null)
            {
                _workshop.Tick(_now, false);
            }
        }

        private void StepOsd()
        {
            if (_osd == null || (!_osdOn && !_osd.Enabled && _osd.Root == null))
            {
                return;
            }

            var enabled = _osdOn && !_wordsCut && !_proofRunning;
            if (!enabled)
            {
                if (_osd.Enabled || _osd.Root != null)
                {
                    _osd.Enabled = false;
                    _osd.Destroy();
                }

                return;
            }

            if (_cam == null)
            {
                if (_osd.Root != null)
                {
                    _osd.Enabled = false;
                    _osd.Destroy();
                }

                return;
            }

            // 1.161.89: the conductor's line index runs up to LeadSeconds early for the
            // wall lookahead, so the on-screen line picks the line at the song time itself.
            var lineNow = -1;
            if (_conductor != null && _conductor.Track != null)
            {
                lineNow = _conductor.Track.IndexAtStartOfGroup(_conductor.Time);
            }

            _osd.Enabled = true;
            _osd.Update(_now, _conductor != null ? _conductor.Track : null,
                lineNow,
                _conductor != null ? _conductor.Time : 0.0, _cam, _holdFinishedLinesOn);
        }

        /// <summary>
        /// True when the current lyric line has words to show but no wall piece is really on
        /// screen for it. The in-world on-screen line and the Unity GUI line both use this.
        /// Style Off and the all-words-off key stay off, as the user chose.
        /// </summary>
        private bool CurrentLineFallback(int lineNow, LyricTrack trackNow)
        {
            // HUD lyric text is removed. Missing surfaces are filled by air words instead.
            return false;
        }

        /// <summary>
        /// Feed the camera and the current lyric line to the small counter model before
        /// the painter runs, so a predicted spot is ready when a line is due.
        /// </summary>
        /// <summary>
        /// 1.161.7: tell the spot cache which song and map is playing. With the feature off
        /// this returns at once and never reads or writes the cache file.
        /// </summary>
        private void StepSpotMemory()
        {
            if (_spots == null || _conductor == null || _settings == null)
            {
                return;
            }

            var enabled = _settings.RememberSpots.Value;
            if (!enabled && !_spots.Active)
            {
                return;
            }

            _spots.Update(_conductor.Title, _conductor.Artist, CurrentSceneName(), enabled);
        }

        /// <summary>
        /// 1.161.16: the faint next-line preview. Off is one bool check and returns at once;
        /// on delegates to the small state machine, which does no per-frame allocation.
        /// </summary>
        /// <summary>
        /// 1.161.16: per-song hand-set look memory. The whole step is skipped while the
        /// feature is off, so there is no file read, write or per-frame work.
        /// </summary>
        private void StepSongLookMemory()
        {
            if (_lookMemory == null || _conductor == null || _settings == null)
            {
                return;
            }

            if (!_settings.RememberSongLook.Value)
            {
                if (_lookMemory.Active)
                {
                    _lookMemory.Disable();
                }

                _appliedLookKey = string.Empty;
                ClearLookMemoryFlags();
                return;
            }

            _lookMemory.Update(_conductor.Title, _conductor.Artist, true);
            var key = _lookMemory.SongKey;
            if (key.Length == 0 || string.Equals(key, _appliedLookKey, StringComparison.Ordinal))
            {
                return;
            }

            _appliedLookKey = key;
            RestoreSongLook();
        }

        private void ClearLookMemoryFlags()
        {
            _lookPresetFromMemory = false;
            _lookScaleFromMemory = false;
            _lookDistanceFromMemory = false;
        }

        /// <summary>
        /// 1.161.16: restore only the look values he set by hand, when the mod would otherwise
        /// use the default. AI emphasis and an active preset win, and a mid-song change is
        /// never overwritten because this runs once per song before any hand change.
        /// </summary>
        private void RestoreSongLook()
        {
            if (_lookMemory == null || _settings == null || _presets == null)
            {
                ClearLookMemoryFlags();
                return;
            }

            var saved = _lookMemory.Current;
            if (saved == null || saved.IsEmpty)
            {
                // 1.161.89: keep the reset result and refresh the live look, so the last
                // song's remembered word height or preset is not left on screen.
                var reset = ResetMemoryAppliedLook(true, true, true);
                RefreshAfterMemoryLook(reset);
                ClearLookMemoryFlags();
                return;
            }

            var presetDefault = _presets.Current.Kind == PresetKind.Medium;
            var presetActive = !presetDefault && !_lookPresetFromMemory;
            // 1.161.89: a remembered preset from the previous song owns WordHeight and
            // MaxDistance too. Without its flag the preset's 0.60 m and 300 m read as
            // hand-set values, so the next song's saved scale and distance were dropped.
            var scaleDefault = Math.Abs(_settings.WordHeight.Value -
                (float)ControlSettings.WordHeightDefault) < 0.0001f || _lookScaleFromMemory ||
                _lookPresetFromMemory;
            var distanceDefault = Math.Abs(_settings.MaxDistance.Value -
                (float)ControlSettings.MaxDistanceDefault) < 0.0001f || _lookDistanceFromMemory ||
                _lookPresetFromMemory;
            var plan = SongLookPrecedence.Plan(saved, true, _settings.AiEmphasis.Value,
                presetActive, presetDefault || _lookPresetFromMemory, scaleDefault, distanceDefault);
            if (plan.IsEmpty)
            {
                // 1.161.89: undo what memory applied for the previous song before the
                // flags are cleared, and refresh the live look. A value the user set by
                // hand for this run is not touched because its flag is already false.
                RefreshAfterMemoryLook(ResetMemoryAppliedLook(_lookPresetFromMemory,
                    _lookScaleFromMemory, _lookDistanceFromMemory));
                if (!_settings.AiEmphasis.Value)
                {
                    ClearLookMemoryFlags();
                }

                return;
            }

            var changed = false;
            var resetPreset = _lookPresetFromMemory && !plan.HasPreset;
            var resetScale = _lookScaleFromMemory && !plan.HasScale && !plan.HasPreset;
            var resetDistance = _lookDistanceFromMemory && !plan.HasDistance && !plan.HasPreset;
            changed = ResetMemoryAppliedLook(resetPreset, resetScale, resetDistance) || changed;
            if (resetPreset)
            {
                _lookPresetFromMemory = false;
                _lookScaleFromMemory = false;
                _lookDistanceFromMemory = false;
            }

            if (resetScale)
            {
                _lookScaleFromMemory = false;
            }

            if (resetDistance)
            {
                _lookDistanceFromMemory = false;
            }

            PresetKind kind;
            if (plan.HasPreset && Presets.TryParse(plan.Preset, out kind))
            {
                _presets.Apply(kind, false);
                _lookPresetFromMemory = true;
                _lookScaleFromMemory = false;
                _lookDistanceFromMemory = false;
                changed = true;
            }

            if (plan.HasScale)
            {
                _settings.WordHeight.Value = (float)plan.Scale;
                _lookScaleFromMemory = true;
                changed = true;
            }

            if (plan.HasDistance)
            {
                _settings.MaxDistance.Value = (float)plan.Distance;
                _lookDistanceFromMemory = true;
                changed = true;
            }

            RefreshAfterMemoryLook(changed);
        }

        /// <summary>
        /// 1.161.89: apply a memory look change to the live look. The rig caches the word
        /// height scale, the painter caches the placed words and the gates cache the row
        /// height, so a reset of the remembered values must refresh all three as well.
        /// </summary>
        private void RefreshAfterMemoryLook(bool changed)
        {
            if (!changed)
            {
                return;
            }

            if (_rig != null)
            {
                _rig.RebuildScale();
            }

            if (_painter != null)
            {
                _painter.RefreshTextLook();
            }

            if (_midair != null)
            {
                _midair.RefreshLayout();
            }
        }

        private bool ResetMemoryAppliedLook(bool preset, bool scale, bool distance)
        {
            var changed = false;
            if (preset && _presets != null && _presets.Current.Kind != PresetKind.Medium)
            {
                _presets.Apply(PresetKind.Medium, false);
                changed = true;
            }

            if (scale && Math.Abs(_settings.WordHeight.Value -
                    (float)ControlSettings.WordHeightDefault) > 0.0001f)
            {
                _settings.WordHeight.Value = (float)ControlSettings.WordHeightDefault;
                changed = true;
            }

            if (distance && Math.Abs(_settings.MaxDistance.Value -
                    (float)ControlSettings.MaxDistanceDefault) > 0.0001f)
            {
                _settings.MaxDistance.Value = (float)ControlSettings.MaxDistanceDefault;
                changed = true;
            }

            return changed;
        }

        private void NoteLookPresetChanged()
        {
            ClearLookMemoryFlags();
            if (_lookMemory == null || _settings == null || _conductor == null ||
                !_settings.RememberSongLook.Value)
            {
                return;
            }

            _lookMemory.Update(_conductor.Title, _conductor.Artist, true);
            if (_presets != null)
            {
                _lookMemory.NotePresetChanged(_presets.Current.Name);
            }

            _appliedLookKey = _lookMemory.SongKey;
        }

        private void NoteLookScaleChanged()
        {
            // 1.161.89: the F2 slider and the app change WordHeight. The text rig keeps the
            // metres per text unit from the last preset, so rebuild it here or the painted
            // words keep the old size.
            if (_rig != null)
            {
                _rig.RebuildScale();
            }

            if (_painter != null)
            {
                _painter.RefreshTextLook();
            }

            if (_midair != null)
            {
                _midair.RefreshLayout();
            }

            _lookScaleFromMemory = false;
            if (_lookMemory == null || _settings == null || _conductor == null ||
                !_settings.RememberSongLook.Value)
            {
                return;
            }

            _lookMemory.Update(_conductor.Title, _conductor.Artist, true);
            _lookMemory.NoteScaleChanged(_settings.WordHeight.Value);
            _appliedLookKey = _lookMemory.SongKey;
        }

        private void NoteLookDistanceChanged()
        {
            _lookDistanceFromMemory = false;
            if (_lookMemory == null || _settings == null || _conductor == null ||
                !_settings.RememberSongLook.Value)
            {
                return;
            }

            _lookMemory.Update(_conductor.Title, _conductor.Artist, true);
            _lookMemory.NoteDistanceChanged(_settings.MaxDistance.Value);
            _appliedLookKey = _lookMemory.SongKey;
        }

        private void StepNextLinePreview()
        {
            if (_nextLinePreview == null)
            {
                return;
            }

            if (!_nextLinePreviewOn)
            {
                if (_nextLinePreview.State.Active || _nextLinePreview.State.LineIndex >= 0)
                {
                    _nextLinePreview.Clear("off");
                }

                return;
            }

            if (_conductor == null || _painter == null || _cam == null)
            {
                _nextLinePreview.Clear("not ready");
                return;
            }

            var allowed = _paintOn && !_wordsCut && !_proofRunning && !GameIsLoading() &&
                          WorldStyles.ShowsWords(_style);
            _nextLinePreview.Update(true, _conductor.Time, _conductor.Clock.Running, allowed,
                _conductor.Track, _conductor.LineIndex, false, _cam, _spots,
                _prediction != null ? _prediction.Engine : null, _painter);
        }

        private void StepPrediction()
        {
            if (_prediction == null || _conductor == null)
            {
                return;
            }

            var track = _conductor.Track;
            var line = _conductor.LineIndex;
            var text = track != null && line >= 0 && line < track.Count
                ? (track.Lines[line].Text ?? string.Empty)
                : string.Empty;
            var shows = _painter != null && _painter.ShowsLine(line);
            var painterOn = _paintOn && !_wordsCut && !_proofRunning && !GameIsLoading() &&
                            WorldStyles.ShowsWords(_style);
            var map = CurrentSceneName();
            var stageStart = Stopwatch.GetTimestamp();
            _prediction.Update(_now, _cam, _conductor.Title, _conductor.Artist, map, line, text,
                shows, painterOn);
            _stages.Add(StageCostProfiler.Prediction,
                (Stopwatch.GetTimestamp() - stageStart) * CostMsPerTick);
        }

        private static string CurrentSceneName()
        {
            try
            {
                var scene = SceneManager.GetActiveScene();
                return string.IsNullOrEmpty(scene.name)
                    ? "map-" + scene.handle.ToString(CultureInfo.InvariantCulture)
                    : scene.name;
            }
            catch (Exception)
            {
                return "unknown map";
            }
        }

        private void StepPaint()
        {
            if (_painter == null)
            {
                return;
            }

            // 1.161.89: while the game loads a map there is no current level. Hold the
            // wall words off so no word is placed on the old map or on the loading screen;
            // the held painter clears its old words, and the scene reset starts the line
            // again on the new map.
            _painter.Enabled = _paintOn && !_wordsCut && !_proofRunning && !GameIsLoading() &&
                               WorldStyles.ShowsWords(_style);
            if (_ghostOn && _prediction != null && _cam != null && !_wordsCut &&
                _prediction.GhostActive && _prediction.GhostPose(out _, out var ghostCentre, out var ghostRight,
                    out var ghostUp, out var ghostWidth, out var ghostHeight))
            {
                _painter.SetGhostOutline(ghostCentre, ghostRight, ghostUp, ghostWidth, ghostHeight);
            }
            else
            {
                _painter.ClearGhostOutline();
            }

            var paintStart = Stopwatch.GetTimestamp();
            _painter.Update(_now, _conductor.Time, _conductor.Clock.Running, _cam, _conductor.Queue,
                _conductor.Track, _conductor.LineIndex);
            _stages.Add(StageCostProfiler.Paint,
                (Stopwatch.GetTimestamp() - paintStart) * CostMsPerTick);
            LogPaintState();
        }

        /// <summary>
        /// The Canvas fallback words, used only when the load self-test says the Canvas path
        /// drew. A world-space Canvas with Unity's built-in Text follows the camera; it is
        /// independent of TMP, the custom shader and the wall painter.
        /// </summary>
        private void StepCanvasWords()
        {
            // HUD-like canvas words are removed. All words go into the world.
            if (_canvasWords != null)
            {
                _canvasWords.Hide();
            }
        }

        /// <summary>
        /// Once a second, while the words are on but nothing is up, one line says why: the
        /// switch, the camera, the style, the line, the queue and the song time. A log can then
        /// name the one condition that stops the words instead of guessing.
        /// </summary>
        private void LogPaintState()
        {
            if (_painter == null || _wordsCut || !_paintOn || !WorldStyles.ShowsWords(_style))
            {
                _paintStateAt = 0.0;
                return;
            }

            if (_painter.ActiveCount > 0 || (_canvasWords != null && _canvasWords.Showing) ||
                _now < _paintStateAt)
            {
                return;
            }

            _paintStateAt = _now + 1.0;
            var track = _conductor.Track;
            var line = _conductor.LineIndex;
            var lineText = "no line";
            if (track != null && line >= 0 && line < track.Count)
            {
                var timed = track.Lines[line];
                var text = timed.Text ?? string.Empty;
                if (text.Length > 24)
                {
                    text = text.Substring(0, 24);
                }

                lineText = "line " + (line + 1) + " of " + track.Count + " (" + text + ")";
            }

            if (_failsafe != null && _failsafe.Fired)
            {
                // The one big line already gave the reason. No more retry noise.
                _paintStateAt = _now + 1e9;
                return;
            }

            _log.Info("Paint: words on, style " + WorldStyles.Name(_style) + ", camera " +
                         (_cam != null ? "'" + _cam.name + "'" : "none") + ", " + lineText +
                         ", song " + _conductor.Time.ToString("0.00", CultureInfo.InvariantCulture) + " s, " +
                         _conductor.Queue.Remaining + " word(s) waiting, " +
                         _painter.ActiveCount + " piece(s) up.");
        }

        /// <summary>
        /// Where the words are: a wall or a gate. It is a guarded part of its own, so a fault
        /// in the wall search can never stop the rest of the plugin.
        /// </summary>
        private void StepPlace()
        {
            if (_painter == null)
            {
                return;
            }

            UpdateWordsWhere(_now);
        }

        /// <summary>
        /// Where the words really are: on a wall or on a gate. One log line each time that
        /// changes, so the log and the panel tell the same story. A line with no surface waits
        /// in the queue; it is never placed in the air.
        /// </summary>
        private void UpdateWordsWhere(double now)
        {
            var painting = _paintOn && !_wordsCut && !_proofRunning && WorldStyles.ShowsWords(_style);
            var track = _conductor.Track;
            var line = _conductor.LineIndex;
            var hasLine = track != null && line >= 0 && line < track.Count;

            // A gate carries the words on its own, with or without the wall paint.
            if (_midair != null && _midairOn && !_wordsCut && !_proofRunning && _midair.ActiveCount > 0)
            {
                _emptySince = -1.0;
                SetWordsWhereState(WordsWhereState.Gate, _midair.ActiveCount);
                return;
            }

            if (!painting || !hasLine || _cam == null)
            {
                _emptySince = -1.0;
                SetWordsWhereState(WordsWhereState.None, 0);
                return;
            }

            if (_painter != null && _painter.ActiveCount > 0)
            {
                _emptySince = -1.0;
                SetWordsWhereState(WordsWhereState.Wall, _painter.ActiveCount);
                return;
            }

            if (_canvasWords != null && _canvasWords.Showing)
            {
                _emptySince = -1.0;
                SetWordsWhereState(WordsWhereState.Canvas, 0);
                return;
            }

            // No surface has taken this line yet. The words are never put in the air: they
            // are only ever painted on a wall, a floor or a gate, where they belong.
            SetWordsWhereState(WordsWhereState.Waiting, 0);
        }

        // 1.156.10: the four steady states and the piece count are cached, so the text and its
        // strings are only built when the state really changes.
        private void SetWordsWhereState(int code, int count)
        {
            if (!_wordsWhereState.Update(code, count))
            {
                return;
            }

            SetWordsWhereText(_wordsWhereState.Text);
        }

        private void SetWordsWhere(string where)
        {
            _wordsWhereState.Reset();
            SetWordsWhereText(where);
        }

        private void SetWordsWhereText(string where)
        {
            if (string.Equals(where, _wordsWhere, StringComparison.Ordinal))
            {
                return;
            }

            _wordsWhere = where;
            if (_log == null || string.IsNullOrEmpty(where))
            {
                return;
            }

            _log.Info("Words: " + where + ".");
        }

        private void StepGates()
        {
            if (_midair == null)
            {
                return;
            }

            var on = _midairOn && !_wordsCut && !_proofRunning && !GameIsLoading() &&
                     WorldStyles.ShowsWords(_style);
            if (!on && !_midair.Enabled && _midair.ActiveCount == 0)
            {
                return;
            }

            _midair.Enabled = on;
            _midair.Update(_now, _conductor.Time, _cam, _conductor.Track, _conductor.LineIndex);
        }

        private void StepReport()
        {
            // The first frame after the plugin loads writes the support report by itself.
            // It is written even if the older report page above could not be made.
            if (!_firstRunReportDone)
            {
                _firstRunReportDone = true;
                WriteRunReport("first frame");
            }

            if (_report == null)
            {
                return;
            }

            // 1.156.10: the report used to be filled and rendered every frame. It is
            // refreshed at most once a second now; the writer renders only on a change or
            // a first-phase tick.
            if (_report.RefreshDue(_now))
            {
                FillReport();
            }

            _report.Tick(_now);

            // A problem that appears later (no player after 10 s) opens the panel once.
            // A changed problem may open it again; a resolved one lets the panel fade.
            // 1.161.89: check at most four times a second so a persistent problem line
            // is not rebuilt as a new string every frame.
            if (_now >= _nextProblemAt)
            {
                _nextProblemAt = _now + 0.25;
                var problem = ProblemLine();
                if (!string.Equals(problem, _lastProblem, StringComparison.Ordinal))
                {
                    _lastProblem = problem;
                    if (!string.IsNullOrEmpty(problem))
                    {
                        ShowPanel(_now);
                    }
                }
            }

            // On the first frame with a filled report: anything wrong shows the panel by
            // itself, so a fault is never silent. A failed load self-test is written to the
            // log and the report only, not turned into an extra on-screen panel by itself.
            if (!_panelChecked)
            {
                _panelChecked = true;
                var allWell = PanelText.AllWell(Facts(), _report.Report);
                if (!allWell && !_report.Report.HasFaultOtherThan("selftest"))
                {
                    allWell = PanelText.AllWell(Facts(), null);
                }

                if (!allWell)
                {
                    ShowPanel(_now);
                }
            }

            UpdatePanelClock(_now);
            if (_statusCard.Visible)
            {
                _statusCard.Tick(_now);
                if (!_statusCard.Visible)
                {
                    _statusCardLines = new string[0];
                }
            }
        }

        /// <summary>
        /// Unity draws this itself, with its own font: no scene object, no font asset, so the
        /// panel and the menu still show when the text library cannot make a word.
        /// </summary>
        private void OnGUI()
        {
            try
            {
                DrawGui();
            }
            catch (Exception exception)
            {
                // The Unity GUI entry point never throws into the game; it retries next frame.
                _isolation.Report(Parts.Panel, exception, _now);
            }
        }

        private void DrawGui()
        {
            if (_quietNow)
            {
                return;
            }

            if (_stallLine.Length > 0)
            {
                try
                {
                    OnScreenUi.BigLine("Liftoff Lyrics: " + _stallLine);
                }
                catch (Exception)
                {
                    // The one-line message must never stop the panel or the game.
                }
            }

            if (_proofRunning && _proofSession.InDemo)
            {
                try
                {
                    OnScreenUi.ProofLine("PROOF " + _proofSession.Drawn + "/" + _proofSession.Total);
                }
                catch (Exception)
                {
                    // The proof counter is one small line; it must never stop the panel or the game.
                }
            }
            else if (!_proofRunning && _now < _proofResultUntil && _proofResultLine.Length > 0)
            {
                try
                {
                    OnScreenUi.ProofLine(_proofResultLine);
                }
                catch (Exception)
                {
                    // The final proof line must never stop the panel or the game.
                }
            }

            if (_now < _hintUntil && _hintText.Length > 0)
            {
                try
                {
                    OnScreenUi.HintLine(_hintText);
                }
                catch (Exception)
                {
                    // The hint line is one small message; it must never stop the panel or the game.
                }
            }

            if (_guard != null && _guard.IsOff(Parts.Panel))
            {
                return;
            }

            var drawing = (_mouseWindow != null && _mouseWindow.Open) ||
                          (_menu != null && _menu.Open) || (_songPicker != null && _songPicker.Open) ||
                          (_panelOn && _report != null) || _statusCard.Visible || _placementDebugOn ||
                          (_placementSelfTest != null && _placementSelfTest.Open) ||
                          (_ghostOn && _prediction != null && _prediction.GhostActive) ||
                          (_nextLinePreviewOn && _nextLinePreview != null && _nextLinePreview.State.Active);
            var started = drawing ? Stopwatch.GetTimestamp() : 0;
            try
            {
                if (_mouseWindow != null && _mouseWindow.Open)
                {
                    _mouseWindow.Draw();
                }

                if (_menu != null && _menu.Open)
                {
                    OnScreenUi.Menu(_menu);
                }

                if (_songPicker != null && _songPicker.Open)
                {
                    OnScreenUi.SongPicker(_songPicker);
                }

                if (_finder != null && _finder.Open)
                {
                    OnScreenUi.SongFinder(_finder);
                }

                if (_panelOn && _report != null)
                {
                    if (_panelLines.Count == 0 || _now >= _nextPanelAt)
                    {
                        _nextPanelAt = _now + 0.25;
                        _panelLines.Clear();
                        _panelLines.AddRange(PanelText.Build(Facts(), _report.Report));
                    }

                    OnScreenUi.Panel(_panelLines, _panelAlpha);
                }
                else if (_panelLines.Count > 0)
                {
                    _panelLines.Clear();
                }

                // F10 placement self-test screen. Closed by default: when closed this is one
                // timed bool check and no loop, no runner call and no draw work.
                var selfTestStart = Stopwatch.GetTimestamp();
                var selfTestOpen = _placementSelfTest != null && _placementSelfTest.Open;
                if (!selfTestOpen)
                {
                    _closedUi.NoteSelfTest(false, (Stopwatch.GetTimestamp() - selfTestStart) * CostMsPerTick);
                }
                else
                {
                    OnScreenUi.PlacementSelfTest(_placementSelfTest.Result, _placementSelfTest.FileNote);
                }

                // F9 placement overlay. Off by default: when off this is one bool check and
                // no loop, no list and no draw work. When on it shows the planned spots for
                // the next words, then the landed spot of the nearest word, and stage costs.
                if (_placementDebugOn && _painter != null && _cam != null)
                {
                    if (_now >= _nextPlacementDebugAt)
                    {
                        _nextPlacementDebugAt = _now + 0.25;
                        var pick = _painter.NearestPlacementDebug(_cam.transform.position, _cam.transform.forward);
                        var placementLines = PlacementDebug.Lines(pick);
                        _placementDebugList.Clear();
                        _placementDebugList.AddRange(placementLines);
                        var planned = _painter.GradeLines();
                        if (planned != null && planned.Count > 0)
                        {
                            _placementDebugList.Add("Next words before they land:");
                            _placementDebugList.AddRange(planned);
                        }

                        if (_prediction != null)
                        {
                            _placementDebugList.AddRange(_prediction.DecisionLines());
                        }

                        _placementDebugList.AddRange(_stages.StageLines());
                        _placementDebugList.Add(_stages.BudgetLine());
                        _placementDebugList.Add(_closedUi.ReportLine());
                        _placementDebugLines = _placementDebugList.ToArray();
                    }

                    OnScreenUi.PlacementDebug(_placementDebugLines);
                }

                // Ghost line. Off by default: when off this block is one bool check and
                // no projection, no list and no draw work.
                if (_ghostOn && _prediction != null && _cam != null && !_wordsCut)
                {
                    string ghostText;
                    Vector3 centre, right, up;
                    float ghostWidth, ghostHeight;
                    if (_prediction.GhostPose(out ghostText, out centre, out right, out up,
                            out ghostWidth, out ghostHeight))
                    {
                        DrawGhostLine(_cam, ghostText, centre, right, up, ghostWidth, ghostHeight);
                    }
                }

                // 1.161.16 next-line preview. Off by default: one bool check, no projection
                // and no draw work. On: faint plain text, hidden if it overlaps a live word.
                if (_nextLinePreviewOn && _nextLinePreview != null && _nextLinePreview.State.Active &&
                    _cam != null)
                {
                    DrawNextLinePreview(_cam, _nextLinePreview.State);
                }

                // ~ on-demand status card. Hidden by default: one bool check and no draw
                // call, no list build and no overlay cost while it stays hidden.
                if (_statusCard.Visible)
                {
                    OnScreenUi.StatusCard(_statusCardLines, _statusCard.Alpha);
                }
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Panel, exception, _now);
                try
                {
                    OnScreenUi.Fallback("FAIL panel: " + exception.Message);
                }
                catch (Exception)
                {
                    // If Unity's GUI itself is broken, the report still has the line.
                }
            }
            finally
            {
                if (drawing)
                {
                    var overlayMs = (Stopwatch.GetTimestamp() - started) * CostMsPerTick;
                    AddFrameCost(overlayMs);
                    _stages.Add(StageCostProfiler.Overlay, overlayMs);
                }
            }
        }

        /// <summary>
        /// 1.161.16: draw the very faint next-line preview at its projected spot box. The
        /// plain OnScreenUi label has no glow, effects or shadow and never enters emphasis.
        /// A preview whose screen box touches any live word is skipped, so it never covers
        /// the current line.
        /// </summary>
        private void DrawNextLinePreview(Camera cam, NextLinePreview preview)
        {
            if (cam == null || preview == null || !preview.Active || preview.Spot == null)
            {
                return;
            }

            var pose = preview.Pose;
            var centre = new Vector3((float)pose.Centre.X, (float)pose.Centre.Y, (float)pose.Centre.Z);
            var right = new Vector3((float)pose.Right.X, (float)pose.Right.Y, (float)pose.Right.Z);
            var up = new Vector3((float)pose.Up.X, (float)pose.Up.Y, (float)pose.Up.Z);
            var halfRight = right * ((float)Math.Max(0.20, pose.Width) * 0.5f);
            var halfUp = up * ((float)Math.Max(0.10, pose.Height) * 0.5f);
            var minX = float.MaxValue;
            var minY = float.MaxValue;
            var maxX = float.MinValue;
            var maxY = float.MinValue;
            for (var corner = 0; corner < 4; corner++)
            {
                var point = centre +
                            ((corner & 1) == 0 ? -halfRight : halfRight) +
                            ((corner & 2) == 0 ? -halfUp : halfUp);
                var screen = cam.WorldToScreenPoint(point);
                if (screen.z <= 0.05f)
                {
                    return;
                }

                minX = Mathf.Min(minX, screen.x);
                maxX = Mathf.Max(maxX, screen.x);
                minY = Mathf.Min(minY, screen.y);
                maxY = Mathf.Max(maxY, screen.y);
            }

            var w = maxX - minX;
            var h = maxY - minY;
            if (w < 4f || h < 4f || maxX < 0f || maxY < 0f ||
                minX > Screen.width || minY > Screen.height)
            {
                return;
            }

            if (_painter != null)
            {
                var box = ScreenBox.FromCorners(minX, minY, maxX, maxY);
                if (_painter.OverlapsLiveWord(box, cam))
                {
                    return;
                }
            }

            OnScreenUi.NextLineGhost(preview.Text, new Rect(minX, Screen.height - maxY, w, h));
        }

        /// <summary>Draw the faint outline of the predicted line at its predicted spot.</summary>
        private static void DrawGhostLine(Camera cam, string text, Vector3 centre, Vector3 right, Vector3 up,
            float width, float height)
        {
            if (cam == null)
            {
                return;
            }

            var halfRight = right * (Mathf.Max(0.10f, width) * 0.5f);
            var halfUp = up * (Mathf.Max(0.05f, height) * 0.5f);
            var minX = float.MaxValue;
            var minY = float.MaxValue;
            var maxX = float.MinValue;
            var maxY = float.MinValue;
            for (var corner = 0; corner < 4; corner++)
            {
                var point = centre +
                            ((corner & 1) == 0 ? -halfRight : halfRight) +
                            ((corner & 2) == 0 ? -halfUp : halfUp);
                var screen = cam.WorldToScreenPoint(point);
                if (screen.z <= 0.05f)
                {
                    return;
                }

                minX = Mathf.Min(minX, screen.x);
                maxX = Mathf.Max(maxX, screen.x);
                minY = Mathf.Min(minY, screen.y);
                maxY = Mathf.Max(maxY, screen.y);
            }

            var w = maxX - minX;
            var h = maxY - minY;
            if (w < 4f || h < 4f || maxX < 0f || maxY < 0f ||
                minX > Screen.width || minY > Screen.height)
            {
                return;
            }

            minX = Mathf.Clamp(minX, 2f, Screen.width - 2f);
            maxX = Mathf.Clamp(maxX, 2f, Screen.width - 2f);
            minY = Mathf.Clamp(minY, 2f, Screen.height - 2f);
            maxY = Mathf.Clamp(maxY, 2f, Screen.height - 2f);
            if (maxX - minX < 4f || maxY - minY < 4f)
            {
                return;
            }

            OnScreenUi.GhostLine(text, new Rect(minX, Screen.height - maxY, maxX - minX, maxY - minY));
        }

        /// <summary>What the panel says now, in one small set of facts.</summary>
        private PanelFacts Facts()
        {
            var facts = new PanelFacts();
            facts.Version = Plugin.PluginVersion;
            facts.Loop = _ready;
            facts.TextRoute = _rig == null
                ? null
                : (_rig.Unavailable ? "neon letters, no text library" : _rig.Route);
            facts.Shader = _rig == null ? null : _rig.ShaderPath;
            facts.Parts = PartsSummary();
            facts.PartsOff = _guard != null && _guard.Any;
            var localPlaying = _music != null && _music.HasFiles && _music.IsPlaying;
            var localWaiting = _music != null && _music.HasFiles && (_media == null || !_media.HasSong);
            facts.Source = localPlaying
                ? Clip(SourceReport.PanelLine("Music folder", SourceRoute.LocalFile, true, false), 72)
                : (localWaiting
                    ? Clip(SourceReport.PanelLine("Music folder", SourceRoute.LocalFile, false, false), 72)
                    : (_media != null ? Clip(_media.SourceLine, 72) : null));
            var artist = _conductor.Artist;
            var title = _conductor.Title;
            facts.Song = string.IsNullOrEmpty(title) && string.IsNullOrEmpty(artist)
                ? null
                : Clip(artist + " - " + title, 64);
            facts.LyricLines = _conductor.Track != null ? _conductor.Track.Count : 0;
            facts.LyricsWhy = Clip(_lyricsWhy, 120);
            facts.SafeMode = null;
            facts.Cue = Clip(CueReport.Line(_conductor.Track, _conductor.Time, _conductor.CueRules), 64);
            if (_guard.IsOff(Parts.Cost))
            {
                facts.Cost = "off: " + _guard.MessageOf(Parts.Cost);
            }
            else
            {
                try
                {
                    var meter = _wordsCut ? _cost.WordsOff : _cost.WordsOn;
                    facts.Cost = meter.PanelLine(_wordsCut);
                }
                catch (Exception exception)
                {
                    facts.Cost = "off: " + OneLine(exception.Message);
                    _isolation.Report(Parts.Cost, exception, _now);
                }
            }

            var signs = _painter != null ? _painter.ActiveCount : 0;
            if (_wordsCut)
            {
                facts.Words = "off (all words off for the cost meter)";
            }
            else if (signs > 0)
            {
                facts.Words = signs + " sign(s) up";
            }
            else if (!string.IsNullOrEmpty(_wordsWhere))
            {
                facts.Words = _wordsWhere;
            }
            else if (!_paintOn || !WorldStyles.ShowsWords(_style))
            {
                facts.Words = "off (style " + WorldStyles.Name(_style) + ")";
            }
            else
            {
                facts.Words = Clip(_lastHold.Length > 0 ? _lastHold : "looking for a surface", 60);

                // A line that waits for a surface is not a fault: red is for a real fault only.
                facts.WordsFault = false;
            }
            facts.Quality = _settings.QualityNow.PanelLine();
            facts.Halo = _style == WorldStyle.Neon && _workshop != null ? _workshop.HaloLine : null;
            facts.Highlight = HighlightReport.Noted ? HighlightReport.PanelLine : null;
            facts.HighlightBase = HighlightReport.Noted ? HighlightReport.BaseDetail : null;
            facts.HighlightBright = HighlightReport.Noted ? HighlightReport.BrightDetail : null;
            facts.Fault = _guard.Any
                ? _guard.Entries[0].Part + ": " + _guard.Entries[0].Message
                : (_isolation.AnyOff ? _isolation.OffEntries[0].Part + ": " + _isolation.OffEntries[0].Message : null);
            facts.Problem = ProblemLine();
            return facts;
        }

        /// <summary>"20 on, 2 off: Harmony patches, shader path" for the Numpad 5 panel.</summary>
        private string PartsSummary()
        {
            var names = Parts.All();
            var offNames = new System.Text.StringBuilder(64);
            var off = 0;
            for (var i = 0; i < names.Length; i++)
            {
                if (!_guard.IsOff(names[i]))
                {
                    continue;
                }

                if (off > 0)
                {
                    offNames.Append(", ");
                }

                offNames.Append(names[i]);
                off++;
            }

            if (off == 0)
            {
                return names.Length + " on, 0 off";
            }

            return names.Length - off + " on, " + off + " off: " + Clip(offNames.ToString(), 100);
        }

        /// <summary>
        /// One plain line on the Numpad 5 panel when words cannot work: the shader failed,
        /// no player reports a song after ten seconds, no lyric file fits, or an online
        /// lookup missed, timed out or failed. Null is quiet. The own clock carries on.
        /// </summary>
        private string ProblemLine()
        {
            try
            {
                var localFiles = _music != null && _music.HasFiles;
                var mediaHas = _media != null && _media.HasSong;
                if (_now - _startedAt >= 10.0 && !mediaHas && !localFiles)
                {
                    return "Problem: no song is playing after 10 s. Start a song, or press F7 / Numpad Enter for the report.";
                }

                var hasSong = mediaHas || localFiles;
                var looking = !string.IsNullOrEmpty(_lyricsWhy) &&
                              _lyricsWhy.StartsWith("looking up", StringComparison.OrdinalIgnoreCase);
                if (hasSong && !looking && !string.IsNullOrEmpty(_lookupProblem))
                {
                    return "Problem: " + _lookupProblem + "; the built-in clock keeps time.";
                }

                if (hasSong && _conductor.Track == null && !looking && !string.IsNullOrEmpty(_lyricsWhy))
                {
                    if (_library != null && _library.Files.Count == 0)
                    {
                        return "Problem: no lyric file was found in the lyrics folder; press " +
                               KeyName(_settings.KeyNextFile.Value) + " to look online.";
                    }

                    return "Problem: no lyric file fits this song; press " +
                           KeyName(_settings.KeyNextFile.Value) + " for another file, or F7 / Numpad Enter for the report.";
                }
            }
            catch (Exception)
            {
                // A problem line is a courtesy; it must never stop the rest of the panel.
            }

                        if (_style == WorldStyle.Channel && _workshop != null && !_workshop.ChannelReady)
            {
                return "Problem: " + _workshop.ChannelProblem + ".";
            }

            return null;
        }

        /// <summary>Why the level shows no piece this frame, in plain words.</summary>

        private string DrawWhy()
        {
            if (_wordsCut)
            {
                return "all words are off for the cost meter";
            }

            if (!_paintOn)
            {
                return "the level words are off";
            }

            if (_style == WorldStyle.Off)
            {
                return "the style is Off";
            }

            if (_osdOn && _conductor.Track == null)
            {
                return "no lyric line; the HUD is on";
            }

            if (_conductor.Track == null)
            {
                return "no lyric line";
            }

            if (!string.IsNullOrEmpty(_wordsWhere))
            {
                return _wordsWhere;
            }

            if (!string.IsNullOrEmpty(_lastHold))
            {
                return _lastHold;
            }

            return "the next frame may place one";
        }

        private bool WriteRunReport(string reason)
        {
            try
            {
                var stateOk = WriteRunState(reason);
                if (_runReport == null)
                {
                    return false;
                }

                var facts = BuildRunReportFacts(reason);
                string error;
                if (_runReport.Write(facts, out error))
                {
                    SafeLogInfo("Report: wrote " + _runReport.PathName + " (" + reason + ").");
                    return stateOk;
                }

                SafeLogWarning("Report: could not write " + _runReport.PathName + ": " + error +
                               ". The game carries on.");
                return false;
            }
            catch (Exception exception)
            {
                try
                {
                    if (_log != null)
                    {
                        _log.Warn("Report: " + exception.Message + ". The game carries on.");
                    }
                }
                catch (Exception)
                {
                    // The report is never allowed to reach the game as a fault.
                }

                return false;
            }
        }

        private void RecordEvent(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            try
            {
                _events.Add(line);
            }
            catch (Exception)
            {
                // The event ring is optional; a bad line never stops the game.
            }
        }

        private BugReportFacts BuildBugReportFacts(string reason)
        {
            var facts = new BugReportFacts
            {
                Reason = string.IsNullOrEmpty(reason) ? "report key" : reason,
                When = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                PluginVersion = Plugin.PluginVersion
            };

            try
            {
                var mediaHas = _media != null && _media.HasSong;
                var local = UseLocalSource() || (!mediaHas && _music != null && _music.HasFiles);
                var localTitle = _conductor != null && !string.IsNullOrEmpty(_conductor.Title)
                    ? _conductor.Title
                    : (_localSnapshot.Title ?? string.Empty);
                var localArtist = _conductor != null && !string.IsNullOrEmpty(_conductor.Artist)
                    ? _conductor.Artist
                    : (_localSnapshot.Artist ?? string.Empty);
                var title = local
                    ? localTitle
                    : (mediaHas ? _media.SongTitle : (_conductor != null ? _conductor.Title : string.Empty));
                var artist = local
                    ? localArtist
                    : (mediaHas ? _media.SongArtist : (_conductor != null ? _conductor.Artist : string.Empty));
                facts.SongTitle = string.IsNullOrEmpty(title) ? "none" : title;
                facts.SongArtist = string.IsNullOrEmpty(artist) ? "none" : artist;
                if (local)
                {
                    facts.AudioSource = SourceReport.PanelLine("Music folder", SourceRoute.LocalFile,
                        _localPlaying, false);
                }
                else if (_media != null && !string.IsNullOrEmpty(_media.SourceLine))
                {
                    facts.AudioSource = _media.SourceLine;
                }
                else
                {
                    facts.AudioSource = "none";
                }

                var clock = _conductor != null && _conductor.UsingMediaPosition
                    ? "player position live, smoothed between polls"
                    : "own clock from the last known position";
                var lyric = string.IsNullOrEmpty(_lyricSource) ? "none" : _lyricSource;
                var fit = string.IsNullOrEmpty(_lyricFit) ? "not checked yet" : _lyricFit;
                var shift = _conductor != null ? _conductor.Clock.AppliedShift : 0.0;
                facts.Timing = "Clock: " + clock + "; lyric source: " + lyric +
                               "; fit: " + fit + "; shift: " +
                               shift.ToString("0.0", CultureInfo.InvariantCulture) +
                               " s; tap sync: " +
                               (_conductor != null && _conductor.Taps.Enabled ? "on" : "off");
                facts.Style = WorldStyles.Name(_style);
                facts.Size = _presets != null ? _presets.Label : "none";
            }
            catch (Exception exception)
            {
                facts.Timing = "could not be read: " + OneLine(exception.Message);
            }

            try
            {
                if (_settings != null && _settings.Source != null)
                {
                    foreach (var pair in _settings.Source)
                    {
                        var section = pair.Key != null ? pair.Key.Section : string.Empty;
                        var key = pair.Key != null ? pair.Key.Key : string.Empty;
                        var value = string.Empty;
                        try
                        {
                            value = Convert.ToString(pair.Value != null ? pair.Value.BoxedValue : null,
                                CultureInfo.InvariantCulture) ?? string.Empty;
                        }
                        catch (Exception)
                        {
                            value = "could not be read";
                        }

                        facts.Settings.Add(section + " / " + key + " = " + value);
                    }

                    facts.Settings.Sort(StringComparer.Ordinal);
                }

                if (facts.Settings.Count == 0)
                {
                    facts.Settings.Add("Settings file: no values could be read");
                }
            }
            catch (Exception exception)
            {
                facts.Settings.Add("Settings read failed: " + OneLine(exception.Message));
            }

            try
            {
                facts.FrameProfile = _settings != null && _settings.ProfileFrames.Value
                    ? _profiler.ReportLine()
                    : "off (set Profile frames to true)";
                facts.StageBudget = _stages.BudgetLine();
                facts.StageCosts = new List<string>(_stages.StageLines());
                facts.ClosedUi = _closedUi.ReportLine();
            }
            catch (Exception exception)
            {
                facts.FrameProfile = "could not be read: " + OneLine(exception.Message);
                facts.StageBudget = "Stage budget: no reading";
                facts.StageCosts = new List<string>();
                facts.ClosedUi = "Closed UI: no reading";
            }

            try
            {
                if (_painter != null && _painter.WordStats != null)
                {
                    var stats = _painter.WordStats;
                    facts.Placed = stats.Placed;
                    facts.Refused = stats.Refused;
                    facts.Split = stats.Split;
                    facts.Faded = stats.Faded;
                    facts.Dropped = stats.Dropped;
                }
            }
            catch (Exception)
            {
                // The counts stay at zero if the painter cannot be read.
            }

            try
            {
                facts.Prediction = _prediction != null ? _prediction.ReportText() : "Model: not started";
            }
            catch (Exception)
            {
                facts.Prediction = "Model: could not be read";
            }

            try
            {
                facts.Events = _events.Copy();
            }
            catch (Exception)
            {
                facts.Events = new List<string>();
            }

            return facts;
        }

        private bool WriteBugReport(string reason)
        {
            try
            {
                if (_bugReport == null)
                {
                    return false;
                }

                var facts = BuildBugReportFacts(reason);
                WriteStageCostsFile();
                var song = !string.IsNullOrEmpty(facts.SongTitle) && facts.SongTitle != "none"
                    ? facts.SongTitle
                    : facts.SongArtist;
                if (string.IsNullOrEmpty(song) || song == "none")
                {
                    song = "no-song";
                }

                string path;
                string error;
                if (_bugReport.Write(facts, song, DateTime.Now, out path, out error))
                {
                    RecordEvent("Report file: wrote " + Path.GetFileName(path));
                    SafeLogInfo("Report file: wrote " + path + " (" + reason + ").");
                    return true;
                }

                SafeLogWarning("Report file: could not write in " + _bugReport.Folder + ": " + error +
                               ". The run carries on.");
                return false;
            }
            catch (Exception exception)
            {
                try
                {
                    if (_log != null)
                    {
                        _log.Warn("Report file: " + exception.Message + ". The run carries on.");
                    }
                }
                catch (Exception)
                {
                    // A failed report file must never reach the game as a fault.
                }

                return false;
            }
        }

        /// <summary>Write stage-costs.txt next to the fault report. Never throws.</summary>
        private void WriteStageCostsFile()
        {
            try
            {
                if (_bugReport == null || string.IsNullOrEmpty(_bugReport.Folder))
                {
                    return;
                }

                string path;
                string error;
                if (!StageCostFile.Write(_bugReport.Folder, _stages, Plugin.PluginVersion,
                        DateTime.Now, _closedUi.ReportLine(), out path, out error))
                {
                    if (!string.IsNullOrEmpty(error))
                    {
                        SafeLogWarning("Stage costs: could not write in " + _bugReport.Folder + ": " +
                                       OneLine(error) + ". The run carries on.");
                    }
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Stage costs: " + OneLine(exception.Message) + ". The run carries on.");
            }
        }

        private string SelfTestLine()
        {
            if (_selfTest != null)
            {
                return _selfTest.ReportLine;
            }

            if (_guard != null && _guard.IsOff(Parts.SelfTest))
            {
                return "selftest: failed: " + _guard.MessageOf(Parts.SelfTest);
            }

            return "selftest: failed: not run";
        }

        /// <summary>polling or patched: the state and report field drawPath.</summary>
        private string DrawPathName()
        {
            return _useCameraHook ? DrawPaths.Patched : DrawPaths.Polling;
        }

        private void HookSceneLoaded()
        {
            try
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneLoaded += OnSceneLoaded;
                var handle = CurrentSceneHandle();
                _sceneWatch.Remember(handle, SceneCount());
                if (_painter != null)
                {
                    _painter.EnterScene(handle);
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Scene hook failed: " + OneLine(exception.Message));
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                if (_ready)
                {
                    ResetForSceneChange("scene loaded: " + scene.name, scene.handle);
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Scene load reset failed: " + OneLine(exception.Message));
            }
        }

        /// <summary>Poll the active scene as a fallback when the scene event is not present.</summary>
        private void StepScene()
        {
            try
            {
                var handle = CurrentSceneHandle();
                if (_sceneWatch.Observe(handle, SceneCount(), GameIsLoading()))
                {
                    ResetForSceneChange("scene changed", handle);
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Scene check failed: " + OneLine(exception.Message));
            }
        }

        /// <summary>
        /// One scene change is one clean cut: no sign, mesh, material, halo, gate, placed word
        /// or wall cache from the old map may survive. The permanent parts of the mod stay.
        /// </summary>
        private void ResetForSceneChange(string reason, int sceneHandle)
        {
            if (_sceneResetBusy)
            {
                return;
            }

            _sceneResetBusy = true;
            try
            {
                _sceneWatch.Remember(sceneHandle, SceneCount());
                try
                {
                    DestroyDemoView();
                }
                catch (Exception exception)
                {
                    SafeLogWarning("Scene reset: demo view: " + OneLine(exception.Message));
                }

                try
                {
                    if (_prediction != null)
                    {
                        _prediction.ResetForMapChange();
                    }
                }
                catch (Exception exception)
                {
                    SafeLogWarning("Scene reset: prediction cache: " + OneLine(exception.Message));
                }

                if (_nextLinePreview != null)
                {
                    _nextLinePreview.Clear("map changed");
                }

                if (_painter != null)
                {
                    try
                    {
                        _painter.ResetForSceneChange(sceneHandle);
                    }
                    catch (Exception exception)
                    {
                        SafeLogWarning("Scene reset: wall paint: " + OneLine(exception.Message));
                    }
                }

                if (_midair != null)
                {
                    try
                    {
                        _midair.ResetForSceneChange();
                    }
                    catch (Exception exception)
                    {
                        SafeLogWarning("Scene reset: gate words: " + OneLine(exception.Message));
                    }
                }

                if (_workshop != null)
                {
                    try
                    {
                        _workshop.ResetForSceneChange();
                    }
                    catch (Exception exception)
                    {
                        SafeLogWarning("Scene reset: neon: " + OneLine(exception.Message));
                    }
                }

                _probeRequested = false;

                if (_canvasWords != null)
                {
                    try
                    {
                        _canvasWords.Hide();
                    }
                    catch (Exception exception)
                    {
                        SafeLogWarning("Scene reset: Canvas words: " + OneLine(exception.Message));
                    }
                }

                if (_selfTest != null)
                {
                    try
                    {
                        _selfTest.Dispose();
                    }
                    catch (Exception exception)
                    {
                        SafeLogWarning("Scene reset: self-test: " + OneLine(exception.Message));
                    }
                }

                if (_osd != null)
                {
                    try
                    {
                        _osd.Enabled = false;
                        _osd.SetHint(string.Empty, 0.0);
                        _osd.Update(_now, null, -1, 0.0, _cam);
                    }
                    catch (Exception exception)
                    {
                        SafeLogWarning("Scene reset: on-screen text: " + OneLine(exception.Message));
                    }
                }

                try
                {
                    ClosePlacementSelfTest("scene change");
                }
                catch (Exception exception)
                {
                    SafeLogWarning("Scene reset: placement self-test: " + OneLine(exception.Message));
                }

                // 1.161.89: the song keeps playing in the new map, so its built lyric
                // choices, choice position and fit state are kept for the next-file key
                // and the panel. Only map-owned state is cleared here.
                _manualTrack = null;
                _manualKey = string.Empty;
                _conductor.ResetForSceneChange();
                _lyricPath = string.Empty;
                _lookupProblem = null;
                _loggedSong = string.Empty;
                _cueLine = -1;
                _cueSongTime = 0.0;
                _lastHold = string.Empty;
                _holdSince = -1.0;
                _emptySince = -1.0;
                SetWordsWhere(string.Empty);
                _isolation.ResetLevel();
                ResetSafeMode();
                SafeLogInfo("Scene: " + reason + " (handle " + sceneHandle +
                            "). Cleared signs, meshes, materials, halos, gates, placed words and the surface cache.");
            }
            catch (Exception exception)
            {
                SafeLogWarning("Scene reset failed: " + OneLine(exception.Message));
            }
            finally
            {
                _sceneResetBusy = false;
            }
        }

        private static int CurrentSceneHandle()
        {
            try
            {
                return SceneManager.GetActiveScene().handle;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static int SceneCount()
        {
            try
            {
                return SceneManager.sceneCount;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static bool GameIsLoading()
        {
            try
            {
                return !SceneManager.GetActiveScene().isLoaded;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>mesh, canvas or none: the state and report field wordPath.</summary>
        private string WordPathName()
        {
            return _selfTest != null ? DrawPaths.NormalizeWordPath(_selfTest.Path) : DrawPaths.None;
        }

        /// <summary>
        /// The proof key: stop the current song line, measure 120 idle frames with no words
        /// drawn, then start the built-in twelve-second demo from the beginning with the path
        /// that passed the load self-test. No music and no internet are needed.
        /// </summary>
        private void StartProof(double now)
        {
            DestroyDemoView();
            _proofResultLine = string.Empty;
            _proofResultUntil = 0.0;
            try
            {
                // Hide the self-test word only when it has resolved. A press during the
                // short start window must not stop the self-test from choosing a path later.
                if (_selfTest != null && _selfTest.Visible)
                {
                    _selfTest.Finish();
                }
            }
            catch (Exception)
            {
                // The self-test word only needs to get out of the demo's way.
            }

            try
            {
                if (_painter != null)
                {
                    _painter.Clear();
                }

                if (_midair != null)
                {
                    _midair.Clear();
                }

                if (_canvasWords != null)
                {
                    _canvasWords.Hide();
                }

                if (_osd != null)
                {
                    _osd.Enabled = false;
                    _osd.Update(now, null, -1, 0.0, _cam);
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Proof: could not hide the current song line: " + OneLine(exception.Message));
            }

            _proofSession.Start(now, CurrentSceneHandle(), SceneCount());
            _proofRunning = true;
            _demoDue.Clear();

            _guard.Note(Parts.Proof, "idle (120 frames, no words)");
            SafeLogInfo("Proof: idle window started (120 frames with no words, wordPath " +
                        WordPathName() + ").");
        }

        /// <summary>After the 120 idle frames, start the twelve-second demo from zero.</summary>
        private void BeginProofDemo()
        {
            _proofSession.BeginDemo(_now);
            var path = WordPathName();
            if (path == DrawPaths.Mesh || path == DrawPaths.Canvas)
            {
                try
                {
                    var holder = _holder != null ? _holder.transform : null;
                    _demoView = new DemoView(_rig, holder, path);
                }
                catch (Exception exception)
                {
                    _demoView = null;
                    _proofSession.RecordFailure("demo view could not start: " + OneLine(exception.Message));
                }
            }
            else
            {
                _proofSession.RecordFailure("no word path passed the self-test");
            }

            _guard.Note(Parts.Proof, "running (path " + (path == DrawPaths.None ? "none" : path) +
                                      ", 0/" + _proofSession.Total + ")");
            SafeLogInfo("Proof: demo started (" + _proofSession.Total + " words, " +
                        ProofSession.DurationSeconds.ToString("0", CultureInfo.InvariantCulture) +
                        " s, wordPath " + path +
                        (_proofSession.Failure.Length > 0 ? "; " + _proofSession.Failure : string.Empty) + ").");
        }

        /// <summary>
        /// One frame of the proof run, guarded by Parts.Proof in Tick. The idle window is
        /// 120 measured frames with no words drawn; the demo window is the whole 12 s demo.
        /// Menu-open frames are skipped, and a game load or scene change marks the run invalid.
        /// </summary>
        private void StepProof()
        {
            if (!_proofRunning || !_proofSession.Running)
            {
                return;
            }

            var frameMs = Time.unscaledDeltaTime * 1000.0;
            var menuOpen = _menu != null && _menu.Open;
            _proofSession.SampleFrame(frameMs, menuOpen, GameIsLoading(),
                CurrentSceneHandle(), SceneCount());
            if (_proofSession.Invalid)
            {
                FinishProof();
                return;
            }

            if (_proofSession.Phase == ProofPhase.Idle)
            {
                if (_proofSession.IdleDone)
                {
                    BeginProofDemo();
                }

                return;
            }

            if (!_proofSession.InDemo)
            {
                return;
            }

            // Follow the camera every frame while the demo runs, not only on a word's
            // due second, so words already shown do not jump when the view turns.
            var placed = false;
            if (_demoView != null && _cam != null)
            {
                try
                {
                    placed = _demoView.Place(_cam);
                }
                catch (Exception exception)
                {
                    _proofSession.RecordFailure("demo view threw: " + OneLine(exception.Message));
                    DestroyDemoView();
                }
            }

            _proofSession.TakeDue(_now, _demoDue);
            if (_demoView != null && _demoDue.Count > 0)
            {
                if (placed)
                {
                    for (var i = 0; i < _demoDue.Count; i++)
                    {
                        var word = _demoDue[i];
                        var drew = _proofSession.TryDraw(word,
                            w => _demoView != null && _demoView.ShowWord(w.Index));
                        if (!drew)
                        {
                            if (_proofSession.Failure.Length == 0)
                            {
                                _proofSession.RecordFailure("demo view did not show word " +
                                    (word.Index + 1) + " ('" + word.Text + "')");
                            }

                            DestroyDemoView();
                            break;
                        }
                    }
                }
                else if (_cam == null)
                {
                    _proofSession.RecordFailure("no camera to place the demo in front of");
                }
            }

            if (_proofSession.IsOver(_now))
            {
                FinishProof();
                return;
            }

            _guard.Note(Parts.Proof, "running (PROOF " + _proofSession.Drawn + "/" + _proofSession.Total + ")");
        }

        /// <summary>End the run, store the nine lines, and write report, state and proof.</summary>
        private void FinishProof()
        {
            _proofSession.MarkFinished();
            _proofRunning = false;
            DestroyDemoView();

            SafeLogInfo("Proof: " + _proofSession.WordUpdates.ToString(CultureInfo.InvariantCulture) +
                        " word updates in the " +
                        ProofSession.DurationSeconds.ToString("0", CultureInfo.InvariantCulture) +
                        " s demo (one per word; an unchanged word set causes 0 string builds).");

            var facts = BuildProofFacts();
            var lines = ProofReport.BuildLines(facts);
            _lastProofLines = new List<string>(lines);
            var reportOk = WriteRunReport("proof");
            if (!reportOk)
            {
                // The report/state write is part of the proof: say FAIL and name it.
                facts.ReportWrittenOk = false;
                facts.ReportValue = "report or state write failed";
                lines = ProofReport.BuildLines(facts);
                _lastProofLines = new List<string>(lines);
                WriteRunState("proof");
            }

            _proofResultLine = lines[lines.Length - 1];
            _proofResultUntil = _now + 20.0;

            if (_proofWriter == null)
            {
                SafeLogWarning("Proof: could not write " + ProofReport.FileName +
                               ": no proof writer. The game carries on.");
            }
            else
            {
                string error;
                if (_proofWriter.WriteLines(lines, out error))
                {
                    SafeLogInfo("Proof: wrote " + _proofWriter.PathName + " (" + _proofSession.Drawn + "/" +
                                _proofSession.Total + " words).");
                }
                else
                {
                    SafeLogWarning("Proof: could not write " + _proofWriter.PathName + ": " + error +
                                   ". The game carries on.");
                }
            }

            _guard.Note(Parts.Proof, "done (" + _proofSession.Drawn + "/" + _proofSession.Total +
                                      "; " + lines[3] + ")");
        }

        private ProofFacts BuildProofFacts()
        {
            var facts = new ProofFacts();
            facts.PluginVersion = Plugin.PluginVersion;
            facts.CameraName = _cam != null && !string.IsNullOrEmpty(_cam.name) ? _cam.name : string.Empty;
            facts.DrawPath = DrawPathName();
            facts.WordPath = WordPathName();
            facts.DemoTotal = _proofSession.Total;
            facts.DemoDrawn = _proofSession.Drawn;
            facts.DemoPath = facts.WordPath == DrawPaths.None ? string.Empty : facts.WordPath;
            facts.IdleFrames = _proofSession.IdleFrames;
            facts.DemoFrames = _proofSession.DemoFrames;
            facts.IdleAverageMs = _proofSession.IdleAverageMs;
            facts.DemoAverageMs = _proofSession.DemoAverageMs;
            facts.TimingInvalidReason = _proofSession.InvalidReason;

            if (_proofSession.Drawn < _proofSession.Total)
            {
                var selfMesh = _selfTest != null ? _selfTest.MeshFailure : string.Empty;
                var selfCanvas = _selfTest != null ? _selfTest.CanvasFailure : string.Empty;
                var selfFail = _selfTest != null && _selfTest.Failed ? _selfTest.Failure : string.Empty;
                var demoReason = _proofSession.Failure.Length > 0
                    ? _proofSession.Failure
                    : "drew " + _proofSession.Drawn + " of " + _proofSession.Total + " words";
                if (facts.WordPath == DrawPaths.Mesh)
                {
                    facts.MeshFailure = demoReason;
                    facts.CanvasFailure = selfCanvas.Length > 0
                        ? selfCanvas
                        : (selfFail.Length > 0 ? selfFail : "not tried (mesh path was selected)");
                }
                else if (facts.WordPath == DrawPaths.Canvas)
                {
                    facts.MeshFailure = selfMesh.Length > 0
                        ? selfMesh
                        : (selfFail.Length > 0 ? selfFail : "not tried (canvas path was selected)");
                    facts.CanvasFailure = demoReason;
                }
                else
                {
                    facts.MeshFailure = selfMesh.Length > 0
                        ? selfMesh
                        : (selfFail.Length > 0 ? selfFail : "self-test did not pass");
                    facts.CanvasFailure = selfCanvas.Length > 0
                        ? selfCanvas
                        : (selfFail.Length > 0 ? selfFail : "self-test did not pass");
                }
            }

            try
            {
                var routesOff = _settings != null && !_settings.ReadMediaDirectly.Value &&
                                !_settings.StartMediaWatcher.Value;
                if (_guard != null && _guard.IsOff(Parts.Media))
                {
                    facts.MediaReadOk = false;
                    facts.MediaValue = "media reader off: " + _guard.MessageOf(Parts.Media);
                }
                else if (_media == null)
                {
                    facts.MediaReadOk = false;
                    facts.MediaValue = "media reader not built";
                }
                else if (routesOff)
                {
                    facts.MediaReadOk = false;
                    facts.MediaValue = "off in config: both media routes are off";
                }
                else
                {
                    facts.MediaReadOk = true;
                    var app = _media.PlayerLabel ?? string.Empty;
                    var title = _media.SongTitle ?? string.Empty;
                    var artist = _media.SongArtist ?? string.Empty;
                    var route = SourceReading.RouteName(_media.Route);
                    if (_media.HasSong)
                    {
                        var song = (artist.Length > 0 ? artist + " - " : string.Empty) + title;
                        if (song.Length == 0)
                        {
                            song = "song with no title";
                        }

                        facts.MediaValue = (app.Length > 0 ? app + ": " : string.Empty) +
                                           "'" + song + "' (" + route + ")";
                    }
                    else
                    {
                        facts.MediaValue = "no song playing; reader ready (" + route + ")";
                    }
                }
            }
            catch (Exception exception)
            {
                facts.MediaReadOk = false;
                facts.MediaValue = "media read failed: " + OneLine(exception.Message);
            }

            if (_runReport != null && _stateReport != null)
            {
                facts.ReportWrittenOk = true;
                facts.ReportValue = RunReport.FileName + " and " + RunState.FileName;
            }
            else
            {
                facts.ReportWrittenOk = false;
                facts.ReportValue = "no report writer";
            }

            return facts;
        }

        private void DestroyDemoView()
        {
            var view = _demoView;
            _demoView = null;
            if (view == null)
            {
                return;
            }

            try
            {
                view.Destroy();
            }
            catch (Exception exception)
            {
                SafeLogWarning("Proof: demo view could not close: " + OneLine(exception.Message));
            }
        }

        /// <summary>Write liftofflyrics-state.json next to the report. Never throws.</summary>
        private bool WriteRunState(string reason)
        {
            try
            {
                if (_stateReport == null)
                {
                    return false;
                }

                var facts = BuildRunStateFacts(reason);
                string error;
                if (_stateReport.Write(facts, out error))
                {
                    SafeLogInfo("State: wrote " + _stateReport.PathName + " (" + reason + ").");
                    return true;
                }

                SafeLogWarning("State: could not write " + _stateReport.PathName + ": " + error +
                               ". The game carries on.");
                return false;
            }
            catch (Exception exception)
            {
                SafeLogWarning("State: " + exception.Message + ". The game carries on.");
                return false;
            }
        }

        private RunStateFacts BuildRunStateFacts(string reason)
        {
            var facts = new RunStateFacts
            {
                WrittenAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                Reason = string.IsNullOrEmpty(reason) ? "first frame" : reason,
                DrawPath = DrawPathName(),
                WordPath = WordPathName(),
                SelfTest = SelfTestLine(),
                ProofLines = _lastProofLines != null
                    ? new List<string>(_lastProofLines)
                    : new List<string>()
            };

            SafeReadState("song title", () =>
            {
                if (UseLocalSource())
                {
                    facts.SongTitle = _conductor != null && !string.IsNullOrEmpty(_conductor.Title)
                        ? _conductor.Title
                        : (_localSnapshot.Title ?? string.Empty);
                }
                else
                {
                    facts.SongTitle = _media != null ? (_media.SongTitle ?? string.Empty) : string.Empty;
                }
            });
            SafeReadState("song artist", () =>
            {
                if (UseLocalSource())
                {
                    facts.SongArtist = _conductor != null && !string.IsNullOrEmpty(_conductor.Artist)
                        ? _conductor.Artist
                        : (_localSnapshot.Artist ?? string.Empty);
                }
                else
                {
                    facts.SongArtist = _media != null ? (_media.SongArtist ?? string.Empty) : string.Empty;
                }
            });
            SafeReadState("lyric source", () =>
            {
                var source = _lyricOrigin;
                if (_conductor != null && _conductor.Track != null &&
                    StateLyricSources.Normalize(source) == StateLyricSources.None)
                {
                    // A track with no recorded origin can still say where its text came from.
                    source = !string.IsNullOrEmpty(_lyricSource) &&
                             _lyricSource.IndexOf("lrclib", StringComparison.OrdinalIgnoreCase) >= 0
                        ? StateLyricSources.Cache
                        : StateLyricSources.File;
                }

                facts.LyricSource = StateLyricSources.Normalize(source);
                facts.TimedLineCount = _conductor != null && _conductor.Track != null
                    ? _conductor.Track.Count
                    : 0;
                facts.CurrentLineIndex = _conductor != null ? _conductor.LineIndex : -1;
            });
            SafeReadState("draw count", () =>
            {
                facts.PiecesDrawnLastFrame = _drawLastFrame;
                facts.PiecesDrawnTotal = _drawTotal;
                facts.LastDrawTime = _lastDrawTime;
                facts.Distance = _lastDrawDistance;
            });
            SafeReadState("camera", () =>
            {
                if (_cam == null)
                {
                    return;
                }

                var transform = _cam.transform;
                var position = transform.position;
                var rotation = transform.rotation;
                var scale = transform.localScale;
                facts.CameraPosX = position.x;
                facts.CameraPosY = position.y;
                facts.CameraPosZ = position.z;
                facts.CameraRotX = rotation.x;
                facts.CameraRotY = rotation.y;
                facts.CameraRotZ = rotation.z;
                facts.CameraRotW = rotation.w;
                facts.CameraScale = scale.x;
                var near = _cam.nearClipPlane;
                if (float.IsNaN(near) || float.IsInfinity(near))
                {
                    near = -1f;
                }

                facts.NearPlane = near;
            });
            SafeReadState("text scale, shader and material", () =>
            {
                if (_rig != null)
                {
                    facts.Scale = _rig.Scale;
                }

                string shaderName;
                string materialName;
                if (_painter != null && _painter.TryActiveLook(out shaderName, out materialName))
                {
                    facts.ShaderName = shaderName;
                    facts.MaterialName = materialName;
                }
                else if (_osd != null && _osd.Showing)
                {
                    facts.ShaderName = _osd.ShaderName;
                    facts.MaterialName = _osd.MaterialName;
                }
                else if (_canvasWords != null && _canvasWords.Showing)
                {
                    facts.ShaderName = _canvasWords.ShaderName;
                    facts.MaterialName = _canvasWords.MaterialName;
                }
                else if (_rig != null)
                {
                    facts.ShaderName = _rig.SharedShaderName;
                    facts.MaterialName = _rig.SharedMaterialName;
                }
            });
            SafeReadState("hook lines", () =>
            {
                var targets = HookTargets.All();
                for (var i = 0; i < targets.Count; i++)
                {
                    var target = targets[i];
                    HookCheckResult found = null;
                    for (var j = 0; j < _hookChecks.Count; j++)
                    {
                        var check = _hookChecks[j];
                        if (check != null && check.Target != null &&
                            string.Equals(check.Target.Id, target.Id, StringComparison.Ordinal))
                        {
                            found = check;
                            break;
                        }
                    }

                    facts.HarmonyHooks.Add(found != null
                        ? found.Line
                        : "NOT FOUND  Hook " + target.Id + ": not checked");
                }
            });

            return facts;
        }

        private static void SafeReadState(string part, Action read)
        {
            try
            {
                read();
            }
            catch (Exception exception)
            {
                // One unreadable field stays at its safe default; the state file is still written.
                System.Diagnostics.Debug.WriteLine("State field '" + part + "' could not be read: " + exception.Message);
            }
        }

        private RunReportFacts BuildRunReportFacts(string reason)
        {
            var facts = new RunReportFacts
            {
                Reason = string.IsNullOrEmpty(reason) ? "first frame" : reason,
                When = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            };

            SafeRead("the version", facts, () =>
            {
                facts.PluginVersion = Plugin.PluginVersion;
                var assembly = typeof(BepInEx.BaseUnityPlugin).Assembly;
                var version = assembly.GetName().Version;
                facts.BepInExVersion = version != null ? version.ToString() : string.Empty;
                facts.GameName = Application.productName;
                facts.GameVersion = Application.version;
                facts.UnityVersion = Application.unityVersion;
            });

            SafeRead("the shader", facts, () =>
            {
                if (_rig == null)
                {
                    facts.ShaderState = "FAIL";
                    facts.ShaderDetail = "the text rig is not built; no words can be made";
                    return;
                }

                if (_rig.Unavailable)
                {
                    facts.ShaderState = "PASS";
                    facts.ShaderDetail = "no text library; neon letters are used, so no text shader is needed";
                    return;
                }

                facts.ShaderPath = _rig.ShaderPath;
                facts.ShaderState = "PASS";
                facts.ShaderDetail = _rig.ShaderDetail;
            });

            SafeRead("online lookup", facts, () =>
            {
                facts.OnlineLookup = LookupSettingText();
            });

            SafeRead("the lyric folder", facts, () =>
            {
                facts.LyricFolder = _settings.LyricsFolderPath;
                facts.LyricFiles = _library != null ? _library.Files.Count : 0;
                if (_conductor.Track != null && !string.IsNullOrEmpty(_lyricPath))
                {
                    facts.LyricFile = Path.GetFileName(_lyricPath);
                    if (!string.IsNullOrEmpty(_lyricSource) &&
                        _lyricSource.IndexOf("lrclib", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        facts.LyricSource = "lrclib.net";
                    }
                    else if (!string.IsNullOrEmpty(_lyricSource) &&
                             _lyricSource.StartsWith("your Lyrics folder", StringComparison.OrdinalIgnoreCase))
                    {
                        facts.LyricSource = "your Lyrics folder";
                    }
                    else if (!string.IsNullOrEmpty(_lyricSource))
                    {
                        facts.LyricSource = _lyricSource;
                    }
                }
                else
                {
                    facts.LyricWhy = string.IsNullOrEmpty(_lyricsWhy)
                        ? "no lyric set has been chosen yet"
                        : _lyricsWhy;
                }
            });

            SafeRead("the media route", facts, () =>
            {
                var mediaHas = _media != null && _media.HasSong;
                var localActive = UseLocalSource();
                var local = localActive || (!mediaHas && _music != null && _music.HasFiles);
                var manual = _media != null && _media.Route == SourceRoute.Manual;
                if (!mediaHas && !local && !manual)
                {
                    facts.MediaState = "NOT FOUND";
                    facts.MediaRouteWhy = "no player is reporting a song; the words use our own clock";
                    return;
                }

                facts.MediaState = "PASS";
                facts.MediaRoute = local
                    ? SourceReading.RouteName(SourceRoute.LocalFile)
                    : SourceReading.RouteName(_media.Route);
                facts.PlayerApp = local
                    ? MediaSourceLabel.LocalFile
                    : (mediaHas ? _media.PlayerLabel : "manual keys");

                facts.SongTitle = localActive
                    ? (_conductor != null && !string.IsNullOrEmpty(_conductor.Title)
                        ? _conductor.Title
                        : (_localSnapshot.Title ?? string.Empty))
                    : (mediaHas ? _media.SongTitle : _conductor.Title);
                facts.SongArtist = localActive
                    ? (_conductor != null && !string.IsNullOrEmpty(_conductor.Artist)
                        ? _conductor.Artist
                        : (_localSnapshot.Artist ?? string.Empty))
                    : (mediaHas ? _media.SongArtist : _conductor.Artist);

                if (local)
                {
                    facts.Position = _music.Time.ToString("0.0", CultureInfo.InvariantCulture) + " s, " +
                                     (_music.IsPlaying ? "live from the local file" : "from our own clock");
                }
                else if (mediaHas && _media.PositionLive && _media.HasPosition)
                {
                    facts.Position = _media.PositionNow.ToString("0.0", CultureInfo.InvariantCulture) +
                                     " s, live from the player";
                }
                else
                {
                    facts.Position = _conductor.Time.ToString("0.0", CultureInfo.InvariantCulture) +
                                     " s, from our own clock";
                }
            });

            SafeRead("the display", facts, () =>
            {
                facts.DisplayMode = "level words " + OnOff(_paintOn) + ", HUD " +
                                    OnOff(_osdOn) + ", gate words " + OnOff(_midairOn);
                if (_wordsCut)
                {
                    facts.DisplayMode += " (all words off for the cost meter)";
                }
                facts.Style = WorldStyles.Name(_style);
                var shift = _conductor.Clock.AppliedShift;
                facts.Offset = (shift > 0.0 ? "+" : string.Empty) +
                               shift.ToString("0.0", CultureInfo.InvariantCulture) + " s";
                facts.Size = _presets != null ? _presets.Label : string.Empty;
                facts.Panel = _panelOn ? "open" : "closed";
                facts.SelfTest = SelfTestLine();

                var pieces = _painter != null ? _painter.ActiveCount : 0;
                var gates = _midair != null ? _midair.ActiveCount : 0;
                var osdUp = _osdOn && !_wordsCut && _osd != null && _osd.Showing;
                if (pieces > 0 || gates > 0 || osdUp)
                {
                    facts.DrawingState = "PASS";
                    facts.Drawing = pieces + " level piece(s)";
                    if (pieces > 0)
                    {
                        facts.Drawing += " at " + _painter.ReportPositions(24);
                    }

                    facts.Drawing += ", " + gates + " gate piece(s)";
                    if (gates > 0)
                    {
                        facts.Drawing += " at " + _midair.ReportPositions(6);
                    }

                    facts.Drawing += osdUp ? "; HUD on" : "; HUD off";
                }
                else
                {
                    facts.DrawingState = "NOT FOUND";
                    facts.Drawing = "nothing drawn: " + DrawWhy();
                }

            });

            facts.SelfTest = SelfTestLine();
            facts.DrawPath = DrawPathName();
            facts.WordPath = WordPathName();
            facts.ProofLines = _lastProofLines != null
                ? new List<string>(_lastProofLines)
                : new List<string>();

            SafeRead("the cost meter", facts, () =>
            {
                facts.FrameCostOn = _cost.WordsOn.ReportLine();
                facts.FrameCostOff = _cost.WordsOff.ReportLine();
                facts.StageBudget = _stages.BudgetLine();
                facts.StageCosts = new List<string>(_stages.StageLines());
                facts.ClosedUi = _closedUi.ReportLine();
                facts.ProfileFrames = _settings.ProfileFrames.Value
                    ? _profiler.ReportLine()
                    : "off (set Profile frames to true)";

                var renderers = 0;
                var drawCalls = 0;
                int partRenderers;
                int partDraws;
                CostStats.CountRenderers(_holder, out partRenderers, out partDraws);
                renderers += partRenderers;
                drawCalls += partDraws;
                if (_osd != null)
                {
                    CostStats.CountRenderers(_osd.Root, out partRenderers, out partDraws);
                    renderers += partRenderers;
                    drawCalls += partDraws;
                }

                facts.Renderers = CostStats.Number(renderers);
                facts.DrawCalls = CostStats.Number(drawCalls);

                var tracks = new List<LyricTrack>(_lyricChoices.Count + 2);
                if (_conductor.Track != null)
                {
                    tracks.Add(_conductor.Track);
                }

                if (_manualTrack != null)
                {
                    tracks.Add(_manualTrack);
                }

                for (var i = 0; i < _lyricChoices.Count; i++)
                {
                    var choice = _lyricChoices[i];
                    if (choice != null && choice.Track != null)
                    {
                        tracks.Add(choice.Track);
                    }
                }

                var sets = 0;
                var lyricBytes = LyricMemory.EstimateBytes(tracks, out sets);
                facts.LyricMemory = CostStats.Number(lyricBytes) + " bytes in " +
                                    CostStats.Number(sets) + " set(s)";

                long textureBytes = 0;
                var textureCount = 0;
                if (_rig != null)
                {
                    textureBytes += _rig.OwnedTextureBytes();
                    textureCount += _rig.OwnedTextureCount();
                }

                if (_workshop != null)
                {
                    textureBytes += _workshop.TextureBytes;
                    textureCount += _workshop.TextureCount;
                }

                facts.TextureMemory = CostStats.Number(textureBytes) + " bytes in " +
                                      CostStats.Number(textureCount) + " texture(s)";
            });

            SafeRead("the key list", facts, () =>
            {
                var keys = _settings.KeyList();
                for (var i = 0; i < keys.Count; i++)
                {
                    var line = keys[i].Key + " = " + KeyName(keys[i].Value.Value);
                    if (string.Equals(keys[i].Key, "write the report", StringComparison.Ordinal))
                    {
                        var names = new List<string> { "F7", "Numpad Enter" };
                        var custom = KeyName(keys[i].Value.Value);
                        if (!names.Contains(custom))
                        {
                            names.Insert(0, custom);
                        }

                        line = "write the report = " + string.Join(", ", names.ToArray());
                    }
                    else if (string.Equals(keys[i].Key, "run the demo proof", StringComparison.Ordinal))
                    {
                        var names = new List<string> { "Numpad ." };
                        var custom = KeyName(keys[i].Value.Value);
                        if (!names.Contains(custom))
                        {
                            names.Insert(0, custom);
                        }

                        line = "run the demo proof = " + string.Join(", ", names.ToArray());
                    }
                    else if (string.Equals(keys[i].Key, "tap the beat", StringComparison.Ordinal))
                    {
                        line += " (Ctrl with it forgets the tap shift)";
                    }
                    else if (string.Equals(keys[i].Key, "word style", StringComparison.Ordinal))
                    {
                        line += " (Shift with it steps the colour)";
                    }

                    facts.Keys.Add(line);
                }

                // Two keys are not settings: Escape closes the menu, and the old style key
                // still works beside the one the config names.
                facts.Keys.Add("close the settings menu = Escape");
                facts.Keys.Add("word style, old key = " + KeyName(Settings.StyleFallbackKey));
            });

            SafeRead("the log lines", facts, () =>
            {
                if (_plugin != null && _plugin.LogRing != null)
                {
                    facts.LogLines = _plugin.LogRing.Copy();
                }
                else
                {
                    facts.Missing.Add("the log lines: the log ring was not made");
                }
            });

            SafeRead("the hook checks", facts, () =>
            {
                for (var i = 0; i < _hookChecks.Count; i++)
                {
                    facts.HookLines.Add(_hookChecks[i].Line);
                }
            });

            SafeRead("the optional parts", facts, () =>
            {
                var names = Parts.All();
                for (var i = 0; i < names.Length; i++)
                {
                    facts.PartLines.Add(_guard.DiagnosisLine(names[i]));
                }
            });

            return facts;
        }

        /// <summary>
        /// The 30 s failsafe: no piece has been drawn since a song was detected. Write one
        /// page to liftofflyrics-report.txt with every part's own report and the hook check.
        /// </summary>
        private void WriteFailsafeDiagnosis()
        {
            try
            {
                var facts = new FailsafeFacts
                {
                    Version = Plugin.PluginVersion,
                    When = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    Song = _conductor != null
                        ? ((_conductor.Artist ?? string.Empty) + " - " + (_conductor.Title ?? string.Empty)).Trim()
                        : string.Empty,
                    Trigger = "song detected; no piece drawn within 30 s",
                    SelfTest = SelfTestLine()
                };

                var names = Parts.All();
                for (var i = 0; i < names.Length; i++)
                {
                    facts.PartLines.Add(_guard.DiagnosisLine(names[i]));
                }

                for (var i = 0; i < _hookChecks.Count; i++)
                {
                    facts.HookLines.Add(_hookChecks[i].Line);
                }

                facts.DetailLines.Add("Camera: " + (_cam != null ? "'" + _cam.name + "'" : "none") +
                                      "; route " + (_useCameraHook ? "Harmony hook" : "polling Camera.main in Update"));
                facts.DetailLines.Add("drawPath: " + DrawPathName() + "; wordPath: " + WordPathName() +
                                      "; words route " + (_canvasWords != null && _canvasWords.Showing
                                          ? "world-space Canvas with Unity Text"
                                          : "mesh/TMP path"));
                facts.DetailLines.Add("Hooks: " + (_hooks != null ? _hooks.StatusLine : "not built") +
                                      "; " + (_useCameraHook ? "patches active" : "no patches"));
                facts.DetailLines.Add("Media: " + (_media != null ? _media.SourceLine : "off") +
                                      "; song poll: " + (_guard.IsOff(Parts.Song) ? _guard.DetailOf(Parts.Song) : "on"));
                facts.DetailLines.Add("Song: " + facts.Song + "; key '" + (_conductor != null ? _conductor.SongKey : string.Empty) +
                                      "'; line " + (_conductor != null ? _conductor.LineIndex : -1) +
                                      "; track " + (_conductor != null && _conductor.Track != null ? _conductor.Track.Count : 0) +
                                      " line(s)");
                facts.DetailLines.Add("Lyrics: " + (_lyricPath.Length > 0 ? Path.GetFileName(_lyricPath) : "none") +
                                      "; why: " + OneLine(_lyricsWhy));
                facts.DetailLines.Add("Words: " + (_wordsWhere.Length > 0 ? _wordsWhere : "none") +
                                      "; level paint " + OnOff(_paintOn) + "; osd " + OnOff(_osdOn) +
                                      "; gates " + OnOff(_midairOn) + "; placed " +
                                      (_painter != null ? _painter.ActiveCount : 0) + "; gates up " +
                                      (_midair != null ? _midair.ActiveCount : 0));
                facts.DetailLines.Add("Style: " + WorldStyles.Name(_style) + "; held: " + OneLine(_lastHold) +
                                      "; paint state: " + OneLine(DrawWhy()));
                facts.DetailLines.Add("Parts detail: shader " + (_rig != null ? _rig.ShaderPath : "none") +
                                      "; library " + (_library != null ? _library.Files.Count + " file(s)" : "off") +
                                      "; lookup " + (_fetcher != null && _fetcher.Enabled ? "on" : "off") +
                                      "; cost " + (_guard.IsOff(Parts.Cost) ? "off" : "on"));
                facts.DetailLines.Add("Failsafe timer: " + _failsafe.SecondsSongsWaiting(_now).ToString("0.0", CultureInfo.InvariantCulture) +
                                      " s with this song; reason: " + (_stallLine.Length > 0 ? _stallLine : "none"));

                if (_plugin != null && _plugin.LogRing != null)
                {
                    var logs = _plugin.LogRing.Copy();
                    for (var i = 0; i < logs.Count; i++)
                    {
                        facts.LogLines.Add(logs[i]);
                    }
                }

                var text = FailsafeDiagnosis.Build(facts);
                string error;
                var wrote = false;
                if (_runReport != null)
                {
                    wrote = _runReport.WriteText(text, out error);
                }
                else
                {
                    var folder = !string.IsNullOrEmpty(_plugin.GameRoot) ? _plugin.GameRoot : _plugin.PluginFolder;
                    var path = Path.Combine(folder, RunReport.FileName);
                    try
                    {
                        Directory.CreateDirectory(folder);
                        wrote = FileResilience.WriteAtomic(path, text, out error);
                    }
                    catch (Exception exception)
                    {
                        error = exception.Message;
                        wrote = false;
                    }
                }

                if (wrote)
                {
                    SafeLogInfo("Failsafe: no piece drawn 30 s after a song was detected; wrote " +
                                (_runReport != null ? _runReport.PathName : RunReport.FileName) + ".");
                }
                else
                {
                    SafeLogWarning("Failsafe: could not write the diagnosis: " + error);
                }

                WriteRunState("30 s failsafe");
                _panelOn = true;
                _panelStays = true;
                _panelAlpha = 1f;
            }
            catch (Exception exception)
            {
                SafeLogWarning("Failsafe: diagnosis failed: " + exception.Message);
            }
        }

        private static void SafeRead(string part, RunReportFacts facts, Action read)
        {
            try
            {
                read();
            }
            catch (Exception exception)
            {
                facts.Missing.Add(part + ": " + exception.Message);
            }
        }

        private static string OnOff(bool value)
        {
            return value ? "on" : "off";
        }

        private static string Clip(string value, int most)
        {
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }

            return value.Length <= most ? value : value.Substring(0, most).TrimEnd() + "...";
        }

        /// <summary>Show the panel. It stays while something is wrong and fades otherwise.</summary>
        private void ShowPanel(double now)
        {
            _panelOn = true;
            _panelFrom = now;
            _panelStays = !PanelText.AllWell(Facts(), _report != null ? _report.Report : null);
            _panelAlpha = 1f;
        }

        private void UpdatePanelClock(double now)
        {
            if (!_panelOn)
            {
                _panelAlpha = 0f;
                return;
            }

            // Re-check once a second: a problem that clears must not pin the panel open.
            if (now >= _nextPanelCheck)
            {
                _nextPanelCheck = now + 1.0;
                try
                {
                    var stays = !PanelText.AllWell(Facts(), _report != null ? _report.Report : null);
                    if (_panelStays && !stays)
                    {
                        _panelFrom = now;
                    }

                    _panelStays = stays;
                }
                catch (Exception)
                {
                    // A panel check must never press a key or stop the report.
                }
            }

            if (_panelStays)
            {
                _panelAlpha = 1f;
                return;
            }

            var left = _panelFrom + 10.0 - now;
            if (left <= 0.0)
            {
                _panelOn = false;
                _panelAlpha = 0f;
                return;
            }

            _panelAlpha = left < 1.0 ? (float)left : 1f;
        }

        /// <summary>
        /// 1.161.16 build the on-demand status card lines from the live switches. Called
        /// only when the key shows the card; hidden means no list and no strings.
        /// </summary>
        private string[] BuildStatusCardLines()
        {
            return StatusCard.BuildLines(
                Plugin.PluginVersion,
                _settings != null && _settings.RememberSpots.Value,
                _settings != null && _settings.NextLinePreview.Value,
                _settings != null && _settings.RememberSongLook.Value,
                _settings != null && _settings.NudgeLine.Value,
                _settings != null && _settings.KeepCentreClear.Value);
        }

        /// <summary>
        /// One line per item for report.txt: what the mod sees now, and what it does not see
        /// yet. Rebuilt in place; the writer decides when the file is due.
        /// </summary>
        private void FillReport()
        {
            var report = _report.Report;

            report.Pass("BepInEx", typeof(BepInEx.BaseUnityPlugin).Assembly.GetName().Version.ToString());
            report.Pass("Plugin", Plugin.PluginName + " " + Plugin.PluginVersion);

            var gameVersion = Application.version;
            report.Pass("Game", Application.productName +
                (string.IsNullOrEmpty(gameVersion) ? ", version not set by the game" : " " + gameVersion));
            report.Pass("Unity", Application.unityVersion);

            for (var i = 0; i < _hookChecks.Count; i++)
            {
                var check = _hookChecks[i];
                var target = check != null ? check.Target : null;
                if (target == null)
                {
                    continue;
                }

                // The report line is the self-check line exactly, so the PASS or NOT FOUND
                // text in report.txt is the same text as in the log.
                var line = check.Line ?? string.Empty;
                var colon = line.IndexOf(": ", StringComparison.Ordinal);
                var detail = colon >= 0 ? line.Substring(colon + 2) : line;
                if (check.Found)
                {
                    report.Pass("Hook " + target.Id, detail);
                }
                else
                {
                    report.NotFound("Hook " + target.Id, detail);
                }
            }

            if (_rig != null && !_rig.Unavailable)
            {
                report.Pass("Text", _rig.Describe());
                report.Pass("Shader", _rig.ShaderPath);
                report.Pass("Text glow", _rig.GlowDetail);
                report.Pass("Text shader", _rig.ShaderDetail);
            }
            else if (_rig != null)
            {
                // Neon letters need no font. This is a working fallback, not a fault: the
                // words still show. The Words line below is the one that says if nothing shows.
                report.Pass("Text", "neon letters, a working fallback: " + _rig.Fault);
                report.Pass("Shader", _rig.ShaderPath);
                report.Pass("Text glow", _rig.GlowDetail);
                report.Pass("Text shader", _rig.ShaderDetail);
            }
            else
            {
                report.Waiting("Text", "not built yet");
                report.Waiting("Shader", "not built yet");
                report.Waiting("Text glow", "not built yet");
                report.Waiting("Text shader", "not built yet");
            }

            // The one line that says whether words are really on screen.
            var signs = _painter != null ? _painter.ActiveCount : 0;
            var wordsOff = _wordsCut || !_paintOn || !WorldStyles.ShowsWords(_style);
            if (signs > 0)
            {
                _holdSince = -1.0;
                report.Pass("Words", signs + " sign(s) up in the world");
            }
            else if (_wordsCut)
            {
                report.Waiting("Words", "the words are off for the cost meter (" +
                                        KeyName(_settings.KeyWordsToggle.Value) + " turns them on again)");
            }
            else if (wordsOff)
            {
                report.Waiting("Words", "the words are off (style " + WorldStyles.Name(_style) +
                                        "): press " + _settings.KeyPaint.Value + " in flight");
            }
            else if (_conductor.Track == null || _conductor.LineIndex < 0)
            {
                report.Waiting("Words", "paint is on, no lyric line to show yet");
            }
            else if (_holdSince >= 0.0 && _now - _holdSince >= 5.0)
            {
                report.Fail("Words", "no surface found for " + ((int)(_now - _holdSince)) + " s: " + _lastHold);
            }
            else
            {
                report.Waiting("Words", _lastHold.Length > 0 ? _lastHold : "looking for a surface");
            }

            report.Pass("Keys", _settings.KeyPaint.Value + " words on the level, " +
                                _settings.KeyStyle.Value + " style, " +
                                _settings.KeyTap.Value + " tap the beat" +
                                (_keySeen ? " (a key was read)" : " (no key pressed yet)"));

            if (_style == WorldStyle.Neon)
            {
                report.Pass("Style shader", _workshop != null ? _workshop.ShaderLine : "none found");
                report.Pass("HALO", _workshop != null ? _workshop.HaloLine : "none found");
            }
            else
            {
                report.Pass("Style shader", "not used, the style is " + WorldStyles.Name(_style));
            }

            if (string.IsNullOrEmpty(_bloomText) && _now >= 2.0)
            {
                try
                {
                    _bloomText = BloomProbe.Find();
                }
                catch (Exception exception)
                {
                    _bloomText = "could not check: " + exception.Message;
                }
            }

            if (string.IsNullOrEmpty(_bloomText))
            {
                report.Waiting("Bloom", "not checked yet");
            }
            else if (_bloomText.StartsWith("found", StringComparison.OrdinalIgnoreCase))
            {
                report.Pass("Bloom", _bloomText);
            }
            else
            {
                report.Waiting("Bloom", _bloomText + "; the neon look is flatter without it");
            }

            if (!_probeRequested && _now >= 2.0)
            {
                _probeRequested = true;
                if (_workshop != null)
                {
                    try
                    {
                        _workshop.ProbeOnce();
                    }
                    catch (Exception exception)
                    {
                        SafeLogWarning("Real bloom check: " + OneLine(exception.Message));
                    }
                }
            }

            if (!_probeRequested || _workshop == null)
            {
                report.Waiting("Real bloom", "not checked yet");
                report.Waiting("Game neon material", "not checked yet");
            }
            else
            {
                report.Pass("Real bloom", _workshop.RealBloomReportLine);
                report.Pass("Game neon material", _workshop.GameNeonReportLine);
            }

            if (_music != null && _music.HasFiles)
            {
                report.Pass("Music", _music.Ready
                    ? "the song file " + _music.FileName + ", " +
                      _music.Length.ToString("0.0", CultureInfo.InvariantCulture) +
                      " s, played by the mod: the words follow this audio exactly"
                    : "song folder found, loading " + _music.FileName + ": " + _music.Problem);
            }

            if (_media != null)
            {
                report.Pass("Source", _media.SourceLine +
                    (string.IsNullOrEmpty(_media.ModeLine) ? string.Empty : " - " + _media.ModeLine));
            }
            else
            {
                report.Waiting("Media", "no media route yet");
            }

            var artist = _conductor.Artist;
            var title = _conductor.Title;
            if (!string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(artist))
            {
                report.Pass("Song", (artist ?? string.Empty) + " - " + (title ?? string.Empty));
            }
            else
            {
                report.Waiting("Song", "nothing playing yet");
            }

            var lines = _conductor.Track != null ? _conductor.Track.Count : 0;
            if (lines > 0)
            {
                report.Pass("Lyrics", lines + " line(s)");
                report.Pass("Lyric source", string.IsNullOrEmpty(_lyricSource) ? "a file" : _lyricSource);
            }
            else
            {
                report.Waiting("Lyrics", string.IsNullOrEmpty(_lyricsWhy)
                    ? "no lyric line yet"
                    : _lyricsWhy);
                report.Waiting("Lyric source", string.IsNullOrEmpty(_lyricSource) ? "-" : _lyricSource);
            }

            report.Set("Lyric fit", lines > 0 ? ReportState.Pass : ReportState.Waiting,
                string.IsNullOrEmpty(_lyricFit) ? "not checked yet" : _lyricFit);
            report.Pass("Online lookup", LookupSettingText());

            var selfTest = SelfTestLine();
            var selfTestColon = selfTest.IndexOf(": ", StringComparison.Ordinal);
            var selfTestDetail = selfTestColon >= 0 ? selfTest.Substring(selfTestColon + 2) : selfTest;
            report.Set("selftest", selfTest.StartsWith("selftest: drawn", StringComparison.Ordinal)
                    ? ReportState.Pass
                    : ReportState.Fail,
                selfTestDetail);

            report.Set("Cue", lines > 0 ? ReportState.Pass : ReportState.Waiting,
                CueReport.Line(_conductor.Track, _conductor.Time, _conductor.CueRules));

            report.Set("Splits", _painter != null && _painter.ActiveCount > 0
                    ? ReportState.Pass
                    : ReportState.Waiting,
                _painter != null ? _painter.SplitReport() : "no piece up");

            report.Pass("Preset", _presets != null ? _presets.Label : "none");
            report.Pass("Song look", CurrentSongHasSavedLook()
                ? "saved for this song"
                : (HasSong() ? "no saved look; using the start preset" : "no song yet"));
            report.Pass("Look values", "palette " + (_settings != null ? _settings.ActivePaletteText : "-") +
                                ", accent colour " + OnOff(_settings != null && _settings.ActiveEmphasis) +
                                ", recent word colour " + OnOff(_settings != null && _settings.ActiveRecent) +
                                ", fit box " + ConfigRule.Show(_settings != null ? _settings.ActiveMaxBlockWidth : 0f) + " m");
            report.Pass("Style", WorldStyles.Name(_style));
            report.Pass("Highlight", HighlightReport.Noted
                ? HighlightReport.Detail
                : "HIGHLIGHT: split layers - not painted yet");
            report.Pass("Visible words", _settings.MaxVisibleWords.Value +
                                " word(s) at once (1 to 24)");
            report.Pass("Cues", _settings.CueWords.Value + " words, " + _settings.CueChars.Value +
                                " characters per cue (1 to 6 words, 6 to 40 characters)");
            report.Pass("Dwell", ConfigRule.Show(_settings.DwellShortest.Value) + " to " +
                                ConfigRule.Show(_settings.DwellLongest.Value) + " s");
            report.Pass("Timing memory", _settings.RememberTiming.Value
                                ? "on (saved timing per song)"
                                : "off (file timing)");
            report.Pass("Placement limits", "distance " + ConfigRule.Show(_settings.MinDistance.Value) +
                                "-" + ConfigRule.Show(_settings.MaxDistance.Value) + " m from you, line area " +
                                ConfigRule.Show(_settings.LineAreaRadius.Value) + " m from the first word");
            report.Pass("Stage costs", _stages.BudgetLine());
            report.Pass("Neon look", _settings != null
                ? NeonSignLook.Describe(_settings.LookNow)
                : "no settings");
            report.Pass("Closed UI", _closedUi.ReportLine());
            report.Pass("Word fade", "in " + ConfigRule.Show(_settings.FadeInSeconds.Value) + " s; out " +
                                ConfigRule.Show(_settings.FadeSeconds.Value) +
                                " s only at window or line end; letters stay fixed");
            report.Pass("Clutter gaps", ConfigRule.Show(SurfaceGuard.AroundWordGapMetres) +
                                " m around each word, " +
                                ConfigRule.Show(SurfaceGuard.BetweenWordsGapMetres) +
                                " m between words; no word or ghost overlap");
            report.Pass("Curve and face limits", "curve tilt " +
                                ConfigRule.Show(CurvePlacement.MaxNeighbourTiltDegrees) +
                                " deg between neighbouring letters, bend " +
                                ConfigRule.Show(CurvePlacement.MaxBendDegrees) +
                                " deg max over a word, level; no spot under " +
                                ConfigRule.Show(SurfaceGuard.FaceDistanceMetres) + " m inside " +
                                ConfigRule.Show(SurfaceGuard.FaceAngleDegrees) + " deg of the view");
            report.Pass("Tap", (_conductor.Taps.Enabled ? "on" : "off") + ", window " +
                                ConfigRule.Show(_conductor.Taps.Window) + " s");

            if (_configNotes.Count == 0)
            {
                report.Pass("Config", SettingsCheck.Summary(_configNotes));
            }
            else
            {
                report.Fail("Config", SettingsCheck.Summary(_configNotes));
            }

            var activeFaults = _guard.Any || _isolation.AnyOff;
            if (activeFaults)
            {
                var parts = new System.Text.StringBuilder(64);
                for (var i = 0; i < _guard.Entries.Count; i++)
                {
                    if (i > 0)
                    {
                        parts.Append("; ");
                    }

                    parts.Append(_guard.Entries[i].Part).Append(": ")
                        .Append(_guard.Entries[i].Message);
                    report.Fail("Part " + _guard.Entries[i].Part, "off: " + _guard.Entries[i].Message);
                }

                for (var i = 0; i < _isolation.OffEntries.Count; i++)
                {
                    if (parts.Length > 0)
                    {
                        parts.Append("; ");
                    }

                    parts.Append(_isolation.OffEntries[i].Part).Append(": ")
                        .Append(_isolation.OffEntries[i].Message);
                    report.Fail("Part " + _isolation.OffEntries[i].Part,
                        "off for this level: " + _isolation.OffEntries[i].Message);
                }

                report.Fail("Faults", parts.ToString());
            }
            else if (!string.IsNullOrEmpty(_faultStack))
            {
                // The failed parts are reset for the new song, but the file he sends must
                // still carry the last stack. It is kept as WAITING, not red.
                report.Pass("Faults", "none this song; last fault: " + _lastFaultPart + ": " +
                                          _lastFaultMessage);
            }
            else
            {
                report.Pass("Faults", "none");
            }

            if (!string.IsNullOrEmpty(_faultStack))
            {
                report.Set("Fault stack", activeFaults ? ReportState.Fail : ReportState.Waiting,
                    OneLine(_faultStack, 1400));
            }

            report.Pass("Safe mode", "off; each part is optional and turns off on its own; the other parts keep working");
        }

        private static string OneLine(string text)
        {
            return OneLine(text, 200);
        }

        private void SafeLogInfo(string text)
        {
            if (_log == null || string.IsNullOrEmpty(text))
            {
                return;
            }

            RecordEvent(text);
            try
            {
                _log.Info(text);
            }
            catch (Exception)
            {
                // A log line never stops the game or another part.
            }
        }

        private void SafeLogWarning(string text)
        {
            if (_log == null || string.IsNullOrEmpty(text))
            {
                return;
            }

            RecordEvent(text);
            try
            {
                _log.Warn(text);
            }
            catch (Exception)
            {
                // A log line never stops the game or another part.
            }
        }

        /// <summary>A stack in one report line, with the useful part first.</summary>
        private static string OneLine(string text, int most)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var one = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
            return one.Length <= most ? one : one.Substring(0, most).TrimEnd() + "...";
        }

        private void ReadKeys(double now)
        {
            LogFirstKey();

            if (_settings != null && Input.GetKeyDown(_settings.KeySelfTest.Value))
            {
                TogglePlacementSelfTest(now);
                return;
            }

            if (_placementSelfTest != null && _placementSelfTest.Open)
            {
                if (Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Return))
                {
                    CopyPlacementSelfTest();
                }
                else if (Input.GetKeyDown(KeyCode.Escape))
                {
                    ClosePlacementSelfTest("Escape");
                }

                return;
            }

            if (_settings != null && Input.GetKeyDown(_settings.KeyControlWindow.Value))
            {
                if (_mouseWindow != null)
                {
                    _mouseWindow.Toggle();
                    _log.Info("Keys: " + _settings.KeyControlWindow.Value + " control window " +
                                 (_mouseWindow.Open ? "open" : "closed") + ".");
                }
                else
                {
                    ShowControlError(_settings.KeyControlWindow.Value, UserMessages.ControlWindowUnavailable);
                }

                return;
            }

            if (_mouseWindow != null && _mouseWindow.Open && Input.GetKeyDown(KeyCode.Escape))
            {
                _mouseWindow.Close();
                return;
            }

            if (_settings != null && Input.GetKeyDown(_settings.KeyPlacementDebug.Value))
            {
                TogglePlacementDebug(now);
            }

            if (_songPicker != null && _songPicker.Open)
            {
                ReadSongPickerKeys();
                return;
            }

            if (_finder != null && _finder.Open)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(_settings.KeyMenu.Value))
                {
                    _finder.Close();
                    return;
                }

                if (Input.GetKeyDown(KeyCode.Backspace))
                {
                    _finder.Backspace();
                    return;
                }

                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    _finder.Enter();
                    return;
                }

                if (Input.GetKeyDown(_settings.KeyEarlier.Value))
                {
                    _finder.Move(-1);
                    return;
                }

                if (Input.GetKeyDown(_settings.KeyLater.Value))
                {
                    _finder.Move(1);
                    return;
                }

                foreach (char typed in Input.inputString)
                {
                    _finder.Type(typed);
                }

                return;
            }

            // While the menu is open the number pad moves inside it, and nothing it does
            // reaches the words behind it.
            if (_menu != null && _menu.Open)
            {
                if (Input.GetKeyDown(_settings.KeyMenu.Value))
                {
                    CloseMenu();
                    return;
                }

                if (Input.GetKeyDown(_settings.KeyEarlier.Value))
                {
                    _menu.Move(-1);
                    return;
                }

                if (Input.GetKeyDown(_settings.KeyLater.Value))
                {
                    _menu.Move(1);
                    return;
                }

                if (Input.GetKeyDown(_settings.KeyStartNow.Value))
                {
                    _menu.Change();
                    return;
                }

                if (Input.GetKeyDown(_settings.KeyForgetOffset.Value) || Input.GetKeyDown(KeyCode.Escape))
                {
                    CloseMenu();
                }

                return;
            }

            if (Input.GetKeyDown(_settings.KeySongPicker.Value))
            {
                if (_songPicker == null)
                {
                    ShowControlError(_settings.KeySongPicker.Value, UserMessages.SongPickerUnavailable);
                    return;
                }

                if (_menu != null && _menu.Open)
                {
                    _menu.Close();
                }

                OpenSongPicker();
                return;
            }

            // 1.161.16: manual nudges for the showing line. One bool check while the
            // feature is off, so the keys do nothing and cost nothing then.
            if (_settings.NudgeLine.Value)
            {
                if (Input.GetKeyDown(_settings.KeyNudgeLeft.Value))
                {
                    NudgeLineKey(LineNudgeAction.Left, now);
                }

                if (Input.GetKeyDown(_settings.KeyNudgeRight.Value))
                {
                    NudgeLineKey(LineNudgeAction.Right, now);
                }

                if (Input.GetKeyDown(_settings.KeyNudgeTurnLeft.Value))
                {
                    NudgeLineKey(LineNudgeAction.TurnLeft, now);
                }

                if (Input.GetKeyDown(_settings.KeyNudgeTurnRight.Value))
                {
                    NudgeLineKey(LineNudgeAction.TurnRight, now);
                }

                if (Input.GetKeyDown(_settings.KeyNudgeReset.Value))
                {
                    ResetNudgeLine(CtrlDown(), now);
                }
            }

            if (Input.GetKeyDown(_settings.KeyMenu.Value))
            {
                if (_menu == null)
                {
                    ShowControlError(_settings.KeyMenu.Value, UserMessages.SettingsMenuUnavailable);
                    return;
                }

                _menu.Toggle();
                _log.Info("Keys: " + _settings.KeyMenu.Value + " opened the settings menu. " +
                             _settings.KeyLater.Value + " next, " + _settings.KeyEarlier.Value +
                             " back, " + _settings.KeyStartNow.Value + " changes, " +
                             _settings.KeyMenu.Value + " or " + _settings.KeyForgetOffset.Value +
                             " closes and saves.");
                return;
            }

            if (Input.GetKeyDown(_settings.KeyStatusCard.Value))
            {
                if (_statusCard.Toggle(now))
                {
                    _statusCardLines = BuildStatusCardLines();
                    _log.Info("Keys: " + _settings.KeyStatusCard.Value + " shows the status card.");
                }
                else
                {
                    _statusCardLines = new string[0];
                    _log.Info("Keys: " + _settings.KeyStatusCard.Value + " hid the status card.");
                }

                return;
            }

            if (Input.GetKeyDown(_settings.KeyPanel.Value))
            {
                if (_panelOn)
                {
                    _panelOn = false;
                    _panelAlpha = 0f;
                    _log.Info("Keys: " + _settings.KeyPanel.Value + " hid the diagnostic panel.");
                }
                else
                {
                    if (_report == null)
                    {
                        ShowControlError(_settings.KeyPanel.Value, UserMessages.PanelUnavailable);
                        return;
                    }

                    ShowPanel(now);
                    _log.Info("Keys: " + _settings.KeyPanel.Value + " shows the diagnostic panel.");
                }

                return;
            }

            if (Input.GetKeyDown(_settings.KeyWordsToggle.Value))
            {
                ToggleWordsCut(now);
            }

            if (Input.GetKeyDown(_settings.KeyPaint.Value))
            {
                _paintOn = !_paintOn;
                if (_settings != null)
                {
                    // 1.161.89: the report settings dump and the run report read this
                    // value, so the live key keeps them in step with the switch.
                    _settings.PaintOnStart.Value = _paintOn;
                    SaveConfig();
                }

                if (!_paintOn && _painter != null)
                {
                    _painter.Clear();
                }

                _log.Info("Keys: " + _settings.KeyPaint.Value + " pressed. Words on the level are " +
                             (_paintOn ? "on" : "off") + ", style " + WorldStyles.Name(_style) +
                             (_style == WorldStyle.Off
                                 ? " (Off shows no words; press " + _settings.KeyStyle.Value + ")"
                                 : string.Empty) + ".");
                if (_paintOn)
                {
                    var reason = WordsFailureReason();
                    if (!string.IsNullOrEmpty(reason))
                    {
                        ShowControlError(_settings.KeyPaint.Value, reason);
                    }
                }

                ShowPanel(now);
            }

            if (Input.GetKeyDown(_settings.KeyOsd.Value))
            {
                SetOsdOn(!_osdOn, now);
            }

            if (Input.GetKeyDown(_settings.KeyMidair.Value))
            {
                SetMidairOn(!_midairOn, now);
            }

            ReadNextFileKey(now);

            if (Input.GetKeyDown(_settings.KeyPlayPause.Value))
            {
                if (_music != null && _music.HasFiles)
                {
                    var playing = _music.Toggle();
                    _hintText = playing ? "song playing" : "song paused";
                    _hintUntil = now + 1.4;
                    _log.Info("Keys: the song is " + (playing ? "playing" : "paused") +".");
                }
                else
                {
                    // No song file: this key starts the words at 0:00 for the player he is
                    // listening to. F1 taps sync, Numpad 7 and 8 nudge.
                    if (StartNow(now))
                    {
                        _hintText = "words start at 0:00";
                        _hintUntil = now + 1.4;
                        _log.Info("Keys: " + _settings.KeyPlayPause.Value +
                                     " starts the words at 0:00. " + _settings.KeyTap.Value +
                                     " taps sync; " + _settings.KeyEarlier.Value + " and " +
                                     _settings.KeyLater.Value + " nudge.");
                    }
                }
            }

            if (Input.GetKeyDown(_settings.KeyStartNow.Value))
            {
                StartNow(now);
            }

            if (Input.GetKeyDown(_settings.KeyTap.Value))
            {
                if (CtrlDown())
                {
                    ForgetTapShift(now);
                }
                else
                {
                    Tap(now);
                }
            }

            if (Input.GetKeyDown(_settings.KeyAlign.Value))
            {
                AlignFirstLineKey(now);
            }

            if (Input.GetKeyDown(_settings.KeyEarlier.Value))
            {
                Nudge(-0.1, now);
            }

            if (Input.GetKeyDown(_settings.KeyLater.Value))
            {
                Nudge(0.1, now);
            }

            if (Input.GetKeyDown(_settings.KeyForgetOffset.Value))
            {
                ForgetNudge(now);
            }

            if (Input.GetKeyDown(_settings.KeyPreset.Value))
            {
                if (_presets == null)
                {
                    ShowControlError(_settings.KeyPreset.Value, UserMessages.PresetsUnavailable);
                    return;
                }

                _presets.Next();
                AfterPresetChange(now);
            }

            if (Input.GetKeyDown(_settings.KeyStyle.Value) ||
                Input.GetKeyDown(Settings.StyleFallbackKey))
            {
                if (ShiftDown())
                {
                    NextColour(now);
                }
                else
                {
                    NextStyle(now);
                    if (_style == WorldStyle.Off)
                    {
                        ShowControlError(_settings.KeyStyle.Value, UserMessages.NoLedSign);
                    }
                }
            }

            if (Input.GetKeyDown(_settings.KeyFlatView.Value))
            {
                if (_flat == null)
                {
                    ShowControlError(_settings.KeyFlatView.Value, UserMessages.FlatTestUnavailable);
                    return;
                }

                _flat.Next();
                _hintText = _flat.Mode == 0
                    ? "flat test off"
                    : (_flat.Mode == 1 ? "flat test: walls" : "flat test: gates");
                _hintUntil = now + 1.4;
            }
        }

        /// <summary>
        /// F10 opens or closes the placement self-test. The eleven checks run once, on the key
        /// press, near the camera. Closing drops the result and its lines so nothing is left
        /// on screen and the song is never touched.
        /// </summary>
        private void TogglePlacementSelfTest(double now)
        {
            if (_placementSelfTest == null)
            {
                ShowControlError(_settings != null ? _settings.KeySelfTest.Value : KeyCode.F10,
                    UserMessages.SelfTestUnavailable);
                return;
            }

            if (_placementSelfTest.Open)
            {
                ClosePlacementSelfTest("F10");
                return;
            }

            try
            {
                Vec3 eye;
                Vec3 forward;
                PlacementSelfTestPose(out eye, out forward);
                if (_placementSelfTestWriter == null)
                {
                    _placementSelfTestWriter = new SelfTestReportWriter(
                        _plugin != null ? _plugin.PluginFolder : string.Empty);
                }

                _placementSelfTest.Toggle(now, () => RunPlacementSelfTest(SelfTestNearView()));
                if (_placementSelfTest.Open && _placementSelfTest.Result != null)
                {
                    _placementSelfTest.NoteView(now, eye, forward);
                }

                _hintText = "placement self-test";
                _hintUntil = now + 1.4;
                var result = _placementSelfTest.Result;
                if (result != null)
                {
                    WriteDiagnosticsReport(result);
                    SafeLogInfo("Self-test: " + result.Summary + ". " + result.PathNote + ". " +
                                string.Join(" | ", result.ScreenLines()) +
                                " | Rules: " + string.Join(" | ", result.Rules.Lines()) +
                                " Numpad Enter writes logs\\selftest-<time>.txt; F10 or Esc closes.");
                }
                else
                {
                    SafeLogWarning("Self-test: the screen opened with no result. F10 closes it.");
                }
            }
            catch (Exception exception)
            {
                _placementSelfTest.Close();
                ShowControlError(_settings != null ? _settings.KeySelfTest.Value : KeyCode.F10,
                    UserMessages.SelfTestFailed + ": " + OneLine(exception.Message));
                SafeLogWarning("Self-test: could not run: " + OneLine(exception.Message) +
                               ". The game carries on.");
            }
        }

        /// <summary>Measure the open F10 screen again when the player turns or moves.</summary>
        private void StepPlacementSelfTest()
        {
            if (_placementSelfTest == null || !_placementSelfTest.Open)
            {
                return;
            }

            Vec3 eye;
            Vec3 forward;
            PlacementSelfTestPose(out eye, out forward);
            if (!_placementSelfTest.NeedsRefresh(_now, eye, forward))
            {
                return;
            }

            var before = _placementSelfTest.Result != null ? _placementSelfTest.Result.Summary : string.Empty;
            var near = SelfTestNearView();
            if (!_placementSelfTest.Refresh(_now, eye, forward, () => RunPlacementSelfTest(near)))
            {
                return;
            }

            var after = _placementSelfTest.Result != null ? _placementSelfTest.Result.Summary : string.Empty;
            if (!string.Equals(before, after, StringComparison.Ordinal))
            {
                SafeLogInfo("Self-test: updated for the current view: " + after + ". " +
                            (_placementSelfTest.Result != null ? _placementSelfTest.Result.PathNote : string.Empty));
            }
        }

        private PlacementSelfTestResult RunPlacementSelfTest(ScanView near)
        {
            var font = SelfTestFont();
            var selfResult = PlacementSelfTest.Run(font, near,
                _settings.MinDistance.Value, _settings.MaxDistance.Value,
                _settings.LineAreaRadius.Value, _settings.FadeInSeconds.Value);
            if (selfResult != null && _painter != null)
            {
                selfResult.Smoothness = _painter.Smoothness();
                selfResult.LineCatchUpSeconds = _settings.LineCatchUpSeconds.Value;
            }

            if (selfResult != null)
            {
                var hasSong = _conductor != null && !string.IsNullOrEmpty(_conductor.SongKey);
                var timingSource = _conductor != null && _conductor.UsingMediaPosition
                    ? "media session"
                    : "own clock";
                var timingOffset = _conductor != null ? _conductor.Clock.OffsetLabel() : string.Empty;
                DiagnosticsSelfTest.AddTiming(selfResult.Rules, hasSong, timingSource, timingOffset,
                    _conductor == null ? "no conductor" : "no song playing");
                DiagnosticsSelfTest.AddControlStatus(selfResult.Rules, _controlBridge != null,
                    _plugin != null ? ControlAppPaths.StatusPath(_plugin.PluginFolder) : string.Empty,
                    UnixTime.Now());
            }

            return selfResult;
        }

        private void ClosePlacementSelfTest(string reason)
        {
            if (_placementSelfTest == null || !_placementSelfTest.Open)
            {
                return;
            }

            _placementSelfTest.Close();
            _hintText = "self-test closed";
            _hintUntil = _now + 1.4;
            SafeLogInfo("Self-test: closed (" + reason +
                        "). The screen and its words are cleared; the song is untouched.");
        }

        private TrueTypeFont SelfTestFont()
        {
            var folder = _plugin != null ? _plugin.PluginFolder : string.Empty;
            if (string.IsNullOrEmpty(folder))
            {
                return null;
            }

            var path = Path.Combine(folder, "ArchivoBlack-Regular.ttf");
            return File.Exists(path) ? TrueTypeFont.Load(path) : null;
        }

        private ScanView SelfTestNearView()
        {
            Vec3 eye;
            Vec3 forward;
            PlacementSelfTestPose(out eye, out forward);
            return ScanView.Make(eye, forward, Vec3.Up, 60.0, 16.0 / 9.0);
        }

        private void PlacementSelfTestPose(out Vec3 eye, out Vec3 forward)
        {
            double px = 0.0, py = 1.7, pz = 0.0, fx = 0.0, fz = 1.0;
            if (_cam != null)
            {
                var p = _cam.transform.position;
                var f = _cam.transform.forward;
                px = p.x;
                py = p.y;
                pz = p.z;
                fx = f.x;
                fz = f.z;
            }

            if (fx * fx + fz * fz < 1e-6)
            {
                fx = 0.0;
                fz = 1.0;
            }

            var length = Math.Sqrt(fx * fx + fz * fz);
            eye = new Vec3(px, py, pz);
            forward = new Vec3(fx / length, 0.0, fz / length);
        }

        /// <summary>
        /// 1.156.18: diagnostic detail is on for a short time, from the config or the F2
        /// switch, and turns itself off and clears the config flag when the time ends.
        /// </summary>
        private void StepDiagnosticFrame()
        {
            StepDiagnostic(_now);
        }

        private void StepDiagnostic(double now)
        {
            if (_settings == null)
            {
                return;
            }

            var wanted = _settings.DiagnosticLog.Value;
            if (wanted && !_diagnostic.Active)
            {
                _diagnostic.Set(true, now);
                ModLog.Diagnostic = true;
            }
            else if (!wanted && _diagnostic.Active)
            {
                _diagnostic.Off();
                ModLog.Diagnostic = false;
            }
            else if (_diagnostic.Tick(now))
            {
                ModLog.Diagnostic = false;
                try
                {
                    _settings.DiagnosticLog.Value = false;
                    _settings.Source.Save();
                }
                catch (Exception)
                {
                    // A read-only config file must not stop the game; the session is off.
                }
            }
        }

        /// <summary>
        /// 1.101.0: every field the F10 report needs, filled from the live runtime. No full
        /// paths, no file lists and no lyric text, so the report stays short and safe to send.
        /// </summary>
        private DiagnosticsReportFacts BuildDiagnosticsReportFacts(ControlStatus status)
        {
            var facts = new DiagnosticsReportFacts
            {
                Version = Plugin.PluginVersion,
                LastError = _lastError ?? string.Empty,
                LogLines = _plugin != null && _plugin.LogRing != null
                    ? _plugin.LogRing.Copy()
                    : new List<string>()
            };

            facts.BepInExVersion = BepInExVersionText();
            facts.GameVersion = string.IsNullOrEmpty(Application.version) ? "unknown" : Application.version;
            facts.Style = WorldStyles.Name(_style);
            facts.FrameRate = _frameRate.Label();
            var platform = Application.platform.ToString();
            var os = SystemInfo.operatingSystem ?? string.Empty;
            facts.Platform = platform + (os.Length > 0 ? " - " + os : string.Empty) +
                             ", " + (IntPtr.Size == 8 ? "64-bit" : "32-bit");
            var cam = _cam != null ? _cam : Camera.main;
            facts.Vr = cam != null && cam.stereoEnabled
                ? "on (headset, stereo camera)"
                : "off (flat screen)";

            var source = status != null ? status.Source ?? string.Empty : string.Empty;
            if (status != null && !string.IsNullOrEmpty(status.SourceDetail))
            {
                source = source.Length > 0 ? source + " - " + status.SourceDetail : status.SourceDetail;
            }

            facts.MusicSource = source;
            var rate = _conductor != null ? _conductor.PlaybackRate : 1.0;
            facts.PlaybackRate = rate.ToString("0.00", CultureInfo.InvariantCulture) + "x";
            var external = _externalSnapshot;
            var useLocal = UseLocalSource();
            if (useLocal)
            {
                facts.MusicState = _localPlaying ? "playing" : "paused";
            }
            else if (_media != null && _media.HasSong)
            {
                facts.MusicState = MediaPlayback.Name(external.EffectivePlaybackState);
            }
            else if (_media != null && _media.Route == SourceRoute.Manual)
            {
                facts.MusicState = "manual keys (no player)";
            }
            else if (_music != null && _music.HasFiles)
            {
                facts.MusicState = _localPlaying ? "playing" : "stopped";
            }
            else
            {
                facts.MusicState = "stopped (no player)";
            }

            facts.Song = status != null ? status.Song ?? string.Empty : string.Empty;
            var track = _conductor != null ? _conductor.Track : null;
            facts.LyricFile = track != null && !string.IsNullOrEmpty(_lyricPath)
                ? Path.GetFileName(_lyricPath)
                : string.Empty;
            var reason = _lyricMatchReason ?? string.Empty;
            if (reason.Length == 0 && !string.IsNullOrEmpty(_lyricSource))
            {
                reason = "source " + _lyricSource;
            }

            if (!string.IsNullOrEmpty(_lyricFit) &&
                reason.IndexOf(_lyricFit, StringComparison.OrdinalIgnoreCase) < 0)
            {
                reason = reason.Length > 0 ? reason + "; " + _lyricFit : _lyricFit;
            }

            if (!string.IsNullOrEmpty(_lyricsWhy) &&
                reason.IndexOf(_lyricsWhy, StringComparison.OrdinalIgnoreCase) < 0)
            {
                reason = reason.Length > 0 ? reason + "; " + _lyricsWhy : _lyricsWhy;
            }

            if (reason.Length == 0)
            {
                reason = facts.LyricFile.Length > 0
                    ? "lyric set chosen"
                    : "no lyric set chosen yet";
            }

            facts.LyricMatch = reason;

            if (_conductor != null)
            {
                facts.Offset = FormatSecondsOffset(_conductor.Clock.AppliedShift);
                var savedText = "not saved";
                if (TapClearPending())
                {
                    // 1.139.0: a stale tap shift in Songs.txt can override the saved offset.
                    savedText = "old tap shift in Songs.txt may override it";
                }
                else if (_nudges != null && !string.IsNullOrEmpty(_conductor.SongKey))
                {
                    // 1.138.0: say saved only when the write reached the file and the
                    // stored value matches the live offset.
                    var stored = RecordingOffsets.Get(_nudges, _conductor.Artist, _conductor.Title,
                        _conductor.AudioLength);
                    if (_nudges.IsSaved(_conductor.Artist, _conductor.Title, _conductor.AudioLength) &&
                        Math.Abs(stored - _conductor.Clock.AppliedShift) < 0.005)
                    {
                        savedText = "saved " + FormatSecondsOffset(stored);
                    }
                }

                facts.Offset += " (" + savedText + ")";
                var line = _conductor.LineIndex;
                if (track != null && line >= 0 && line < track.Count)
                {
                    facts.Line = (line + 1).ToString(CultureInfo.InvariantCulture) +
                                 " of " + track.Count.ToString(CultureInfo.InvariantCulture) +
                                 " (index " + line.ToString(CultureInfo.InvariantCulture) + ")";
                    facts.CueTime = track.Lines[line].Start.ToString("0.00", CultureInfo.InvariantCulture) +
                                    " s (song time " +
                                    _conductor.Time.ToString("0.00", CultureInfo.InvariantCulture) + " s)";
                }
                else
                {
                    facts.Line = "none (index " + line.ToString(CultureInfo.InvariantCulture) + ")";
                    facts.CueTime = "none (song time " +
                                    _conductor.Time.ToString("0.00", CultureInfo.InvariantCulture) + " s)";
                }
            }
            else
            {
                facts.Offset = "none";
                facts.Line = "none";
                facts.CueTime = "none";
            }

            var live = 0;
            var wall = 0;
            var air = 0;
            var hud = 0;
            if (_painter != null)
            {
                int pieces, wallWords, airWords, hudWords;
                _painter.ReportCounts(out pieces, out wallWords, out airWords, out hudWords);
                live += pieces;
                wall += wallWords;
                air += airWords;
                hud += hudWords;
            }

            if (_midair != null)
            {
                live += _midair.ActiveCount;
                air += _midair.ReportWords();
            }

            facts.LivePhrases = live;
            facts.WallWords = wall;
            facts.AirWords = air;
            facts.HudWords = hud;
            facts.PlacedWords = wall + air + hud;
            return facts;
        }

        private static string BepInExVersionText()
        {
            try
            {
                var version = typeof(BepInEx.BaseUnityPlugin).Assembly.GetName().Version;
                return version != null ? version.ToString() : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string FormatSecondsOffset(double seconds)
        {
            // 1.161.89: round to the one decimal the label shows, so 0.04 s reads "0.0 s".
            var value = Math.Round(seconds, 1, MidpointRounding.AwayFromZero);
            if (Math.Abs(value) < 0.05)
            {
                return "0.0 s";
            }

            return (value > 0.0 ? "+" : "-") +
                   Math.Abs(value).ToString("0.0", CultureInfo.InvariantCulture) + " s";
        }

        private void WriteDiagnosticsReport(PlacementSelfTestResult result)
        {
            if (result == null)
            {
                return;
            }

            try
            {
                var status = BuildControlStatus();
                var facts = BuildDiagnosticsReportFacts(status);

                string path;
                string error;
                if (DiagnosticsReportFile.Write(_plugin != null ? _plugin.PluginFolder : string.Empty,
                        facts, result.Rules, DateTime.Now, out path, out error))
                {
                    SafeLogInfo("Report: wrote logs\\report.txt.");
                }
                else
                {
                    SafeLogWarning("Report: could not write logs\\report.txt: " + OneLine(error) +
                                   ". Check the disk has free space and logs\\report.txt is not locked, then press F10 again.");
                }
            }
            catch (Exception exception)
            {
                SafeLogWarning("Report: could not write logs\\report.txt: " +
                               OneLine(exception.Message) +
                               ". Check the disk has free space and logs\\report.txt is not locked, then press F10 again.");
            }
        }

        private void CopyPlacementSelfTest()
        {
            if (_placementSelfTest == null || !_placementSelfTest.Open ||
                _placementSelfTest.Result == null)
            {
                return;
            }

            try
            {
                WriteDiagnosticsReport(_placementSelfTest.Result);
                if (_placementSelfTestWriter == null)
                {
                    _placementSelfTestWriter = new SelfTestReportWriter(
                        _plugin != null ? _plugin.PluginFolder : string.Empty);
                }

                string path;
                string error;
                var when = DateTime.Now;
                if (_placementSelfTestWriter.Write(_placementSelfTest.Result, Plugin.PluginVersion,
                        when, out path, out error))
                {
                    var name = Path.GetFileName(path);
                    _placementSelfTest.NoteSaved(path, name);
                    SafeLogInfo("Self-test: wrote logs\\" + name + ".");
                }
                else
                {
                    _placementSelfTest.NoteSaveFailed(error);
                    SafeLogWarning("Self-test: could not write logs\\selftest-<time>.txt: " +
                                   OneLine(error) + ". The screen stays open.");
                }
            }
            catch (Exception exception)
            {
                _placementSelfTest.NoteSaveFailed(OneLine(exception.Message));
                SafeLogWarning("Self-test: could not copy the file: " +
                               OneLine(exception.Message) + ". The screen stays open.");
            }
        }

        /// <summary>F9 toggles the placement debug overlay. It starts off by default.</summary>
        private void TogglePlacementDebug(double now)
        {
            _placementDebugOn = !_placementDebugOn;
            _placementDebugLines = new string[0];
            _placementDebugList.Clear();
            _nextPlacementDebugAt = 0.0;
            if (_settings != null)
            {
                _settings.PlacementDebugOnStart.Value = _placementDebugOn;
                SaveConfig();
            }

            _hintText = _placementDebugOn ? "placement debug on" : "placement debug off";
            _hintUntil = now + 1.4;
            SafeLogInfo("Keys: " + _settings.KeyPlacementDebug.Value + " placement debug overlay " +
                        (_placementDebugOn ? "on" : "off") + ".");
        }

        /// <summary>
        /// Turn every word off, or back on, while the meter keeps counting. The state is kept
        /// until the key is pressed again, so a whole verse can be measured with no words and
        /// the next verse with words; the report shows both windows. The transition frame is
        /// left out of both windows so the clear or first repaint does not skew either one.
        /// </summary>
        private void ToggleWordsCut(double now)
        {
            _wordsCut = !_wordsCut;
            _cost.Toggle(Time.frameCount, _wordsCut);
            if (_wordsCut)
            {
                if (_painter != null)
                {
                    _painter.Clear();
                }

                if (_midair != null)
                {
                    _midair.Clear();
                }

                if (_osd != null)
                {
                    _osd.Enabled = false;
                }

                if (_canvasWords != null)
                {
                    _canvasWords.Hide();
                }

                SetWordsWhere(string.Empty);
            }

            _hintText = _wordsCut ? "all words off; meter counting" : "all words on; meter counting";
            _hintUntil = now + 1.4;
            _log.Info("Keys: " + KeyName(_settings.KeyWordsToggle.Value) + " pressed. All words are " +
                         (_wordsCut ? "off" : "on") +
                         "; the cost meter keeps counting this state for liftofflyrics-report.txt.");
            ShowPanel(now);
        }

        /// <summary>
        /// One line the first time any of our keys is read. If the game swallowed the keys the
        /// line never comes and the report says no key was pressed. Unity's Input.GetKeyDown is
        /// what the game uses for its own keys, so it sees the same presses in the same window.
        /// </summary>
        private void LogFirstKey()
        {
            if (_keySeen || _settings == null)
            {
                return;
            }

            var keys = _settings.KeyList();
            for (var i = 0; i < keys.Count; i++)
            {
                var key = keys[i].Value.Value;
                if (!Input.GetKeyDown(key))
                {
                    continue;
                }

                _keySeen = true;
                _log.Info("Keys: " + key + " (" + keys[i].Key + ") was read from the game: " +
                             "Unity's Input.GetKeyDown works here, so the window passes keys to the mod.");
                return;
            }
        }

        private void CloseMenu()
        {
            if (_menu == null)
            {
                return;
            }

            _menu.Close();
            if (_finder != null && _finder.Open)
            {
                _finder.Cancel();
                _finder.Close();
            }
            _log.Info("Keys: the settings menu closed and saved the config file.");
        }

        /// <summary>
        /// 1.156.19: a song removed from the folder leaves the recent list and the remembered
        /// pick quietly, so the next save holds no missing path.
        /// </summary>
        private void PruneSongPickerMemory(List<SongInfo> songs)
        {
            if (_settings == null || songs == null)
            {
                return;
            }

            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < songs.Count; i++)
            {
                var song = songs[i];
                if (song != null && !string.IsNullOrEmpty(song.Path))
                {
                    known.Add(song.Path);
                }
            }

            var changed = false;
            var recent = SongPickerPrefs.ParseRecent(_settings.RecentSongs.Value);
            var kept = new List<string>(recent.Count);
            for (var i = 0; i < recent.Count; i++)
            {
                if (known.Contains(recent[i]))
                {
                    kept.Add(recent[i]);
                }
            }

            var cleanRecent = SongPickerPrefs.FormatRecent(kept);
            if (!string.Equals(cleanRecent, _settings.RecentSongs.Value ?? string.Empty,
                    StringComparison.Ordinal))
            {
                _settings.RecentSongs.Value = cleanRecent;
                changed = true;
                _songPicker.SetRecents(kept);
            }

            var remembered = SongPickerPrefs.CleanSong(_settings.RememberedSong.Value);
            if (remembered.Length > 0 && !known.Contains(remembered))
            {
                _settings.RememberedSong.Value = string.Empty;
                changed = true;
            }

            if (changed)
            {
                SaveConfig();
            }
        }

        /// <summary>
        /// 1.156.31: a local song file renamed or removed keeps its entry in Songs.txt, but the
        /// entry is marked unused and is no longer applied to that song key.
        /// </summary>
        private void PruneUnusedSongLooks(List<SongInfo> songs)
        {
            if (_songs == null || songs == null)
            {
                return;
            }

            var live = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < songs.Count; i++)
            {
                var song = songs[i];
                if (song != null)
                {
                    var key = LiftoffLyrics.Core.SongName.SongKey(song);
                    if (key.Length > 0)
                    {
                        live.Add(key);
                    }
                }
            }

            _songs.MarkUnusedForMissing(live);
        }

        private void OpenSongPicker()
        {
            if (_songPicker == null)
            {
                return;
            }

            if (_finder != null && _finder.Open)
            {
                _finder.Cancel();
                _finder.Close();
            }

            _songPicker.OpenPicker();
            if (_music != null)
            {
                // 1.156.25: pick up songs added while the game runs on the next pick.
                _music.RequestRescan();
                if (_songCatalog != null && !_songCatalog.IsLoading)
                {
                    _songCatalog.Begin(_music.Folder);
                }
            }

            SafeLogInfo("Keys: " + _settings.KeySongPicker.Value + " opened the song picker. " +
                        "Type to search, Up/Down or the stick scrolls, Enter plays, Tab sorts, Esc closes.");
        }

        private void CloseSongPicker()
        {
            if (_songPicker == null)
            {
                return;
            }

            _songPicker.Close();
            if (_settings != null)
            {
                _settings.SongPickerScroll.Value = SongPickerPrefs.CleanScroll(_songPicker.ScrollRow);
                SaveConfig();
            }

            SafeLogInfo("Keys: the song picker closed. Scroll row " + _songPicker.ScrollRow + " saved.");
        }

        private void ReadSongPickerKeys()
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(_settings.KeySongPicker.Value) ||
                Input.GetKeyDown(_settings.KeyMenu.Value))
            {
                CloseSongPicker();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Backspace))
            {
                _songPicker.Backspace();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                PickSelectedSong();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                _songPicker.ToggleSort();
                return;
            }

            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(_settings.KeyEarlier.Value))
            {
                _songPicker.Move(-1);
                return;
            }

            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(_settings.KeyLater.Value))
            {
                _songPicker.Move(1);
                return;
            }

            if (Input.GetKeyDown(KeyCode.PageUp))
            {
                _songPicker.Move(-SongPickerLayout.VisibleRows);
                return;
            }

            if (Input.GetKeyDown(KeyCode.PageDown))
            {
                _songPicker.Move(SongPickerLayout.VisibleRows);
                return;
            }

            foreach (char typed in Input.inputString)
            {
                if (typed == '\b' || typed == '\n' || typed == '\r')
                {
                    continue;
                }

                _songPicker.TypeChar(typed);
            }
        }

        private void PickSelectedSong()
        {
            var song = _songPicker != null ? _songPicker.PickSelected() : null;
            if (song == null)
            {
                return;
            }

            PickSong(song);
        }

        /// <summary>
        /// Start one song from the picker: stop the old song, reset the words and the song
        /// state, then load the new file in the background. The picker shows loading until
        /// the clip is ready.
        /// </summary>
        private void PickSong(SongInfo song)
        {
            if (song == null)
            {
                return;
            }

            if (_music != null)
            {
                _music.SelectFile(song.Path, true);
            }

            _songPicker.MarkLoading(song.Path);
            _songPicker.MarkPlaying(string.Empty);
            ResetWordsForNewSong();

            _songPicker.RememberPlayed(song.Path);
            if (_settings != null)
            {
                _settings.RememberedSong.Value = SongPickerPrefs.CleanSong(song.Path);
                _settings.SongPickerScroll.Value = SongPickerPrefs.CleanScroll(_songPicker.ScrollRow);
                _settings.RecentSongs.Value = SongPickerPrefs.FormatRecent(_songPicker.RecentPaths);
                SaveConfig();
            }

            RefreshLocalMusic();
            _hintText = "song: " + song.Title;
            _hintUntil = _now + 1.6;
            SafeLogInfo("Song picker: picked '" + song.Title + "' by " + song.Artist +
                        " (" + song.FileName + "). The old words are cleared and the new song loads.");
        }

        /// <summary>Clear every old word and song state before a picked song starts.</summary>
        private void ResetWordsForNewSong()
        {
            _conductor.ResetForNewSong();
            if (_prediction != null)
            {
                _prediction.ResetForSongChange();
            }

            if (_nextLinePreview != null)
            {
                _nextLinePreview.Clear("song changed");
            }

            if (_spots != null)
            {
                _spots.ResetForSongChange();
            }

            _appliedLookKey = string.Empty;
            ClearLookMemoryFlags();
            if (_lookMemory != null)
            {
                _lookMemory.ResetForSongChange();
            }

            _manualTrack = null;
            _manualKey = string.Empty;
            _manualLyricChoice = false;
            _alignedKey = string.Empty;
            _nextLyricRetry = 0.0;
            _lastQuietLyricWhy = null;
            _lyricChoices.Clear();
            _lyricChoiceIndex = -1;
            _lyricPath = string.Empty;
            _lyricSource = string.Empty;
            _lyricFit = string.Empty;
            _lyricMatchReason = string.Empty;
            _lyricOrigin = StateLyricSources.None;
            _lyricsWhy = null;
            _lookupProblem = null;
            _loggedSong = string.Empty;
            _cueLine = -1;
            _cueSongTime = 0.0;
            _lastHold = string.Empty;
            _holdSince = -1.0;
            _emptySince = -1.0;
            if (_prediction != null)
            {
                _prediction.ClearGhost();
            }

            if (_painter != null)
            {
                _painter.Clear();
            }

            if (_midair != null)
            {
                _midair.Clear();
            }

            if (_osd != null)
            {
                _osd.SetHint(string.Empty, 0.0);
            }

            if (_canvasWords != null)
            {
                _canvasWords.Hide();
            }

            ResetSafeMode();
        }

        private void NextStyle(double now)
        {
            // 1.143.0: the style key steps through every word style that can draw here.
            var style = WorldStyles.Next(_style);
            for (var step = 0; step < WorldStyles.Count; step++)
            {
                if (style == WorldStyle.Off || CanShow(style))
                {
                    break;
                }

                style = WorldStyles.Next(style);
            }

            if (!CanShow(style))
            {
                style = WorldStyle.Off;
            }

            _style = style;
            _normalStyle = style;

            if (_settings != null)
            {
                _settings.StartStyle.Value = WorldStyles.Name(style);
            }

            if (HasSong())
            {
                SaveSongLook();
            }

            if (_painter != null)
            {
                _painter.Style = style;
            }

            if (_midair != null)
            {
                _midair.Style = style;
            }

            if (_flat != null)
            {
                _flat.Caption = (_presets != null ? _presets.Label : "Liftoff Lyrics") + " - " +
                                WorldStyles.Name(style);
            }

            SaveConfig();
            _hintText = "Style: " + WorldStyles.Name(style);
            _hintUntil = now + 1.4;
            SafeLogInfo("Style: " + WorldStyles.Name(style) + ".");
        }

        /// <summary>True when this style can draw with the glyph source that loaded.</summary>
        private bool CanShow(WorldStyle style)
        {
            if (style == WorldStyle.Off)
            {
                return true;
            }

            if (_workshop == null || !_workshop.Ready)
            {
                return false;
            }

            // Without the outline font only the old Neon and LED stroke paths exist.
            if (!_workshop.HasFont && (style == WorldStyle.Channel || style == WorldStyle.Block ||
                                       style == WorldStyle.Metal))
            {
                return false;
            }

            return true;
        }

        /// <summary>One tap on the beat. The first press turns tap sync on.</summary>
        private void Tap(double now)
        {
            var key = _settings != null ? _settings.KeyTap.Value : KeyCode.F1;
            if (_conductor == null)
            {
                ShowControlError(key, UserMessages.WordsUnavailable);
                return;
            }

            if (!_conductor.Taps.Enabled)
            {
                _conductor.Taps.Enabled = true;
                _hintText = "tap sync on";
                _hintUntil = now + 1.4;
                _log.Info("Tap sync: listening. Press " + _settings.KeyTap.Value +
                             " on the beat of a line; Ctrl with it forgets the shift for this song.");
                return;
            }

            if (!_conductor.Tap())
            {
                var reason = WordsFailureReason();
                if (string.IsNullOrEmpty(reason))
                {
                    reason = UserMessages.TapNoCue;
                }

                ShowControlError(key, reason);
                return;
            }

            _alignedKey = string.Empty;
            var shift = _conductor.Taps.Offset;
            // 1.137.0: say saved only when Songs.txt was really written.
            var saved = _songs != null && _songs.LastSaveOk;
            _hintText = "tap: " + ShiftLabel(shift);
            _hintUntil = now + 1.4;
            _log.Info("Tap sync: " + _conductor.Taps.Taps + " tap(s), the words now follow " +
                         ShiftLabel(shift) + (saved ? ", saved for this song." : ", live only; not saved."));
        }

        /// <summary>Forget the tap shift for this song: the words go back to the manual offset.</summary>
        private void ForgetTapShift(double now)
        {
            if (_conductor == null)
            {
                return;
            }

            var cleared = _conductor.ForgetTapShift();
            _alignedKey = string.Empty;
            _hintText = "tap sync: 0.0 s";
            _hintUntil = now + 1.4;
            if (!cleared)
            {
                ShowErrorNow(UserMessages.SongsSaveFailed);
                return;
            }

            _log.Info("Tap sync: forgotten for this song, so the saved song offset applies again.");
        }

        /// <summary>Shift with F6: the next line colour, kept for this song.</summary>
        private void NextColour(double now)
        {
            var palette = _settings.ActivePaletteColors;
            if (palette == null || palette.Length == 0)
            {
                ShowErrorNow(UserMessages.Control(HintKeyName(_settings.KeyStyle.Value),
                    UserMessages.LinePaletteEmpty));
                return;
            }

            _colourIndex = (_colourIndex + 1) % palette.Length;
            _songColour = palette[_colourIndex];
            ApplyColour();
            // 1.138.0: say saved only when Songs.txt was really written.
            // 1.139.0: with no song the choice is live only and the next song resets it.
            var saved = HasSong() && SaveSongLook();
            _hintText = "colour " + (_colourIndex + 1) + "/" + palette.Length;
            _hintUntil = now + 1.4;
            var tail = !HasSong()
                ? ", live only; not saved."
                : (saved
                    ? ", saved for this song."
                    : (_songs == null
                        ? ", timing memory is off; live only."
                        : ", live only; not saved."));
            _log.Info("Colour: " + Settings.HexColour(_songColour.Value) + tail);
        }

        /// <summary>The look saved for the song that just started, or the normal one.</summary>
        private void ApplySongLook()
        {
            if (_songs == null || !HasSong())
            {
                if (_settings != null)
                {
                    _settings.ClearSongLookOverrides();
                }

                ApplyLook(_normalStyle, null);
                return;
            }

            var entry = _songs.Get(_conductor.Artist, _conductor.Title);
            if (!entry.HasLook || entry.Unused)
            {
                if (_settings != null)
                {
                    _settings.ClearSongLookOverrides();
                }

                ApplyLook(_normalStyle, null);
                return;
            }

            var colour = Settings.ParseColour(entry.Colour);
            // 1.152.0: restore this song's saved style when there is one; otherwise use
            // the normal style. This keeps the per-song look after a restart.
            var style = _normalStyle;
            WorldStyle savedStyle;
            if (!string.IsNullOrEmpty(entry.Style) &&
                WorldStyles.TryParse(entry.Style, out savedStyle))
            {
                style = savedStyle;
            }

            if (_settings != null)
            {
                _settings.ApplySongLookOverrides(entry.Palette, entry.HasEmphasis, entry.Emphasis,
                    entry.HasRecent, entry.Recent, entry.HasFitBox, entry.FitBox);
            }

            ApplyLook(style, colour);
            if (_painter != null)
            {
                _painter.RefreshTextLook();
            }

            if (_midair != null)
            {
                _midair.RefreshTextLook();
            }

            _log.Info("Song look: " + WorldStyles.Name(_style) +
                         (colour.HasValue ? " in " + entry.Colour : string.Empty) +
                         ", as you left it.");
        }

        private void ApplyLook(WorldStyle style, Color? colour)
        {
            if (!CanShow(style))
            {
                SafeLogWarning("The " + WorldStyles.Name(style) + " look cannot draw here: " +
                               (_workshop != null ? _workshop.FontProblem : "the sign workshop is missing") +
                               ". Using Off.");
                style = WorldStyle.Off;
            }

            if (_style != style)
            {
                _style = style;
                if (_painter != null)
                {
                    _painter.Style = style;
                }

                if (_midair != null)
                {
                    _midair.Style = style;
                }

                if (_flat != null)
                {
                    _flat.Caption = (_presets != null ? _presets.Label : "Liftoff Lyrics") + " - " +
                                    WorldStyles.Name(style);
                }
            }

            _colourIndex = -1;
            _songColour = colour;
            ApplyColour();
        }

        private void ApplyColour()
        {
            if (_painter != null)
            {
                _painter.SongColour = _songColour;
            }

            if (_midair != null)
            {
                _midair.SongColour = _songColour;
            }

            if (_osd != null)
            {
                _osd.SongColour = _songColour;
            }
        }

        /// <summary>Turn the on-screen lyric line on or off at once and save the choice.</summary>
        private void SetOsdOn(bool on, double now)
        {
            _osdOn = on;
            if (_settings != null)
            {
                _settings.OsdOnStart.Value = on;
            }

            if (!on && _osd != null)
            {
                _osd.Enabled = false;
                _osd.Destroy();
            }

            SaveConfig();
            _hintText = on ? "on-screen lyrics on" : "on-screen lyrics off";
            _hintUntil = now + 1.4;
            if (_log != null)
            {
                _log.Info(on ? "Keys: on-screen lyrics on." : "Keys: on-screen lyrics off.");
            }
        }

        /// <summary>
        /// Turn midair gates on or off at once and save the choice. Turning them off only
        /// hides the gates; the word queue and line cursor stay where they were.
        /// </summary>
        private void SetMidairOn(bool on, double now)
        {
            _midairOn = on;
            if (_settings != null)
            {
                _settings.MidairOnStart.Value = on;
            }

            if (_midair != null)
            {
                _midair.Enabled = on;
                if (!on)
                {
                    _midair.HideGates();
                }
            }

            SaveConfig();
            _hintText = on ? "gate words on" : "gate words off";
            _hintUntil = now + 1.4;
            if (_log != null)
            {
                _log.Info(on ? "Keys: gate words on." : "Keys: gate words off.");
            }

            if (on)
            {
                var reason = MidairFailureReason();
                if (!string.IsNullOrEmpty(reason))
                {
                    ShowControlError(_settings.KeyMidair.Value, reason);
                }
            }
        }

        /// <summary>Keep this song's whole look, the first time he changes it with it playing.</summary>
        private bool SaveSongLook()
        {
            if (_songs == null || !HasSong())
            {
                return false;
            }

            var palette = _settings != null ? _settings.ActivePaletteText : string.Empty;
            var emphasis = _settings != null && _settings.ActiveEmphasis;
            var recent = _settings != null && _settings.ActiveRecent;
            var fitBox = _settings != null ? _settings.ActiveMaxBlockWidth : 2.8f;
            _songs.SetLook(_conductor.Artist, _conductor.Title, WorldStyles.Name(_style),
                _songColour.HasValue ? Settings.HexColour(_songColour.Value) : string.Empty,
                palette, emphasis, recent, fitBox, UseLocalSource());
            return _songs.LastSaveOk;
        }

        private bool HasSong()
        {
            return _conductor != null && _conductor.SongKey.Length > 0;
        }

        private bool CurrentSongHasSavedLook()
        {
            if (_songs == null || !HasSong())
            {
                return false;
            }

            return _songs.HasSavedLook(_conductor.Artist, _conductor.Title);
        }

        /// <summary>1.139.0: true while Songs.txt still holds a tap shift that a clear must remove.</summary>
        private bool TapClearPending()
        {
            return _conductor != null &&
                   !string.IsNullOrEmpty(_conductor.SongKey) &&
                   (_conductor.TapClearFailed ||
                    (_songs != null && _songs.HasPendingTapClear(_conductor.Artist, _conductor.Title)));
        }

        // ------------------------------------------------- the settings menu

        public string StyleName
        {
            get
            {
                return WorldStyles.Name(_style) +
                       (_style == WorldStyle.Off ? " (no words)" : string.Empty);
            }
        }

        public string ColourName
        {
            get
            {
                var palette = _settings.ActivePaletteColors;
                if (palette == null || palette.Length == 0)
                {
                    return "none";
                }

                if (_songColour.HasValue)
                {
                    return Settings.HexColour(_songColour.Value) + " for this song";
                }

                var index = _colourIndex < 0 ? 0 : _colourIndex % palette.Length;
                // 1.161.89: show the colour the words really get. With emphasis colour on,
                // EmphasisPalette.Pick skips palette entries near the emphasis gold, so the
                // raw palette[index] was a colour the Normal words never use.
                return Settings.HexColour(EmphasisPalette.Pick(palette, index,
                    _settings.ActiveEmphasis, _settings.EmphasisColourHexNow));
            }
        }

        public string PresetName
        {
            get { return _presets != null ? _presets.Label : "none"; }
        }

        public string PanelName
        {
            get { return _panelOn ? "on" : "off"; }
        }

        public string FirstRunLine
        {
            get { return BuildFirstRunState(); }
        }

        public void CycleStyle()
        {
            NextStyle(_now);
        }

        public void CycleColour()
        {
            NextColour(_now);
        }

        public void CyclePreset()
        {
            if (_presets == null)
            {
                return;
            }

            _presets.Next();
            AfterPresetChange(_now);
        }

        /// <summary>
        /// 1.156.31: a preset change shows its name on screen for a moment, saves the song's
        /// look entry and keeps the preset saved in the config. It never touches timing,
        /// offset or cue controls.
        /// </summary>
        private void AfterPresetChange(double now)
        {
            if (_flat != null && _presets != null)
            {
                _flat.Caption = _presets.Label + " - " + WorldStyles.Name(_style);
            }

            if (_presets != null)
            {
                _hintText = _presets.Label;
                _hintUntil = now + 1.4;
            }

            if (HasSong())
            {
                SaveSongLook();
            }

            NoteLookPresetChanged();
            SaveConfig();
        }

        public void TogglePanel()
        {
            if (_panelOn)
            {
                _panelOn = false;
                _panelAlpha = 0f;
            }
            else
            {
                ShowPanel(_now);
            }
        }

        public string PlaylistName
        {
            get
            {
                if (_music == null || !_music.HasFiles)
                {
                    return "no songs in song folder";
                }

                return _music.PlaylistName + " (" + _music.PlaylistNumber + "/" + _music.PlaylistCount + ")";
            }
        }

        public void NextPlaylist()
        {
            if (_music == null)
            {
                ShowErrorNow(UserMessages.NoSongsInFolder);
                return;
            }

            _music.Rescan();
            if (!_music.HasFiles)
            {
                ShowErrorNow(UserMessages.NoSongsInFolder);
                return;
            }

            _music.NextPlaylist(true);
            ResetWordsForNewSong();
            RefreshLocalMusic();
            _hintText = "playlist: " + _music.PlaylistName;
            _hintUntil = _now + 1.6;
            _log.Info("Music: playlist " + _music.PlaylistName + " (" + _music.PlaylistNumber + "/" +
                         _music.PlaylistCount + "), song " + _music.TrackName + ".");
        }

        public string SongName
        {
            get
            {
                if (_music == null || !_music.HasFiles || _music.TrackCount == 0)
                {
                    return "none";
                }

                return _music.TrackNumber + "/" + _music.TrackCount + "  " + _music.TrackName;
            }
        }

        public void NextSong()
        {
            if (_music == null)
            {
                ShowErrorNow(UserMessages.NoSongsInFolder);
                return;
            }

            _music.Rescan();
            if (!_music.HasFiles)
            {
                ShowErrorNow(UserMessages.NoSongsInFolder);
                return;
            }

            _music.Next(true);
            ResetWordsForNewSong();
            RefreshLocalMusic();
            _hintText = "song: " + _music.TrackName;
            _hintUntil = _now + 1.6;
            _log.Info("Music: next song " + _music.TrackNumber + "/" + _music.TrackCount + " " +
                         _music.TrackName + ".");
        }

        public void PreviousSong()
        {
            if (_music == null)
            {
                ShowErrorNow(UserMessages.NoSongsInFolder);
                return;
            }

            _music.Rescan();
            if (!_music.HasFiles)
            {
                ShowErrorNow(UserMessages.NoSongsInFolder);
                return;
            }

            _music.Previous(true);
            ResetWordsForNewSong();
            RefreshLocalMusic();
            _hintText = "song: " + _music.TrackName;
            _hintUntil = _now + 1.6;
            _log.Info("Music: previous song " + _music.TrackNumber + "/" + _music.TrackCount + " " +
                         _music.TrackName + ".");
        }

        public string MusicState
        {
            get
            {
                if (_music == null || !_music.HasFiles)
                {
                    return "no songs in song folder";
                }

                if (_music.IsPlaying)
                {
                    return "playing";
                }

                return _music.Ready ? "paused" : "loading";
            }
        }

        public void ToggleMusic()
        {
            if (_music == null || !_music.HasFiles)
            {
                ShowErrorNow(UserMessages.NoSongsInFolder);
                return;
            }

            var playing = _music.Toggle();
            RefreshLocalMusic();
            _hintText = playing ? "song playing" : "song paused";
            _hintUntil = _now + 1.6;
            _log.Info("Music: the song is " + (playing ? "playing" : "paused") + ".");
        }

        /// <summary>Read the local player right now so a menu choice takes effect at once.</summary>
        private void RefreshLocalMusic()
        {
            if (_music == null)
            {
                return;
            }

            _localReady = _music.Ready;
            _localPlaying = _localReady && _music.IsPlaying;
            _localSnapshot = _localReady ? _music.Snapshot(UnixTime.Now()) : new NowPlayingSnapshot();
        }

        /// <summary>A setting changed in the menu: push it into the parts that use it.</summary>
        public void Changed(string what)
        {
            ApplyRules();
            ApplyTimingMemory();
            if (_rig != null)
            {
                _rig.RefreshLook();
                // 1.161.89: the settings menu Word height row writes WordHeight; rebuild the
                // text scale so the painted words take the new size.
                if (what != null && what.StartsWith("Word height", StringComparison.Ordinal))
                {
                    _rig.RebuildScale();
                    // 1.161.89: the menu row is a hand-set word height, so save it in the
                    // per-song look memory like the F2 slider and the app do.
                    NoteLookScaleChanged();
                }
            }

            if (_painter != null)
            {
                _painter.RefreshTextLook();
            }

            if (_osd != null)
            {
                _osd.RefreshTextLook();
            }

            if (_midair != null)
            {
                _midair.RefreshTextLook();
            }

            SaveConfig();
            if (_log != null)
            {
                _log.Info("Setting: " + what + ". The config file is saved when the menu closes.");
            }
        }

        // ------------------------------------------------- the mouse control window

        public bool WindowPanelOn
        {
            get { return _panelOn; }
        }

        /// <summary>1.156.33: the live gate switch, for F2 and the app.</summary>
        public bool WindowMidairOn
        {
            get { return _midairOn; }
        }

        /// <summary>1.156.33: the live on-screen lyric switch, for F2 and the app.</summary>
        public bool WindowOsdOn
        {
            get { return _osdOn; }
        }

        public void WindowToggleMidair()
        {
            SetMidairOn(!_midairOn, _now);
        }

        public void WindowToggleOsd()
        {
            SetOsdOn(!_osdOn, _now);
        }

        public bool WindowPlacementDebugOn
        {
            get { return _placementDebugOn; }
        }

        public bool WindowGhostOn
        {
            get { return _ghostOn; }
        }

        /// <summary>1.156.18: true while the short diagnostic log session is on.</summary>
        public bool WindowDiagnosticLogOn
        {
            get { return _diagnostic.Active; }
        }

        public void WindowToggleDiagnosticLog()
        {
            SetDiagnosticLog(!_diagnostic.Active);
        }

        /// <summary>1.156.33: F2 and the companion app drive the same short log session.</summary>
        private void SetDiagnosticLog(bool on)
        {
            _diagnostic.Set(on, _now);
            ModLog.Diagnostic = _diagnostic.Active;
            if (_settings != null)
            {
                try
                {
                    _settings.DiagnosticLog.Value = on;
                }
                catch (Exception)
                {
                    // The switch still works for this session when the config is read-only.
                }

                SaveConfig();
            }

            _hintText = _diagnostic.Active
                ? "diagnostic log on for " + LogPolicy.DiagnosticSeconds + " s"
                : "diagnostic log off";
            _hintUntil = _now + 1.4;
        }

        public void WindowTogglePlacementDebug()
        {
            TogglePlacementDebug(_now);
        }

        public void WindowToggleGhost()
        {
            _ghostOn = !_ghostOn;
            if (_settings != null)
            {
                _settings.GhostLineOn.Value = _ghostOn;
            }

            if (!_ghostOn)
            {
                if (_prediction != null)
                {
                    _prediction.ClearGhost();
                }

                if (_painter != null)
                {
                    _painter.ClearGhostOutline();
                }
            }

            SaveConfig();
            _hintText = _ghostOn ? "ghost line on" : "ghost line off";
            _hintUntil = _now + 1.4;
        }

        public void WindowToggleSelfTest()
        {
            TogglePlacementSelfTest(_now);
        }

        /// <summary>Companion app and F2 window: one tap on the beat, same as the tap key.</summary>
        public void WindowTapBeat()
        {
            Tap(_now);
        }

        /// <summary>Companion app and F2 window: open the in-game song list, same as the song list key.</summary>
        public bool WindowOpenSongList()
        {
            if (_songPicker == null)
            {
                ShowErrorNow(UserMessages.SongPickerUnavailable);
                return false;
            }

            if (_menu != null && _menu.Open)
            {
                CloseMenu();
            }

            if (_mouseWindow != null && _mouseWindow.Open)
            {
                _mouseWindow.Close();
            }

            OpenSongPicker();
            return true;
        }

        /// <summary>Refresh placed words after a look switch toggled in the F2 window.</summary>
        public void WindowRefreshTextLook()
        {
            if (_painter != null)
            {
                _painter.RefreshTextLook();
            }
        }

        /// <summary>1.156.31: accent colour toggled in F2 or the app, kept for this song.</summary>
        public void WindowEmphasisChanged()
        {
            if (_settings != null)
            {
                _settings.SetEmphasisOverride(_settings.EmphasisColour.Value);
            }

            if (HasSong())
            {
                SaveSongLook();
            }
        }

        /// <summary>1.161.16: word height (sign scale) set by hand in the mouse window, kept for this song.</summary>
        public void WindowWordHeightChanged()
        {
            NoteLookScaleChanged();
        }

        /// <summary>1.161.16: max search distance set by hand in the mouse window, kept for this song.</summary>
        public void WindowMaxDistanceChanged()
        {
            NoteLookDistanceChanged();
        }

        /// <summary>1.156.31: recent-word colour toggled in F2 or the app, kept for this song.</summary>
        public void WindowRecentChanged()
        {
            if (_settings != null)
            {
                _settings.SetRecentOverride(_settings.MostRecentColour.Value);
            }

            if (HasSong())
            {
                SaveSongLook();
            }
        }

        /// <summary>1.156.31: true when the current song has a saved look that still applies.</summary>
        public bool WindowSongLookSaved
        {
            get { return CurrentSongHasSavedLook(); }
        }

        public string WindowPalette
        {
            get { return _settings != null ? _settings.ActivePaletteText : string.Empty; }
        }

        public bool WindowEmphasis
        {
            get { return _settings != null && _settings.ActiveEmphasis; }
        }

        public bool WindowRecent
        {
            get { return _settings != null && _settings.ActiveRecent; }
        }

        public float WindowFitBox
        {
            get { return _settings != null ? _settings.ActiveMaxBlockWidth : 0f; }
        }

        /// <summary>F2 and the companion app: every saved key goes back to its default.</summary>
        public void WindowResetSettings()
        {
            ResetAllSettings();
        }

        /// <summary>
        /// 1.156.19: reset every saved key, apply the defaults live and write the file so no
        /// old key or value remains. Per-song offsets and the song list are not settings.
        /// </summary>
        public void ResetAllSettings()
        {
            if (_settings == null)
            {
                return;
            }

            _settings.ResetToDefaults();
            try
            {
                SettingsCheck.Apply(_settings, _log);
            }
            catch (Exception exception)
            {
                SafeLogWarning("Reset: settings check: " + exception.Message);
            }

            WorldStyle resetStyle;
            if (!WorldStyles.TryParse(_settings.StartStyle.Value, out resetStyle) ||
                resetStyle == WorldStyle.Off)
            {
                resetStyle = WorldStyle.Led;
            }

            _normalStyle = resetStyle;
            ApplyLook(resetStyle, null);
            _paintOn = _settings.PaintOnStart.Value;
            _osdOn = _settings.OsdOnStart.Value;
            _midairOn = _settings.MidairOnStart.Value;
            _placementDebugOn = _settings.PlacementDebugOnStart.Value;
            _ghostOn = _settings.GhostLineOn.Value;
            if (!_ghostOn)
            {
                if (_prediction != null)
                {
                    _prediction.ClearGhost();
                }

                if (_painter != null)
                {
                    _painter.ClearGhostOutline();
                }
            }

            _quietWhilePausedOn = _settings.QuietWhilePaused.Value;
            _holdFinishedLinesOn = _settings.HoldFinishedLines.Value;
            _nextLinePreviewOn = _settings.NextLinePreview.Value;
            if (!_nextLinePreviewOn && _nextLinePreview != null)
            {
                _nextLinePreview.Clear("off");
            }

            _rememberSongLookOn = _settings.RememberSongLook.Value;
            if (!_rememberSongLookOn)
            {
                if (_lookMemory != null)
                {
                    _lookMemory.Disable();
                }

                _appliedLookKey = string.Empty;
                ClearLookMemoryFlags();
            }

            if (_midair != null)
            {
                _midair.Enabled = _midairOn;
                if (!_midairOn)
                {
                    _midair.HideGates();
                }
            }

            if (!_osdOn && _osd != null)
            {
                _osd.Enabled = false;
                _osd.Destroy();
            }

            if (_presets != null)
            {
                PresetKind resetPreset;
                if (Presets.TryParse(_settings.StartPreset.Value, out resetPreset))
                {
                    _presets.Apply(resetPreset, false);
                }
            }

            if (_rig != null)
            {
                _rig.RebuildScale();
            }

            Changed("Reset all settings to defaults");
        }

        // Per-song timing controls in the mouse control window. The default is zero:
        // no guessed value is added. Every nudge is saved for the current song when
        // Remember timing per song is on; the Save button also stores it on demand.
        public string WindowOffsetLabel
        {
            get { return _conductor != null ? _conductor.Clock.OffsetLabel() : "0.0 s"; }
        }

        /// <summary>1.115.0: the timing mode of the current lyric line, as the app shows it.</summary>
        public string WindowTimingLabel
        {
            get
            {
                try
                {
                    if (_conductor == null || _conductor.Track == null ||
                        _conductor.Track.Count == 0 || _conductor.LineIndex < 0)
                    {
                        return "-";
                    }

                    var mode = _conductor.Track.TimingModeFor(_conductor.LineIndex);
                    return string.IsNullOrEmpty(mode) ? "-" : mode;
                }
                catch (Exception exception)
                {
                    _isolation.Report(Parts.Offsets, exception, _now);
                    return "-";
                }
            }
        }

        /// <summary>1.116.0: the helper used to identify the recording that was aligned.</summary>
        private string RecordingIdentity()
        {
            if (_conductor == null || string.IsNullOrEmpty(_conductor.SongKey))
            {
                return string.Empty;
            }

            return OffsetKey.Recording(_conductor.Artist, _conductor.Title, _conductor.AudioLength);
        }

        /// <summary>
        /// 1.116.0: one quiet hint for the companion app when the audio and lyric file lengths
        /// differ by more than 3 s and no offset is active. It never changes timing.
        /// </summary>
        public string WindowOffsetHint
        {
            get
            {
                try
                {
                    if (_conductor == null || string.IsNullOrEmpty(_conductor.SongKey))
                    {
                        return string.Empty;
                    }

                    double difference;
                    if (!OffsetKey.NeedsAlignHint(_conductor.AudioLength, _conductor.Track,
                            out difference))
                    {
                        return string.Empty;
                    }

                    if (Math.Abs(_conductor.Clock.AppliedShift) >= 0.005)
                    {
                        return string.Empty;
                    }

                    if (RecordingOffsets.HasRecording(_nudges, _conductor.Artist, _conductor.Title,
                            _conductor.AudioLength))
                    {
                        return string.Empty;
                    }

                    return OffsetKey.LengthHint;
                }
                catch (Exception exception)
                {
                    _isolation.Report(Parts.Offsets, exception, _now);
                    return string.Empty;
                }
            }
        }

        /// <summary>
        /// 1.125.0: one-time notice for the companion app when LyricOffsets.txt or Songs.txt
        /// has entries but no format marker. Old and 1.123.0/1.124.0 files cannot be told
        /// apart, so values are kept unchanged and the app tells the user what to check.
        /// </summary>
        public string WindowOffsetNotice
        {
            get
            {
                var unmarkedNudges = _nudges != null && _nudges.LegacyFormatNotice;
                var unmarkedSongs = _songs != null && _songs.LegacyFormatNotice;
                if (!unmarkedNudges && !unmarkedSongs)
                {
                    return string.Empty;
                }

                return "Saved timing is from an older version. If you saved it with 1.122.0 or earlier, " +
                       "positive now moves words later, opposite of before. Press Numpad 9 to clear the old " +
                       "value, then press F3 at the first sung line (or nudge) to set it again. Values from " +
                       "1.123.0 or newer are correct.";
            }
        }

        public string WindowOffsetStatus
        {
            get
            {
                try
                {
                    if (_conductor == null || string.IsNullOrEmpty(_conductor.SongKey))
                    {
                        return "No song yet. Default is 0.0 s.";
                    }

                    var timingOff = _settings != null && !_settings.RememberTiming.Value;
                    if (_conductor.Clock.HasTapShift)
                    {
                        if (_alignedKey == RecordingIdentity())
                        {
                            return timingOff
                                ? "Aligned first line to now; timing memory is off; this session only."
                                : "Aligned first line to now; saved for this recording.";
                        }

                        // 1.137.0: a tap shift is live only when Songs.txt is off or the
                        // write failed; do not claim it was saved.
                        if (timingOff)
                        {
                            return "Tap sync is live only. Not saved.";
                        }

                        return _songs != null && _songs.IsTapSaved(_conductor.Artist, _conductor.Title)
                            ? "Saved for this recording (tap sync)."
                            : "Tap sync is live only. Not saved.";
                    }

                    var shift = _conductor.Clock.AppliedShift;
                    var tapPending = TapClearPending();
                    if (Math.Abs(shift) < 0.005)
                    {
                        if (tapPending)
                        {
                            return _alignedKey == RecordingIdentity()
                                ? "Aligned first line to now; old tap shift in Songs.txt may still apply."
                                : "Reset to 0.0 s; the old tap shift in Songs.txt may override it.";
                        }

                        if (!timingOff && _nudges != null &&
                            !string.IsNullOrEmpty(_conductor.SongKey))
                        {
                            if (!_nudges.IsSaved(_conductor.Artist, _conductor.Title, _conductor.AudioLength))
                            {
                                return "Live offset is 0.0 s, but LyricOffsets.txt could not be updated; an old saved offset may come back on the next play.";
                            }

                            var savedZero = RecordingOffsets.Get(_nudges, _conductor.Artist,
                                _conductor.Title, _conductor.AudioLength);
                            if (Math.Abs(savedZero) >= 0.005)
                            {
                                return "Live offset is 0.0 s, but the saved offset " +
                                       FormatSecondsOffset(savedZero) +
                                       " is still in LyricOffsets.txt and will apply on the next play.";
                            }
                        }

                        return _alignedKey == RecordingIdentity()
                            ? "Aligned first line to now; no offset needed."
                            : "Default 0.0 s; no offset saved.";
                    }

                    if (timingOff)
                    {
                        return _alignedKey == RecordingIdentity()
                            ? "Timing memory is off; aligned for this session only."
                            : "Timing memory is off; this offset is for this session only.";
                    }

                    if (_nudges != null &&
                        _nudges.IsSaved(_conductor.Artist, _conductor.Title, _conductor.AudioLength) &&
                        Math.Abs(RecordingOffsets.Get(_nudges, _conductor.Artist, _conductor.Title,
                            _conductor.AudioLength) - shift) < 0.005)
                    {
                        if (tapPending)
                        {
                            return _alignedKey == RecordingIdentity()
                                ? "Aligned first line to now; saved in LyricOffsets.txt, but the old tap shift in Songs.txt may override it."
                                : "Saved in LyricOffsets.txt, but the old tap shift in Songs.txt may override it.";
                        }

                        return _alignedKey == RecordingIdentity()
                            ? "Aligned first line to now; saved for this recording."
                            : "Saved for this recording.";
                    }

                    if (_nudges != null &&
                        !_nudges.IsSaved(_conductor.Artist, _conductor.Title, _conductor.AudioLength))
                    {
                        return "Not saved (could not save the offset).";
                    }

                    return "Not saved yet. Press Save.";
                }
                catch (Exception exception)
                {
                    _isolation.Report(Parts.Offsets, exception, _now);
                    return "Offset status unavailable; default 0.0 s.";
                }
            }
        }

        public void WindowNudge(double seconds)
        {
            Nudge(seconds, _now);
        }

        private bool EnsureNudges()
        {
            // 1.137.0: Remember timing per song = off means no timing file at all.
            // Align still applies live and reports that it was not saved; Save refuses.
            if (_settings == null || !_settings.RememberTiming.Value)
            {
                return false;
            }

            if (_nudges == null && _plugin != null && _conductor != null)
            {
                _nudges = new NudgeFile(Path.Combine(_plugin.PluginFolder, NudgeFile.FileName),
                    line => SafeLogWarning(line));
                _conductor.Nudges = _nudges;
            }

            return _nudges != null;
        }

        /// <summary>
        /// 1.114.0: one-press align for a song with an extra beginning. The app button, the F2
        /// control window button and the align key all use this. It saves the offset for the
        /// song at once and shows the result; a refusal names the real reason.
        /// </summary>
        private bool AlignFirstLineCore(KeyCode key, double now)
        {
            if (_conductor == null || string.IsNullOrEmpty(_conductor.SongKey))
            {
                ReportAlignFailure(key, UserMessages.AlignNoSong);
                return false;
            }

            try
            {
                EnsureNudges();
                double offset;
                string reason;
                if (!_conductor.AlignFirstLineToNow(out offset, out reason))
                {
                    ReportAlignFailure(key, reason);
                    return false;
                }

                _alignedKey = RecordingIdentity();
                ClearWordsForChange();
                if (_conductor.TapClearFailed)
                {
                    ReportAlignFailure(key, UserMessages.SongsSaveFailed);
                    _hintText = "aligned: first line at now; tap shift may come back";
                    _hintUntil = now + 2.4;
                    return false;
                }

                var timingOff = _settings != null && !_settings.RememberTiming.Value;
                var saved = _nudges != null && _nudges.LastSaveOk;
                if (!saved)
                {
                    ReportAlignFailure(key, timingOff
                        ? UserMessages.AlignTimingOff
                        : (_nudges == null
                            ? UserMessages.OffsetSaveUnavailable
                            : UserMessages.AlignNotSaved));
                    _hintText = "aligned: first line at now, not saved";
                    _hintUntil = now + 2.4;
                    return false;
                }

                _hintText = "aligned: first line at now (" + _conductor.Clock.OffsetLabel() + "), saved";
                _hintUntil = now + 2.4;
                _log.Info("Timing align: first line at now; offset " + _conductor.Clock.OffsetLabel() +
                             ", saved for this recording in LyricOffsets.txt.");
                return true;
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Offsets, exception, now);
                ReportAlignFailure(key, UserMessages.AlignNotSaved + ": " + OneLine(exception.Message));
                return false;
            }
        }

        private void ReportAlignFailure(KeyCode key, string reason)
        {
            if (key == KeyCode.None)
            {
                ShowErrorNow(reason);
            }
            else
            {
                ShowControlError(key, reason);
            }
        }

        /// <summary>Companion app and F2 window: align the first line to now.</summary>
        public bool WindowAlignFirstLine()
        {
            return AlignFirstLineCore(KeyCode.None, _now);
        }

        private void AlignFirstLineKey(double now)
        {
            AlignFirstLineCore(_settings != null ? _settings.KeyAlign.Value : KeyCode.F3, now);
        }

        public bool WindowSaveOffset()
        {
            if (_conductor == null || string.IsNullOrEmpty(_conductor.SongKey))
            {
                ShowErrorNow(UserMessages.NoSongToSave);
                return false;
            }

            try
            {
                if (_settings != null && !_settings.RememberTiming.Value)
                {
                    ShowErrorNow(UserMessages.TimingMemoryOff);
                    return false;
                }

                if (!EnsureNudges())
                {
                    ShowErrorNow(UserMessages.OffsetSaveUnavailable);
                    return false;
                }

                // 1.136.0: a live temporary shift above the 600 s save limit is refused here,
                // so the app never reports a saved value that differs from the file.
                var shift = _conductor.Clock.AppliedShift;
                if (Math.Abs(shift) > LyricClock.MaxOffsetSeconds + 1e-9)
                {
                    ShowErrorNow(UserMessages.OffsetLimited);
                    return false;
                }

                if (Math.Abs(shift) < 0.005)
                {
                    RecordingOffsets.Clear(_nudges, _conductor.Artist, _conductor.Title,
                        _conductor.AudioLength);
                }
                else
                {
                    RecordingOffsets.Set(_nudges, _conductor.Artist, _conductor.Title,
                        _conductor.AudioLength, shift);
                }

                if (!_nudges.LastSaveOk)
                {
                    ShowErrorNow(UserMessages.SaveOffsetFailed);
                    return false;
                }

                // 1.119.0: saving is a manual choice. A late audio length must not replace
                // the offset the player just saved.
                _conductor.MarkOffsetTouched();
                _hintText = "saved " + _conductor.Clock.OffsetLabel();
                _hintUntil = _now + 1.4;
                return true;
            }
            catch (Exception exception)
            {
                ShowErrorNow(UserMessages.SaveOffsetFailed + ": " + OneLine(exception.Message));
                _isolation.Report(Parts.Offsets, exception, _now);
                return false;
            }
        }

        public void WindowForgetOffset()
        {
            ForgetNudge(_now);
        }

        /// <summary>Show the mouse cursor and free it while the control window is open.</summary>
        private void ApplyWindowCursor()
        {
            var open = _mouseWindow != null && _mouseWindow.Open;
            if (open)
            {
                if (!_windowCursorSaved)
                {
                    _windowCursorSaved = true;
                    _windowCursorVisible = Cursor.visible;
                    _windowLockState = Cursor.lockState;
                }

                if (!Cursor.visible)
                {
                    Cursor.visible = true;
                }

                if (Cursor.lockState != CursorLockMode.None)
                {
                    Cursor.lockState = CursorLockMode.None;
                }
            }
            else if (_windowCursorSaved)
            {
                _windowCursorSaved = false;
                Cursor.visible = _windowCursorVisible;
                Cursor.lockState = _windowLockState;
            }
        }

        /// <summary>Live status lines and ranked spot lines for the mouse control window.</summary>
        public void WindowRefreshLines(List<string> debug, List<string> grades)
        {
            if (debug != null)
            {
                debug.Add("Style: " + StyleName + "   Colour: " + ColourName);
                debug.Add("Preset: " + PresetName + "   Fit box: " +
                          (_settings != null ? _settings.ActiveMaxBlockWidth.ToString("0.00", CultureInfo.InvariantCulture) + " m" : "-"));
                debug.Add("Song look: " + (CurrentSongHasSavedLook() ? "saved for this song" : "no saved look; start preset"));
                debug.Add("Song: " + SongName + "   " + MusicState);
                if (_painter != null)
                {
                    debug.Add("Words drawn: " + _painter.ActiveCount +
                              "   Mesh builds this frame: " + _painter.MeshBuildsThisFrame);
                }

                debug.Add("Control window key: " + (_settings != null ? _settings.KeyControlWindow.Value.ToString() : "F2"));
            }

            if (grades != null && _painter != null)
            {
                var lines = _painter.GradeLines();
                if (lines != null)
                {
                    for (var i = 0; i < lines.Count; i++)
                    {
                        grades.Add(lines[i]);
                    }
                }
            }
        }

        public void SaveConfig()
        {
            string error;
            if (!SettingsStore.Save(_settings, out error))
            {
                _settingsSaved = false;
                _settingsSaveError = string.IsNullOrEmpty(error)
                    ? "the file could not be written"
                    : error;
                if (!_configSaveWarned && _log != null)
                {
                    _configSaveWarned = true;
                    _log.Warn(SettingsStore.SaveFailedPrefix + error +
                              ". Changes are kept for this session.");
                }

                return;
            }

            _configSaveWarned = false;
            _settingsSaved = true;
            _settingsSaveError = string.Empty;
        }

        // ------------------------------------------------- desktop control app file bridge

        private static string HintKeyName(KeyCode key)
        {
            return KeyName(key).ToLowerInvariant();
        }

        private bool IsLookingUpLyrics()
        {
            return !string.IsNullOrEmpty(_lyricsWhy) &&
                   _lyricsWhy.StartsWith("looking up", StringComparison.OrdinalIgnoreCase);
        }

        private void ShowErrorNow(string message)
        {
            var line = UserMessages.Clean(UserMessages.WithAction(message), UserMessages.MaxLength);
            if (line.Length == 0)
            {
                return;
            }

            _hintText = line;
            _hintUntil = _now + 3.0;
            _lastError = line;
        }

        private void ShowControlError(KeyCode key, string reason)
        {
            ShowErrorNow(UserMessages.Control(HintKeyName(key), reason));
        }

        private string WordsFailureReason()
        {
            if (_settings == null || _guard == null)
            {
                return UserMessages.WordsUnavailable;
            }

            if (GameIsLoading() || _cam == null)
            {
                return UserMessages.NoLevel;
            }

            if (_style == WorldStyle.Off)
            {
                return UserMessages.NoLedSign;
            }

            if (_painter == null)
            {
                return UserMessages.WordsUnavailable;
            }

            if (!HasSong())
            {
                return UserMessages.NoSong;
            }

            var track = _conductor != null ? _conductor.Track : null;
            if (track != null && track.Count > 0)
            {
                return null;
            }

            if (IsLookingUpLyrics())
            {
                return UserMessages.LookingUpLyrics;
            }

            if (_library == null)
            {
                return UserMessages.LyricLibraryOff;
            }

            if (_library.Files.Count == 0)
            {
                return UserMessages.LyricsFileMissing;
            }

            return UserMessages.NoLyrics;
        }

        private string MidairFailureReason()
        {
            if (_settings == null || _guard == null)
            {
                return UserMessages.GateWordsUnavailable;
            }

            if (GameIsLoading() || _cam == null)
            {
                return UserMessages.NoLevel;
            }

            if (_midair == null)
            {
                return UserMessages.GateWordsUnavailable;
            }

            if (!HasSong())
            {
                return UserMessages.NoSong;
            }

            var track = _conductor != null ? _conductor.Track : null;
            if (track != null && track.Count > 0)
            {
                return null;
            }

            if (IsLookingUpLyrics())
            {
                return UserMessages.LookingUpLyrics;
            }

            if (_library == null)
            {
                return UserMessages.LyricLibraryOff;
            }

            if (_library.Files.Count == 0)
            {
                return UserMessages.LyricsFileMissing;
            }

            return UserMessages.NoLyrics;
        }

        private string BuildStatusMessage()
        {
            var hasSong = _conductor != null && !string.IsNullOrEmpty(_conductor.SongKey);
            var track = _conductor != null ? _conductor.Track : null;
            var libraryOff = _library == null;
            var libraryEmpty = _library != null && _library.Files.Count == 0;
            if (hasSong && (track == null || track.Count == 0) && !IsLookingUpLyrics() && _library != null)
            {
                if (libraryEmpty)
                {
                    return UserMessages.NoLyricsFor(_conductor.Artist, _conductor.Title);
                }

                if (!string.IsNullOrEmpty(_closestLyrics))
                {
                    return UserMessages.NoLyricsMatch(_conductor.Artist, _conductor.Title, _closestLyrics);
                }
            }

            return UserMessages.Status(hasSong, track != null && track.Count > 0,
                IsLookingUpLyrics(), libraryOff, libraryEmpty);
        }

        /// <summary>1.156.25: what is loaded, the two counts and the one next step.</summary>
        private string BuildFirstRunState()
        {
            var style = WorldStyles.Name(_style);
            var songs = _music != null ? _music.TrackCount : 0;
            if (songs == 0 && _songCatalog != null && _songCatalog.IsReady && _songCatalog.Songs != null)
            {
                songs = _songCatalog.Songs.Count;
            }

            var files = _library != null ? _library.Files.Count : 0;
            var hasSong = _conductor != null && !string.IsNullOrEmpty(_conductor.SongKey);
            var track = _conductor != null ? _conductor.Track : null;
            return FirstRunState.Build(style, songs, files, hasSong,
                track != null && track.Count > 0);
        }

        /// <summary>1.156.25: show the F1 tap-the-beat hint once only.</summary>
        private void ShowTapHintOnce()
        {
            if (_tapHintShown)
            {
                return;
            }

            _tapHintShown = true;
            _hintText = FirstRunState.TapHint(_settings != null ? KeyName(_settings.KeyTap.Value) : "F1");
            _hintUntil = Time.time + 4.0;
        }

        private void StepNotices()
        {
            if (!_ready)
            {
                return;
            }

            try
            {
                if (_media != null && _media.ProblemVersion > 0 &&
                    _media.ProblemVersion != _shownWatcherProblem)
                {
                    _shownWatcherProblem = _media.ProblemVersion;
                    ShowErrorNow(UserMessages.WatcherFailed(_media.LastProblem));
                }

                if (_conductor == null)
                {
                    return;
                }

                var track = _conductor.Track;
                var hasSong = !string.IsNullOrEmpty(_conductor.SongKey);
                if (!hasSong || (track != null && track.Count > 0))
                {
                    _noticeKey = string.Empty;
                    return;
                }

                if (IsLookingUpLyrics())
                {
                    _noticeKey = string.Empty;
                    return;
                }

                var kind = string.Empty;
                var message = string.Empty;
                if (_library == null)
                {
                    kind = "library";
                    message = UserMessages.LyricLibraryOff;
                }
                else if (_library.Files.Count == 0)
                {
                    kind = "missing";
                    message = UserMessages.NoLyricsFor(_conductor.Artist, _conductor.Title);
                }
                else if (track != null || _lookupProblem != null || !string.IsNullOrEmpty(_lyricsWhy))
                {
                    kind = "nolyrics";
                    message = string.IsNullOrEmpty(_closestLyrics)
                        ? UserMessages.NoLyrics
                        : UserMessages.NoLyricsMatch(_conductor.Artist, _conductor.Title, _closestLyrics);
                }

                if (kind.Length == 0)
                {
                    return;
                }

                var key = _conductor.SongKey + "|" + kind;
                if (key == _noticeKey)
                {
                    return;
                }

                _noticeKey = key;
                ShowErrorNow(message);
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Panel, exception, _now);
            }
        }

        private void StepControl()
        {
            if (_controlBridge == null || _settings == null || !_ready)
            {
                return;
            }

            try
            {
                _controlBridge.Tick(UnixTime.Now(), _buildControlStatus, _applyControlCommand, _controlNote);
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Control, exception, _now);
            }
        }

        private ControlStatus BuildControlStatus()
        {
            var unixNow = UnixTime.Now();
            var status = new ControlStatus
            {
                Version = Plugin.PluginVersion,
                UpdatedUnix = unixNow
            };

            var external = _externalSnapshot;
            var useLocal = UseLocalSource();
            var snapshot = useLocal ? _localSnapshot : external;
            var hasSong = _conductor != null && !string.IsNullOrEmpty(_conductor.SongKey);

            if (_conductor != null &&
                (!string.IsNullOrEmpty(_conductor.Artist) || !string.IsNullOrEmpty(_conductor.Title)))
            {
                status.Song = _conductor.Artist.Length > 0 && _conductor.Title.Length > 0
                    ? _conductor.Artist + " - " + _conductor.Title
                    : (_conductor.Title.Length > 0 ? _conductor.Title : _conductor.Artist);
            }
            else if (snapshot.HasTitle)
            {
                status.Song = snapshot.Artist.Length > 0 && snapshot.Title.Length > 0
                    ? snapshot.Artist + " - " + snapshot.Title
                    : snapshot.Title;
            }

            if (useLocal && _music != null && _music.HasFiles)
            {
                status.Source = "Local file";
                status.SourceDetail = _music.PlaylistName + " " + _music.TrackNumber + "/" + _music.TrackCount;
            }
            else if (_media != null && _media.HasSong)
            {
                status.Source = FriendlySource(_media.Route, _media.PlayerApp, _media.PlayerLabel);
                status.SourceDetail = MediaSourceLabel.ShortDetail(_media.Route, _media.PositionLive, false);
            }
            else if (_media != null && _media.Route == SourceRoute.Manual)
            {
                status.Source = "Manual";
                status.SourceDetail = "manual keys";
            }
            else
            {
                status.Source = "None";
                status.SourceDetail = "no player";
            }

            if (snapshot.HasPosition)
            {
                status.HasPosition = true;
                status.Position = snapshot.PositionAt(unixNow);
            }
            else if (hasSong && _conductor != null)
            {
                status.HasPosition = true;
                status.Position = _conductor.Time;
            }
            else
            {
                status.HasPosition = false;
                status.Position = -1.0;
            }

            status.Duration = Math.Max(0.0, snapshot.Duration);
            status.Playing = snapshot.Playing || (_localReady && _localPlaying);
            var track = _conductor != null ? _conductor.Track : null;
            var line = _conductor != null ? _conductor.LineIndex : -1;
            if (track != null && line >= 0 && line < track.Lines.Count)
            {
                status.LyricLine = track.Lines[line].Text ?? string.Empty;
            }

            status.TimingMode = track != null ? track.TimingModeFor(line) : string.Empty;

            status.WatcherRunning = _media != null && _media.WatcherRunning;
            status.Listening = _media != null && _media.Listening;
            status.OffsetLabel = WindowOffsetLabel;
            status.OffsetStatus = WindowOffsetStatus;
            status.OffsetHint = WindowOffsetHint;
            status.OffsetNotice = WindowOffsetNotice;
            status.Colour = ColourName;
            status.Preset = PresetName;
            status.WordHeight = _settings.WordHeight.Value;
            status.MaxVisibleWords = _settings.MaxVisibleWords.Value;
            status.MaxDistance = _settings.MaxDistance.Value;
            status.FadeOut = _settings.FadeSeconds.Value;
            NeonLookQuality look;
            if (!NeonLookProfiles.TryParse(_settings.NeonLookQualityName.Value, out look))
            {
                look = NeonLookQuality.Normal;
            }

            status.LookQuality = NeonLookProfiles.For(look).Name;
            // 1.143.0: live style, text mode and the wall turn switch for the companion app.
            status.Style = WorldStyles.Name(_style);
            status.Mode = TextModes.Label(_settings.TextMode.Value);
            status.SurfaceFacesPlayer = _settings.SurfaceFacesPlayer.Value;
            status.EmphasisColour = _settings.EmphasisColour.Value;
            status.MostRecentColour = _settings.MostRecentColour.Value;
            status.EmphasisColourHex = _settings.EmphasisColourHexNow;
            status.MostRecentColourHex = _settings.RecentColourHexNow;
            status.AiEmphasis = _settings.AiEmphasis.Value;
            status.AiEmphasisAuto = _settings.AiEmphasisAuto.Value;
            status.RememberSpots = _settings.RememberSpots.Value;
            status.NextLinePreview = _settings.NextLinePreview.Value;
            status.RememberSongLook = _settings.RememberSongLook.Value;
            status.NudgeLine = _settings.NudgeLine.Value;
            status.KeepCentreClear = _settings.KeepCentreClear.Value;
            status.QuietWhilePaused = _settings.QuietWhilePaused.Value;
            status.HoldFinishedLines = _settings.HoldFinishedLines.Value;
            status.RealBloom = _settings.RealBloom.Value;
            status.UseGameNeonMaterial = _settings.UseGameNeonMaterial.Value;
            status.SteepTightWalls = _settings.SteepTightWalls.Value;
            status.LyricPath = !string.IsNullOrEmpty(_lyricPath)
                ? _lyricPath
                : (_conductor.Track != null ? _conductor.Track.SourcePath ?? string.Empty : string.Empty);
            // 1.156.31: the live per-song look values and whether this song has its own entry.
            status.EmphasisColour = _settings.ActiveEmphasis;
            status.MostRecentColour = _settings.ActiveRecent;
            status.Palette = _settings.ActivePaletteText;
            status.FitBox = _settings.ActiveMaxBlockWidth;
            status.HasSavedLook = CurrentSongHasSavedLook();
            status.RememberTiming = _settings.RememberTiming.Value;
            status.CueWords = _settings.CueWords.Value;
            status.CueChars = _settings.CueChars.Value;
            status.DwellShortest = _settings.DwellShortest.Value;
            status.DwellLongest = _settings.DwellLongest.Value;
            status.SignStyle = SignStyles.Name(_settings.SignStyleNow);
            status.Plate = _settings.NeonPlate.Value;
            status.Shadow = _settings.NeonShadow.Value;
            status.TubeThickness = _settings.NeonTubeThickness.Value;
            status.GlowStrength = _settings.NeonGlowStrength.Value;
            status.HudDocking = _settings.HudDocking.Value;
            status.OcclusionDocking = _settings.HudOcclusionDocking.Value;
            status.MidairGates = _midairOn;
            status.OsdLyrics = _osdOn;
            status.DiagnosticLog = _diagnostic.Active;
            status.DebugPanel = _panelOn;
            status.PlacementOverlay = _placementDebugOn;
            status.GhostLine = _ghostOn;
            status.LastError = _lastError;
            if (string.IsNullOrEmpty(status.LastError) && _controlBridge != null &&
                !string.IsNullOrEmpty(_controlBridge.LastProblem))
            {
                status.LastError = _controlBridge.LastProblem;
            }

            // 1.156.39: the app must not treat a value as saved when the config write failed.
            status.SettingsSaved = _settingsSaved;
            status.SettingsError = _settingsSaveError;
            if (!_settingsSaved)
            {
                status.LastError = "Setting not saved: " + _settingsSaveError +
                                   ". Changes work now but will be lost when the game closes.";
            }

            status.StatusMessage = BuildStatusMessage();
            status.FirstRunState = BuildFirstRunState();
            return status;
        }

        private static string FriendlySource(SourceRoute route, string app, string label)
        {
            if (route == SourceRoute.LocalFile)
            {
                return MediaSourceLabel.LocalFile;
            }

            if (route == SourceRoute.Manual)
            {
                return "Manual";
            }

            if (route == SourceRoute.None)
            {
                return "None";
            }

            if (!string.IsNullOrEmpty(label))
            {
                return label.Trim();
            }

            var name = MediaSourceLabel.ForApp(app);
            return string.IsNullOrEmpty(name) ? SourceReading.RouteName(route) : name;
        }

        private bool ApplyControlCommand(ControlCommand command)
        {
            if (command == null || _settings == null)
            {
                return false;
            }

            switch (command.Action)
            {
                case ControlProtocol.Note:
                    // 1.161.16: one plain log line from the companion app (auto AI result).
                    SafeLogInfo(OneLine(command.Value, 180));
                    return true;
                case ControlProtocol.PreviousSong:
                    PreviousSong();
                    return true;
                case ControlProtocol.NextSong:
                    NextSong();
                    return true;
                case ControlProtocol.PlayPause:
                    ToggleMusic();
                    return true;
                case ControlProtocol.NextPlaylist:
                    NextPlaylist();
                    return true;
                case ControlProtocol.StartListening:
                    if (_media == null)
                    {
                        ShowErrorNow(UserMessages.MediaReaderUnavailable);
                        return false;
                    }

                    _media.StartListening();
                    return true;
                case ControlProtocol.StopListening:
                    if (_media == null)
                    {
                        ShowErrorNow(UserMessages.MediaReaderUnavailable);
                        return false;
                    }

                    _media.StopListening();
                    _externalSnapshot = new NowPlayingSnapshot();
                    return true;
                case ControlProtocol.Nudge:
                {
                    double seconds;
                    if (!ControlSettings.TryParseNudge(command.Value, out seconds))
                    {
                        return false;
                    }

                    WindowNudge(seconds);
                    return true;
                }
                case ControlProtocol.SaveOffset:
                    return WindowSaveOffset();
                case ControlProtocol.ResetOffset:
                    WindowForgetOffset();
                    return true;
                case ControlProtocol.AlignHere:
                    return WindowAlignFirstLine();
                case ControlProtocol.NextColour:
                    CycleColour();
                    return true;
                case ControlProtocol.TapBeat:
                    WindowTapBeat();
                    return true;
                case ControlProtocol.OpenSongList:
                    return WindowOpenSongList();
                case ControlProtocol.SelfTest:
                    WindowToggleSelfTest();
                    return true;
                case ControlProtocol.Preset:
                {
                    string name;
                    PresetKind kind;
                    if (!ControlSettings.TryParsePreset(command.Value, out name) ||
                        !Presets.TryParse(name, out kind))
                    {
                        return false;
                    }

                    if (_presets == null)
                    {
                        ShowErrorNow(UserMessages.PresetsUnavailable);
                        return false;
                    }

                    _presets.Apply(kind, true);
                    AfterPresetChange(_now);
                    Changed("Preset " + Presets.Get(kind).Name);
                    return true;
                }
                case ControlProtocol.Set:
                {
                    ControlSetting setting;
                    string problem;
                    if (!ControlSettings.TryParseSet(command.Key, command.Value, out setting, out problem))
                    {
                        return false;
                    }

                    if (!ApplyControlSetting(setting))
                    {
                        return false;
                    }

                    SaveConfig();
                    return true;
                }
                case ControlProtocol.ResetSettings:
                    ResetAllSettings();
                    return true;
                case ControlProtocol.NudgeLineLeft:
                    NudgeLineKey(LineNudgeAction.Left, _now);
                    return true;
                case ControlProtocol.NudgeLineRight:
                    NudgeLineKey(LineNudgeAction.Right, _now);
                    return true;
                case ControlProtocol.NudgeLineTurnLeft:
                    NudgeLineKey(LineNudgeAction.TurnLeft, _now);
                    return true;
                case ControlProtocol.NudgeLineTurnRight:
                    NudgeLineKey(LineNudgeAction.TurnRight, _now);
                    return true;
                case ControlProtocol.ResetLineSpot:
                    ResetNudgeLine(false, _now);
                    return true;
                case ControlProtocol.ResetSongSpots:
                    ResetNudgeLine(true, _now);
                    return true;
                default:
                    return false;
            }
        }

        private bool ApplyControlSetting(ControlSetting setting)
        {
            var inv = CultureInfo.InvariantCulture;
            switch (setting.Key)
            {
                case ControlSettings.WordHeightKey:
                    _settings.WordHeight.Value = (float)setting.NumberValue;
                    NoteLookScaleChanged();
                    Changed("Word height " + setting.NumberValue.ToString("0.00", inv) + " m");
                    return true;
                case ControlSettings.MaxVisibleWordsKey:
                    _settings.MaxVisibleWords.Value = setting.IntValue;
                    SafeLogInfo("Control: visible words " + setting.IntValue + ".");
                    return true;
                case ControlSettings.MaxDistanceKey:
                    _settings.MaxDistance.Value = (float)setting.NumberValue;
                    NoteLookDistanceChanged();
                    Changed("Max distance " + setting.NumberValue.ToString("0", inv) + " m");
                    return true;
                case ControlSettings.FadeOutKey:
                    _settings.FadeSeconds.Value = (float)setting.NumberValue;
                    Changed("Fade out " + setting.NumberValue.ToString("0.00", inv) + " s");
                    return true;
                case ControlSettings.LookQualityKey:
                    _settings.NeonLookQualityName.Value = setting.TextValue;
                    Changed("Neon look quality " + setting.TextValue);
                    return true;
                case ControlSettings.PlateKey:
                    _settings.NeonPlate.Value = setting.BoolValue;
                    Changed("Neon backing plate " + (setting.BoolValue ? "on" : "off"));
                    return true;
                case ControlSettings.ShadowKey:
                    _settings.NeonShadow.Value = setting.BoolValue;
                    Changed("Neon shadow " + (setting.BoolValue ? "on" : "off"));
                    return true;
                case ControlSettings.TubeThicknessKey:
                    _settings.NeonTubeThickness.Value = (float)setting.NumberValue;
                    Changed("Neon tube thickness " + setting.NumberValue.ToString("0.000", inv));
                    return true;
                case ControlSettings.GlowStrengthKey:
                    _settings.NeonGlowStrength.Value = (float)setting.NumberValue;
                    Changed("Neon glow strength " + setting.NumberValue.ToString("0.00", inv));
                    return true;
                case ControlSettings.HudDockingKey:
                    _settings.HudDocking.Value = setting.BoolValue;
                    SafeLogInfo("Control: HUD docking " + (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.OcclusionDockingKey:
                    _settings.HudOcclusionDocking.Value = setting.BoolValue;
                    SafeLogInfo("Control: occlusion docking " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.MidairGatesKey:
                    SetMidairOn(setting.BoolValue, _now);
                    return true;
                case ControlSettings.OsdLyricsKey:
                    SetOsdOn(setting.BoolValue, _now);
                    return true;
                case ControlSettings.DiagnosticLogKey:
                    SetDiagnosticLog(setting.BoolValue);
                    return true;
                case ControlSettings.DebugPanelKey:
                    SetControlPanel(setting.BoolValue);
                    return true;
                case ControlSettings.PlacementOverlayKey:
                    _placementDebugOn = setting.BoolValue;
                    _settings.PlacementDebugOnStart.Value = setting.BoolValue;
                    SafeLogInfo("Control: placement overlay " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.GhostLineKey:
                    _ghostOn = setting.BoolValue;
                    _settings.GhostLineOn.Value = setting.BoolValue;
                    if (!setting.BoolValue)
                    {
                        if (_prediction != null)
                        {
                            _prediction.ClearGhost();
                        }

                        if (_painter != null)
                        {
                            _painter.ClearGhostOutline();
                        }
                    }

                    SafeLogInfo("Control: ghost line " + (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.SignStyleKey:
                {
                    string signStyleName;
                    if (!ControlSettings.TryParseSignStyle(setting.TextValue, out signStyleName))
                    {
                        return false;
                    }

                    var beforeSignStyle = SignStyles.Name(_settings.SignStyleNow);
                    _settings.SignStyleName.Value = signStyleName;
                    if (!string.Equals(beforeSignStyle, signStyleName, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(_appliedSignStyle, signStyleName, StringComparison.OrdinalIgnoreCase))
                    {
                        // 1.158.0: setting the config entry raises SettingChanged, which
                        // applies the change; this call also covers a case where no event
                        // is raised. ApplySignStyleNow runs once per real change.
                        ApplySignStyleNow();
                    }

                    Changed("Sign style " + signStyleName);
                    SafeLogInfo("Control: sign style " + signStyleName + ".");
                    return true;
                }
                case ControlSettings.StyleKey:
                {
                    WorldStyle style;
                    if (!WorldStyles.TryParse(setting.TextValue, out style) ||
                        (style != WorldStyle.Off && !CanShow(style)))
                    {
                        return false;
                    }

                    // 1.156.6: keep the song's saved colour, so a style change from the
                    // control window does not erase it from Songs.txt.
                    ApplyLook(style, _songColour);
                    _normalStyle = style;

                    if (_settings != null)
                    {
                        _settings.StartStyle.Value = WorldStyles.Name(style);
                    }

                    if (HasSong())
                    {
                        SaveSongLook();
                    }

                    Changed("Style " + WorldStyles.Name(style));
                    return true;
                }
                case ControlSettings.ModeKey:
                {
                    string mode;
                    if (!TextModes.TryParse(setting.TextValue, out mode))
                    {
                        return false;
                    }

                    var beforeMode = _settings.TextMode.Value;
                    _settings.TextMode.Value = mode;
                    if (!string.Equals(beforeMode, mode, StringComparison.OrdinalIgnoreCase))
                    {
                        // 1.149.0: a live mode change removes old words, so no Tricks word
                        // or Tricks collision box survives into Normal or the other way round.
                        ClearWordsForChange();
                    }

                    Changed("Mode " + mode);
                    SafeLogInfo("Control: text mode " + mode + ".");
                    return true;
                }
                case ControlSettings.SurfaceFacesKey:
                    _settings.SurfaceFacesPlayer.Value = setting.BoolValue;
                    Changed("Surface faces player " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: surface text faces player " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.EmphasisColourKey:
                    _settings.EmphasisColour.Value = setting.BoolValue;
                    _settings.SetEmphasisOverride(setting.BoolValue);
                    if (HasSong())
                    {
                        SaveSongLook();
                    }

                    Changed("Emphasis colour " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: emphasis colour " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    if (_painter != null)
                    {
                        _painter.RefreshTextLook();
                    }

                    return true;
                case ControlSettings.AiEmphasisKey:
                    _settings.AiEmphasis.Value = setting.BoolValue;
                    Changed("AI emphasis " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: AI emphasis " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.AiEmphasisAutoKey:
                    _settings.AiEmphasisAuto.Value = setting.BoolValue;
                    Changed("AI emphasis automatic " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: AI emphasis automatic " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.RememberSpotsKey:
                    _settings.RememberSpots.Value = setting.BoolValue;
                    Changed("Remember lyric spots " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: remember lyric spots " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.NudgeLineKey:
                    _settings.NudgeLine.Value = setting.BoolValue;
                    Changed("Nudge the current line " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: nudge the current line " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.KeepCentreClearKey:
                    _settings.KeepCentreClear.Value = setting.BoolValue;
                    Changed("Keep the middle of the view clear " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: keep the middle of the view clear " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.QuietWhilePausedKey:
                    _settings.QuietWhilePaused.Value = setting.BoolValue;
                    _quietWhilePausedOn = setting.BoolValue;
                    Changed("Quiet while paused or in a menu " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: quiet while paused or in a menu " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.HoldFinishedLinesKey:
                    _settings.HoldFinishedLines.Value = setting.BoolValue;
                    _holdFinishedLinesOn = setting.BoolValue;
                    Changed("Hold finished lines a little longer " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: hold finished lines a little longer " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.RealBloomKey:
                    _settings.RealBloom.Value = setting.BoolValue;
                    ClearWordsForChange();
                    Changed("Real bloom " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: real bloom " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.UseGameNeonMaterialKey:
                    _settings.UseGameNeonMaterial.Value = setting.BoolValue;
                    ClearWordsForChange();
                    Changed("Use game neon material " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: use game neon material " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.SteepTightWallsKey:
                    _settings.SteepTightWalls.Value = setting.BoolValue;
                    ClearWordsForChange();
                    Changed("Steep wall words in tight areas " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: steep wall words in tight areas " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.RememberSongLookKey:
                    _settings.RememberSongLook.Value = setting.BoolValue;
                    _rememberSongLookOn = setting.BoolValue;
                    if (!setting.BoolValue)
                    {
                        if (_lookMemory != null)
                        {
                            _lookMemory.Disable();
                        }

                        _appliedLookKey = string.Empty;
                        ClearLookMemoryFlags();
                    }
                    else if (_lookMemory != null && _conductor != null && HasSong())
                    {
                        _lookMemory.Update(_conductor.Title, _conductor.Artist, true);
                        _appliedLookKey = _lookMemory.SongKey;
                        ClearLookMemoryFlags();
                    }

                    Changed("Remember song look " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: remember song look " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.NextLinePreviewKey:
                    _settings.NextLinePreview.Value = setting.BoolValue;
                    _nextLinePreviewOn = setting.BoolValue;
                    if (!_nextLinePreviewOn && _nextLinePreview != null)
                    {
                        _nextLinePreview.Clear("off");
                    }

                    Changed("Next line preview " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: next line preview " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    return true;
                case ControlSettings.MostRecentColourKey:
                    _settings.MostRecentColour.Value = setting.BoolValue;
                    _settings.SetRecentOverride(setting.BoolValue);
                    if (HasSong())
                    {
                        SaveSongLook();
                    }

                    Changed("Most recent word colour " + (setting.BoolValue ? "on" : "off"));
                    SafeLogInfo("Control: most recent word colour " +
                                (setting.BoolValue ? "on" : "off") + ".");
                    if (_painter != null)
                    {
                        _painter.RefreshTextLook();
                    }

                    return true;
                case ControlSettings.EmphasisColourHexKey:
                    _settings.EmphasisAccentColour.Value = PaletteCheck.SafeColour(setting.TextValue,
                        PaletteCheck.EmphasisGold);
                    Changed("Emphasis colour #" + _settings.EmphasisAccentColour.Value);
                    SafeLogInfo("Control: emphasis colour #" +
                                _settings.EmphasisAccentColour.Value + ".");
                    if (_painter != null)
                    {
                        _painter.RefreshTextLook();
                    }

                    return true;
                case ControlSettings.MostRecentColourHexKey:
                    _settings.MostRecentColourHex.Value = PaletteCheck.SafeColour(setting.TextValue,
                        PaletteCheck.MostRecentColour);
                    Changed("Most recent word colour #" + _settings.MostRecentColourHex.Value);
                    SafeLogInfo("Control: most recent word colour #" +
                                _settings.MostRecentColourHex.Value + ".");
                    if (_painter != null)
                    {
                        _painter.RefreshTextLook();
                    }

                    return true;
                case ControlSettings.RememberTimingKey:
                    _settings.RememberTiming.Value = setting.BoolValue;
                    Changed("Timing memory " + (setting.BoolValue ? "on" : "off"));
                    return true;
                case ControlSettings.CueWordsKey:
                    _settings.CueWords.Value = setting.IntValue;
                    Changed("A cue is " + setting.IntValue +
                            (setting.IntValue == 1 ? " word." : " words."));
                    return true;
                case ControlSettings.CueCharsKey:
                    _settings.CueChars.Value = setting.IntValue;
                    Changed("A cue stops at " + setting.IntValue + " characters.");
                    return true;
                case ControlSettings.DwellPairKey:
                {
                    double shortest;
                    double longest;
                    if (!ControlSettings.TryParseDwellPair(setting.TextValue, out shortest,
                            out longest))
                    {
                        return false;
                    }

                    _settings.DwellShortest.Value = (float)shortest;
                    _settings.DwellLongest.Value = (float)longest;
                    Changed("A word piece stays " + shortest.ToString("0.0", inv) + " - " +
                            longest.ToString("0.0", inv) + " s.");
                    return true;
                }
                default:
                    return false;
            }
        }

        private void SetControlPanel(bool on)
        {
            if (on)
            {
                if (!_panelOn)
                {
                    ShowPanel(_now);
                }
            }
            else
            {
                _panelOn = false;
                _panelAlpha = 0f;
            }
        }

        /// <summary>Push cue, dwell and tap values into the parts that read them.</summary>
        private void ApplyRules()
        {
            if (_conductor == null)
            {
                return;
            }

            // 1.123.0: use the configured cue size again; the default is 3 words.
            var cues = CueRules.For(_settings.CueWords.Value, _settings.CueChars.Value);
            _conductor.CueRules = cues;

            var dwell = DwellRules.Defaults();
            dwell.MinSeconds = _settings.DwellShortest.Value;
            dwell.MaxSeconds = _settings.DwellLongest.Value;

            if (_painter != null)
            {
                _painter.Cues = cues;
                _painter.DwellRules = dwell;
            }

            if (_midair != null)
            {
                _midair.Cues = cues;
            }
        }

        private static bool ShiftDown()
        {
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        private static bool CtrlDown()
        {
            return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        }

        private static string ShiftLabel(double seconds)
        {
            // 1.161.89: round to the one decimal the label shows, so 0.04 s reads "0.0 s".
            var value = System.Math.Round(seconds, 1, MidpointRounding.AwayFromZero);
            if (System.Math.Abs(value) < 0.05)
            {
                return "0.0 s";
            }

            var sign = value > 0 ? "+" : "\u2212";
            return sign + System.Math.Abs(value).ToString("0.0",
                System.Globalization.CultureInfo.InvariantCulture) + " s";
        }

        /// <summary>Move the words and remember the shift for this song.</summary>
        /// <summary>
        /// 1.161.16: one small nudge of the line that is showing. Off returns at once; on
        /// asks the painter to validate and move the live line and save the moved spot.
        /// </summary>
        private void NudgeLineKey(LineNudgeAction action, double now)
        {
            if (_settings == null || !_settings.NudgeLine.Value || _painter == null)
            {
                return;
            }

            string message;
            if (_painter.NudgeCurrentLine(action, _spots, out message))
            {
                string label;
                switch (action)
                {
                    case LineNudgeAction.Left:
                        label = "left";
                        break;
                    case LineNudgeAction.Right:
                        label = "right";
                        break;
                    case LineNudgeAction.TurnLeft:
                        label = "turned left";
                        break;
                    default:
                        label = "turned right";
                        break;
                }

                _hintText = "Line nudged " + label;
                _hintUntil = now + 1.4;
                RecordEvent("Nudge: " + message + " (" + label + ")");
            }
            else if (!string.IsNullOrEmpty(message))
            {
                RecordEvent("Nudge refused: " + message);
            }
        }

        /// <summary>
        /// 1.161.16: reset the current line, or every saved spot for the song, to fresh
        /// placement. Off returns at once. The current line restarts through the normal scan.
        /// </summary>
        private void ResetNudgeLine(bool wholeSong, double now)
        {
            if (_settings == null || !_settings.NudgeLine.Value || _painter == null ||
                _conductor == null || _spots == null)
            {
                return;
            }

            string message;
            if (_painter.ResetNudge(_cam, now, _conductor.Time, _conductor.Queue, _conductor.Track,
                    _spots, wholeSong, out message))
            {
                _hintText = message;
                _hintUntil = now + 1.4;
                RecordEvent("Nudge reset: " + message);
            }
            else if (!string.IsNullOrEmpty(message))
            {
                RecordEvent("Nudge reset refused: " + message);
            }
        }

        private void Nudge(double seconds, double now)
        {
            var limited = _conductor.Nudge(seconds);
            _alignedKey = string.Empty;
            if (_painter != null)
            {
                _painter.ForgetPlacedAfter(_conductor.LineIndex, _conductor.Queue.Cursor);
            }

            if (_nudges != null && !_nudges.LastSaveOk)
            {
                ShowErrorNow(UserMessages.SaveOffsetFailed);
                return;
            }

            if (_conductor.TapClearFailed)
            {
                ShowErrorNow(UserMessages.SongsSaveFailed);
                return;
            }

            if (limited)
            {
                ShowErrorNow(UserMessages.OffsetLimited);
                return;
            }

            _hintText = _conductor.Clock.OffsetLabel();
            _hintUntil = now + 1.4;
        }

        /// <summary>Back to zero timing for this recording, and forget the saved shift.</summary>
        private void ForgetNudge(double now)
        {
            _conductor.ForgetNudge();
            _alignedKey = string.Empty;
            if (_painter != null)
            {
                _painter.Clear();
            }

            if (_midair != null)
            {
                _midair.Clear();
            }

            if (_nudges != null && !_nudges.LastSaveOk)
            {
                ShowErrorNow(UserMessages.SaveOffsetFailed);
                return;
            }

            if (_conductor.TapClearFailed)
            {
                ShowErrorNow(UserMessages.SongsSaveFailed);
                return;
            }

            _hintText = "0.0 s";
            _hintUntil = now + 1.4;
        }

        private bool StartNow(double now)
        {
            _manualTrack = null;
            _manualKey = string.Empty;
            _alignedKey = string.Empty;
            _conductor.StartNow();
            if (_media != null)
            {
                _media.NoteManual();
            }

            ClearWordsForChange();
            if (_conductor.TapClearFailed)
            {
                ShowErrorNow(UserMessages.SongsSaveFailed);
                return false;
            }

            _hintText = _conductor.Clock.OffsetLabel();
            _hintUntil = now + 1.4;
            return true;
        }

        /// <summary>
        /// Numpad 6: a short press keeps the old job (next lyric set or file). A long press
        /// (0.7 s) or a second press within 0.8 s asks lrclib.net for a fresh copy for the
        /// current song, even when a file or a cached miss already exists.
        /// </summary>
        private void ReadNextFileKey(double now)
        {
            if (_settings == null)
            {
                return;
            }

            var key = _settings.KeyNextFile.Value;
            if (_nextFileHeld && !Input.GetKey(key) && !Input.GetKeyUp(key))
            {
                _nextFileHeld = false;
                _nextFileLongDone = false;
            }

            if (Input.GetKeyDown(key))
            {
                var second = now >= _lastNextFileTapAt && now - _lastNextFileTapAt <= 0.8;
                _nextFileDownAt = now;
                _nextFileHeld = true;
                _nextFileLongDone = false;
                if (second)
                {
                    _nextFileLongDone = true;
                    _lastNextFileTapAt = -10.0;
                    FetchFreshOnline(now, "second press");
                }
            }

            if (_nextFileHeld && Input.GetKey(key) && !_nextFileLongDone &&
                now - _nextFileDownAt >= 0.7)
            {
                _nextFileLongDone = true;
                FetchFreshOnline(now, "long press");
            }

            if (_nextFileHeld && Input.GetKeyUp(key))
            {
                if (!_nextFileLongDone)
                {
                    _lastNextFileTapAt = now;
                    NextFileShort(now);
                }

                _nextFileHeld = false;
                _nextFileLongDone = false;
            }
        }

        private void NextFileShort(double now)
        {
            // If lyric sets are waiting, or the words are off for want of one, this key
            // works on the lyrics. Only a song with words already up uses it to move to
            // the next song file in the Music folder.
            if (_lyricChoices.Count > 0 ||
                (_conductor.Track == null && !string.IsNullOrEmpty(_lyricsWhy)))
            {
                NextFile();
            }
            else if (_music != null && _music.HasFiles)
            {
                _music.Next(true);
                ResetWordsForNewSong();
                RefreshLocalMusic();
                _hintText = "next song";
                _hintUntil = now + 1.4;
                _log.Info("Keys: next song file: " + _music.FileName);
            }
            else
            {
                NextFile();
            }
        }

        /// <summary>Ask for a fresh online result for the current song, bypassing the cache.</summary>
        private void FetchFreshOnline(double now, string why)
        {
            try
            {
                FetchFreshOnlineCore(now, why);
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Lookups, exception, _now);
                ShowControlError(_settings.KeyNextFile.Value,
                    "lyric lookup failed: " + OneLine(exception.Message));
            }
        }

        private void FetchFreshOnlineCore(double now, string why)
        {
            if (_conductor == null || string.IsNullOrEmpty(_conductor.Title))
            {
                ShowControlError(_settings.KeyNextFile.Value, UserMessages.NoSongToLookUp);
                return;
            }

            if (_fetcher == null || !_fetcher.Enabled)
            {
                _lookupProblem = "online lookup is off";
                _lyricFit = "online lookup off";
                _lyricsWhy = NoSetLine(_lastDuration);
                ShowControlError(_settings.KeyNextFile.Value, UserMessages.OnlineLookupOff);
                _log.Info("Keys: " + KeyName(_settings.KeyNextFile.Value) + " " + why +
                             ": online lookup is off, so no request is made.");
                ShowPanel(now);
                return;
            }

            if (!_fetcher.Request(_conductor.Artist, _conductor.Title, _lastDuration, true))
            {
                _lyricFit = "lookup busy";
                _lyricsWhy = "lyric lookup is busy; try again in a moment.";
                ShowControlError(_settings.KeyNextFile.Value, UserMessages.LookupBusy);
                _hintText = "lookup busy; try again";
                _hintUntil = now + 1.4;
                ShowPanel(now);
                _log.Info("Keys: " + KeyName(_settings.KeyNextFile.Value) + " " + why +
                             ": online lookup queue is full; try again.");
                return;
            }

            _lookupProblem = null;
            _lyricSource = "lrclib.net";
            _lyricFit = "fresh lookup running";
            _lyricsWhy = "looking up a fresh copy for track " + TrackLength(_lastDuration) +
                         " (lrclib.net). Words stay as they are until one fits.";
            _hintText = "looking up fresh lyrics";
            _hintUntil = now + 1.4;
            _log.Info("Keys: " + KeyName(_settings.KeyNextFile.Value) + " " + why +
                         ": asking lrclib.net for a fresh copy for '" + _conductor.Title + "'.");
        }

        /// <summary>
        /// One key does both jobs. With sets already found for this song it offers the next
        /// one that fits; with none it opens the next file in Lyrics. A known wrong length is
        /// never shown: the panel says which source and length it found instead.
        /// </summary>
        private void NextFile()
        {
            if (_lyricChoices.Count > 0)
            {
                NextChoice();
                return;
            }

            if (_library == null)
            {
                ShowControlError(_settings.KeyNextFile.Value, UserMessages.LyricLibraryOff);
                return;
            }

            try
            {
                NextFileFromLibrary();
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Library, exception, _now);
                ShowControlError(_settings.KeyNextFile.Value,
                    "lyric library failed: " + OneLine(exception.Message));
            }
        }

        private void NextFileFromLibrary()
        {
            _library.Refresh();
            var files = _library.Files;
            if (files.Count == 0)
            {
                ShowControlError(_settings.KeyNextFile.Value, UserMessages.LyricsFileMissing);
                _log.Warn("No lyric file in " + _settings.LyricsFolderPath);
                return;
            }

            // Step past an unreadable file so the key never sticks on it.
            var path = _lyricPath;
            LyricTrack track = null;
            for (var step = 0; step < files.Count; step++)
            {
                path = _library.Next(path);
                if (path == null)
                {
                    break;
                }

                track = _library.Load(path, _settings.PlainLineSeconds.Value);
                if (track != null && track.Count > 0)
                {
                    break;
                }

                _log.Warn("Could not read " + path);
                track = null;
            }

            if (track == null || path == null)
            {
                ShowControlError(_settings.KeyNextFile.Value, UserMessages.NoReadableLyrics);
                _log.Warn("No readable lyric file in " + _settings.LyricsFolderPath);
                return;
            }

            var candidate = LocalCandidate(_conductor.Artist, _conductor.Title, path, track);
            var fit = LyricPick.Fit(LyricPick.KnownLength(track), _lastDuration);
            if (fit == LyricFit.WrongLength)
            {
                // 1.118.0: clear the old manual track so its words do not stay on screen.
                _manualTrack = null;
                _manualKey = string.Empty;
                _manualLyricChoice = true;
                _lyricChoices.Clear();
                _lyricChoiceIndex = -1;
                _conductor.UseTrack(null);
                FadeOldWords(Time.time, 0.2);
                _lyricPath = path;
                _lyricSource = SourceName(candidate);
                _lyricFit = FitText(candidate, fit);
                _lyricOrigin = StateLyricSources.None;
                _lyricMatchReason = "chosen file does not fit the track length";
                ShowControlError(_settings.KeyNextFile.Value, UserMessages.LyricFileDoesNotFit);
                _lyricsWhy = "no fit: track " +
                             Math.Round(Math.Max(0.0, _lastDuration)).ToString("0", CultureInfo.InvariantCulture) +
                             " s; " + Path.GetFileName(path) + " is " +
                             Math.Round(LyricPick.KnownLength(track)).ToString("0", CultureInfo.InvariantCulture) +
                             " s. Words off; press " + KeyName(_settings.KeyNextFile.Value) +
                             " for the next file.";
                _log.Info("Lyrics: " + _lyricsWhy);
                ShowPanel(Time.time);
                return;
            }

            _manualTrack = track;
            _manualKey = _conductor.SongKey;
            _manualLyricChoice = true;
            _lyricChoices.Clear();
            _lyricChoiceIndex = -1;
            _lyricPath = path;
            _lyricSource = SourceName(candidate);
            _lyricOrigin = OriginForRecord(candidate, true);
            _lyricFit = FitText(candidate, fit);
            _lyricMatchReason = "chosen by hand from your lyric folder";
            _lyricsWhy = null;
            _conductor.UseTrack(track);
            FadeOldWords(Time.time, 0.3);
            _hintText = "lyric file: " + Path.GetFileName(path);
            _hintUntil = Time.time + 1.4;
            _log.Info("Lyrics: " + Path.GetFileName(path) + ", " + track.Count + " lines, " +
                         _lyricFit + ".");
        }

        private void NextChoice()
        {
            var count = _lyricChoices.Count;
            if (count == 0)
            {
                return;
            }

            // Every named set can be shown, even one that does not fit the track length
            // within 3 s: the words always come on, the panel still names the fit.
            var start = _lyricChoiceIndex;
            var index = ((start + 1) % count + count) % count;
            _manualTrack = null;
            _manualKey = string.Empty;
            _manualLyricChoice = true;
            UseChoice(index, true);
            FadeOldWords(Time.time, 0.3);
            _hintText = "lyrics: " + _lyricSource;
            _hintUntil = Time.time + 1.4;
        }

        /// <summary>
        /// A new song starts a new lyric search and a new failsafe timer. Failed parts stay
        /// off for the rest of the run; the other parts keep working for every song.
        /// </summary>
        private void ResetSafeMode(bool keepLyricNote = false)
        {
            _panelChecked = false;
            if (!keepLyricNote)
            {
                _lyricsWhy = null;
                _lookupProblem = null;
            }

            _stallLine = string.Empty;
            _paintStateAt = 0.0;
            _failsafe.Reset();
        }

        /// <summary>
        /// True when the local song file owns the words. A playing local song always wins;
        /// a paused local song yields only to an external player that is playing now.
        /// </summary>
        private bool UseLocalSource()
        {
            if (!_localReady)
            {
                return false;
            }

            if (_localPlaying)
            {
                return true;
            }

            var external = _externalSnapshot;
            return !(external.HasTitle &&
                     external.EffectivePlaybackState == MediaPlaybackState.Playing);
        }

        private void PollMedia(double now, double unixNow)
        {
            // A picked song is still loading its file. The old words were cleared and no
            // other source may take its place for the short wait.
            if (_music != null && _music.Loading && !string.IsNullOrEmpty(_music.LoadingPath))
            {
                _lastDuration = 0.0;
                return;
            }

            // The local song wins while it plays: the mod owns that clock. A paused local
            // song steps aside for a player that is playing now, so Spotify or YouTube takes
            // over without a key press. Missing or failed sources simply read empty, so the
            // own clock and every other part keep going.
            var external = _externalSnapshot;
            var useLocal = UseLocalSource();
            var snapshot = useLocal ? _localSnapshot : external;

            _lastDuration = snapshot.Duration;
            var before = _conductor.SongKey;
            var evt = _conductor.Poll(snapshot, unixNow, now, SongFrameSeconds());
            if (_conductor.PositionNotice != _loggedPositionNote)
            {
                _loggedPositionNote = _conductor.PositionNotice;
                if (_loggedPositionNote.Length > 0)
                {
                    SafeLogInfo("Source: " + _loggedPositionNote + ".");
                }
                else if (_conductor.UsingMediaPosition)
                {
                    SafeLogInfo("Source: player position live again; the words follow the player.");
                }
            }

            if (evt == ConductorEvent.Ended)
            {
                // 1.96.0: the track ended or the player closed. The last words fade out
                // on the game clock with no song clock needed, then retire cleanly.
                var fade = _settings != null ? _settings.FadeSeconds.Value : 0.3f;
                FadeOldWords(now, Math.Max(0.05f, fade));
                if (_prediction != null)
                {
                    _prediction.ClearGhost();
                }

                if (_nextLinePreview != null)
                {
                    _nextLinePreview.Clear("song ended");
                }

                if (_canvasWords != null)
                {
                    _canvasWords.Hide();
                }

                _cueLine = -1;
                _cueSongTime = 0.0;
            }
            else if (_conductor.SongKey != before)
            {
                _manualTrack = null;
                _manualKey = string.Empty;
                _manualLyricChoice = false;
                _alignedKey = string.Empty;
                // 1.161.89: StartSong's FindLyrics and lookup request for the new song run
                // inside Poll, before this branch. Keep the choices, index, fit, origin
                // and lookup note they just set; the path is restored from the new
                // track at the end of this poll.
                _lyricPath = string.Empty;
                ResetSafeMode(true);
                _nextLyricRetry = now + 2.0;
                _lastQuietLyricWhy = null;
                var name = _conductor.Artist.Length > 0
                    ? _conductor.Artist + " - " + _conductor.Title
                    : _conductor.Title;
                if (name != _loggedSong)
                {
                    _loggedSong = name;
                    SafeLogInfo("Song: " + name);
                    ModLog.SetSong(name);
                }

                // A new song is a clean cut: save the old prediction cache, clear every old
                // word, the queue and the ghost before the first new line can show.
                if (_prediction != null)
                {
                    _prediction.ResetForSongChange();
                }

                ClearWordsForChange();
                ApplySongLook();
            }
            else if (evt == ConductorEvent.Seek)
            {
                // 1.60.0: a skip is one hard cut, not a fade. Clear every old word, queue
                // entry and ghost once, then the painter places the due line on this same
                // frame with only its own fade-in. No old fade and new fade overlap.
                ClearWordsForChange();
            }
            else if (evt == ConductorEvent.Pause)
            {
                // Normal mode pause holds the current words; finish any half-written base word first.
                // 1.149.0: Tricks words are fixed and solid, so a pause clears them and their
                // collision boxes instead of leaving them stuck in the air or on a wall.
                if (_conductor.PauseMoved ||
                    (_settings != null && TextModes.IsTricks(_settings.TextMode.Value)))
                {
                    ClearWordsForChange();
                }

                if (_painter != null)
                {
                    _painter.FinishHalfPlaced();
                }
            }

            LogCueLine();

            // A local song file has no length until it has loaded. The first choice may then
            // have been made against 0 s. Try once more when a real length arrives, also when
            // an automatic track was already chosen. Never override a manual choice.
            var canRecheck = _conductor.Track == null || (_manualTrack == null && !_manualLyricChoice);
            if (canRecheck && _lastDuration > 1.0 &&
                _fitDurationTried <= 1.0 && !string.IsNullOrEmpty(_conductor.SongKey))
            {
                _isolation.Run(Parts.Library, now, delegate
                {
                    var chosenBefore = _conductor.Track;
                    var late = FindLyrics(_conductor.Artist, _conductor.Title);
                    if (late != null && !ReferenceEquals(chosenBefore, late) &&
                        _conductor.Deliver(_conductor.Artist, _conductor.Title, late))
                    {
                        FadeOldWords(now, 0.2);
                        _log.Info("Lyrics: track length is now " +
                                     Math.Round(_lastDuration).ToString("0", CultureInfo.InvariantCulture) +
                                     " s; " + _lyricFit + ".");
                    }
                });
            }

            // 1.102.0: a missing lyrics folder, a bad lyric file or a failed parse is retried
            // every 2 s while the song plays. When the folder/file is fixed, the words
            // recover without a game restart; the retry is a guarded call of its own.
            if (_conductor.Track == null && !_manualLyricChoice &&
                !string.IsNullOrEmpty(_conductor.SongKey) &&
                !(_music != null && _music.Loading) && now >= _nextLyricRetry)
            {
                _nextLyricRetry = now + 2.0;
                _isolation.Run(Parts.Library, _now, delegate
                {
                    if (_library == null)
                    {
                        InitLibrary();
                    }

                    // 1.118.0: a lookup dropped by a full fetch queue is asked again here.
                    _conductor.RetryLookup();
                    var recovered = FindLyrics(_conductor.Artist, _conductor.Title, true);
                    if (recovered != null && _conductor.Deliver(_conductor.Artist, _conductor.Title, recovered))
                    {
                        FadeOldWords(now, 0.2);
                        _log.Info("Lyrics: recovered while the song plays; " + _lyricFit + ".");
                    }
                });
            }

            if (_conductor.Track != null && _conductor.Track.SourcePath != _lyricPath)
            {
                _lyricPath = _conductor.Track.SourcePath;
                _log.Info("Lyrics: " + Path.GetFileName(_lyricPath) + ", " +
                             _conductor.Track.Count + " lines.");
            }

            StepAutoRefresh(now, useLocal);
        }

        /// <summary>
        /// 1.161.16: take a finished auto refresh at the slow song poll only. The
        /// background watcher did every file read and parse. When a lyric, emphasis or
        /// audio file changed, the new data is applied here without clearing the saved
        /// spots, the song look or any other saved data.
        /// </summary>
        private void StepAutoRefresh(double now, bool useLocal)
        {
            if (_autoRefresh == null || _conductor == null)
            {
                return;
            }

            var songKey = _conductor.SongKey ?? string.Empty;
            var audioPath = useLocal && _music != null ? (_music.CurrentPath ?? string.Empty) : string.Empty;
            _autoRefresh.SetTarget(songKey, songKey.Length > 0 ? _lyricPath : string.Empty, audioPath,
                _settings != null ? _settings.PlainLineSeconds.Value : 3.4);
            AutoRefreshResult result;
            if (!_autoRefresh.TryTake(out result) || result == null)
            {
                return;
            }

            if (!string.Equals(result.SongKey, songKey, StringComparison.Ordinal))
            {
                return;
            }

            if ((result.Kind & (AutoRefreshKind.Lyric | AutoRefreshKind.Emphasis)) != AutoRefreshKind.None)
            {
                if (!string.Equals(result.LyricPath, _lyricPath, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (result.Track == null)
                {
                    SafeLogInfo(string.IsNullOrEmpty(result.LogLine)
                        ? "Auto refresh: the lyric file could not be read; the old words stay."
                        : result.LogLine);
                }
                else if (_conductor.Deliver(_conductor.Artist, _conductor.Title, result.Track))
                {
                    if (_manualTrack != null)
                    {
                        _manualTrack = result.Track;
                    }

                    for (var i = 0; i < _lyricChoices.Count; i++)
                    {
                        if (_lyricChoices[i] != null && _lyricChoices[i].Track != null &&
                            string.Equals(_lyricChoices[i].Track.SourcePath, result.LyricPath,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            _lyricChoices[i].Track = result.Track;
                        }
                    }

                    // A clean cut like a seek: the due line is placed again with the new
                    // words and emphasis. Spots, looks, offsets and saved data stay.
                    ClearWordsForChange();
                    _lastQuietLyricWhy = null;
                    SafeLogInfo(result.LogLine);
                }
                else
                {
                    SafeLogInfo("Auto refresh: the lyric file changed, but the current song did not change; the next play uses it.");
                }
            }

            if ((result.Kind & AutoRefreshKind.Audio) != AutoRefreshKind.None && _music != null &&
                !string.IsNullOrEmpty(result.AudioPath) &&
                string.Equals(result.AudioPath, _music.CurrentPath, StringComparison.OrdinalIgnoreCase))
            {
                var wasPlaying = _music.IsPlaying;
                if (_music.ReloadCurrent(wasPlaying))
                {
                    SafeLogInfo(string.IsNullOrEmpty(result.LogLine)
                        ? "Auto refresh: audio file changed; the song file is loaded again."
                        : result.LogLine);
                }
                else
                {
                    SafeLogInfo("Auto refresh: the audio file could not be loaded (" +
                                Path.GetFileName(result.AudioPath) + "); the old song stays.");
                }
            }
        }

        /// <summary>
        /// One log line each time the lyric line moves, with the song time and the line's own
        /// time, so the words on the wall can be checked against the seconds of the song. A
        /// line that moves backwards is a fault and says so.
        /// </summary>
        private void LogCueLine()
        {
            var track = _conductor.Track;
            var line = _conductor.LineIndex;
            if (track == null || line < 0 || line >= track.Count)
            {
                if (_cueLine != -1)
                {
                    _cueLine = -1;
                    ModLog.SetLine("none");
                }

                return;
            }

            if (line == _cueLine)
            {
                return;
            }

            var timed = track.Lines[line];
            var songTime = _conductor.Time;
            if (_cueLine >= 0 && line < _cueLine && songTime + 0.05 >= _cueSongTime)
            {
                _log.Warn("Cue: the line went backwards, from line " + (_cueLine + 1) + " to line " +
                                (line + 1) + ", at " + songTime.ToString("0.00", CultureInfo.InvariantCulture) + " s. That is a fault.");
            }

            _cueLine = line;
            _cueSongTime = songTime;
            ModLog.SetLine("line " + (line + 1) + " of " + track.Count);
            _log.Info("Cue: line " + (line + 1) + " of " + track.Count + ", song " +
                         songTime.ToString("0.00", CultureInfo.InvariantCulture) + " s, this line " +
                         timed.Start.ToString("0.00", CultureInfo.InvariantCulture) + "-" +
                         timed.End.ToString("0.00", CultureInfo.InvariantCulture) + " s, " +
                         (timed.Words == null ? 0 : timed.Words.Length) + " word(s).");
        }

        /// <summary>1.158.0: the sign style changed in the config; apply it live.</summary>
        private void OnSignStyleSettingChanged(object sender, EventArgs e)
        {
            try
            {
                ApplySignStyleNow();
            }
            catch (Exception exception)
            {
                SafeLogWarning("Sign style change: " + OneLine(exception.Message));
            }
        }

        /// <summary>
        /// 1.158.0: apply a new sign style now. Clears every word made with the old style,
        /// stops the live signs and frees the old-style meshes and glyphs. Safe to call
        /// twice: the second call sees the style already applied.
        /// </summary>
        private bool ApplySignStyleNow()
        {
            if (_settings == null)
            {
                return false;
            }

            var name = SignStyles.Name(_settings.SignStyleNow);
            if (string.Equals(_appliedSignStyle, name, StringComparison.Ordinal))
            {
                return false;
            }

            _appliedSignStyle = name;
            ClearWordsForChange();
            if (_workshop != null)
            {
                _workshop.OnSignStyleChanged();
            }

            SafeLogInfo("Sign style: " + name + ". Old words, meshes and glyphs are freed.");
            return true;
        }

        /// <summary>Let the old words fade out instead of snapping away on a song change.</summary>
        /// <summary>
        /// Clear every placed word, gate word, ghost outline, Canvas word and line log state
        /// for a song change, map change or seek. No old word or ghost may survive the cut.
        /// </summary>
        private void ClearWordsForChange()
        {
            if (_painter != null)
            {
                _painter.Clear();
            }

            if (_midair != null)
            {
                _midair.Clear();
            }

            if (_prediction != null)
            {
                _prediction.ClearGhost();
            }

            if (_nextLinePreview != null)
            {
                _nextLinePreview.Clear("words cleared");
            }

            if (_canvasWords != null)
            {
                _canvasWords.Hide();
            }

            if (_osd != null)
            {
                _osd.SetHint(string.Empty, 0.0);
            }

            _cueLine = -1;
            _cueSongTime = 0.0;
        }

        private void FadeOldWords(double now, double seconds)
        {
            if (_painter != null)
            {
                _painter.FadeOut(now, seconds);
            }

            if (_midair != null)
            {
                _midair.Clear();
            }
        }

        /// <summary>Turn finished background lookups into lyrics, on the game thread.</summary>
        private void DrainLookups()
        {
            if (_fetcher == null)
            {
                return;
            }

            LyricFetchResult result;
            for (var i = 0; i < 2 && _fetcher.TryTake(out result); i++)
            {
                if (result == null)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(result.Error))
                {
                    // A worker fault is reported once per 10 s; the next lookup can recover.
                    _isolation.Report(Parts.Lookups, result.Error, _now);
                    continue;
                }

                if (!string.Equals(TitleClean.Key(result.Artist, result.Title), _conductor.SongKey,
                        StringComparison.Ordinal))
                {
                    // A slow answer for a song that already changed is dropped, not shown.
                    continue;
                }

                if (result.Sets == 0)
                {
                    _conductor.MarkMissing(result.Artist, result.Title);
                    _lookupProblem = LookupProblemBody(result);
                    _lyricsWhy = _lookupProblem;
                    _lyricSource = "lrclib.net: " + (string.IsNullOrEmpty(result.Reason) ? "no result" : result.Reason);
                    _lyricFit = string.IsNullOrEmpty(result.Reason) ? "no result" : result.Reason;
                    _log.Info("Lyrics: online lookup " + result.Reason + ": " + result.Detail +
                                 ". No retry is made; the own clock keeps time.");
                    continue;
                }

                // The result is already in the lyrics folder. Choose from disk, so the next
                // run takes the same path without the network.
                LyricTrack track;
                _onlineDeliveryActive = true;
                try
                {
                    track = FindLyrics(result.Artist, result.Title);
                }
                finally
                {
                    _onlineDeliveryActive = false;
                }

                if (track != null && _conductor.Deliver(result.Artist, result.Title, track))
                {
                    _lyricOrigin = StateLyricSources.Online;
                    _lookupProblem = null;
                    FadeOldWords(Time.time, 0.2);
                    _log.Info("Lyrics: " + _conductor.Track.Count + " line(s) from " +
                                 _lyricSource + " (" + _lyricFit + ").");
                }
                else if (string.IsNullOrEmpty(_lyricsWhy))
                {
                    _lyricsWhy = NoFitLine(_lastDuration);
                }
            }
        }

        /// <summary>Local file first, then the disk cache. Never the network: that is a background job.</summary>
        /// <summary>Why a line is waiting, logged when the reason changes rather than every scan.</summary>
        private void OnHold(string reason)
        {
            if (_holdSince < 0.0)
            {
                _holdSince = _now;
            }

            if (string.Equals(reason, _lastHold, StringComparison.Ordinal))
            {
                return;
            }

            _lastHold = reason;
            if (_failsafe != null && _failsafe.Fired)
            {
                // After the 30 s line, keep the reason for the state file but stop repeating it.
                return;
            }

            _log.Info("Placement: the line waits (" + reason +
                         ") until a surface he can read is ahead.");
        }

        /// <summary>
        /// A lyric record is used only when its name and its length fit the track that is
        /// playing. A file of the right name with the wrong length is another recording, and
        /// its words would sit on the wrong seconds of the song.
        /// </summary>
        private LyricTrack FindLyrics(string artist, string title)
        {
            return FindLyrics(artist, title, false);
        }

        private LyricTrack FindLyrics(string artist, string title, bool quiet)
        {
            // 1.121.0: a manual lyric file belongs to the song it was chosen for. A new
            // song must not inherit it or skip its own local/online lookup.
            if (_manualTrack != null &&
                string.Equals(_manualKey, TitleClean.Key(artist, title), StringComparison.OrdinalIgnoreCase))
            {
                return _manualTrack;
            }

            _fitDurationTried = _lastDuration;
            BuildChoices(artist, title, quiet);
            if (_lyricChoices.Count == 0)
            {
                _lyricChoiceIndex = -1;
                _lyricOrigin = StateLyricSources.None;
                _lyricSource = string.Empty;
                _lyricFit = "no set found";
                _lyricsWhy = NoSetLine(_lastDuration);
                LogLyricWhy(quiet, _lyricsWhy);
                return null;
            }

            // The best fit wins: synced first, then the closest length. A local file with no
            // stated length is still his own choice, so it is used with a note, never silently.
            var best = -1;
            var bestScore = double.MinValue;
            for (var i = 0; i < _lyricChoices.Count; i++)
            {
                var choice = _lyricChoices[i];
                var trackKnown = _lastDuration > 1.0;
                if (choice.Fit != LyricFit.Fit &&
                    !(!trackKnown && choice.Fit == LyricFit.UnknownLength))
                {
                    continue;
                }

                var score = (choice.Record.Timed ? 100.0 : 0.0) -
                            Math.Abs(choice.Record.Duration - _lastDuration);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            if (best < 0)
            {
                // No set fits the track within 3 s. Something is still better than nothing:
                // take a local file with no stated length first, then the closest length.
                var closest = double.MaxValue;
                for (var i = 0; i < _lyricChoices.Count; i++)
                {
                    var choice = _lyricChoices[i];
                    if (choice.Local && choice.Fit == LyricFit.UnknownLength)
                    {
                        best = i;
                        break;
                    }

                    var gap = choice.Record.Duration > 1.0 && _lastDuration > 1.0
                        ? Math.Abs(choice.Record.Duration - _lastDuration) : 0.0;
                    if (gap < closest)
                    {
                        closest = gap;
                        best = i;
                    }
                }

                if (best >= 0 && !quiet)
                {
                    _log.Info("Lyrics: no set fits the track length within 3 s; the closest set will be used so the words still show.");
                }
            }

            if (best < 0)
            {
                _lyricChoiceIndex = -1;
                _lyricOrigin = StateLyricSources.None;
                _lyricSource = FoundSetList();
                _lyricFit = "no set fits this track";
                _lyricsWhy = NoFitLine(_lastDuration);
                if (!quiet)
                {
                    _log.Info("Lyrics: " + _lyricsWhy + " Found: " + _lyricSource + ".");
                }
                return null;
            }

            UseChoice(best, false);
            _lastQuietLyricWhy = null;
            _log.Info("Lyrics: chose " + _lyricSource + ", " + _lyricFit + ", " +
                         (_lyricChoices[best].Record.Timed ? "synced" : "plain") + ", " +
                         _lyricChoices[best].Record.Lines + " line(s).");
            return _lyricChoices[best].Track;
        }

        private void LogLyricWhy(bool quiet, string why)
        {
            if (_log == null)
            {
                return;
            }

            if (!quiet || !string.Equals(why, _lastQuietLyricWhy, StringComparison.Ordinal))
            {
                _log.Info("Lyrics: " + why);
                _lastQuietLyricWhy = why;
            }
        }

        /// <summary>Read every line set that is already on disk and compare its length.</summary>
        private void BuildChoices(string artist, string title)
        {
            BuildChoices(artist, title, false);
        }

        private void BuildChoices(string artist, string title, bool quiet)
        {
            _lyricChoices.Clear();
            _lyricChoiceIndex = -1;
            _lyricMatchReason = string.Empty;
            var seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenPaths = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (_library != null)
            {
                try
                {
                    _library.Refresh();
                    var match = _library.FindSong(artist, title);
                    var path = match.Found ? match.Path : null;
                    var label = string.IsNullOrEmpty(artist) ? title : artist + " - " + title;
                    if (match.Found)
                    {
                        _closestLyrics = string.Empty;
                        _noMatchLoggedKey = string.Empty;
                        _lyricMatchReason = match.Detail;
                        if (!quiet)
                        {
                            SafeLogInfo("Lyrics: song match for '" + label + "' -> " + match.FileName +
                                        ": " + match.Detail + ".");
                        }
                    }
                    else if (_library.Files.Count > 0)
                    {
                        _lyricMatchReason = "no lyric file matched the song name";
                        _closestLyrics = _library.Closest(artist, title, 3);
                        if (!quiet && !string.Equals(_noMatchLoggedKey, artist + "|" + title,
                                StringComparison.Ordinal))
                        {
                            _noMatchLoggedKey = artist + "|" + title;
                            SafeLogInfo("Lyrics: no lyric file match for '" + label +
                                        "'; looked for " + LyricLibrary.LookedForText(artist, title) +
                                        " in " + _library.Folder + "; closest: " + _closestLyrics + ".");
                        }
                    }
                    else
                    {
                        _lyricMatchReason = "no lyric file in the lyrics folder";
                        _closestLyrics = string.Empty;
                        if (!quiet && !string.Equals(_noMatchLoggedKey, artist + "|" + title,
                                StringComparison.Ordinal))
                        {
                            _noMatchLoggedKey = artist + "|" + title;
                            SafeLogInfo("Lyrics: no lyric file in " + _library.Folder +
                                        " for '" + label + "'; looked for " +
                                        LyricLibrary.LookedForText(artist, title) + ".");
                        }
                    }

                    if (path != null)
                    {
                        var local = _library.Load(path, _settings.PlainLineSeconds.Value);
                        if (local == null || local.Count == 0)
                        {
                            // One clear line for a bad or empty local lyric file, then other
                            // sets and online cache can still supply the words. Never a crash.
                            if (_badLyricFiles.Add(path))
                            {
                                if (_badLyricFiles.Count > 128)
                                {
                                    _badLyricFiles.Clear();
                                    _badLyricFiles.Add(path);
                                }

                                if (string.IsNullOrEmpty(_library.LastProblem))
                                {
                                    SafeLogWarning("Lyrics: could not read " + Path.GetFileName(path) +
                                                   "; the bad or empty lyric file was skipped.");
                                }
                            }
                        }

                        if (local != null && local.Count > 0)
                        {
                            _badLyricFiles.Remove(path);
                            local.SourcePath = path;
                            var candidate = LocalCandidate(artist, title, path, local);
                            _lyricChoices.Add(new LyricChoice
                            {
                                Record = candidate,
                                Track = local,
                                Local = true,
                                Fit = LyricPick.Fit(candidate.Duration, _lastDuration)
                            });
                            seen.Add(candidate.Source + "|" + candidate.Id);
                            seenPaths.Add(NormalizePath(path));

                            // His own file is kept beside the found sets too, unless the cache is
                            // already the lyrics folder. That copy is skipped when read again.
                            if (!SameFolder(_settings.CacheFolderPath, _settings.LyricsFolderPath))
                            {
                                LyricCache.WriteLocalBackground(_settings.CacheFolderPath,
                                    artist, title, path, candidate.Duration, _lastDuration);
                            }
                        }
                    }
                }
                catch (Exception exception)
                {
                    // 1.102.0: report and retry next poll. Online cache sets can still be used.
                    _isolation.Report(Parts.Library, exception, _now);
                }
            }

            if (_fetcher == null)
            {
                return;
            }

            System.Collections.Generic.List<CachedLyricSet> sets;
            try
            {
                sets = LyricCache.ReadAll(_fetcher.CacheFolder, artist, title);
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Lookups, exception, _now);
                return;
            }

            for (var i = 0; i < sets.Count; i++)
            {
                var set = sets[i];
                if (!seenPaths.Add(NormalizePath(set.Path)))
                {
                    continue;
                }

                LyricTrack cached;
                try
                {
                    cached = LyricFormat.Parse(set.Text, set.Path, _settings.PlainLineSeconds.Value);
                }
                catch (Exception exception)
                {
                    _isolation.Report(Parts.Library, exception, _now);
                    continue;
                }

                if (cached == null || cached.Count == 0)
                {
                    continue;
                }

                cached.SourcePath = set.Path;
                EmphasisFile.LoadForTrack(cached, set.Path);
                var source = string.IsNullOrEmpty(cached.SourceName) ? set.Source : cached.SourceName;
                var id = string.IsNullOrEmpty(cached.SourceId) ? set.Id : cached.SourceId;
                var duration = LyricPick.KnownLength(cached);
                if (duration <= 1.0 && set.RecordedDuration > 1.0)
                {
                    duration = set.RecordedDuration;
                }

                var candidate = new LyricCandidate
                {
                    Id = id,
                    Artist = string.IsNullOrEmpty(cached.Artist) ? artist : cached.Artist,
                    Title = string.IsNullOrEmpty(cached.Title) ? title : cached.Title,
                    Duration = duration,
                    Timed = cached.HasTimings,
                    Lines = cached.Count,
                    Source = source
                };
                if (!seen.Add(candidate.Source + "|" + candidate.Id))
                {
                    continue;
                }

                _lyricChoices.Add(new LyricChoice
                {
                    Record = candidate,
                    Track = cached,
                    Local = false,
                    Fit = LyricPick.Fit(candidate.Duration, _lastDuration)
                });
            }
        }

        /// <summary>Make one choice the words, and say where it came from and how it fits.</summary>
        private void UseChoice(int index, bool announce)
        {
            var choice = _lyricChoices[index];
            _lyricChoiceIndex = index;
            _lyricPath = choice.Track.SourcePath;
            _lyricSource = SourceName(choice.Record);
            _lyricOrigin = _onlineDeliveryActive
                ? StateLyricSources.Online
                : OriginForRecord(choice.Record, choice.Local);
            _lyricFit = FitText(choice.Record, choice.Fit);
            if (choice.Local)
            {
                if (string.IsNullOrEmpty(_lyricMatchReason))
                {
                    _lyricMatchReason = "lyric file matched the song name";
                }
            }
            else
            {
                _lyricMatchReason = "cached lyric set from " +
                                    (string.IsNullOrEmpty(choice.Record.Source) ? "cache" : choice.Record.Source);
            }

            _lyricsWhy = null;
            _lookupProblem = null;
            _conductor.UseTrack(choice.Track);
            ShowTapHintOnce();
            if (announce)
            {
                _log.Info("Lyrics: now using " + _lyricSource + ", " + _lyricFit + ".");
            }
        }

        private static LyricCandidate LocalCandidate(string artist, string title, string path, LyricTrack track)
        {
            return LyricPick.FileCandidate(artist, title, path, track);
        }

        /// <summary>cache for a cached online set, file for the user's own lyric file.</summary>
        private static string OriginForRecord(LyricCandidate record, bool local)
        {
            var source = record.Source ?? string.Empty;
            if (source.IndexOf("lrclib", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return StateLyricSources.Cache;
            }

            if (source.IndexOf("your Lyrics", StringComparison.OrdinalIgnoreCase) >= 0 || local)
            {
                return StateLyricSources.File;
            }

            return StateLyricSources.Cache;
        }

        private string SourceName(LyricCandidate record)
        {
            var source = string.IsNullOrEmpty(record.Source) ? "a file" : record.Source;
            var id = record.Id ?? string.Empty;
            return id.Length == 0 || string.Equals(id, "set", StringComparison.Ordinal)
                ? source
                : source + " " + id;
        }

        private string FitText(LyricCandidate record, LyricFit fit)
        {
            var track = TrackLength(_lastDuration);
            if (fit == LyricFit.UnknownLength || record.Duration <= 1.0)
            {
                return "length not stated; track " + track + ", check the timing";
            }

            var set = Math.Round(record.Duration).ToString("0", CultureInfo.InvariantCulture);
            return fit == LyricFit.Fit
                ? set + " s against track " + track + ", fits within 3 s"
                : set + " s against track " + track + ", does not fit within 3 s";
        }

        private static string TrackLength(double seconds)
        {
            return seconds > 1.0
                ? Math.Round(seconds).ToString("0", CultureInfo.InvariantCulture) + " s"
                : "length not known yet";
        }

        /// <summary>The key as a player reads it: Keypad6 becomes Numpad 6.</summary>
        private static string KeyName(KeyCode key)
        {
            var name = key.ToString();
            if (!name.StartsWith("Keypad", StringComparison.Ordinal))
            {
                return name;
            }

            var part = name.Substring(6);
            switch (part)
            {
                case "Plus":
                    part = "+";
                    break;
                case "Minus":
                    part = "-";
                    break;
                case "Multiply":
                    part = "*";
                    break;
                case "Divide":
                    part = "/";
                    break;
                case "Period":
                    part = ".";
                    break;
                case "Equals":
                    part = "=";
                    break;
            }

            return "Numpad " + part;
        }

        private string FoundSetList()
        {
            var text = new System.Text.StringBuilder(80);
            var shown = 0;
            for (var i = 0; i < _lyricChoices.Count && shown < 3; i++)
            {
                if (i > 0)
                {
                    text.Append(", ");
                }

                var record = _lyricChoices[i].Record;
                var source = string.IsNullOrEmpty(record.Source) ? "file" : record.Source;
                text.Append(source).Append(' ');
                text.Append(record.Duration > 1.0
                    ? Math.Round(record.Duration).ToString("0", CultureInfo.InvariantCulture) + " s"
                    : "length not stated");
                shown++;
            }

            if (_lyricChoices.Count > shown)
            {
                text.Append(" and ").Append(_lyricChoices.Count - shown).Append(" more");
            }

            return text.ToString();
        }

        private string NoFitLine(double trackLength)
        {
            var track = TrackLength(trackLength);
            return "no fit: track " + track + "; " + FoundSetList() +
                   ". Words off; press " + KeyName(_settings.KeyNextFile.Value) + " for the next set.";
        }

        private string NoSetLine(double trackLength)
        {
            var track = TrackLength(trackLength);
            var found = _fetcher != null && _fetcher.Enabled
                ? "online lookup found no lyrics"
                : "online lookup is off";
            return "no set: track " + track + "; " + found + ". Words off; press " +
                   KeyName(_settings.KeyNextFile.Value) + " to pick a lyric file.";
        }

        private static string LookupProblemBody(LyricFetchResult result)
        {
            var detail = result != null && !string.IsNullOrEmpty(result.Detail) ? result.Detail : string.Empty;
            var reason = result != null && !string.IsNullOrEmpty(result.Reason) ? result.Reason : string.Empty;
            if (reason == "timeout")
            {
                return "lyrics lookup timed out (" + detail + ")";
            }

            if (reason == "offline")
            {
                return "online lyrics lookup could not reach the internet";
            }

            if (reason == "bad reply")
            {
                return "online lyrics lookup got an invalid reply";
            }

            if (reason == "cached miss")
            {
                return "no lyrics found online for this song; not searched again today";
            }

            if (reason == "miss")
            {
                return "no lyrics found online for this song";
            }

            return detail.Length > 0 ? "online lyrics lookup failed: " + detail : "online lyrics lookup failed";
        }

        private string LookupSettingText()
        {
            if (_settings == null || !_settings.LookupOnline.Value)
            {
                return "off";
            }

            var seconds = Math.Min(5.0, Math.Max(1.0, _settings.LookupTimeout.Value));
            return "on (lrclib.net, timeout " + seconds.ToString("0.#", CultureInfo.InvariantCulture) + " s)";
        }

        private static string NormalizePath(string path)
        {
            try
            {
                return Path.GetFullPath(path ?? string.Empty)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch (Exception)
            {
                return path ?? string.Empty;
            }
        }

        private static bool SameFolder(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
            {
                return false;
            }

            return string.Equals(NormalizePath(a), NormalizePath(b), StringComparison.OrdinalIgnoreCase);
        }

        private bool RequestLookup(string artist, string title)
        {
            try
            {
                return RequestLookupCore(artist, title);
            }
            catch (Exception exception)
            {
                _isolation.Report(Parts.Lookups, exception, _now);
                return false;
            }
        }

        private bool RequestLookupCore(string artist, string title)
        {
            if (_fetcher == null)
            {
                // 1.119.0: never fail silently. The player sees why no lookup starts.
                _lookupProblem = UserMessages.LookupUnavailable;
                _lyricSource = string.Empty;
                _lyricFit = "online lookup is not available";
                _lyricsWhy = NoSetLine(_lastDuration);
                _log.Info("Lyrics: " + _lookupProblem + "; no lookup is made.");
                return true;
            }

            if (_fetcher.HasSets(artist, title))
            {
                // An online lookup hit is already cached. The panel names what did not fit;
                // the network is not asked a second time for the same song. A user's own
                // file in the same folder is not an online hit and does not block a lookup.
                _log.Info("Lyrics: an online set for '" + title + "' is already in " +
                             _fetcher.CacheFolder + "; no lookup is made.");
                return true;
            }

            if (!_fetcher.Enabled)
            {
                _lookupProblem = "online lookup is off; no lyric file fits this song";
                _lyricSource = string.Empty;
                _lyricFit = "online lookup off";
                _lyricsWhy = NoSetLine(_lastDuration);
                _log.Info("Lyrics: " + _lyricsWhy);
                return true;
            }

            if (_fetcher.HasFreshMiss(artist, title))
            {
                _conductor.MarkMissing(artist, title);
                _lookupProblem = "no lyrics found online for this song; not searched again today";
                _lyricsWhy = _lookupProblem;
                _lyricSource = "lrclib.net: cached miss";
                _lyricFit = "cached miss";
                _log.Info("Lyrics: " + _lookupProblem + "; no network is used.");
                return true;
            }

            if (!_fetcher.Request(artist, title, _lastDuration, false))
            {
                // 1.118.0: queue is full. Do not mark the song asked; the retry loop asks again.
                return false;
            }

            _lookupProblem = null;
            _lyricSource = "lrclib.net";
            _lyricFit = "lookup running";
            _lyricsWhy = "looking up lyrics for track " + TrackLength(_lastDuration) +
                         " (lrclib.net). Words stay off until one fits.";
            return true;
        }
    }
}
