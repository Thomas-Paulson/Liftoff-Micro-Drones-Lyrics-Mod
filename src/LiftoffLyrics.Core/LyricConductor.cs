using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>What one poll of the media session did.</summary>
    public enum ConductorEvent
    {
        None,
        SongChanged,
        Seek,
        Pause,
        Resume,
        Ended
    }

    /// <summary>
    /// The song follower. It reads what the media session says, decides when the song
    /// changed, when the player seeked, paused or resumed, and keeps the playhead and the
    /// word queue in step. All the logic that must never confuse one song with another
    /// lives here, so the offline tests can play a whole fake session through it.
    /// </summary>
    public sealed class LyricConductor
    {
        private readonly LyricClock _clock = new LyricClock();
        private readonly FallbackClockStepper _clockStep = new FallbackClockStepper();
        private readonly WordQueue _queue = new WordQueue();
        private readonly List<double> _tapTargets = new List<double>(32);

        /// <summary>Tap sync: off until he turns it on.</summary>
        public readonly TapSync Taps = new TapSync();

        /// <summary>The cues a press may land on, and how a line is cut. Same rules as the painter.</summary>
        public CueRules CueRules = CueRules.Defaults();

        /// <summary>Where a song's tap shift and look are kept. Null keeps nothing.</summary>
        public ISongStore Songs;
        /// <summary>1.95.0: cap remembered lookup keys so a very long session cannot grow them.</summary>
        public const int MaxRememberedSongs = 256;
        private readonly HashSet<string> _asked = new HashSet<string>();
        private readonly HashSet<string> _missing = new HashSet<string>();
        private readonly Queue<string> _askedOrder = new Queue<string>();
        private readonly Queue<string> _missingOrder = new Queue<string>();

        /// <summary>1.95.0: number of remembered lookup keys, always capped.</summary>
        public int RememberedSongs
        {
            get { return _asked.Count + _missing.Count; }
        }

        private static void Remember(HashSet<string> set, Queue<string> order, string key)
        {
            if (key == null || key.Length == 0)
            {
                return;
            }

            if (!set.Add(key))
            {
                return;
            }

            order.Enqueue(key);
            while (order.Count > MaxRememberedSongs)
            {
                set.Remove(order.Dequeue());
            }
        }

        private static void Forget(HashSet<string> set, Queue<string> order, string key)
        {
            if (key == null || key.Length == 0 || !set.Remove(key) || order.Count == 0)
            {
                return;
            }

            var keep = new Queue<string>(order.Count);
            while (order.Count > 0)
            {
                var old = order.Dequeue();
                if (!string.Equals(old, key, StringComparison.Ordinal))
                {
                    keep.Enqueue(old);
                }
            }

            while (keep.Count > 0)
            {
                order.Enqueue(keep.Dequeue());
            }
        }

        private LyricTrack _track;
        private int _lineIndex = -1;
        private string _key = string.Empty;
        private string _endedKey = string.Empty;
        private string _artist = string.Empty;
        private string _title = string.Empty;

        // Cleaning a title costs a few allocations, and the poll runs every 0.4 s even when
        // nothing changed. Clean once per new raw title, not once per poll.
        private string _rawArtist = "\0";
        private string _rawTitle = "\0";
        private string _rawSite = "\0";
        private string _cleanArtist = string.Empty;
        private string _cleanTitle = string.Empty;
        private string _cleanKey = string.Empty;
        private bool _usingMediaPosition;
        private bool _paused;
        private bool _holding;
        private bool _ticked;
        private bool _dropNextDelta;
        /// <summary>1.161.86: a 2 s or longer frame gap was thrown away and the audio kept
        /// moving, so the next player report is the truth even when the lag is under 2 s.</summary>
        private bool _afterGap;
        private bool _manualOwn;
        private bool _finishing;
        private bool _offsetTouched;
        private double _audioLength;
        private double _holdingSince = -1.0;
        private double _missingSince = -1.0;
        private string _positionNotice = string.Empty;
        private double _playbackRate = 1.0;
        private double _finishingStop = -1.0;

        // 1.161.86: the Windows wall clock can step by seconds (time sync). Report age and
        // position must run on the steady game clock, so a wall step is not a seek.
        private const double ClockStepToleranceSeconds = 0.25;
        private bool _hasSteadyWall;
        private double _steadyWall;
        private double _steadyGame;
        private bool _hasSnapshotAge;
        private double _snapshotStamp;
        private double _snapshotAge;
        private double _snapshotGameAt;

        /// <summary>1.156.18: the playback rate the conductor is using, for the F10 report.</summary>
        public double PlaybackRate
        {
            get { return _playbackRate; }
        }

        private static bool Finite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static double PlaybackRateOf(NowPlayingSnapshot snapshot)
        {
            var rate = snapshot.PlaybackRate;
            if (double.IsNaN(rate) || double.IsInfinity(rate) || rate < 0.05 || rate > 8.0)
            {
                return 1.0;
            }

            return rate;
        }

        /// <summary>1.96.0: an advert or placeholder title ends the words after this hold.</summary>
        public const double HeldEndSeconds = 1.5;

        /// <summary>1.156.31: a source that reports nothing keeps the words moving for this long.</summary>
        public const double NoReportEndSeconds = 5.0;

        /// <summary>Seconds per line for .txt files with no time stamps.</summary>
        public double PlainLineSeconds = 3.4;

        /// <summary>A reported jump bigger than this, or backwards, is a seek.</summary>
        public double SeekThreshold = 2.0;

        /// <summary>A paused player seek this small still moves the words, in seconds.</summary>
        public const double PausedSeekSeconds = 0.25;

        /// <summary>A session older than this is not believed: the words keep their own time.</summary>
        public double StaleSeconds = 3.0;

        public int LookaheadLines = 2;

        /// <summary>
        /// Seconds before its first cue that the next line becomes current, so the painter can
        /// look for a surface early: Lyrical's `LEAD` in `place_next`.
        /// </summary>
        public double LeadSeconds = 0.35;

        /// <summary>Local files and the disk cache. Returns null when nothing is known yet.</summary>
        public Func<string, string, LyricTrack> FindLyrics;

        /// <summary>Start a background lookup for this song. Called once per song.</summary>
        public Action<string, string> RequestLookup;

        /// <summary>1.118.0: like RequestLookup, but returns false when the lookup queue is full.</summary>
        public Func<string, string, bool> TryRequestLookup;

        /// <summary>Keeps the timing shift per song, so a nudge survives the next play.</summary>
        public INudgeStore Nudges;

        public LyricTrack Track
        {
            get { return _track; }
        }

        public int LineIndex
        {
            get { return _lineIndex; }
        }

        public double Time
        {
            get { return _clock.Time; }
        }

        public LyricClock Clock
        {
            get { return _clock; }
        }

        /// <summary>1.92.0: the clamped fallback frame stepper. Tests read its state.</summary>
        public FallbackClockStepper ClockStep
        {
            get { return _clockStep; }
        }

        public WordQueue Queue
        {
            get { return _queue; }
        }

        public bool UsingMediaPosition
        {
            get { return _usingMediaPosition; }
        }

        /// <summary>1.156.31: why the words run on our own clock, or empty when live.</summary>
        public string PositionNotice
        {
            get { return _positionNotice; }
        }

        /// <summary>True when the session shows nothing useful: the current words stay put.</summary>
        public bool Holding
        {
            get { return _holding; }
        }

        public string Artist
        {
            get { return _artist; }
        }

        public string Title
        {
            get { return _title; }
        }

        public string SongKey
        {
            get { return _key; }
        }

        /// <summary>1.116.0: the played audio length in seconds, or 0 when unknown.</summary>
        public double AudioLength
        {
            get { return _audioLength; }
        }

        public bool Paused
        {
            get { return _paused; }
        }

        /// <summary>True when the last Poll paused after the song place moved, so old words must clear.</summary>
        public bool PauseMoved { get; private set; }

        /// <summary>1.96.0: true while the track ended and the last line is finishing its hold.</summary>
        public bool Finishing
        {
            get { return _finishing; }
        }

        /// <summary>How many background lookups were started. Used by the tests.</summary>
        public int LookupsStarted { get; private set; }

        public bool HasSong
        {
            get { return _track != null; }
        }

        /// <summary>
        /// One frame of our own time, between the player's polls. The words move every frame,
        /// so a player that reports twice a second still gives smooth words.
        /// </summary>
        public void NoteFocusGap()
        {
            _dropNextDelta = true;
        }

        public void Tick(double deltaSeconds)
        {
            _ticked = true;
            if (_dropNextDelta)
            {
                // 1.156.21: the first frame after a focus change is not song time.
                _dropNextDelta = false;
                _clockStep.Reset();
                return;
            }

            if (_paused || _holding || !_clock.Running)
            {
                // A pause or an advert holds the words exactly where they are. The next real
                // position from the player realigns them.
                _clockStep.Reset();
                return;
            }

            // 1.92.0: a stall is paid out in small steps, and a sleep or focus gap is
            // discarded instead of moving the song clock by the gap length.
            var step = _clockStep.Step(deltaSeconds);
            if (_clockStep.Suspended)
            {
                // 1.161.86: the gap was dropped but the audio moved on. The next player
                // report must put the words back on the audio at once (a 2 s hitch lands
                // right at the two second seek limit, so the limit alone missed it).
                _afterGap = true;
            }

            if (step <= 0.0)
            {
                return;
            }

            _clock.Advance(step * _playbackRate);
            UpdateLines();
        }

        /// <summary>Advance our own clock on a caller that does not tick every frame.</summary>
        private void AdvanceClock(double deltaSeconds)
        {
            if (_dropNextDelta)
            {
                _dropNextDelta = false;
                _clockStep.Reset();
                return;
            }

            var step = _clockStep.Step(deltaSeconds);
            if (_clockStep.Suspended)
            {
                _afterGap = true;
            }

            if (step > 0.0)
            {
                _clock.Advance(step * _playbackRate);
            }
        }

        /// <summary>
        /// 1.161.86: keep the wall clock steady across a Windows time step. When the wall
        /// clock moves with the game clock it is followed; when it steps, the old offset is
        /// kept and only the steady game time moves it on.
        /// </summary>
        private double SteadyWallUnix(double wallUnix, double gameNow)
        {
            if (!Finite(wallUnix) || !Finite(gameNow))
            {
                return wallUnix;
            }

            if (!_hasSteadyWall)
            {
                _hasSteadyWall = true;
                _steadyWall = wallUnix;
                _steadyGame = gameNow;
                return wallUnix;
            }

            var gameDelta = gameNow - _steadyGame;
            if (gameDelta < 0.0 || gameDelta > 3600.0)
            {
                _steadyWall = wallUnix;
                _steadyGame = gameNow;
                return wallUnix;
            }

            var wallDelta = wallUnix - _steadyWall;
            if (Math.Abs(wallDelta - gameDelta) <= ClockStepToleranceSeconds)
            {
                _steadyWall = wallUnix;
                _steadyGame = gameNow;
                return wallUnix;
            }

            _steadyWall += gameDelta;
            _steadyGame = gameNow;
            return _steadyWall;
        }

        /// <summary>
        /// 1.161.86: the steady equivalent of the wall clock for this player report. Its
        /// stamp is seen on the wall clock once, then its age grows on the steady game clock.
        /// This keeps a report old or new across a wall clock step without a jump.
        /// </summary>
        private double SnapshotWallNow(NowPlayingSnapshot snapshot, double wallNow, double gameNow, double steadyNow)
        {
            if (!Finite(snapshot.UpdatedUnix) || snapshot.UpdatedUnix <= 0.0)
            {
                return steadyNow;
            }

            if (_hasSnapshotAge && snapshot.UpdatedUnix == _snapshotStamp)
            {
                var delta = gameNow - _snapshotGameAt;
                if (Finite(delta) && delta > 0.0)
                {
                    _snapshotAge += delta;
                }

                _snapshotGameAt = gameNow;
                return snapshot.UpdatedUnix + _snapshotAge;
            }

            _hasSnapshotAge = true;
            _snapshotStamp = snapshot.UpdatedUnix;
            _snapshotGameAt = gameNow;
            var wallAge = wallNow - snapshot.UpdatedUnix;
            var steadyAge = steadyNow - snapshot.UpdatedUnix;
            var age = -1.0;
            if (wallAge >= 0.0 && steadyAge >= 0.0)
            {
                age = Math.Min(wallAge, steadyAge);
            }
            else if (wallAge >= 0.0)
            {
                age = wallAge;
            }
            else if (steadyAge >= 0.0)
            {
                age = steadyAge;
            }

            if (!Finite(age) || age < 0.0)
            {
                age = 0.0;
            }

            _snapshotAge = age;
            return snapshot.UpdatedUnix + _snapshotAge;
        }

        /// <summary>
        /// Feed one media session snapshot. <paramref name="gameNow"/> is the game clock,
        /// <paramref name="unixNow"/> the wall clock the snapshot was stamped with.
        /// </summary>
        public ConductorEvent Poll(NowPlayingSnapshot snapshot, double unixNow, double gameNow, double deltaSeconds)
        {
            // The frame clock has already moved the words since the last poll: do not move
            // them a second time here. A caller that does not tick still gets the old step.
            var ticked = _ticked;
            _ticked = false;
            PauseMoved = false;
            var wallNow = unixNow;
            var steadyNow = SteadyWallUnix(wallNow, gameNow);
            unixNow = SnapshotWallNow(snapshot, wallNow, gameNow, steadyNow);
            UpdateCleanNames(snapshot);

            if (string.IsNullOrEmpty(snapshot.Title))
            {
                // 1.156.31: a source that reports nothing does not freeze the words. Keep
                // them moving on our own clock from the last good position, with no jump
                // and no clear, for the short grace, then end the song as before.
                _holding = false;
                _holdingSince = -1.0;
                _usingMediaPosition = false;
                if (_track == null)
                {
                    _missingSince = -1.0;
                    return ConductorEvent.None;
                }

                if (_missingSince < 0.0)
                {
                    _missingSince = steadyNow;
                    _positionNotice = "no player report; own clock from the last good position " +
                                      _clock.Position.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
                }

                if (steadyNow - _missingSince > NoReportEndSeconds)
                {
                    return EndSong();
                }

                if (!_paused && !_clock.Running)
                {
                    _clock.Start(_clock.Position);
                }

                if (!_paused && !ticked)
                {
                    AdvanceClock(deltaSeconds);
                    UpdateLines();
                }

                return ConductorEvent.None;
            }

            _missingSince = -1.0;
            if (IsPlaceholder(_cleanTitle))
            {
                // An advert or another placeholder holds the current song and stops the
                // clock, so the words stay put until the real song comes back.
                _holding = true;
                if (_holdingSince < 0.0)
                {
                    _holdingSince = steadyNow;
                }

                if (_track != null && steadyNow - _holdingSince >= HeldEndSeconds)
                {
                    return EndSong();
                }

                if (!_usingMediaPosition && !ticked)
                {
                    AdvanceClock(deltaSeconds);
                }

                return ConductorEvent.None;
            }

            _holding = false;
            _holdingSince = -1.0;
            _playbackRate = PlaybackRateOf(snapshot);
            var artist = _cleanArtist;
            var title = _cleanTitle;
            var key = _cleanKey;
            if (key == _endedKey && !snapshot.Playing)
            {
                // The player is still stopped on the song that just ended. Do not start
                // the same song again until it really plays from the start.
                return ConductorEvent.None;
            }

            if (key != _key)
            {
                // 1.123.0: a paused or idle title never starts a song or a lookup. Wait
                // until the player really plays before loading and asking.
                if (!snapshot.Playing)
                {
                    return ConductorEvent.None;
                }

                _finishing = false;
                StartSong(artist, title, key, snapshot, unixNow);
                return ConductorEvent.SongChanged;
            }

            // 1.116.0: a player can fill in the duration after the song starts. Keep the
            // recording key up to date before the next nudge, align or clear.
            var newLength = snapshot.Duration;
            if (OffsetKey.HasLength(newLength) &&
                (!OffsetKey.HasLength(_audioLength) || Math.Abs(newLength - _audioLength) > 1.0))
            {
                _audioLength = newLength;
                // 1.118.0: re-read the saved offset for this audio length when the length was
                // not known at song start. Never override a manual nudge, align, reset or tap.
                // 1.161.86: a refined length with no saved offset of its own must not wipe
                // the offset that StartSong applied for this song, so replace only with a
                // saved offset that exists.
                if (!_manualOwn && !_offsetTouched && !_clock.HasTapShift && Nudges != null && _key.Length > 0)
                {
                    var lateSaved = RecordingOffsets.Get(Nudges, _artist, _title, _audioLength);
                    if (Math.Abs(lateSaved) >= 0.005 && Math.Abs(lateSaved - _clock.Offset) >= 0.005)
                    {
                        _clock.SetOffset(lateSaved);
                        RestartFromClock();
                    }
                }
            }

            // Numpad - or Numpad + set the song's own place by hand. From then on the words
            // run on our clock until the next song, so the player's next report cannot pull
            // the words back to its own place.
            if (_manualOwn)
            {
                _holding = false;
                if (!snapshot.Playing)
                {
                    var manualHasPosition = snapshot.HasPosition;
                    var manualReported = manualHasPosition ? snapshot.PositionAt(unixNow) : _clock.Position;
                    if (snapshot.IsFresh(unixNow, StaleSeconds) && TrackReachedEnd(snapshot, manualReported))
                    {
                        _paused = false;
                        _usingMediaPosition = false;
                        if (!_finishing)
                        {
                            _finishing = true;
                            if (manualHasPosition)
                            {
                                _clock.Seek(manualReported);
                            }

                            // Compare cues on the shifted clock time, not the raw player
                            // position, so a saved offset cannot let later words fire.
                            _finishingStop = _clock.Time;
                        }

                        if (!_clock.Running)
                        {
                            _clock.Start(_clock.Position);
                        }

                        if (!ticked)
                        {
                            AdvanceClock(deltaSeconds);
                        }

                        UpdateLines();
                        if (_clock.Time >= LastOwnEnd() - 1e-9)
                        {
                            return EndSong();
                        }

                        return ConductorEvent.None;
                    }

                    if (!_paused)
                    {
                        _paused = true;
                        _clock.Stop();
                        UpdateLines();
                        return ConductorEvent.Pause;
                    }

                    return ConductorEvent.None;
                }

                if (_paused)
                {
                    _paused = false;
                    _clock.Start(_clock.Position);
                    UpdateLines();
                    return ConductorEvent.Resume;
                }

                if (!ticked)
                {
                    AdvanceClock(deltaSeconds);
                    UpdateLines();
                }

                return ConductorEvent.None;
            }

            if (!snapshot.IsFresh(unixNow, StaleSeconds))
            {
                // The watcher stopped writing. Keep the words moving on our own clock and
                // say in the log that the position is stale.
                if (_usingMediaPosition || _positionNotice.Length == 0)
                {
                    _positionNotice = "player position stale for 3 s; own clock from the last good position";
                }

                _usingMediaPosition = false;
                if (!_paused && !ticked)
                {
                    AdvanceClock(deltaSeconds);
                    UpdateLines();
                }

                return ConductorEvent.None;
            }

            var hasPosition = snapshot.HasPosition;
            var reported = hasPosition ? snapshot.PositionAt(unixNow) : _clock.Position;
            if (!snapshot.Playing)
            {
                // 1.161.5: an explicit stop in the middle of the song ends it now, so no old
                // line stays on the screen. A pause still holds the words where they are.
                if (snapshot.PlaybackState == MediaPlaybackState.Stopped &&
                    !TrackReachedEnd(snapshot, reported))
                {
                    return EndSong();
                }

                // 1.96.0: the track reached its end and stopped (or stopped on the last
                // line). Do not freeze the last words: let the song clock finish the last
                // line's hold, then end the song so the normal fade clears everything.
                if (TrackReachedEnd(snapshot, reported))
                {
                    _paused = false;
                    _usingMediaPosition = false;
                    if (!_finishing)
                    {
                        _finishing = true;
                        if (hasPosition)
                        {
                            _clock.Seek(reported);
                        }

                        // Stop later words on the shifted clock time, with or without a
                        // player position, and keep the last line that is already on screen.
                        _finishingStop = _clock.Time;
                    }

                    if (!_clock.Running)
                    {
                        _clock.Start(_clock.Position);
                    }

                    if (!ticked)
                    {
                        AdvanceClock(deltaSeconds);
                    }

                    UpdateLines();
                    if (_clock.Time >= LastOwnEnd() - 1e-9)
                    {
                        return EndSong();
                    }

                    return ConductorEvent.None;
                }

                if (!_paused)
                {
                    // Pause holds the words exactly where they are, with or without a
                    // position from the player.
                    _paused = true;
                    _usingMediaPosition = false;
                    var pauseGap = hasPosition ? reported - _clock.Position : 0.0;
                    if (hasPosition && (pauseGap > LyricClock.SnapSeconds ||
                                        pauseGap < -LyricClock.BackSnapSeconds))
                    {
                        // A reload or restart that pauses before the next report moves
                        // the words like a seek: clear the old line and word queue.
                        _clock.Seek(reported);
                        _clock.Stop();
                        _clock.ResyncAt(gameNow);
                        RestartFromClock();
                        PauseMoved = true;
                        return ConductorEvent.Pause;
                    }

                    if (hasPosition && (reported > _clock.Position ||
                                        _clock.Position - reported > PausedSeekSeconds))
                    {
                        // Take a forward place or a real place change; ignore a small report
                        // behind, which is coarse jitter and would flicker the current word.
                        _clock.Seek(reported);
                    }

                    _clock.Stop();
                    UpdateLines();
                    return ConductorEvent.Pause;
                }

                // A seek while paused still moves the words. A paused player does not
                // move, so even a small step back inside the same line is a real seek.
                if (hasPosition && Math.Abs(reported - _clock.Position) > PausedSeekSeconds)
                {
                    _clock.Seek(reported);
                    _clock.ResyncAt(gameNow);
                    RestartFromClock();
                    return ConductorEvent.Seek;
                }

                return ConductorEvent.None;
            }

            if (_paused)
            {
                // 1.96.0: a paused player restarted at 0 (same song repeated or looped) is
                // a seek, not a resume. The old words must clear before the new first cue.
                if (hasPosition && Math.Abs(reported - _clock.Position) > SeekThreshold)
                {
                    _paused = false;
                    _finishing = false;
                    _finishingStop = -1.0;
                    _clock.Start(reported);
                    _clock.Settle(gameNow, 1.0);
                    _usingMediaPosition = true;
                    RestartFromClock();
                    return ConductorEvent.Seek;
                }

                // 1.156.22: a paused seek back inside a cue is a real seek, not a resume.
                // A smaller step back is player jitter and must not replay an earlier word.
                if (hasPosition && reported < _clock.Position - PausedSeekSeconds)
                {
                    _paused = false;
                    _finishing = false;
                    _finishingStop = -1.0;
                    _clock.Start(reported);
                    _clock.Settle(gameNow, 1.0);
                    _usingMediaPosition = true;
                    RestartFromClock();
                    return ConductorEvent.Seek;
                }

                _paused = false;
                var resumeAt = hasPosition && reported > _clock.Position ? reported : _clock.Position;
                _clock.Start(resumeAt);
                _clock.Settle(gameNow, 1.0);
                _usingMediaPosition = hasPosition;
                // 1.161.86: keep the word queue where the pause left it. Restarting the queue
                // from the line start offered a word shown at the pause again (within the
                // late-cue limit), and the painter holds a word that is already up, so the
                // line stalled and the old word came back. Only refresh the line and drop
                // cues that are now gone.
                UpdateLines();
                SkipGoneCues();
                return ConductorEvent.Resume;
            }

            _finishing = false;
            _finishingStop = -1.0;
            if (!hasPosition)
            {
                // A browser title names the song but gives no place in it. Run on our own
                // clock from the last known position; a later report resyncs it.
                if (_usingMediaPosition || _positionNotice.Length == 0)
                {
                    _positionNotice = "no player position; own clock from the last good position " +
                                      _clock.Position.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
                }

                _usingMediaPosition = false;
                if (!ticked)
                {
                    AdvanceClock(deltaSeconds);
                    UpdateLines();
                }

                return ConductorEvent.None;
            }

            // A caller that does not tick every frame (the end-to-end run, or a slow render
            // loop) still gets the time between two reports.
            if (!ticked)
            {
                AdvanceClock(deltaSeconds);
            }

            // Seek: a big jump forward, or a clear jump back. A small step back is the
            // player's coarse report and is not a seek: the log showed the song at 77.02 s
            // and then 76.41 s, and every one of those steps reset the line, so the words
            // went back and never lined up. A real seek back within a line (more than
            // BackSnapSeconds behind the clock) must still cut at once.
            var gap = reported - _clock.Position;
            var afterGap = _afterGap;
            _afterGap = false;
            if (gap > LyricClock.SnapSeconds || gap < -LyricClock.BackSnapSeconds ||
                (afterGap && Math.Abs(gap) > PausedSeekSeconds))
            {
                _clock.Start(reported);
                _clock.Settle(gameNow, 1.0);
                _usingMediaPosition = true;
                _positionNotice = string.Empty;
                RestartFromClock();
                return ConductorEvent.Seek;
            }

            // Normal play: our own time between reports, a little catch-up towards each one,
            // and never a step back.
            _clock.Follow(reported, gameNow);
            _usingMediaPosition = true;
            _positionNotice = string.Empty;
            UpdateLines();
            return ConductorEvent.None;
        }

        /// <summary>
        /// A lyric file or a finished lookup for this song. Ignored when the song already
        /// changed, so a slow answer can never show the wrong words.
        /// </summary>
        public bool Deliver(string artist, string title, LyricTrack track)
        {
            if (track == null || track.Count == 0)
            {
                return false;
            }

            var key = TitleClean.Key(artist, title);
            if (key != _key)
            {
                return false;
            }

            var previous = _track;
            try
            {
                _track = track;
                RestartFromClock();
                return true;
            }
            catch (Exception)
            {
                // 1.156.31: a bad lyric file leaves the previous words usable.
                _track = previous;
                try
                {
                    RestartFromClock();
                }
                catch (Exception)
                {
                    _queue.Reset(null);
                }

                throw;
            }
        }

        /// <summary>Mark a song as having no lyrics, so it is not looked up again this session.</summary>
        public void MarkMissing(string artist, string title)
        {
            Remember(_missing, _missingOrder, TitleClean.Key(artist, title));
        }

        public bool WasMissing(string artist, string title)
        {
            return _missing.Contains(TitleClean.Key(artist, title));
        }

        /// <summary>True when a lookup was already started for this song.</summary>
        public bool WasLookedUp(string artist, string title)
        {
            return _asked.Contains(TitleClean.Key(artist, title));
        }

        /// <summary>The manual file choice: load this track now, whatever the session says.</summary>
        public void UseTrack(LyricTrack track)
        {
            var previous = _track;
            try
            {
                if (track == null || track.Count == 0)
                {
                    // 1.118.0: null clears the track, so a wrong-length manual pick leaves no old words.
                    _track = null;
                    RestartFromClock();
                    return;
                }

                _track = track;
                RestartFromClock();
            }
            catch (Exception)
            {
                // 1.156.31: a failed lyric load keeps the previous track usable.
                _track = previous;
                try
                {
                    RestartFromClock();
                }
                catch (Exception)
                {
                    _queue.Reset(null);
                }

                throw;
            }
        }

        /// <summary>
        /// Forget the current song and its words at once. The next poll of any song counts as
        /// a new song, so no cue, line or clock place from the old track can survive.
        /// </summary>
        public void ResetForNewSong()
        {
            if (_key.Length > 0)
            {
                Forget(_asked, _askedOrder, _key);
                Forget(_missing, _missingOrder, _key);
            }

            _key = string.Empty;
            _artist = string.Empty;
            _title = string.Empty;
            _track = null;
            _lineIndex = -1;
            _manualOwn = false;
            _paused = false;
            _usingMediaPosition = false;
            _holding = false;
            _finishing = false;
            _audioLength = 0.0;
            _offsetTouched = false;
            _holdingSince = -1.0;
            _playbackRate = 1.0;
            _finishingStop = -1.0;
            _queue.Reset(null);
            _clockStep.Reset();
            _afterGap = false;
            _dropNextDelta = false;
            _hasSteadyWall = false;
            _hasSnapshotAge = false;
            _clock.ResetOffset();
            _clock.ClearTapShift();
            _clock.Seek(0.0);
            _clock.Stop();
            Taps.Clear();
            TapClearFailed = false;
            _endedKey = string.Empty;
            _rawArtist = "\0";
            _rawTitle = "\0";
            _cleanArtist = string.Empty;
            _cleanTitle = string.Empty;
            _cleanKey = string.Empty;
        }

        /// <summary>Shift the words and remember the shift for this song.</summary>
        public void ResetForSceneChange()
        {
            _dropNextDelta = false;
            _queue.Reset(null);
            _lineIndex = -1;
            UpdateLines();
            SkipGoneCues();
        }

        public bool Nudge(double seconds)
        {
            // 1.137.0: while tap sync is active the words follow the tap shift, not the
            // manual offset. Keep that shift: absorb it into the manual offset first, so
            // the nudge moves the words by one step from where they are now and saves it.
            if (_clock.HasTapShift)
            {
                _clock.SetOffset(_clock.TapShift);
            }

            // 1.135.0: StartNow on a track past 10 minutes leaves a temporary shift above
            // the 600 s save limit. A nudge must move that shift by the step, not clamp it
            // to 600 s and jump the words or save the clamped value.
            // 1.136.0: only a temporary shift above the 600 s limit stays unsaved. After
            // StartNow or Numpad - below the limit, a nudge saves the live offset again.
            if (Math.Abs(_clock.Offset) > LyricClock.MaxOffsetSeconds + 1e-9)
            {
                _clock.ShiftOffset(seconds);
                _offsetTouched = true;
                ForgetTapShift();
                return false;
            }

            var wanted = _clock.Offset + seconds;
            _clock.Nudge(seconds);
            _offsetTouched = true;
            var clamped = !double.IsNaN(wanted) && !double.IsInfinity(wanted) &&
                          Math.Abs(wanted - _clock.Offset) > 0.0001;
            if (Nudges != null && _key.Length > 0)
            {
                RecordingOffsets.Set(Nudges, _artist, _title, _audioLength, _clock.Offset);
            }

            // One shift at a time: a manual nudge takes over from the taps.
            ForgetTapShift();
            return clamped;
        }

        /// <summary>
        /// 1.114.0: put the first timed lyric line at the current raw position and save that
        /// offset for this song. Explicit one-press action: no intro is detected or guessed.
        /// Returns false with a plain reason when there is no timed lyric or no playing clock.
        /// </summary>
        public bool AlignFirstLineToNow(out double offset, out string reason)
        {
            offset = 0.0;
            reason = string.Empty;
            if (_track == null || _key.Length == 0)
            {
                reason = IntroAlign.NoLyrics;
                return false;
            }

            if (!IntroAlign.TryCompute(_track, _clock.Position, _clock.Running, out offset, out reason))
            {
                return false;
            }

            // One shift at a time: align replaces any tap shift and any old manual offset.
            ForgetTapShift();
            _offsetTouched = true;
            _clock.SetOffset(offset);
            if (Nudges != null)
            {
                RecordingOffsets.Set(Nudges, _artist, _title, _audioLength, offset);
            }

            RestartFromClock();
            return true;
        }

        /// <summary>
        /// 1.156.31: timing memory was switched off. Use the lyric file timing again
        /// without deleting any saved offset or tap shift.
        /// </summary>
        public void ClearLiveTimingNow()
        {
            _clock.ResetOffset();
            _clock.ClearTapShift();
            Taps.Clear();
            TapClearFailed = false;
            _offsetTouched = false;
            if (_track != null)
            {
                RestartFromClock();
            }
        }

        /// <summary>
        /// 1.156.31: timing memory was switched on. Bring back the saved timing for the
        /// current song from the stores without changing the saved files.
        /// </summary>
        public void ApplySavedTimingNow()
        {
            _clock.ResetOffset();
            _clock.ClearTapShift();
            Taps.Clear();
            TapClearFailed = false;
            _offsetTouched = false;
            if (_key.Length > 0)
            {
                if (Songs != null)
                {
                    var entry = Songs.Get(_artist, _title);
                    if (entry.HasTap)
                    {
                        Taps.Restore(entry.TapShift, entry.Taps);
                        _clock.SetTapShift(Taps.Offset);
                    }
                }

                if (Nudges != null)
                {
                    var saved = RecordingOffsets.Get(Nudges, _artist, _title, _audioLength);
                    if (Math.Abs(saved) >= 0.005)
                    {
                        _clock.Nudge(saved);
                    }
                }
            }

            if (_track != null)
            {
                RestartFromClock();
            }
        }

        /// <summary>Forget the saved shift for this song and go back to zero.</summary>
        public void ForgetNudge()
        {
            _clock.ResetOffset();
            _offsetTouched = true;
            if (Nudges != null && _key.Length > 0)
            {
                RecordingOffsets.Clear(Nudges, _artist, _title, _audioLength);
            }

            ForgetTapShift();
        }

        /// <summary>
        /// One tap on the beat. The press is measured against the song position with no shift,
        /// so the presses average into one number instead of chasing each other. True when the
        /// press was near a cue and the shift moved.
        /// </summary>
        public bool Tap()
        {
            if (!Taps.Enabled || _track == null)
            {
                return false;
            }

            TapTargets.Collect(_track, _clock.Position, CueRules, _tapTargets);
            double delta;
            if (!Taps.Tap(_clock.Position, _tapTargets, out delta))
            {
                return false;
            }

            _clock.SetTapShift(Taps.Offset);
            if (Songs != null && _key.Length > 0)
            {
                Songs.SetTap(_artist, _title, Taps.Offset, Taps.Taps);
            }

            return true;
        }

        /// <summary>1.138.0: true when the last ForgetTapShift call could not clear Songs.txt.</summary>
        public bool TapClearFailed { get; private set; }

        /// <summary>Forget the tap shift for this song: the words go back to the manual offset.</summary>
        public bool ForgetTapShift()
        {
            TapClearFailed = false;
            var hadTap = Taps.HasShift || _clock.HasTapShift || Taps.Taps != 0;
            if (hadTap)
            {
                Taps.Clear();
                _clock.ClearTapShift();
            }

            if (Songs != null && _key.Length > 0 &&
                (hadTap || Songs.HasPendingTapClear(_artist, _title)))
            {
                Songs.ClearTap(_artist, _title);
                if (!Songs.LastSaveOk)
                {
                    // 1.138.0: the old tap shift is still in Songs.txt and will come back
                    // on the next play unless the caller reports it. 1.139.0: retry the
                    // clear even when the live tap state is already empty.
                    TapClearFailed = true;
                    return false;
                }
            }

            return true;
        }

        /// <summary>"This song starts now": line one is at this moment.</summary>
        public void StartNow()
        {
            _manualOwn = true;
            _holding = false;
            _paused = false;
            // 1.137.0: tap sync replaces the manual offset; drop it first so line one
            // starts now in both branches.
            ForgetTapShift();
            if (_usingMediaPosition)
            {
                // Positive offset = words later, and Time = Position - Offset. To make
                // line one start now the applied shift must become the current position,
                // whatever manual offset was saved before.
                _clock.ShiftOffset(_clock.Position - _clock.Offset);
            }
            else
            {
                // 1.138.0: Position is clamped to 0, so a negative offset would leave
                // Time ahead of line one. Clear the live offset and start at 0:00.
                _clock.SetOffset(0.0);
                _clock.Start(0.0);
            }

            _usingMediaPosition = false;
            RestartFromClock();
        }

        /// <summary>True while the words run on the clock set by Numpad - or Numpad +.</summary>
        public bool ManualOwn
        {
            get { return _manualOwn; }
        }

        /// <summary>
        /// 1.72.0: start the word window again at the current clock place. Use this after a
        /// new song, a delivered track, a seek, a resume or a scene change. Every cue that
        /// is already gone at this place is skipped silently; cues due now or later stay.
        /// The line gate's catch-up rule is separate and still applies to waiting lines.
        /// </summary>
        private void RestartFromClock()
        {
            _clockStep.Reset();
            _afterGap = false;
            _lineIndex = -1;
            _queue.Reset(null);
            UpdateLines();
            SkipGoneCues();
        }

        /// <summary>Drop cues that are already gone at the current clock place.</summary>
        private void SkipGoneCues()
        {
            if (_track != null && _queue.Remaining > 0)
            {
                _queue.SkipBefore(_clock.Time, _track, CueRules);
            }
        }

        /// <summary>1.96.0: when the last line's own time (hold) ends.</summary>
        private double LastOwnEnd()
        {
            if (_track == null || _track.Count == 0)
            {
                return 0.0;
            }

            return LineLife.ForLine(_track, _track.Count - 1, LineLife.FadeSeconds).FadeStart;
        }

        /// <summary>1.96.0: true when the player stopped at the track end or after the last line.</summary>
        private bool TrackReachedEnd(NowPlayingSnapshot snapshot, double reported)
        {
            if (_track == null || _track.Count == 0)
            {
                return false;
            }

            if (snapshot.Duration > 0.0 && reported >= snapshot.Duration - 0.25)
            {
                return true;
            }

            return reported >= LastOwnEnd() - 0.05;
        }

        /// <summary>
        /// 1.96.0: end the current song. The next play of the same song is a new song from
        /// the start, with no old words, queue, clock offset or taps left behind.
        /// </summary>
        private ConductorEvent EndSong()
        {
            // 1.115.0: the next play of this song may ask again when the last result was a
            // miss or a failed lookup. A fresh cached miss still stops the network call.
            if (_key.Length > 0)
            {
                Forget(_asked, _askedOrder, _key);
                Forget(_missing, _missingOrder, _key);
            }

            _endedKey = _key;
            _key = string.Empty;
            _artist = string.Empty;
            _title = string.Empty;
            _track = null;
            _lineIndex = -1;
            _manualOwn = false;
            _paused = false;
            _usingMediaPosition = false;
            _holding = false;
            _finishing = false;
            _audioLength = 0.0;
            _holdingSince = -1.0;
            _playbackRate = 1.0;
            _finishingStop = -1.0;
            _usingMediaPosition = false;
            _queue.Reset(null);
            _clockStep.Reset();
            _hasSteadyWall = false;
            _hasSnapshotAge = false;
            _clock.ResetOffset();
            _clock.ClearTapShift();
            _clock.Seek(0.0);
            _clock.Stop();
            Taps.Clear();
            TapClearFailed = false;
            return ConductorEvent.Ended;
        }

        /// <summary>Follow the song clock and keep the word window on the current line.</summary>
        private void UpdateLines()
        {
            if (_track == null)
            {
                _lineIndex = -1;
                _queue.Reset(null);
                return;
            }

            var index = _track.IndexAtStartOfGroup(_clock.Time + Math.Max(0.0, LeadSeconds));
            if (index < 0)
            {
                _lineIndex = -1;
                _queue.Reset(null);
                return;
            }

            if (_finishing && _finishingStop >= 0.0)
            {
                _queue.TrimAfter(_finishingStop, _track, CueRules);
                return;
            }

            var gap = _track.IsGap(index, _clock.Time);
            if (index == _lineIndex)
            {
                // 1.72.0: a missing verse can start while the same line is current.
                // Clear the lookahead so no old words can paint or stay queued in the gap.
                if (gap && _queue.Remaining > 0)
                {
                    _queue.Reset(null);
                }

                return;
            }

            _lineIndex = index;
            if (gap)
            {
                _queue.Reset(null);
                return;
            }

            // Words of the new line may already be waiting (lookahead paint). Keep them,
            // so a word is never painted twice on two different walls.
            var lookahead = Math.Max(1, LookaheadLines);
            if (_queue.Remaining > 0 && _queue.CurrentLine > index)
            {
                // A backwards line move without RestartFromClock (for example the first
                // pause report after a restart) must not keep the later line's window.
                _queue.Reset(_track.BuildWindow(index, lookahead));
                return;
            }

            if (_queue.Remaining > 0 && _queue.CurrentLine >= index)
            {
                _queue.SkipTo(index);
                if (_queue.Remaining > 0)
                {
                    return;
                }
            }

            _queue.Reset(_track.BuildWindow(index, lookahead));
        }

        private void StartSong(string artist, string title, string key, NowPlayingSnapshot snapshot, double unixNow)
        {
            // 1.156.31: read the song file, saved data and lyric set BEFORE changing the
            // current song. If any read or lookup throws, the previous song, track, word
            // queue and clock stay usable and no half-loaded song is left behind.
            var audioLength = OffsetKey.HasLength(snapshot.Duration) ? snapshot.Duration : 0.0;
            var playbackRate = PlaybackRateOf(snapshot);
            SongEntry entry = new SongEntry();
            if (Songs != null && key != null && key.Length > 0)
            {
                entry = Songs.Get(artist, title);
            }

            var savedNudge = 0.0;
            if (Nudges != null)
            {
                savedNudge = RecordingOffsets.Get(Nudges, artist, title, audioLength);
            }

            var local = FindLyrics != null ? FindLyrics(artist, title) : null;
            var loadedTrack = local != null && local.Count > 0 ? local : null;
            if (loadedTrack == null && !_missing.Contains(key) && !_asked.Contains(key))
            {
                // 1.118.0: only mark the song as asked when the request was really queued.
                if (TryRequestLookup == null && RequestLookup == null)
                {
                    Remember(_asked, _askedOrder, key);
                    LookupsStarted++;
                }
                else if (AskLookup(artist, title))
                {
                    Remember(_asked, _askedOrder, key);
                    LookupsStarted++;
                }
            }

            // Starting a song partway through must be right from the first line: take the
            // player position now, not from zero. A browser title gives no position, and an
            // old stale position is not believed either, so the song starts at 0:00 and our
            // own clock runs from there.
            var position = snapshot.HasPosition && snapshot.IsFresh(unixNow, StaleSeconds)
                ? snapshot.PositionAt(unixNow)
                : 0.0;
            if (position < 0.0)
            {
                position = 0.0;
            }

            var oldEndedKey = _endedKey;
            var oldKey = _key;
            var oldArtist = _artist;
            var oldTitle = _title;
            var oldAudioLength = _audioLength;
            var oldOffsetTouched = _offsetTouched;
            var oldTrack = _track;
            var oldLineIndex = _lineIndex;
            var oldManualOwn = _manualOwn;
            var oldFinishing = _finishing;
            var oldFinishingStop = _finishingStop;
            var oldPlaybackRate = _playbackRate;
            var oldHoldingSince = _holdingSince;
            var oldMissingSince = _missingSince;
            var oldPositionNotice = _positionNotice;
            var oldPaused = _paused;
            var oldUsingMediaPosition = _usingMediaPosition;
            var oldClockPosition = _clock.Position;
            var oldClockOffset = _clock.Offset;
            var oldClockTapShift = _clock.TapShift;
            var oldClockHasTapShift = _clock.HasTapShift;
            var oldClockRunning = _clock.Running;
            var oldTapsOffset = Taps.Offset;
            var oldTaps = Taps.Taps;

            try
            {
                // 1.115.0: coming back to a song in the same session retries a lookup that was
                // asked before, so an offline or time-out miss does not stick until a restart.
                if (_key.Length > 0)
                {
                    Forget(_asked, _askedOrder, _key);
                    Forget(_missing, _missingOrder, _key);
                }

                _endedKey = string.Empty;
                _key = key;
                _artist = artist;
                _title = title;
                _audioLength = audioLength;
                _offsetTouched = false;
                _track = loadedTrack;
                _lineIndex = -1;
                _manualOwn = false;
                _finishing = false;
                _finishingStop = -1.0;
                _playbackRate = playbackRate;
                _holdingSince = -1.0;
                _missingSince = -1.0;
                _positionNotice = string.Empty;
                _queue.Reset(null);
                _clock.ResetOffset();
                _clock.ClearTapShift();
                Taps.Clear();
                TapClearFailed = false;

                // A saved tap shift for this song comes back with it, and replaces the offset.
                if (entry.HasTap)
                {
                    Taps.Restore(entry.TapShift, entry.Taps);
                    _clock.SetTapShift(Taps.Offset);
                }

                // A saved shift for this recording comes back with it; an old song-only line
                // is read as a fallback. One nudge, kept for good.
                if (Math.Abs(savedNudge) >= 0.005)
                {
                    _clock.Nudge(savedNudge);
                }

                if (snapshot.Playing)
                {
                    _clock.Start(position);
                    _usingMediaPosition = snapshot.HasPosition && snapshot.IsFresh(unixNow, StaleSeconds);
                }
                else
                {
                    _clock.Seek(position);
                    _clock.Stop();
                    _usingMediaPosition = false;
                }

                _paused = !snapshot.Playing;
                RestartFromClock();
            }
            catch (Exception)
            {
                _endedKey = oldEndedKey;
                _key = oldKey;
                _artist = oldArtist;
                _title = oldTitle;
                _audioLength = oldAudioLength;
                _offsetTouched = oldOffsetTouched;
                _track = oldTrack;
                _lineIndex = oldLineIndex;
                _manualOwn = oldManualOwn;
                _finishing = oldFinishing;
                _finishingStop = oldFinishingStop;
                _playbackRate = oldPlaybackRate;
                _holdingSince = oldHoldingSince;
                _missingSince = oldMissingSince;
                _positionNotice = oldPositionNotice;
                _paused = oldPaused;
                _usingMediaPosition = oldUsingMediaPosition;
                _clock.ResetOffset();
                if (Math.Abs(oldClockOffset) >= 0.0001)
                {
                    _clock.Nudge(oldClockOffset);
                }

                if (oldClockHasTapShift)
                {
                    _clock.SetTapShift(oldClockTapShift);
                }
                else
                {
                    _clock.ClearTapShift();
                }

                _clock.Seek(oldClockPosition);
                if (oldClockRunning)
                {
                    _clock.Start(oldClockPosition);
                }
                else
                {
                    _clock.Stop();
                }

                Taps.Restore(oldTapsOffset, oldTaps);
                try
                {
                    RestartFromClock();
                }
                catch (Exception)
                {
                    _queue.Reset(null);
                    _lineIndex = -1;
                }

                throw;
            }
        }

        private bool AskLookup(string artist, string title)
        {
            if (TryRequestLookup != null)
            {
                return TryRequestLookup(artist, title);
            }

            if (RequestLookup != null)
            {
                RequestLookup(artist, title);
                return true;
            }

            return false;
        }

        /// <summary>1.119.0: keep an offset saved from the app or F2 window when the audio length arrives late.</summary>
        public void MarkOffsetTouched()
        {
            _offsetTouched = true;
        }

        /// <summary>
        /// 1.118.0: retry a lookup that was dropped because the queue was full. Returns true
        /// when a request was queued now.
        /// </summary>
        public bool RetryLookup()
        {
            if (_key.Length == 0 || _missing.Contains(_key) || _asked.Contains(_key) ||
                (TryRequestLookup == null && RequestLookup == null))
            {
                return false;
            }

            if (!AskLookup(_artist, _title))
            {
                return false;
            }

            Remember(_asked, _askedOrder, _key);
            LookupsStarted++;
            return true;
        }

        /// <summary>Clean the names once per new raw title, not once per poll.</summary>
        private void UpdateCleanNames(NowPlayingSnapshot snapshot)
        {
            var rawTitle = snapshot.Title ?? string.Empty;
            var rawArtist = snapshot.Artist ?? string.Empty;
            var rawSite = snapshot.SourceLabel ?? string.Empty;
            if (string.Equals(rawTitle, _rawTitle, StringComparison.Ordinal) &&
                string.Equals(rawArtist, _rawArtist, StringComparison.Ordinal) &&
                string.Equals(rawSite, _rawSite, StringComparison.Ordinal))
            {
                return;
            }

            _rawTitle = rawTitle;
            _rawArtist = rawArtist;
            _rawSite = rawSite;
            TitleClean.ArtistAndTitle(rawArtist, rawTitle, rawSite, out _cleanArtist, out _cleanTitle);
            _cleanKey = TitleClean.Key(_cleanArtist, _cleanTitle);
        }

        /// <summary>
        /// A placeholder instead of a song name: the media session is between tracks, or an
        /// advert is playing. Holding the current song is better than blanking the level.
        /// </summary>
        public static bool IsPlaceholder(string title)
        {
            if (string.IsNullOrEmpty(title))
            {
                return true;
            }

            var lower = title.ToLowerInvariant();
            return lower == "unknown" || lower == "unknown title" || lower == "no title" ||
                   lower == "advertisement" || lower == "ad" || lower == "ads" || lower == "advert" ||
                   lower == "spotify" || lower == "youtube" || lower == "music" ||
                   lower == "loading" || lower == "connecting";
        }
    }
}
