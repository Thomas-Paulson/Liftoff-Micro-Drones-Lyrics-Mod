using System;
using System.IO;
using System.Threading;

namespace LiftoffLyrics.Core
{
    /// <summary>What changed for the current song. Flags can combine.</summary>
    [Flags]
    public enum AutoRefreshKind
    {
        None = 0,
        Lyric = 1,
        Emphasis = 2,
        Audio = 4
    }

    /// <summary>One finished refresh, prepared off the game frame, ready to apply.</summary>
    public sealed class AutoRefreshResult
    {
        public AutoRefreshKind Kind;
        public string SongKey = string.Empty;
        public string LyricPath = string.Empty;
        public string AudioPath = string.Empty;
        public LyricTrack Track;
        public string LogLine = string.Empty;
        public int Sequence;
    }

    /// <summary>
    /// 1.161.16: remembers the last seen stamps for the current song and reports a
    /// change only after two polls see the same new stamps (so a file that is still
    /// being written is not read half way). A new song or a new path takes a fresh
    /// baseline and repeats no work. The same song twice with no change gives None.
    /// </summary>
    public sealed class AutoRefreshState
    {
        private bool _hasBase;
        private string _songKey = string.Empty;
        private string _lyricPath = string.Empty;
        private string _audioPath = string.Empty;
        private FileStamp _baseLyric;
        private FileStamp _baseEmphasis;
        private FileStamp _baseAudio;
        private bool _hasCandidate;
        private AutoRefreshKind _candidateKind;
        private FileStamp _candidateLyric;
        private FileStamp _candidateEmphasis;
        private FileStamp _candidateAudio;

        public void Reset()
        {
            _hasBase = false;
            _songKey = string.Empty;
            _lyricPath = string.Empty;
            _audioPath = string.Empty;
            _hasCandidate = false;
            _candidateKind = AutoRefreshKind.None;
        }

        public AutoRefreshKind Observe(string songKey, string lyricPath, string audioPath,
            FileStamp lyric, FileStamp emphasis, FileStamp audio)
        {
            if (string.IsNullOrEmpty(songKey))
            {
                Reset();
                return AutoRefreshKind.None;
            }

            var cleanLyric = lyricPath ?? string.Empty;
            var cleanAudio = audioPath ?? string.Empty;
            var pathsChanged =
                !string.Equals(cleanLyric, _lyricPath, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(cleanAudio, _audioPath, StringComparison.OrdinalIgnoreCase);
            if (!_hasBase || !string.Equals(songKey, _songKey, StringComparison.Ordinal) || pathsChanged)
            {
                _songKey = songKey;
                _lyricPath = cleanLyric;
                _audioPath = cleanAudio;
                _hasBase = true;
                _baseLyric = lyric;
                _baseEmphasis = emphasis;
                _baseAudio = audio;
                _hasCandidate = false;
                _candidateKind = AutoRefreshKind.None;
                return AutoRefreshKind.None;
            }

            var kind = AutoRefreshKind.None;
            if (!AutoRefreshFiles.Same(lyric, _baseLyric))
            {
                kind |= AutoRefreshKind.Lyric;
            }

            if (!AutoRefreshFiles.Same(emphasis, _baseEmphasis))
            {
                kind |= AutoRefreshKind.Emphasis;
            }

            if (!AutoRefreshFiles.Same(audio, _baseAudio))
            {
                kind |= AutoRefreshKind.Audio;
            }

            if (kind == AutoRefreshKind.None)
            {
                _hasCandidate = false;
                _candidateKind = AutoRefreshKind.None;
                return AutoRefreshKind.None;
            }

            if (_hasCandidate && kind == _candidateKind &&
                AutoRefreshFiles.Same(lyric, _candidateLyric) &&
                AutoRefreshFiles.Same(emphasis, _candidateEmphasis) &&
                AutoRefreshFiles.Same(audio, _candidateAudio))
            {
                _baseLyric = lyric;
                _baseEmphasis = emphasis;
                _baseAudio = audio;
                _hasCandidate = false;
                _candidateKind = AutoRefreshKind.None;
                return kind;
            }

            _hasCandidate = true;
            _candidateKind = kind;
            _candidateLyric = lyric;
            _candidateEmphasis = emphasis;
            _candidateAudio = audio;
            return AutoRefreshKind.None;
        }
    }

    /// <summary>
    /// 1.161.16: watches the current song's lyric file, its .emph.json and the local
    /// audio file on one background thread. All file stamps, reads and the lyric
    /// parse run on that thread. The game frame only asks for a finished result at the
    /// normal slow song poll, and only when a change has happened.
    /// </summary>
    public sealed class AutoRefreshWatcher : IDisposable
    {
        private sealed class Target
        {
            public string SongKey = string.Empty;
            public string LyricPath = string.Empty;
            public string AudioPath = string.Empty;
            public double PlainLineSeconds = 3.4;
        }

        public const int DefaultPollMilliseconds = 1000;

        private readonly object _gate = new object();
        private readonly AutoRefreshState _state = new AutoRefreshState();
        private readonly ManualResetEvent _stop = new ManualResetEvent(false);
        private readonly int _pollMilliseconds;
        private Target _target;
        private AutoRefreshResult _pending;
        private int _sequence;
        private int _resultsBuilt;
        private Thread _thread;
        private volatile bool _disposed;

        public AutoRefreshWatcher(int pollMilliseconds = DefaultPollMilliseconds)
        {
            _pollMilliseconds = pollMilliseconds < 10 ? 10 : pollMilliseconds;
        }

        /// <summary>How many refresh results this watcher built (for checks).</summary>
        public int ResultsBuilt
        {
            get
            {
                lock (_gate)
                {
                    return _resultsBuilt;
                }
            }
        }

        public bool WorkerAlive
        {
            get
            {
                lock (_gate)
                {
                    return _thread != null && _thread.IsAlive;
                }
            }
        }

        public void Start()
        {
            lock (_gate)
            {
                if (_thread != null || _disposed)
                {
                    return;
                }

                _thread = new Thread(Loop);
                _thread.IsBackground = true;
                _thread.Name = "LiftoffLyrics auto refresh";
                _thread.Start();
            }
        }

        /// <summary>Tell the watcher which song is playing. Called at the slow song poll only.</summary>
        public void SetTarget(string songKey, string lyricPath, string audioPath, double plainLineSeconds)
        {
            var key = songKey ?? string.Empty;
            var lyric = lyricPath ?? string.Empty;
            var audio = audioPath ?? string.Empty;
            var plain = plainLineSeconds > 0.1 ? plainLineSeconds : 3.4;
            lock (_gate)
            {
                if (_target != null &&
                    string.Equals(_target.SongKey, key, StringComparison.Ordinal) &&
                    string.Equals(_target.LyricPath, lyric, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(_target.AudioPath, audio, StringComparison.OrdinalIgnoreCase) &&
                    Math.Abs(_target.PlainLineSeconds - plain) < 0.0001)
                {
                    return;
                }

                _target = new Target
                {
                    SongKey = key,
                    LyricPath = lyric,
                    AudioPath = audio,
                    PlainLineSeconds = plain
                };
            }
        }

        /// <summary>Take one finished result, or null when nothing changed.</summary>
        public bool TryTake(out AutoRefreshResult result)
        {
            lock (_gate)
            {
                result = _pending;
                _pending = null;
                return result != null;
            }
        }

        /// <summary>
        /// One poll: read the three stamps, decide, and build the new lyric data when
        /// needed. The worker thread calls this once a second; checks call it directly.
        /// </summary>
        public bool PollOnce()
        {
            Target target;
            lock (_gate)
            {
                target = _target;
            }

            if (target == null || string.IsNullOrEmpty(target.SongKey))
            {
                lock (_gate)
                {
                    _state.Reset();
                }

                return false;
            }

            var lyricPath = target.LyricPath ?? string.Empty;
            var emphasisPath = string.IsNullOrEmpty(lyricPath)
                ? string.Empty
                : EmphasisExport.JsonPathFor(lyricPath);
            var lyric = AutoRefreshFiles.Stamp(lyricPath);
            var emphasis = AutoRefreshFiles.Stamp(emphasisPath);
            var audio = AutoRefreshFiles.Stamp(target.AudioPath);
            AutoRefreshKind kind;
            lock (_gate)
            {
                kind = _state.Observe(target.SongKey, lyricPath, target.AudioPath,
                    lyric, emphasis, audio);
            }

            if (kind == AutoRefreshKind.None)
            {
                return false;
            }

            var result = new AutoRefreshResult
            {
                Kind = kind,
                SongKey = target.SongKey,
                LyricPath = lyricPath,
                AudioPath = target.AudioPath
            };

            var lyricKind = AutoRefreshKind.Lyric | AutoRefreshKind.Emphasis;
            if ((kind & lyricKind) != AutoRefreshKind.None)
            {
                var problem = string.Empty;
                var track = LoadTrack(lyricPath, target.PlainLineSeconds, out problem, kind);
                result.Track = track;
                result.LogLine = BuildLogLine(kind, lyricPath, target.AudioPath,
                    track == null, problem);
            }
            else
            {
                result.LogLine = BuildLogLine(kind, lyricPath, target.AudioPath, false,
                    string.Empty);
            }

            lock (_gate)
            {
                _sequence++;
                result.Sequence = _sequence;
                _resultsBuilt++;
                _pending = result;
            }

            return true;
        }

        private static LyricTrack LoadTrack(string lyricPath, double plainLineSeconds, out string problem,
            AutoRefreshKind kind)
        {
            problem = string.Empty;
            if (string.IsNullOrEmpty(lyricPath))
            {
                problem = "no lyric file is selected; the old words stay.";
                return null;
            }

            var name = FileNameOnly(lyricPath);
            var read = FileResilience.ReadTextWithLatin1Fallback(lyricPath);
            if (read.State != SafeFileState.Ok)
            {
                // 1.161.87: name a missing, empty or locked file plainly instead of one
                // catch-all "could not be read" line.
                var why = "could not be read";
                if (read.State == SafeFileState.Missing)
                {
                    why = "is missing";
                }
                else if (read.State == SafeFileState.Empty)
                {
                    why = "is empty";
                }
                else if (read.State == SafeFileState.Busy || read.State == SafeFileState.Unreadable)
                {
                    why = "is busy or locked";
                }

                problem = "the lyric file " + name + " " + why + "; the old words stay.";
                return null;
            }

            LyricTrack track;
            try
            {
                track = LyricFormat.Parse(read.Text, lyricPath, plainLineSeconds);
            }
            catch (Exception)
            {
                problem = "the lyric file " + name + " could not be parsed; the old words stay.";
                return null;
            }

            if (track == null || track.Count == 0)
            {
                problem = "the lyric file " + name + " has no lines; the old words stay.";
                return null;
            }

            track.SourcePath = lyricPath;
            if (string.IsNullOrEmpty(track.Title))
            {
                track.Title = Path.GetFileNameWithoutExtension(lyricPath);
            }

            var emphasis = EmphasisFile.LoadForTrack(track, lyricPath);
            // 1.161.87: when only the .emph.json changed and another program holds it or it
            // cannot be read, keep the old emphasis instead of switching to rule-based marks.
            if ((kind & AutoRefreshKind.Lyric) == AutoRefreshKind.None &&
                (emphasis.State == SafeFileState.Busy || emphasis.State == SafeFileState.Unreadable))
            {
                problem = "the emphasis file " + EmphasisFileName(lyricPath) + " " +
                    (emphasis.State == SafeFileState.Busy ? "is busy or locked" : "could not be read") +
                    "; the old emphasis stays.";
                return null;
            }

            return track;
        }

        private static string EmphasisFileName(string lyricPath)
        {
            if (string.IsNullOrEmpty(lyricPath))
            {
                return "file";
            }

            try
            {
                return FileNameOnly(EmphasisExport.JsonPathFor(lyricPath));
            }
            catch (Exception)
            {
                return "file";
            }
        }

        private static string BuildLogLine(AutoRefreshKind kind, string lyricPath, string audioPath,
            bool failed, string problem)
        {
            var lyric = FileNameOnly(lyricPath);
            var audio = FileNameOnly(audioPath);
            if ((kind & AutoRefreshKind.Lyric) != AutoRefreshKind.None)
            {
                if (failed)
                {
                    return "Auto refresh: " + AutoRefreshFiles.OneLine(problem, 180);
                }

                if ((kind & AutoRefreshKind.Emphasis) != AutoRefreshKind.None)
                {
                    return "Auto refresh: lyric file and emphasis changed (" + lyric +
                           "); the words and emphasis are loaded again.";
                }

                return "Auto refresh: lyric file changed (" + lyric +
                       "); the words and emphasis are loaded again.";
            }

            if ((kind & AutoRefreshKind.Emphasis) != AutoRefreshKind.None)
            {
                if (failed)
                {
                    return "Auto refresh: " + AutoRefreshFiles.OneLine(problem, 180);
                }

                return "Auto refresh: emphasis file changed (" + lyric +
                       "); the emphasis is loaded again.";
            }

            if ((kind & AutoRefreshKind.Audio) != AutoRefreshKind.None)
            {
                return "Auto refresh: audio file changed (" + audio +
                       "); the song file is loaded again.";
            }

            return string.Empty;
        }

        private static string FileNameOnly(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "file";
            }

            try
            {
                var name = Path.GetFileName(path);
                return string.IsNullOrEmpty(name) ? "file" : name;
            }
            catch (Exception)
            {
                return "file";
            }
        }

        private void Loop()
        {
            while (!_disposed && !_stop.WaitOne(_pollMilliseconds))
            {
                try
                {
                    PollOnce();
                }
                catch (Exception)
                {
                    // A bad file or path never stops the watcher or the game.
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                _stop.Set();
            }
            catch (Exception)
            {
            }

            Thread thread;
            lock (_gate)
            {
                thread = _thread;
                _thread = null;
                _pending = null;
                _target = null;
            }

            if (thread != null && thread.IsAlive && thread != Thread.CurrentThread)
            {
                try
                {
                    thread.Join(1000);
                }
                catch (Exception)
                {
                    // A background thread that cannot be joined ends with the process.
                }
            }

            try
            {
                _stop.Dispose();
            }
            catch (Exception)
            {
            }
        }
    }
}
