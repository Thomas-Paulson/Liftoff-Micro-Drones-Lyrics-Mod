using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BepInEx.Logging;
using LiftoffLyrics.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace LiftoffLyrics
{
    /// <summary>
    /// Plays song files stored in the song folder, with playlists, so the mod owns the clock.
    /// Every .ogg, .wav or .mp3 in the folder is in the "All songs" playlist; every .m3u or
    /// .m3u8 file in the folder is another playlist. The words follow the audio that is
    /// playing right now, to the frame: no browser, no Windows media session, no second of
    /// slop. The built-in menu selects the playlist and the song.
    /// </summary>
    public sealed class LocalMusic : IDisposable
    {
        public const string FolderName = "Music";

        private sealed class Playlist
        {
            public string Name;
            public List<string> Files = new List<string>();
        }

        private readonly MonoBehaviour _host;
        private readonly ManualLogSource _log;
        private readonly List<Playlist> _playlists = new List<Playlist>(4);
        private readonly string _folder;
        private readonly object _gate = new object();

        private AudioSource _source;
        private AudioClip _clip;
        private int _playlistIndex;
        private int _index = -1;
        private bool _loading;
        private int _loadToken;
        private bool _wantPlay;
        private string _currentPath = string.Empty;
        private int _rescanToken;
        private bool _rescanning;
        private readonly List<Thread> _rescanThreads = new List<Thread>();
        private List<Playlist> _pendingRescan;
        private string _pendingRescanProblem = string.Empty;
        private string _lastLoggedProblem = string.Empty;

        public LocalMusic(MonoBehaviour host, string folder, ManualLogSource log)
        {
            _host = host;
            _log = log;
            _folder = folder ?? string.Empty;
        }

        /// <summary>The folder the songs are read from.</summary>
        public string Folder
        {
            get { return _folder; }
        }

        private Playlist Current
        {
            get
            {
                return _playlistIndex >= 0 && _playlistIndex < _playlists.Count ? _playlists[_playlistIndex] : null;
            }
        }

        /// <summary>True when the folder holds at least one song file, in any playlist.</summary>
        public bool HasFiles
        {
            get
            {
                for (var i = 0; i < _playlists.Count; i++)
                {
                    if (_playlists[i].Files.Count > 0)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>True when a song is loaded and ready to play.</summary>
        public bool Ready
        {
            get { return _clip != null && _source != null; }
        }

        /// <summary>Why no song is playing, for the log and the panel.</summary>
        public string Problem { get; private set; }

        /// <summary>True while a selected song is still loading. The picker shows it as loading.</summary>
        public bool Loading
        {
            get { return _loading; }
        }

        /// <summary>The full path of the song that is loaded, playing or still loading.</summary>
        public string CurrentPath
        {
            get { return _currentPath; }
        }

        /// <summary>The path of the song that is loading, or empty when none is loading.</summary>
        public string LoadingPath
        {
            get { return _loading ? _currentPath : string.Empty; }
        }

        /// <summary>The name of the playlist that is selected.</summary>
        public string PlaylistName
        {
            get { return Current != null ? Current.Name : string.Empty; }
        }

        public int PlaylistCount
        {
            get { return _playlists.Count; }
        }

        public int PlaylistNumber
        {
            get { return _playlists.Count == 0 ? 0 : _playlistIndex + 1; }
        }

        /// <summary>The names of every playlist, for the menu and the report.</summary>
        public IList<string> PlaylistNames
        {
            get
            {
                var names = new List<string>(_playlists.Count);
                for (var i = 0; i < _playlists.Count; i++)
                {
                    names.Add(_playlists[i].Name);
                }

                return names;
            }
        }

        /// <summary>The selected song's place in its playlist, from 1.</summary>
        public int TrackNumber
        {
            get { return Current != null && _index >= 0 ? _index + 1 : 0; }
        }

        public int TrackCount
        {
            get { return Current != null ? Current.Files.Count : 0; }
        }

        /// <summary>The selected song file name, without its folder.</summary>
        public string FileName
        {
            get
            {
                if (!string.IsNullOrEmpty(_currentPath))
                {
                    return Path.GetFileName(_currentPath);
                }

                var playlist = Current;
                return playlist != null && _index >= 0 && _index < playlist.Files.Count
                    ? Path.GetFileName(playlist.Files[_index])
                    : string.Empty;
            }
        }

        /// <summary>The selected song name: its file name without the extension.</summary>
        public string TrackName
        {
            get { return LocalPlaylists.NameOf(FileName); }
        }

        /// <summary>Seconds of the song that have played. This is the clock the words follow.</summary>
        public double Time
        {
            get { return _source != null && _clip != null ? _source.time : 0.0; }
        }

        public double Length
        {
            get { return _clip != null ? _clip.length : 0.0; }
        }

        public bool IsPlaying
        {
            get { return _source != null && _clip != null && _source.isPlaying; }
        }

        /// <summary>Finds the playlists and the songs and starts the first one. Never throws.</summary>
        public void Start(bool play)
        {
            Problem = string.Empty;
            Rescan();
            if (_playlists.Count == 0)
            {
                if (string.IsNullOrEmpty(Problem))
                {
                    Problem = "no song file in " + _folder;
                }

                LogProblemOnce();
                return;
            }

            _playlistIndex = 0;
            _wantPlay = play;
            Load(0, play);
        }

        /// <summary>
        /// Read the folder again. "All songs" holds every song file in the folder in name
        /// order; each .m3u or .m3u8 file is a named playlist, in name order. Missing song
        /// files named by a playlist are skipped.
        /// </summary>
        public void Rescan()
        {
            string problem;
            var built = BuildPlaylists(_folder, out problem);
            _playlists.Clear();
            _playlists.AddRange(built);
            if (!string.IsNullOrEmpty(problem))
            {
                Problem = problem;
                LogProblemOnce();
            }
        }

        private void LogProblemOnce()
        {
            if (string.IsNullOrEmpty(Problem) ||
                string.Equals(Problem, _lastLoggedProblem, StringComparison.Ordinal))
            {
                return;
            }

            _lastLoggedProblem = Problem;
            if (_log != null)
            {
                _log.Warn("Music: " + Problem);
            }
        }

        /// <summary>
        /// Read the folder on a worker thread. The next Update swaps in the new lists, so a
        /// menu or picker frame never waits for the disk.
        /// </summary>
        public void RequestRescan()
        {
            int token;
            lock (_gate)
            {
                _rescanToken++;
                token = _rescanToken;
                _rescanning = true;
            }

            var folder = _folder;
            lock (_gate)
            {
                _rescanThreads.RemoveAll(scan => !scan.IsAlive);
            }

            var thread = new Thread(delegate()
            {
                string problem;
                var built = BuildPlaylists(folder, out problem);
                lock (_gate)
                {
                    if (token != _rescanToken)
                    {
                        return;
                    }

                    _pendingRescan = built;
                    _pendingRescanProblem = problem;
                    _rescanning = false;
                }
            });
            thread.IsBackground = true;
            thread.Name = "LiftoffLyrics.MusicRescan";
            lock (_gate)
            {
                _rescanThreads.Add(thread);
            }

            thread.Start();
        }

        private static List<Playlist> BuildPlaylists(string folder, out string problem)
        {
            var playlists = new List<Playlist>();
            List<string> notes;
            var scanned = LocalPlaylists.ScanFolder(folder, out problem, out notes);
            for (var i = 0; i < scanned.Count; i++)
            {
                var list = new Playlist { Name = scanned[i].Name };
                list.Files.AddRange(scanned[i].Files);
                playlists.Add(list);
            }

            if (string.IsNullOrEmpty(problem) && notes != null && notes.Count > 0)
            {
                problem = notes[0];
            }

            return playlists;
        }

        private void ApplyPendingRescan()
        {
            List<Playlist> built;
            string problem;
            lock (_gate)
            {
                if (_pendingRescan == null)
                {
                    return;
                }

                built = _pendingRescan;
                problem = _pendingRescanProblem;
                _pendingRescan = null;
                _pendingRescanProblem = string.Empty;
            }

            var keepPath = _currentPath;
            _playlists.Clear();
            _playlists.AddRange(built);
            if (!string.IsNullOrEmpty(problem))
            {
                Problem = problem;
                LogProblemOnce();
            }

            _playlistIndex = Math.Max(0, Math.Min(_playlistIndex, _playlists.Count - 1));
            if (!string.IsNullOrEmpty(keepPath))
            {
                for (var p = 0; p < _playlists.Count; p++)
                {
                    for (var i = 0; i < _playlists[p].Files.Count; i++)
                    {
                        if (string.Equals(_playlists[p].Files[i], keepPath, StringComparison.OrdinalIgnoreCase))
                        {
                            _playlistIndex = p;
                            _index = i;
                            return;
                        }
                    }
                }
            }
        }

        /// <summary>Select a playlist by its index, wrapping around, and play its first song.</summary>
        public void SelectPlaylist(int index, bool play)
        {
            if (_playlists.Count == 0)
            {
                return;
            }

            _playlistIndex = ((index % _playlists.Count) + _playlists.Count) % _playlists.Count;
            _index = -1;
            _wantPlay = play;
            Load(0, play);
        }

        /// <summary>The next playlist, wrapping around to the first.</summary>
        public void NextPlaylist(bool play)
        {
            SelectPlaylist(_playlistIndex + 1, play);
        }

        /// <summary>Loads the next song in the playlist and plays it from the start.</summary>
        public void Next(bool play)
        {
            var playlist = Current;
            if (playlist == null || playlist.Files.Count == 0)
            {
                return;
            }

            _wantPlay = play;
            Load((_index + 1) % playlist.Files.Count, play);
        }

        /// <summary>Loads the previous song in the playlist and plays it from the start.</summary>
        public void Previous(bool play)
        {
            var playlist = Current;
            if (playlist == null || playlist.Files.Count == 0)
            {
                return;
            }

            _wantPlay = play;
            var from = _index < 0 ? 0 : _index;
            Load(((from - 1) % playlist.Files.Count + playlist.Files.Count) % playlist.Files.Count, play);
        }

        /// <summary>
        /// Called at the poll rate. When a song that was told to play has reached its end,
        /// it stops there. Nothing starts after it until the user asks for another song.
        /// </summary>
        public void Update()
        {
            ApplyPendingRescan();
            if (!_wantPlay || _loading || _source == null || _clip == null)
            {
                return;
            }

            if (!_source.isPlaying)
            {
                _wantPlay = false;
                _log.Info("Music: '" + TrackName + "' ended; stopped.");
            }
        }

        /// <summary>Play or pause the song that is loaded.</summary>
        public bool Toggle()
        {
            if (!Ready)
            {
                var playlist = Current;
                if (playlist != null && playlist.Files.Count > 0)
                {
                    Load(Math.Max(0, _index), true);
                    return true;
                }

                return false;
            }

            if (_source.isPlaying)
            {
                _source.Pause();
                _wantPlay = false;
                return false;
            }

            _source.UnPause();
            if (!_source.isPlaying)
            {
                _source.Play();
            }

            _wantPlay = true;
            return true;
        }

        /// <summary>Stops and starts the loaded song at its first second.</summary>
        public void Restart()
        {
            if (!Ready)
            {
                return;
            }

            _source.time = 0f;
            _source.Play();
            _wantPlay = true;
        }

        /// <summary>
        /// What the conductor reads: the exact place in the audio that is playing now. The title
        /// and artist come from the file name, so the lyric file with the same name is found.
        /// </summary>
        public NowPlayingSnapshot Snapshot(double unixNow)
        {
            // The real AudioSource time is the position; the rate rule matches 1.67.0.
            return LocalPlayback.Snapshot(TrackName, Time, Length, IsPlaying, 1.0, unixNow);
        }

        /// <summary>
        /// Pick one song file by its full path and play it. The old song stops at once, the
        /// old clip is dropped, and the new one loads asynchronously so the picker shows a
        /// short loading state. No playlist membership is needed.
        /// </summary>
        public bool SelectFile(string path, bool play)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            try
            {
                var full = path;
                try
                {
                    full = Path.GetFullPath(path);
                }
                catch (Exception)
                {
                    // Keep the path as given.
                }

                var found = false;
                for (var p = 0; p < _playlists.Count && !found; p++)
                {
                    for (var i = 0; i < _playlists[p].Files.Count; i++)
                    {
                        if (string.Equals(_playlists[p].Files[i], full, StringComparison.OrdinalIgnoreCase))
                        {
                            _playlistIndex = p;
                            _index = i;
                            found = true;
                            break;
                        }
                    }
                }

                _wantPlay = play;
                LoadPath(full, play);
                return true;
            }
            catch (Exception exception)
            {
                Problem = "could not play " + Path.GetFileName(path) + ": " + exception.Message;
                _log.Warn("Music: " + Problem);
                return false;
            }
        }

        /// <summary>
        /// 1.161.16: load the current song file again from disk, for a replaced audio
        /// file. The song name and the playlist place stay the same, so the saved spots,
        /// looks and offsets for this song stay in force.
        /// </summary>
        public bool ReloadCurrent(bool play)
        {
            var path = _currentPath;
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            try
            {
                if (!File.Exists(path))
                {
                    Problem = Path.GetFileName(path) + " not found";
                    return false;
                }

                _wantPlay = play;
                LoadPath(path, play);
                return true;
            }
            catch (Exception exception)
            {
                Problem = "could not reload " + Path.GetFileName(path) + ": " + exception.Message;
                return false;
            }
        }

        private void Load(int index, bool play)
        {
            var playlist = Current;
            if (playlist == null || playlist.Files.Count == 0)
            {
                return;
            }

            _index = ((index % playlist.Files.Count) + playlist.Files.Count) % playlist.Files.Count;
            LoadPath(playlist.Files[_index], play);
        }

        private void LoadPath(string path, bool play)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            if (_source == null)
            {
                var go = new GameObject("LiftoffLyrics.Music");
                go.transform.SetParent(_host.transform, false);
                go.hideFlags = HideFlags.HideAndDontSave;
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.loop = false;
                _source.spatialBlend = 0f;
                _source.volume = 1f;
            }

            _loadToken++;
            _loading = true;
            _currentPath = path;
            _wantPlay = play;
            Problem = string.Empty;
            if (_source != null)
            {
                _source.Stop();
                _source.clip = null;
            }

            if (_clip != null)
            {
                UnityEngine.Object.Destroy(_clip);
                _clip = null;
            }

            _host.StartCoroutine(LoadClip(_loadToken, path, play));
        }

        private IEnumerator LoadClip(int token, string path, bool play)
        {
            var uri = new Uri(path).AbsoluteUri;
            var type = AudioTypeFor(path);
            var request = UnityWebRequestMultimedia.GetAudioClip(uri, type);
            yield return request.SendWebRequest();

            if (token != _loadToken)
            {
                request.Dispose();
                yield break;
            }

            _loading = false;
            if (request.result != UnityWebRequest.Result.Success)
            {
                Problem = "could not read " + Path.GetFileName(path) + ": " + request.error;
                _log.Warn("Music: " + Problem);
                request.Dispose();
                yield break;
            }

            var clip = DownloadHandlerAudioClip.GetContent(request);
            request.Dispose();
            if (clip == null)
            {
                Problem = Path.GetFileName(path) + " holds no playable audio";
                _log.Warn("Music: " + Problem);
                yield break;
            }

            if (_clip != null)
            {
                UnityEngine.Object.Destroy(_clip);
            }

            _clip = clip;
            _currentPath = path;
            Problem = string.Empty;
            _source.clip = clip;
            if (play || _wantPlay)
            {
                _source.Play();
                _wantPlay = true;
            }

            _log.Info("Music: " + (play || _wantPlay ? "playing" : "loaded (not playing)") + " '" + Path.GetFileNameWithoutExtension(path) + "', " +
                         clip.length.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) +
                         " s, playlist '" + PlaylistName + "' (" +
                         TrackNumber + "/" + TrackCount + ") from " + _folder + ".");
        }

        private static AudioType AudioTypeFor(string path)
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".wav")
            {
                return AudioType.WAV;
            }

            if (extension == ".mp3")
            {
                return AudioType.MPEG;
            }

            return AudioType.OGGVORBIS;
        }

        /// <summary>Add a newly downloaded song to the playlist and play it.</summary>
        public void AddDownloaded(string path, bool play)
        {
            Rescan();
            if (_playlists.Count > 0)
            {
                _playlistIndex = 0;
            }

            var playlist = Current;
            if (playlist == null)
            {
                return;
            }

            for (var i = 0; i < playlist.Files.Count; i++)
            {
                if (string.Equals(playlist.Files[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    Load(i, play);
                    return;
                }
            }
        }

        public void Dispose()
        {
            _loadToken++;
            _loading = false;
            List<Thread> rescans;
            lock (_gate)
            {
                _rescanToken++;
                _pendingRescan = null;
                _rescanning = false;
                rescans = new List<Thread>(_rescanThreads);
                _rescanThreads.Clear();
            }

            for (var i = 0; i < rescans.Count; i++)
            {
                var rescan = rescans[i];
                if (rescan == null || rescan == Thread.CurrentThread)
                {
                    continue;
                }

                try
                {
                    rescan.Join(1000);
                }
                catch (Exception)
                {
                    // A background rescan thread dies with the process.
                }
            }

            _currentPath = string.Empty;

            if (_source != null)
            {
                _source.Stop();
                UnityEngine.Object.Destroy(_source.gameObject);
                _source = null;
            }

            if (_clip != null)
            {
                UnityEngine.Object.Destroy(_clip);
                _clip = null;
            }
        }

        /// <summary>True while a rescan worker is still alive (used by shutdown checks).</summary>
        public bool WorkerAlive
        {
            get
            {
                lock (_gate)
                {
                    for (var i = 0; i < _rescanThreads.Count; i++)
                    {
                        if (_rescanThreads[i] != null && _rescanThreads[i].IsAlive)
                        {
                            return true;
                        }
                    }
                }

                return false;
            }
        }
    }
}
