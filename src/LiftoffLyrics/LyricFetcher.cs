using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BepInEx.Logging;
using LiftoffLyrics.Core;

namespace LiftoffLyrics
{
    /// <summary>What one background lookup did. A failed worker carries its stack to the game thread.</summary>
    internal sealed class LyricFetchResult
    {
        public string Artist;
        public string Title;
        public bool Found;
        public int Sets;
        public string Outcome;
        public string Reason;
        public string Detail;
        public bool Cached;
        public string CachePath;
        public string Error;
        public string ErrorStack;
    }

    /// <summary>
    /// Looks up lyrics for the playing song on LRCLIB, the free synced-lyric service.
    /// One background thread, one request at a time, so the game thread never waits.
    /// One song change asks for one request only; the result is saved under the lyrics
    /// folder as Artist - Song.lrc and a miss is saved for one day.
    /// </summary>
    internal sealed class LyricFetcher : IDisposable
    {
        private struct LookupRequest
        {
            public string Artist;
            public string Title;
            public double Duration;
            public bool Force;
        }

        private readonly object _lock = new object();
        private readonly Queue<LookupRequest> _requests = new Queue<LookupRequest>(4);
        private readonly Queue<LyricFetchResult> _results = new Queue<LyricFetchResult>(4);
        private readonly HashSet<string> _queued = new HashSet<string>();
        private readonly ManualLogSource _log;
        private readonly string _cacheFolder;
        private readonly string _baseUrl;
        private readonly double _timeoutSeconds;
        private readonly int _keepFiles;
        private readonly bool _trimCache;
        private readonly bool _cacheIsLyricsFolder;
        private Thread _thread;
        private volatile bool _stop;
        private int _made;

        public LyricFetcher(Settings settings, string pluginFolder, ManualLogSource log)
            : this(settings, pluginFolder, log, null)
        {
        }

        public LyricFetcher(Settings settings, string pluginFolder, ManualLogSource log, string baseUrl)
        {
            _log = log;
            _cacheFolder = settings.CacheFolderPath;
            _baseUrl = string.IsNullOrEmpty(baseUrl) ? LrclibApi.Host : baseUrl;
            _timeoutSeconds = Math.Min(5.0, Math.Max(0.5, settings.LookupTimeout.Value));
            _keepFiles = Math.Max(10, settings.KeepCachedSongs.Value);
            _cacheIsLyricsFolder = SameFolder(_cacheFolder, settings.LyricsFolderPath);
            _trimCache = !_cacheIsLyricsFolder;

            if (!settings.LookupOnline.Value)
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(_cacheFolder);
            }
            catch (Exception exception)
            {
                _log.Warn("Could not make the lyrics folder: " + exception.Message);
                return;
            }

            _thread = new Thread(Run) { IsBackground = true, Name = "LiftoffLyricsLookup" };
            _thread.Start();
        }

        public string CacheFolder
        {
            get { return _cacheFolder; }
        }

        public bool Enabled
        {
            get { return _thread != null; }
        }

        /// <summary>Read one cached set, if there is one. Safe to call from the game thread.</summary>
        public string ReadCache(string artist, string title)
        {
            return LyricCache.Read(_cacheFolder, artist, title);
        }

        /// <summary>
        /// True when an online lookup hit for this song is already cached. A user's own
        /// lyric file in the same lyrics folder is not an online hit and does not stop a
        /// lookup when that file is the wrong length for the track.
        /// </summary>
        public bool HasSets(string artist, string title)
        {
            var text = LyricCache.Read(_cacheFolder, artist, title);
            if (string.IsNullOrEmpty(text) || LyricCache.IsMiss(text))
            {
                return false;
            }

            if (!_cacheIsLyricsFolder)
            {
                // An old line-timed cache hit without the word-timing check mark counts as
                // not final, so one lookup can try for word timing and mark the file.
                return LyricCache.HasWordTiming(text) || LyricCache.IsWordChecked(text);
            }

            if (text.IndexOf("[ll-source:", StringComparison.OrdinalIgnoreCase) < 0 &&
                text.IndexOf("[ll-id:", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }

            return LyricCache.HasWordTiming(text) || LyricCache.IsWordChecked(text);
        }

        /// <summary>True when a cached miss for this song is still inside its 24-hour window.</summary>
        public bool HasFreshMiss(string artist, string title)
        {
            return LyricCache.HasFreshMiss(_cacheFolder, artist, title, DateTime.UtcNow);
        }

        /// <summary>Ask for one song. Called on the game thread; returns at once. False when the queue is full or off.</summary>
        public bool Request(string artist, string title, double duration)
        {
            return Request(artist, title, duration, false);
        }

        /// <summary>A normal request uses the cache; a fresh request skips it for the same song.</summary>
        public bool Request(string artist, string title, double duration, bool force)
        {
            if (_thread == null || string.IsNullOrEmpty(title))
            {
                return false;
            }

            var key = TitleClean.Key(artist, title);
            lock (_lock)
            {
                if (!force && _queued.Contains(key))
                {
                    return true;
                }

                if (_requests.Count >= 4)
                {
                    return false;
                }

                if (force)
                {
                    _queued.Remove(key);
                }

                _queued.Add(key);
                _requests.Enqueue(new LookupRequest { Artist = artist, Title = title, Duration = duration, Force = force });
                Monitor.Pulse(_lock);
                return true;
            }
        }

        /// <summary>Take one finished lookup, if there is one.</summary>
        public bool TryTake(out LyricFetchResult result)
        {
            lock (_lock)
            {
                if (_results.Count == 0)
                {
                    result = null;
                    return false;
                }

                result = _results.Dequeue();
                return true;
            }
        }

        private void Run()
        {
            while (!_stop)
            {
                LookupRequest request;
                lock (_lock)
                {
                    while (_requests.Count == 0 && !_stop)
                    {
                        Monitor.Wait(_lock, 500);
                    }

                    if (_stop)
                    {
                        return;
                    }

                    request = _requests.Dequeue();
                }

                try
                {
                    Look(request);
                }
                catch (Exception exception)
                {
                    // This is the network entry point's own guard. The game thread turns the
                    // text into a report line and safe mode, with the stack kept here.
                    _log.Error("Lyric lookup failed: " + exception.Message + "\n" + exception);
                    Return(new LyricFetchResult
                    {
                        Artist = request.Artist,
                        Title = request.Title,
                        Found = false,
                        Sets = 0,
                        Error = exception.GetType().Name + ": " + exception.Message,
                        ErrorStack = exception.ToString()
                    });
                }

                _made++;
                if (_made == 20 && _trimCache)
                {
                    LyricCache.Trim(_cacheFolder, _keepFiles);
                }
            }
        }

        private void Look(LookupRequest request)
        {
            var key = TitleClean.Key(request.Artist, request.Title);
            lock (_lock)
            {
                _queued.Remove(key);
            }

            var timeoutMs = (int)Math.Round(_timeoutSeconds * 1000.0);
            var lookup = LyricLookup.Fetch(_cacheFolder, request.Artist, request.Title, request.Duration,
                _baseUrl, timeoutMs, DateTime.UtcNow, request.Force);

            var result = new LyricFetchResult
            {
                Artist = request.Artist,
                Title = request.Title,
                Found = lookup.Found,
                Sets = lookup.Found ? 1 : 0,
                Outcome = lookup.Outcome.ToString(),
                Reason = lookup.Reason,
                Detail = lookup.Detail,
                Cached = lookup.FromCache,
                CachePath = lookup.CachePath
            };

            if (lookup.Found)
            {
                if (lookup.FromCache)
                {
                    _log.Info("Lyrics: cached file for '" + request.Title + "' is in " +
                                 _cacheFolder + "; no network is used.");
                }
                else if (string.IsNullOrEmpty(lookup.CachePath))
                {
                    _log.Info("Lyrics: " + lookup.Detail + " for '" + request.Artist + " - " +
                                 request.Title + "'; the cache file could not be saved in " +
                                 _cacheFolder + ". The words still work this session.");
                }
                else
                {
                    _log.Info("Lyrics: " + lookup.Detail + " for '" + request.Artist + " - " +
                                 request.Title + "'; saved " +
                                 Path.GetFileName(lookup.CachePath) + " in " + _cacheFolder + ".");
                }
            }
            else if (lookup.FromCache)
            {
                _log.Info("Lyrics: cached miss for '" + request.Title + "'; no network is used (" +
                             lookup.Detail + ").");
            }
            else
            {
                _log.Info("Lyrics: " + lookup.Reason + " for '" + request.Title + "': " +
                             lookup.Detail + ". No retry is made.");
            }

            Return(result);
        }

        private void Return(LyricFetchResult result)
        {
            lock (_lock)
            {
                _results.Enqueue(result);
            }
        }

        private static bool SameFolder(string a, string b)
        {
            try
            {
                if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
                {
                    return false;
                }

                var left = Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var right = Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void Dispose()
        {
            _stop = true;
            lock (_lock)
            {
                _requests.Clear();
                _queued.Clear();
                Monitor.PulseAll(_lock);
            }

            // 1.121.0: do not wait on the network worker during game quit. The thread is a
            // background thread and dies with the process, so a slow 5 s request cannot
            // freeze the game window for up to 5.5 s.
            _thread = null;
        }

        /// <summary>True while the background lookup thread is still alive (used by shutdown checks).</summary>
        public bool WorkerAlive
        {
            get
            {
                var thread = _thread;
                return thread != null && thread.IsAlive;
            }
        }
    }
}
