using System;
using System.Diagnostics;
using System.IO;
using BepInEx.Logging;
using LiftoffLyrics.Core;

namespace LiftoffLyrics
{
    /// <summary>
    /// Tells the plugin what is playing, in the order that covers the most players:
    ///
    ///   1. The Windows media session (WinRT, read in this process). Spotify, Chrome, Edge,
    ///      Firefox, YouTube Music and VLC all report here when they report to Windows.
    ///   2. The same session through MediaWatcher.ps1, for a Unity build whose Mono has no
    ///      WinRT bridge. The script writes nowplaying.txt twice a second.
    ///   3. A browser or player window title, when the session gives no song. A YouTube tab
    ///      says "Artist - Song - YouTube"; VLC says "Artist - Song - VLC media player".
    ///   4. Manual: Numpad - starts the clock at 0:00, F1 taps sync, Numpad 7 and 8 nudge.
    ///
    /// One line in the log says which route is in use, and the Numpad 5 panel shows it.
    /// </summary>
    internal sealed class MediaSource : IDisposable
    {
        private const string WatcherScript = "MediaWatcher.ps1";

        /// <summary>1.156.45: the script header must name this exact plugin version.</summary>
        private const string WatcherHeader = "# Liftoff Lyrics MediaWatcher ";

        /// <summary>1.156.31: the source order in one clear log line.</summary>
        public const string SourceOrderLine = "Media: source order: local media player position, then Windows media session, then local file in Music, then Steam music setting.";

        /// <summary>1.156.31: one line that says which sources were checked when none has a song.</summary>
        public const string NoSourceLine = "Media: no player found. Checked the local media player position, Windows media session, MediaWatcher.ps1, browser window titles, the local Music folder and the Steam music setting.";

        private readonly Settings _settings;
        private readonly ManualLogSource _log;
        private readonly string _folder;
        private readonly FaultIsolation _isolation = new FaultIsolation();
        private WindowsMediaSession _direct;
        private Process _watcher;
        private bool _startTried;
        private bool _scriptStarted;
        private bool _scriptTried;
        private double _nextPoll;
        private double _nextFilePoll;
        private double _nextWindowPoll;
        private SourceReading _windowReading;
        private double _startedAt;
        private string _lastRaw = string.Empty;
        private NowPlayingSnapshot _fileSnapshot;
        private NowPlayingSnapshot _snapshot;
        private SourceRoute _route;
        private bool _positionLive;
        private string _lastLoggedSource = string.Empty;
        private string _lastPicked = string.Empty;
        private bool _loggedNoSource;
        private string _lastSongKey = string.Empty;
        private bool _manual;
        private bool _listening;
        private string _lastProblem = string.Empty;
        private int _problemVersion;
        private string _siteKey = string.Empty;
        private string _site = string.Empty;
        private double _siteCheckedAt = -100.0;

        public MediaSource(Settings settings, string folder, ManualLogSource log)
        {
            _settings = settings;
            _folder = folder;
            _log = log;
            _snapshot = new NowPlayingSnapshot();
            _route = SourceRoute.None;
            _isolation.OnWarning = line =>
            {
                if (_log == null)
                {
                    return;
                }

                try
                {
                    _log.Warn(line);
                }
                catch (Exception)
                {
                    // A log line never stops a media poll.
                }
            };
        }

        public string DataFile
        {
            get { return Path.Combine(_folder, NowPlayingFile.FileName); }
        }

        /// <summary>The one line to log: which route is in use.</summary>
        public string ModeLine { get; private set; }

        /// <summary>"Spotify, media session, position live" - the Numpad 5 Source line.</summary>
        public string SourceLine { get; private set; }

        public SourceRoute Route
        {
            get { return _route; }
        }

        public bool PositionLive
        {
            get { return _positionLive; }
        }

        /// <summary>True when a player or a window names a song right now.</summary>
        public bool HasSong
        {
            get { return _snapshot.HasTitle; }
        }

        public string SongTitle
        {
            get { return _snapshot.Title ?? string.Empty; }
        }

        public string SongArtist
        {
            get { return _snapshot.Artist ?? string.Empty; }
        }

        public string PlayerApp
        {
            get { return SourceReading.AppName(_snapshot.Source); }
        }

        /// <summary>Short player label: "YouTube (Chrome)", "YouTube Music", "Spotify", "Local file".</summary>
        public string PlayerLabel
        {
            get
            {
                if (!string.IsNullOrEmpty(_snapshot.SourceLabel))
                {
                    return _snapshot.SourceLabel;
                }

                return MediaSourceLabel.ForApp(_snapshot.Source);
            }
        }

        /// <summary>The live position now, or the last one when the track is paused.</summary>
        public double PositionNow
        {
            get { return _snapshot.PositionAt(UnixTime.Now()); }
        }

        public bool HasPosition
        {
            get { return _snapshot.HasPosition; }
        }

        /// <summary>True while the mod is listening to a player or the watcher file.</summary>
        public bool Listening
        {
            get { return _listening; }
        }

        /// <summary>The last real reason the watcher could not start, or an empty string.</summary>
        public string LastProblem
        {
            get { return _lastProblem ?? string.Empty; }
        }

        /// <summary>Rises once for each failed watcher start, so it is shown once.</summary>
        public int ProblemVersion
        {
            get { return _problemVersion; }
        }

        /// <summary>True while the MediaWatcher.ps1 process is alive.</summary>
        public bool WatcherRunning
        {
            get
            {
                try
                {
                    return _watcher != null && !_watcher.HasExited;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        public void Start()
        {
            if (_startTried)
            {
                return;
            }

            _startTried = true;
            _startedAt = 0.0;
            _listening = _settings.ReadMediaDirectly.Value || _settings.StartMediaWatcher.Value;
            if (_log != null)
            {
                _log.Info(SourceOrderLine);
            }

            if (_settings.ReadMediaDirectly.Value)
            {
                _direct = new WindowsMediaSession(Math.Max(0.5, _settings.MediaPollSeconds.Value));
                _direct.Start();
            }

            // Start the watcher beside the direct read too. Its file gives a fresh playback
            // position for a browser (YouTube) even when the direct read only names the song.
            if (_settings.StartMediaWatcher.Value)
            {
                StartScript("started with the plugin");
            }
        }

        /// <summary>Start listening again after StopListening, or from the desktop app.</summary>
        public void StartListening()
        {
            _listening = true;
            _startedAt = 0.0;
            _nextPoll = 0.0;
            _nextFilePoll = 0.0;
            _nextWindowPoll = 0.0;
            _windowReading = new SourceReading();
            if (_log != null)
            {
                _log.Info(SourceOrderLine);
            }
            if (_settings.ReadMediaDirectly.Value && (_direct == null || !_direct.Running))
            {
                try
                {
                    if (_direct != null)
                    {
                        _direct.Dispose();
                    }
                }
                catch (Exception)
                {
                    // A handle that cannot be closed must not stop the restart.
                }

                _direct = new WindowsMediaSession(Math.Max(0.5, _settings.MediaPollSeconds.Value));
                _direct.Start();
            }

            _scriptTried = false;
            _scriptStarted = false;
            StartScript("started from the control app", true);
            if (_log != null)
            {
                _log.Info("Media: listening started from the control app.");
            }
        }

        /// <summary>Stop reading players and stop the watcher script.</summary>
        public void StopListening()
        {
            _listening = false;
            _nextPoll = 0.0;
            if (_direct != null)
            {
                try
                {
                    _direct.Dispose();
                }
                catch (Exception)
                {
                    // Shutdown must still finish if the thread is already gone.
                }

                _direct = null;
            }

            StopWatcher();
            _scriptStarted = false;
            _scriptTried = false;
            _snapshot = new NowPlayingSnapshot();
            _fileSnapshot = new NowPlayingSnapshot();
            _lastRaw = string.Empty;
            _lastSongKey = string.Empty;
            _manual = false;
            _positionLive = false;
            _route = SourceRoute.None;
            ModeLine = "Media: listening stopped from the control app.";
            SourceLine = "listening off";
            if (_log != null)
            {
                _log.Info("Media: listening stopped from the control app.");
            }
        }

        /// <summary>Read at most twice a second. Never throws, never blocks a frame.</summary>
        public NowPlayingSnapshot Poll(double now, double unixNow)
        {
            if (!_listening)
            {
                return new NowPlayingSnapshot();
            }

            if (now < _nextPoll)
            {
                return _snapshot;
            }

            _nextPoll = now + Math.Max(0.5, _settings.MediaPollSeconds.Value);
            if (_startedAt <= 0.0)
            {
                _startedAt = now;
            }

            var direct = new NowPlayingSnapshot();
            if (_direct != null)
            {
                _isolation.Run(Parts.Media, now, delegate { direct = _direct.Snapshot(); });
            }

            if (_direct == null && _watcher != null && !WatcherRunning && now - _startedAt > 1.0)
            {
                _isolation.Run(Parts.Watcher, now, delegate { StartScript("the watcher stopped"); });
            }
            else if (_direct != null && !_direct.Running && now - _startedAt > 1.0)
            {
                var reason = string.IsNullOrEmpty(_direct.Problem) ? "the direct read stopped" : _direct.Problem;
                _isolation.Run(Parts.Watcher, now, delegate { StartScript(reason); });
            }
            else if (_direct != null && !direct.HasTitle && now - _startedAt > 3.0)
            {
                _isolation.Run(Parts.Watcher, now, delegate
                {
                    StartScript(string.IsNullOrEmpty(_direct.Problem)
                        ? "the direct read found no song"
                        : _direct.Problem);
                });
            }

            // 1.156.38: the watcher file poll and the window-title fallback run slower than
            // the media snapshot poll, so the frame thread does less folder and window work.
            var script = _fileSnapshot;
            if (now >= _nextFilePoll)
            {
                _nextFilePoll = now + 1.0;
                _isolation.Run(Parts.Watcher, now, delegate { script = ReadFile(now, unixNow); });
            }

            bool usedScript = false;
            var chosen = new NowPlayingSnapshot();
            _isolation.Run(Parts.Media, now, delegate
            {
                chosen = MediaPick.Choose(direct, script, unixNow, _snapshot, out usedScript);
            });
            // Always poll window titles on the slow cadence: a playing browser tab (YouTube)
            // must be able to beat a stopped game or player session, not only fill an empty slot.
            if (now >= _nextWindowPoll)
            {
                _nextWindowPoll = now + 2.0;
                _isolation.Run(Parts.Media, now, delegate { _windowReading = WindowTitles.Read(unixNow); });
            }

            var windowReading = _windowReading;
            var chosenState = chosen.HasTitle ? chosen.EffectivePlaybackState : MediaPlaybackState.Stopped;
            var windowPlaying = windowReading.HasTitle && windowReading.Playing;

            SourceRoute route;
            if (chosen.HasTitle && !(chosenState != MediaPlaybackState.Playing && windowPlaying))
            {
                route = SourceRoute.MediaSession;
                SetMode(usedScript
                    ? "Media: reading the Windows media session through MediaWatcher.ps1 (playback position)."
                    : "Media: reading the Windows media session directly.");
            }
            else if (windowReading.HasTitle)
            {
                chosen = ToSnapshot(windowReading);
                route = SourceRoute.BrowserTitle;
                SetMode("Media: the session gave no song or was stopped; reading the " +
                        (SourceReading.AppName(windowReading.App).Length > 0
                            ? SourceReading.AppName(windowReading.App) + " window title."
                            : "browser or player window title."));
            }
            else
            {
                if (chosen.HasTitle)
                {
                    route = SourceRoute.MediaSession;
                    SetMode(usedScript
                        ? "Media: reading the Windows media session through MediaWatcher.ps1 (playback position)."
                        : "Media: reading the Windows media session directly.");
                }
                else
                {
                    chosen = new NowPlayingSnapshot();
                    route = SourceRoute.None;
                    if (!_loggedNoSource)
                    {
                        _loggedNoSource = true;
                        SetMode(NoSourceLine);
                    }

                    _lastPicked = string.Empty;
                }
            }

            chosen.SourceLabel = MediaSourceLabel.Resolve(chosen.Source, chosen.Title, chosen.Artist,
                chosen.SourceLabel, SiteFor(chosen, unixNow));

            var key = TitleClean.Key(chosen.Artist, chosen.Title);
            if (key.Length > 0 && key != _lastSongKey)
            {
                _lastSongKey = key;
                _manual = false;
            }

            if (chosen.HasTitle)
            {
                var picked = (string.IsNullOrEmpty(chosen.SourceLabel) ? chosen.Source : chosen.SourceLabel) + "|" + key;
                if (picked != _lastPicked)
                {
                    _lastPicked = picked;
                    if (_log != null)
                    {
                        _log.Info("Media: picked " +
                                  (string.IsNullOrEmpty(chosen.SourceLabel) ? chosen.Source : chosen.SourceLabel) +
                                  " (" + (usedScript ? "MediaWatcher.ps1" : "direct read") + ", " +
                                  chosen.EffectivePlaybackState + ").");
                    }
                }
            }
            else
            {
                _lastPicked = string.Empty;
            }

            _snapshot = chosen;
            _route = _manual ? SourceRoute.Manual : route;
            _positionLive = chosen.HasPosition && route == SourceRoute.MediaSession &&
                            chosen.EffectivePlaybackState == MediaPlaybackState.Playing;
            SourceLine = SourceReport.PanelLine(
                string.IsNullOrEmpty(chosen.SourceLabel) ? chosen.Source : chosen.SourceLabel,
                _route, _positionLive, _manual);

            if (SourceLine != _lastLoggedSource)
            {
                _lastLoggedSource = SourceLine;
                if (_log != null)
                {
                    _log.Info("Source: " + SourceLine + ".");
                }
            }

            return _snapshot;
        }

        /// <summary>He pressed Numpad - with no song file: the clock starts at 0:00 by hand.</summary>
        public void NoteManual()
        {
            _manual = true;
            _route = SourceRoute.Manual;
            SourceLine = SourceReport.PanelLine(PlayerLabel, SourceRoute.Manual, false, true);
            if (_log != null)
            {
                _log.Info("Source: " + SourceLine + ".");
            }
        }

        private string SiteFor(NowPlayingSnapshot snapshot, double unixNow)
        {
            if (!snapshot.HasTitle || !MediaSourceLabel.IsBrowser(snapshot.Source))
            {
                return string.Empty;
            }

            var key = (snapshot.Source ?? string.Empty) + "|" + TitleClean.Key(snapshot.Artist, snapshot.Title);
            if (key == _siteKey && unixNow - _siteCheckedAt < 5.0)
            {
                return _site;
            }

            _siteKey = key;
            _siteCheckedAt = unixNow;
            _site = WindowTitles.SiteFor(snapshot.Source, snapshot.Title, snapshot.Artist);
            return _site;
        }

        private void SetMode(string line)
        {
            if (string.Equals(ModeLine, line, StringComparison.Ordinal))
            {
                return;
            }

            ModeLine = line;
            if (_log != null)
            {
                _log.Info(line);
            }
        }

        private static NowPlayingSnapshot ToSnapshot(SourceReading reading)
        {
            return new NowPlayingSnapshot
            {
                Title = reading.Title,
                Artist = reading.Artist,
                Album = reading.Album,
                Source = reading.App,
                SourceLabel = reading.SourceLabel,
                Position = reading.HasPosition ? reading.Position : 0.0,
                Duration = reading.Duration,
                Playing = reading.Playing,
                HasPosition = reading.HasPosition,
                UpdatedUnix = reading.UpdatedUnix
            };
        }

        private void StartScript(string reason)
        {
            StartScript(reason, false);
        }

        private void StartScript(string reason, bool force)
        {
            if (!_settings.StartMediaWatcher.Value && !force)
            {
                return;
            }

            if (_watcher != null)
            {
                var alive = false;
                try
                {
                    alive = !_watcher.HasExited;
                }
                catch (Exception)
                {
                    alive = false;
                }

                if (alive)
                {
                    return;
                }

                // The script stopped: let it start again on this poll.
                try
                {
                    _watcher.Dispose();
                }
                catch (Exception)
                {
                    // A handle that cannot be closed must not stop the poll.
                }

                _watcher = null;
                _scriptStarted = false;
                _scriptTried = false;
            }

            if (_scriptStarted || _scriptTried)
            {
                return;
            }

            _scriptTried = true;
            var script = Path.Combine(_folder, WatcherScript);
            if (!File.Exists(script))
            {
                NoteProblem("the helper file is missing; reinstall the mod");
                if (_log != null)
                {
                    _log.Info("No " + WatcherScript + " next to the DLL either (" + reason +
                                 "). Browser window titles and the keys still work.");
                }

                return;
            }

            // 1.156.45: an old or unknown MediaWatcher.ps1 left from an earlier release is
            // ignored, never started. The current helper names this plugin version.
            var scriptCurrent = false;
            try
            {
                var scriptText = File.ReadAllText(script);
                scriptCurrent = scriptText.IndexOf(WatcherHeader + ControlProtocol.AppVersion,
                    StringComparison.Ordinal) >= 0;
            }
            catch (Exception exception)
            {
                NoteProblem("the helper file could not be read: " + exception.Message);
                return;
            }

            if (!scriptCurrent)
            {
                NoteProblem("the media watcher helper is from another version; reinstall plugin " +
                            ControlProtocol.AppVersion);
                if (_log != null)
                {
                    _log.Info("Media: ignored old or wrong " + WatcherScript + " (plugin is " +
                                 ControlProtocol.AppVersion + "); browser window titles and the keys still work.");
                }

                return;
            }

            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" +
                                script + "\" -OutFile \"" + DataFile + "\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                _watcher = Process.Start(info);
                if (_watcher == null)
                {
                    _scriptStarted = false;
                    NoteProblem("powershell.exe did not start");
                    _isolation.Report(Parts.Watcher, "powershell.exe did not start", UnixTime.Now());
                    return;
                }

                _scriptStarted = true;
                if (_log != null)
                {
                    _log.Info("Media: started MediaWatcher.ps1 (" + reason + ").");
                }
            }
            catch (Exception exception)
            {
                NoteProblem(exception.Message);
                _isolation.Report(Parts.Watcher, exception, UnixTime.Now());
            }
        }

        private void NoteProblem(string reason)
        {
            _lastProblem = string.IsNullOrEmpty(reason) ? "unknown error" : reason;
            _problemVersion++;
        }

        /// <summary>The script's text file route.</summary>
        private NowPlayingSnapshot ReadFile(double now, double unixNow)
        {
            try
            {
                var path = DataFile;
                var read = FileResilience.ReadText(path, 65536);
                if (read.State == SafeFileState.Missing || read.State == SafeFileState.Busy)
                {
                    return _fileSnapshot;
                }

                if (read.State != SafeFileState.Ok)
                {
                    _isolation.Report(Parts.Watcher,
                        "could not read nowplaying.txt: " + read.Message + "; the last song state is kept", now);
                    return _fileSnapshot;
                }

                var raw = read.Text;
                if (!NowPlayingFile.HasCurrentWatcherMarker(raw))
                {
                    // 1.156.45: an old watcher file is stale or partial output from another
                    // release. Ignore it; never trust old positions or names.
                    if (raw != _lastRaw)
                    {
                        _lastRaw = raw;
                        _fileSnapshot = new NowPlayingSnapshot();
                    }

                    return _fileSnapshot;
                }

                if (raw != _lastRaw)
                {
                    _lastRaw = raw;
                    _fileSnapshot = NowPlayingFile.Parse(raw);
                }
            }
            catch (Exception exception)
            {
                // A sharing fault means the watcher is writing the file right now. The next
                // poll reads it, so this is normal and must not fill the log.
                if (!(exception is IOException))
                {
                    _isolation.Report(Parts.Watcher, exception, now);
                }
            }

            return _fileSnapshot;
        }

        public void Dispose()
        {
            if (_direct != null)
            {
                _direct.Dispose();
                _direct = null;
            }

            StopWatcher();
        }

        private void StopWatcher()
        {
            try
            {
                if (_watcher != null && !_watcher.HasExited)
                {
                    _watcher.Kill();
                    _watcher.WaitForExit(1000);
                }
            }
            catch (Exception)
            {
                // The watcher also stops itself after its time limit.
            }

            try
            {
                if (_watcher != null)
                {
                    _watcher.Dispose();
                }
            }
            catch (Exception)
            {
                // A handle that cannot be closed must not stop shutdown.
            }

            _watcher = null;
        }
    }
}
