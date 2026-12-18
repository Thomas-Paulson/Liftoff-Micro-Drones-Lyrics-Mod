using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Reads the Windows media session directly, the same one the volume keys use. No
    /// PowerShell, no script policy, no text file. A browser tab, Spotify and VLC all show
    /// up here when they report to Windows.
    ///
    /// The Windows API for this is WinRT (Windows.Media.Control). Unity's Mono build may or
    /// may not have the WinRT bridge, so this file talks to it through reflection only: if
    /// any step is missing, TryOpen says why and the caller falls back to the watcher script.
    /// The read runs on its own thread, so a waiting WinRT call never stalls a frame.
    /// </summary>
    public sealed class WindowsMediaSession : IDisposable
    {
        private const int StatusCompleted = 1;
        private const int StatusCanceled = 2;
        private const int StatusError = 3;
        private const int PlaybackPlaying = 4;
        private const int PlaybackPaused = 5;
        private const int PlaybackStopped = 2;

        private readonly object _lock = new object();
        private readonly double _interval;
        private Thread _thread;
        private volatile bool _stop;
        private NowPlayingSnapshot _snapshot;
        private readonly MediaSessionPicker _picker = new MediaSessionPicker();
        private bool _opened;
        private string _problem = string.Empty;
        private int _failures;

        public WindowsMediaSession(double intervalSeconds)
        {
            // Twice a second at most: the session is cheap, but the game needs its frames.
            _interval = Math.Max(0.5, intervalSeconds);
        }

        /// <summary>Why the direct read is not available, in one short line.</summary>
        public string Problem
        {
            get { return _problem; }
        }

        public bool Running
        {
            get { return _thread != null && !_stop; }
        }

        /// <summary>True while the background media thread is still alive (used by shutdown checks).</summary>
        public bool WorkerAlive
        {
            get
            {
                var thread = _thread;
                try
                {
                    return thread != null && thread.IsAlive;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>True when the media session runs on its own background thread.</summary>
        public bool UsesWorkerThread
        {
            get
            {
                var thread = _thread;
                if (thread == null)
                {
                    return false;
                }

                try
                {
                    return thread.IsAlive && thread.IsBackground &&
                           thread.ManagedThreadId != Thread.CurrentThread.ManagedThreadId;
                }
                catch (Exception)
                {
                    // A thread that already ended is not a running worker thread.
                    return false;
                }
            }
        }

        public void Start()
        {
            if (_thread != null)
            {
                return;
            }

            _thread = new Thread(Run) { IsBackground = true, Name = "LiftoffLyricsMedia" };
            _thread.Start();
        }

        /// <summary>The last read. Never blocks: a copy of a small struct.</summary>
        public NowPlayingSnapshot Snapshot()
        {
            lock (_lock)
            {
                return _snapshot;
            }
        }

        private void Run()
        {
            while (!_stop)
            {
                try
                {
                    if (!_opened)
                    {
                        _opened = TryOpen();
                        if (!_opened)
                        {
                            _stop = true;
                            return;
                        }
                    }

                    ReadOnce();
                }
                catch (Exception exception)
                {
                    _failures++;
                    _problem = exception.Message;
                    if (_failures > 20)
                    {
                        // Something is badly wrong: let the caller fall back for good.
                        lock (_lock)
                        {
                            _snapshot = new NowPlayingSnapshot();
                        }

                        _stop = true;
                        return;
                    }
                }

                var waited = 0;
                while (!_stop && waited < (int)(_interval * 1000))
                {
                    Thread.Sleep(50);
                    waited += 50;
                }
            }
        }

        /// <summary>Open the session manager. False with a reason when WinRT is not reachable.</summary>
        private bool TryOpen()
        {
            var managerType = WinRtType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager");
            if (managerType == null)
            {
                _problem = "WinRT is not available in this Unity build";
                return false;
            }

            var request = FindMethod(managerType, "RequestAsync", 0);
            if (request == null)
            {
                _problem = "the Windows media manager has no RequestAsync";
                return false;
            }

            var operation = request.Invoke(null, null);
            if (operation == null)
            {
                _problem = "the Windows media manager returned nothing";
                return false;
            }

            // On some runtimes a WinRT async call comes back as a bare COM object with no
            // visible interface, so its result can never be read by reflection. Say that in
            // one line instead of waiting, and let the caller use the watcher script.
            if (FindMethod(operation.GetType(), "GetResults", 0) == null && !(operation is Task))
            {
                _problem = "WinRT returned a bare COM object, so the async result cannot be read by reflection";
                return false;
            }

            var manager = Await(operation, 2000);
            if (manager == null)
            {
                _problem = "the Windows media manager did not answer";
                return false;
            }

            _manager = manager;
            return true;
        }

        private object _manager;

        private sealed class SessionEntry
        {
            public object Session;
            public string Id = string.Empty;
            public bool Playing;
            public MediaPlaybackState PlaybackState;
            public string Title = string.Empty;
            public string Artist = string.Empty;
            public string Album = string.Empty;
            public bool PropertiesRead;
        }

        private void ReadOnce()
        {
            if (_manager == null)
            {
                return;
            }

            var sessions = Invoke(_manager, "GetSessions");
            var list = ToList(sessions);
            if (list.Count == 0)
            {
                lock (_lock)
                {
                    _snapshot = new NowPlayingSnapshot();
                }

                return;
            }

            var entries = new List<SessionEntry>(list.Count);
            var playingCount = 0;
            for (var i = 0; i < list.Count; i++)
            {
                var entry = new SessionEntry();
                entry.Session = list[i];
                entry.Id = StringValue(entry.Session, "SourceAppUserModelId");
                var info = Invoke(entry.Session, "GetPlaybackInfo");
                entry.PlaybackState = MediaPlayback.FromWinRt(EnumValue(info, "PlaybackStatus", PlaybackPaused));
                entry.Playing = entry.PlaybackState == MediaPlaybackState.Playing;
                if (entry.Playing)
                {
                    playingCount++;
                }

                entries.Add(entry);
            }

            // One playing session is the answer without reading every other player. When
            // several play, or none plays, read the names so the current song can win.
            for (var i = 0; i < entries.Count; i++)
            {
                if (playingCount == 1)
                {
                    if (entries[i].Playing)
                    {
                        ReadProperties(entries[i]);
                    }
                }
                else
                {
                    ReadProperties(entries[i]);
                }
            }

            var candidates = new List<MediaSessionCandidate>(entries.Count);
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                candidates.Add(new MediaSessionCandidate
                {
                    Id = entry.Id,
                    Title = entry.Title,
                    Artist = entry.Artist,
                    Playing = entry.Playing,
                    PlaybackState = entry.PlaybackState
                });
            }

            var chosenIndex = _picker.Choose(candidates);
            if (chosenIndex < 0 || chosenIndex >= entries.Count)
            {
                return;
            }

            var chosen = entries[chosenIndex];
            ReadProperties(chosen);
            var playback = Invoke(chosen.Session, "GetPlaybackInfo");
            var rate = NumberValue(playback, "PlaybackRate", 1.0);
            if (rate < 0.05 || rate > 8.0)
            {
                rate = 1.0;
            }

            var timeline = Invoke(chosen.Session, "GetTimelineProperties");
            var position = TimeSpanValue(timeline, "Position");
            var end = TimeSpanValue(timeline, "EndTime");
            var updated = DateValue(timeline, "LastUpdatedTime");
            var source = chosen.Id;

            var readUnix = UnixTime.Now();
            // A timeline the player never updates, and that stays at 0:00, says nothing
            // about the song's place. Duration alone is not a position.
            var hasPosition = updated > 0.0 || position.TotalSeconds > 0.01;
            var seconds = Math.Max(0.0, position.TotalSeconds);
            if (hasPosition && chosen.Playing && updated > 0.0)
            {
                // The timeline gives the place at LastUpdatedTime, not at this moment. Add the
                // time since then, so the words start at the right second even between polls.
                // Keep projecting for the whole song: the old 30 s cap made a long video jump
                // back to the stale last update and loop the lyrics.
                var elapsed = readUnix - updated;
                if (elapsed > 0.0)
                {
                    seconds += elapsed * rate;
                }
            }

            if (seconds < 0.0)
            {
                seconds = 0.0;
            }

            if (end.TotalSeconds > 0.0 && seconds > end.TotalSeconds)
            {
                seconds = end.TotalSeconds;
            }

            var snapshot = new NowPlayingSnapshot
            {
                Title = chosen.Title,
                Artist = chosen.Artist,
                Album = chosen.Album,
                Source = source ?? string.Empty,
                SourceLabel = MediaSourceLabel.ForApp(source),
                Position = seconds,
                Duration = Math.Max(0.0, end.TotalSeconds),
                PlaybackRate = rate,
                Playing = chosen.Playing,
                PlaybackState = chosen.PlaybackState,
                HasPosition = hasPosition,
                UpdatedUnix = readUnix
            };

            lock (_lock)
            {
                _snapshot = snapshot;
            }

            _failures = 0;
        }

        private static void ReadProperties(SessionEntry entry)
        {
            if (entry == null || entry.PropertiesRead)
            {
                return;
            }

            entry.PropertiesRead = true;
            try
            {
                var properties = Await(Invoke(entry.Session, "TryGetMediaPropertiesAsync"), 500);
                if (properties != null)
                {
                    entry.Title = Clean(StringValue(properties, "Title"));
                    entry.Artist = Clean(StringValue(properties, "Artist"));
                    entry.Album = Clean(StringValue(properties, "AlbumTitle"));
                }
            }
            catch (Exception)
            {
                // A session that closes between calls is skipped on the next poll.
            }
        }

        private static string Clean(string value)
        {
            return string.IsNullOrEmpty(value) ? string.Empty : value.Trim();
        }

        public void Dispose()
        {
            _stop = true;
            var thread = _thread;
            _thread = null;
            if (thread != null && thread != Thread.CurrentThread)
            {
                try
                {
                    // The loop sleeps in 50 ms slices: wait until the thread has left.
                    thread.Join(1000);
                }
                catch (Exception)
                {
                    // a background thread dies with the process
                }
            }

            _manager = null;
        }

        // ---------------------------------------------------------------- WinRT by reflection

        private static Type WinRtType(string name)
        {
            try
            {
                return Type.GetType(name + ", Windows, ContentType=WindowsRuntime");
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Call a method on a WinRT object, looking on its interfaces too.</summary>
        private static object Invoke(object target, string method, params object[] arguments)
        {
            if (target == null)
            {
                return null;
            }

            var found = FindMethod(target.GetType(), method, arguments == null ? 0 : arguments.Length);
            if (found == null)
            {
                return null;
            }

            return found.Invoke(target, arguments);
        }

        private static MethodInfo FindMethod(Type type, string name, int argumentCount)
        {
            if (type == null)
            {
                return null;
            }

            var method = type.GetMethod(name);
            if (method != null && method.GetParameters().Length == argumentCount)
            {
                return method;
            }

            var interfaces = type.GetInterfaces();
            for (var i = 0; i < interfaces.Length; i++)
            {
                method = interfaces[i].GetMethod(name);
                if (method != null && method.GetParameters().Length == argumentCount)
                {
                    return method;
                }
            }

            return null;
        }

        private static PropertyInfo FindProperty(Type type, string name)
        {
            if (type == null)
            {
                return null;
            }

            var property = type.GetProperty(name);
            if (property != null)
            {
                return property;
            }

            var interfaces = type.GetInterfaces();
            for (var i = 0; i < interfaces.Length; i++)
            {
                property = interfaces[i].GetProperty(name);
                if (property != null)
                {
                    return property;
                }
            }

            return null;
        }

        private static object GetValue(object target, string property)
        {
            if (target == null)
            {
                return null;
            }

            var found = FindProperty(target.GetType(), property);
            if (found == null)
            {
                return null;
            }

            try
            {
                return found.GetValue(target, null);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static int EnumValue(object target, string property, int fallback)
        {
            var value = GetValue(target, property);
            if (value == null)
            {
                return fallback;
            }

            try
            {
                return Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static double NumberValue(object target, string property, double fallback)
        {
            var value = GetValue(target, property);
            if (value == null)
            {
                return fallback;
            }

            try
            {
                return Convert.ToDouble(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static string StringValue(object target, string property)
        {
            var value = GetValue(target, property);
            return value == null ? string.Empty : value.ToString();
        }

        private static TimeSpan TimeSpanValue(object target, string property)
        {
            var value = GetValue(target, property);
            return value is TimeSpan ? (TimeSpan)value : TimeSpan.Zero;
        }

        private static double DateValue(object target, string property)
        {
            var value = GetValue(target, property);
            if (value is DateTimeOffset)
            {
                return UnixTime.From(((DateTimeOffset)value).UtcDateTime);
            }

            if (value is DateTime)
            {
                return UnixTime.From((DateTime)value);
            }

            return 0.0;
        }

        /// <summary>Turn a WinRT list (IVectorView) into plain objects, without its type.</summary>
        private static List<object> ToList(object vector)
        {
            var list = new List<object>(4);
            if (vector == null)
            {
                return list;
            }

            var type = vector.GetType();
            var countProperty = FindProperty(type, "Size");
            if (countProperty == null)
            {
                countProperty = FindProperty(type, "Count");
            }

            var getAt = FindMethod(type, "GetAt", 1);
            if (countProperty != null && getAt != null)
            {
                try
                {
                    var count = Convert.ToInt32(countProperty.GetValue(vector, null), CultureInfo.InvariantCulture);
                    for (var i = 0; i < count; i++)
                    {
                        list.Add(getAt.Invoke(vector, new object[] { i }));
                    }

                    return list;
                }
                catch (Exception)
                {
                    list.Clear();
                }
            }

            var enumerable = vector as IEnumerable;
            if (enumerable != null)
            {
                foreach (var item in enumerable)
                {
                    list.Add(item);
                }
            }

            return list;
        }

        /// <summary>
        /// Wait for a WinRT async operation without Task support: watch its Status and then
        /// read GetResults. A runtime that projects the operation as a Task is handled too.
        /// Only ever called on the media thread.
        /// </summary>
        private static object Await(object operation, int timeoutMs)
        {
            if (operation == null)
            {
                return null;
            }

            var task = operation as Task;
            if (task != null)
            {
                try
                {
                    if (!task.Wait(timeoutMs))
                    {
                        return null;
                    }

                    var resultProperty = task.GetType().GetProperty("Result");
                    return resultProperty == null ? null : resultProperty.GetValue(task, null);
                }
                catch (Exception)
                {
                    return null;
                }
            }

            var type = operation.GetType();
            var status = FindProperty(type, "Status");
            var results = FindMethod(type, "GetResults", 0);
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < timeoutMs)
            {
                var state = 1;
                if (status != null)
                {
                    try
                    {
                        state = Convert.ToInt32(status.GetValue(operation, null), CultureInfo.InvariantCulture);
                    }
                    catch (Exception)
                    {
                        return null;
                    }
                }

                if (state == StatusCompleted)
                {
                    break;
                }

                if (state == StatusCanceled || state == StatusError)
                {
                    return null;
                }

                Thread.Sleep(2);
            }

            if (results == null)
            {
                return null;
            }

            try
            {
                return results.Invoke(operation, null);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
