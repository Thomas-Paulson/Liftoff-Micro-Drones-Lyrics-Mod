using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.156.18: what the mod writes to its own log file. Normal play keeps the one
    /// start line and errors (warnings stay because they name a real problem). A diagnostic
    /// session may write detail too, and always turns itself off after a fixed time.
    /// </summary>
    public static class LogPolicy
    {
        public const int DiagnosticSeconds = 120;

        public static bool IsStartLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var line = text.Trim();
            if (line.StartsWith(LogPrefix.Value, StringComparison.Ordinal))
            {
                line = line.Substring(LogPrefix.Value.Length);
            }

            return line.StartsWith("Liftoff Lyrics ", StringComparison.Ordinal) &&
                   line.IndexOf(" loaded", StringComparison.Ordinal) >= 0;
        }

        /// <summary>Info lines pass only in diagnostic mode or for the one start line.</summary>
        public static bool InfoAllowed(string text, bool diagnostic)
        {
            return diagnostic || IsStartLine(text);
        }
    }

    /// <summary>A diagnostic window that turns itself off after a fixed number of seconds.</summary>
    public sealed class DiagnosticTimer
    {
        private bool _active;
        private double _until;

        public bool Active
        {
            get { return _active; }
        }

        public double Until
        {
            get { return _until; }
        }

        public bool Remaining(double now)
        {
            return _active && now < _until;
        }

        public bool Set(bool wanted, double now)
        {
            if (!wanted)
            {
                var was = _active;
                _active = false;
                _until = 0.0;
                return was;
            }

            if (!_active)
            {
                _active = true;
                _until = now + LogPolicy.DiagnosticSeconds;
                return true;
            }

            return false;
        }

        /// <summary>Call once a frame. True on the frame the window turns itself off.</summary>
        public bool Tick(double now)
        {
            if (_active && now >= _until)
            {
                _active = false;
                _until = 0.0;
                return true;
            }

            return false;
        }

        public void Off()
        {
            _active = false;
            _until = 0.0;
        }
    }

    /// <summary>Average frame rate over a short rolling window, with no per-frame allocation.</summary>
    public sealed class FrameRateMeter
    {
        public const int WindowFrames = 120;
        private double _sumSeconds;
        private int _samples;
        private double _average;

        public double AverageFps
        {
            get
            {
                if (_samples >= 10 && _sumSeconds > 0.0)
                {
                    return _samples / _sumSeconds;
                }

                return _average;
            }
        }

        public void Add(double deltaSeconds)
        {
            if (double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds) ||
                deltaSeconds <= 0.0 || deltaSeconds > 10.0)
            {
                return;
            }

            _sumSeconds += deltaSeconds;
            _samples++;
            if (_samples >= WindowFrames)
            {
                _average = _sumSeconds > 0.0 ? _samples / _sumSeconds : 0.0;
                _sumSeconds = 0.0;
                _samples = 0;
            }
        }

        public string Label()
        {
            var fps = AverageFps;
            return fps > 0.0
                ? fps.ToString("0.0", CultureInfo.InvariantCulture) + " fps"
                : "not measured yet";
        }
    }

    /// <summary>
    /// One capped log file with one old copy. A full or locked disk returns false and a
    /// short error; it never throws into the game and never lets the file grow past its cap.
    /// </summary>
    public sealed class RotatingLogFile
    {
        public const int DefaultMaxBytes = 256 * 1024;
        public const string OldSuffix = ".old";

        private readonly object _lock = new object();
        private readonly object _queueLock = new object();
        private readonly Queue<string> _queued = new Queue<string>(64);
        private Thread _queueThread;
        private bool _queueBusy;
        private bool _stopping;
        private bool _failureLogged;
        private readonly string _path;

        public RotatingLogFile(string path, int maxBytes)
        {
            _path = path ?? string.Empty;
            MaxBytes = maxBytes >= 256 ? maxBytes : DefaultMaxBytes;
        }

        public string PathName
        {
            get { return _path; }
        }

        public string OldPathName
        {
            get { return _path + OldSuffix; }
        }

        public int MaxBytes { get; private set; }

        public string LastError { get; private set; }

        /// <summary>
        /// 1.156.39: called once for a run of failed writes, so a locked log file or a
        /// full disk still leaves one plain line in the BepInEx log and the game keeps going.
        /// </summary>
        public Action<string> OnError { get; set; }

        /// <summary>1.156.38: hand one line to the background log writer.</summary>
        public void QueueWrite(string line)
        {
            lock (_queueLock)
            {
                if (_queued.Count >= 4096)
                {
                    _queued.Dequeue();
                }

                _queued.Enqueue(line ?? string.Empty);
                if (_queueThread == null)
                {
                    _stopping = false;
                    _queueThread = new Thread(QueueLoop);
                    _queueThread.IsBackground = true;
                    _queueThread.Name = "LiftoffLyrics log writer";
                    _queueThread.Start();
                }

                Monitor.Pulse(_queueLock);
            }
        }

        /// <summary>Wait until queued log lines have reached the disk, or the timeout passes.</summary>
        public bool Flush(int timeoutMilliseconds)
        {
            var deadline = Environment.TickCount + (timeoutMilliseconds < 1 ? 1 : timeoutMilliseconds);
            lock (_queueLock)
            {
                while (_queueBusy || _queued.Count > 0)
                {
                    var left = deadline - Environment.TickCount;
                    if (left <= 0)
                    {
                        return false;
                    }

                    Monitor.Wait(_queueLock, left);
                }

                return true;
            }
        }

        /// <summary>
        /// 1.156.41: finish queued log lines, stop the writer thread and join it briefly.
        /// A later QueueWrite starts a fresh writer, so a reloaded plugin makes no extra thread.
        /// </summary>
        public bool Shutdown(int timeoutMilliseconds)
        {
            var timeout = timeoutMilliseconds < 1 ? 1 : timeoutMilliseconds;
            var deadline = Environment.TickCount + timeout;
            Thread thread;
            lock (_queueLock)
            {
                while (_queueBusy || _queued.Count > 0)
                {
                    var left = deadline - Environment.TickCount;
                    if (left <= 0)
                    {
                        break;
                    }

                    Monitor.Wait(_queueLock, left);
                }

                _stopping = true;
                Monitor.PulseAll(_queueLock);
                thread = _queueThread;
            }

            var joined = true;
            if (thread != null && thread.IsAlive && thread != Thread.CurrentThread)
            {
                try
                {
                    var left = deadline - Environment.TickCount;
                    joined = thread.Join(left < 1 ? 1 : left);
                }
                catch (Exception)
                {
                    joined = !thread.IsAlive;
                }
            }

            lock (_queueLock)
            {
                if (ReferenceEquals(_queueThread, thread) && (thread == null || !thread.IsAlive))
                {
                    _queueThread = null;
                    _stopping = false;
                }
            }

            return joined || thread == null || !thread.IsAlive;
        }

        private void QueueLoop()
        {
            while (true)
            {
                string line;
                lock (_queueLock)
                {
                    while (_queued.Count == 0 && !_stopping)
                    {
                        Monitor.Wait(_queueLock);
                    }

                    if (_queued.Count == 0)
                    {
                        if (ReferenceEquals(_queueThread, Thread.CurrentThread))
                        {
                            _queueThread = null;
                        }

                        _queueBusy = false;
                        Monitor.PulseAll(_queueLock);
                        return;
                    }

                    line = _queued.Dequeue();
                    _queueBusy = true;
                }

                try
                {
                    Write(line);
                }
                catch (Exception)
                {
                    // The log writer must never stop the game.
                }

                lock (_queueLock)
                {
                    _queueBusy = false;
                    Monitor.PulseAll(_queueLock);
                }
            }
        }

        public bool Write(string line)
        {
            lock (_lock)
            {
                LastError = null;
                try
                {
                    if (string.IsNullOrWhiteSpace(_path))
                    {
                        LastError = "log file path is empty";
                        return false;
                    }

                    var text = (line ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
                    if (text.Length == 0)
                    {
                        return true;
                    }

                    // One very long line must not break the cap: keep the first part.
                    var bytes = new UTF8Encoding(false).GetBytes(text + "\n");
                    if (bytes.Length > MaxBytes)
                    {
                        var cut = Encoding.UTF8.GetMaxByteCount(MaxBytes) > 0
                            ? Encoding.UTF8.GetBytes(text.Substring(0, Math.Min(text.Length, MaxBytes / 4)) + "\n")
                            : bytes;
                        bytes = cut.Length > MaxBytes ? new byte[0] : cut;
                        if (bytes.Length == 0)
                        {
                            return true;
                        }
                    }

                    var folder = Path.GetDirectoryName(_path);
                    if (!string.IsNullOrEmpty(folder))
                    {
                        Directory.CreateDirectory(folder);
                    }

                    if (File.Exists(_path))
                    {
                        var length = new FileInfo(_path).Length;
                        if (length + bytes.Length > MaxBytes)
                        {
                            var old = OldPathName;
                            if (File.Exists(old))
                            {
                                var attributes = File.GetAttributes(old);
                                if ((attributes & FileAttributes.ReadOnly) != 0)
                                {
                                    File.SetAttributes(old, attributes & ~FileAttributes.ReadOnly);
                                }

                                File.Delete(old);
                            }

                            File.Move(_path, old);
                        }
                    }

                    using (var stream = new FileStream(_path, FileMode.Append, FileAccess.Write,
                               FileShare.Read))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush();
                    }

                    _failureLogged = false;
                    return true;
                }
                catch (Exception exception)
                {
                    LastError = exception.Message;
                    if (!_failureLogged)
                    {
                        _failureLogged = true;
                        var callback = OnError;
                        if (callback != null)
                        {
                            try
                            {
                                callback("Log file could not be written (" + LastError +
                                         "); the game keeps running.");
                            }
                            catch (Exception)
                            {
                                // A logger that fails must not stop the game or the log worker.
                            }
                        }
                    }

                    return false;
                }
            }
        }
    }

    /// <summary>
    /// Removes machine details from a report before it is written: user names, full file
    /// paths, Steam ids, IP addresses and headset serials. Song and lyric names stay as
    /// file names only. The same text is safe to send to the developer.
    /// </summary>
    public static class ReportSanitizer
    {
        private static readonly Regex Url = new Regex(
            @"\b(?:https?|ftp)://[^\s""'<>]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex UncPath = new Regex(
            @"\\\\[^\s""'<>|,;]+", RegexOptions.Compiled);

        private static readonly Regex WindowsFileWithExtension = new Regex(
            @"\b[A-Za-z]:[\\/][^""'<>\r\n|]*?\.(?:lrc|txt|mp3|flac|wav|ogg|m4a|mp4|webm|srt|vtt|ass|cfg|json|log|dll|exe|ps1|bat|png|jpg|jpeg|ttf|otf|zip|old)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex WindowsPath = new Regex(
            @"\b[A-Za-z]:[\\/][^\s""',;<>|]+", RegexOptions.Compiled);

        private static readonly Regex UnixHomePath = new Regex(
            @"(?:/Users/|/home/)[^\s""',;<>|]+", RegexOptions.Compiled);

        private static readonly Regex UnixAbsolutePath = new Regex(
            @"(?<=^|[\s""'(=\[])/(?:[^\s""',;<>|]+/)+[^\s""',;<>|]+", RegexOptions.Compiled);

        private static readonly Regex UsersFolder = new Regex(
            @"\b(?:users?|documents and settings)[\\/][^\\/\s""',;<>|]+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex UserField = new Regex(
            @"\b(user(?:name)?)\s*[:=]\s*[^\s,;""']+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex Ipv4 = new Regex(
            @"(?<![\d.])(?:\d{1,3}\.){3}\d{1,3}(?![\d.])", RegexOptions.Compiled);

        private static readonly Regex Ipv6Compressed = new Regex(
            @"(?i)(?<![\w:])(?:(?:[0-9a-f]{1,4}:){1,7}:|::)(?:[0-9a-f]{1,4}(?::[0-9a-f]{1,4})*)?(?![\w:])", RegexOptions.Compiled);

        private static readonly Regex Ipv6Full = new Regex(
            @"(?i)(?<![\w:])(?:[0-9a-f]{1,4}:){7}[0-9a-f]{1,4}(?![\w:])", RegexOptions.Compiled);

        private static readonly Regex SteamId = new Regex(
            @"\b7656119\d{10}\b", RegexOptions.Compiled);

        private static readonly Regex SteamIdField = new Regex(
            @"\bsteam(?:\s*_?\s*(?:id|account\s*id))?\s*[:=]\s*\d{5,}\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex SerialField = new Regex(
            @"\b(serial(?:\s*(?:number|no\.?|#))?|headset\s*(?:serial|id|sn)|hmd\s*(?:serial|id|sn)|device\s*(?:serial|id))\s*[:=]\s*[""']?[A-Za-z0-9._-]{4,}[""']?",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static string Sanitize(string text)
        {
            return Sanitize(text, null, true);
        }

        public static string Sanitize(string text, IEnumerable<string> privateNames)
        {
            return Sanitize(text, privateNames, true);
        }

        public static string Sanitize(string text, IEnumerable<string> privateNames, bool redactIp)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var value = text.Replace('\r', ' ').Replace('\n', ' ');
            var names = new List<string>();
            var pathNames = Regex.Matches(value,
                @"(?i)(?:^|[\\/])(?:users?|home)[\\/]([^\\/\s""',;<>|]+)");
            for (var i = 0; i < pathNames.Count; i++)
            {
                AddName(names, pathNames[i].Groups[1].Value);
            }

            // Web addresses keep only the host; an IP host is removed below.
            value = Url.Replace(value, RemoveUrlTail);
            value = UncPath.Replace(value, "[network path]");

            // Full paths become just the file name.
            value = WindowsFileWithExtension.Replace(value, FileNameOfPath);
            value = WindowsPath.Replace(value, FileNameOfPath);
            value = UnixHomePath.Replace(value, FileNameOfPath);
            value = UnixAbsolutePath.Replace(value, FileNameOfPath);
            value = UsersFolder.Replace(value, "[user]");

            // The machine's own account name, wherever it appears as a word.
            AddName(names, SafeUserName());
            if (privateNames != null)
            {
                foreach (var name in privateNames)
                {
                    AddName(names, name);
                }
            }

            for (var i = 0; i < names.Count; i++)
            {
                var escaped = Regex.Escape(names[i]);
                value = Regex.Replace(value, @"(?i)(?<![\w])" + escaped + @"(?![\w])", "[user]");
            }

            value = UserField.Replace(value, "$1=[user]");
            value = SteamIdField.Replace(value, "steam id=[removed]");
            value = SteamId.Replace(value, "[steam id]");
            if (redactIp)
            {
                value = Ipv6Full.Replace(value, "[ip]");
                value = Ipv6Compressed.Replace(value, "[ip]");
                value = Ipv4.Replace(value, "[ip]");
            }

            value = SerialField.Replace(value, "$1: [removed]");
            return value;
        }

        private static string RemoveUrlTail(Match match)
        {
            var url = match.Value;
            var start = url.IndexOf("://", StringComparison.Ordinal);
            if (start < 0)
            {
                return "[web address]";
            }

            start += 3;
            var slash = url.IndexOf('/', start);
            if (slash > 0)
            {
                url = url.Substring(0, slash);
            }

            // User info in a URL is never needed.
            var at = url.LastIndexOf('@');
            if (at >= start)
            {
                return url.Substring(0, start) + url.Substring(at + 1);
            }

            return url;
        }

        private static string FileNameOfPath(Match match)
        {
            var path = match.Value ?? string.Empty;
            path = path.TrimEnd('.', ',', ';', ':', ')', ']', '}');
            var cut = path.LastIndexOfAny(new[] { '\\', '/' });
            if (cut >= 0)
            {
                path = path.Substring(cut + 1);
            }

            path = path.Trim();
            return path.Length == 0 ? "[path]" : path;
        }

        private static void AddName(List<string> names, string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            var clean = name.Trim();
            if (clean.Length < 2)
            {
                return;
            }

            for (var i = 0; i < names.Count; i++)
            {
                if (string.Equals(names[i], clean, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            names.Add(clean);
        }

        private static string SafeUserName()
        {
            try
            {
                return Environment.UserName ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
