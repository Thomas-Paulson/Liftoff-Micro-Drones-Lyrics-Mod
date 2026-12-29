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

        public const int MaxLineChars = 1200;
        private readonly object _lock = new object();
        private readonly object _queueLock = new object();
        private readonly object _factsLock = new object();
        private readonly Queue<string> _queued = new Queue<string>(64);
        private Thread _queueThread;
        private bool _queueBusy;
        private bool _stopping;
        private bool _failureLogged;
        private readonly string _path;
        private string _factVersion = string.Empty;
        private string _factSong = string.Empty;
        private string _factLine = string.Empty;
        private string _factFault = string.Empty;
        private bool _hasFacts;
        private bool _factsPending;
        private string _lastKey = string.Empty;
        private string _lastText = string.Empty;
        private int _repeatCount;
        private bool _writtenInFile;
        private bool _justRotated;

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

        public int FoldedCount { get; private set; }

        /// <summary>
        /// 1.161.16: the newest log keeps a short facts line with version, song, line and
        /// last fault; it is written before the next line after a change and at every roll.
        /// </summary>
        public void SetContext(string version, string song, string line, string fault)
        {
            var v = CleanField(version, 40);
            var s = CleanField(song, 120);
            var l = CleanField(line, 40);
            var f = CleanField(fault, 160);
            lock (_factsLock)
            {
                if (string.Equals(v, _factVersion, StringComparison.Ordinal) &&
                    string.Equals(s, _factSong, StringComparison.Ordinal) &&
                    string.Equals(l, _factLine, StringComparison.Ordinal) &&
                    string.Equals(f, _factFault, StringComparison.Ordinal))
                {
                    return;
                }

                _factVersion = v;
                _factSong = s;
                _factLine = l;
                _factFault = f;
                _hasFacts = v.Length > 0 || s.Length > 0 || l.Length > 0 || f.Length > 0;
                if (_hasFacts)
                {
                    _factsPending = true;
                }
            }
        }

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
            }

            FlushRepeatSummary();
            return true;
        }

        /// <summary>
        /// 1.156.45: finish queued log lines, stop the writer thread and join it briefly.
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

            FlushRepeatSummary();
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

        private static string CleanField(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var clean = text.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            if (clean.Length == 0 || string.Equals(clean, "none", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            return clean.Length <= max ? clean : clean.Substring(0, max - 3).TrimEnd() + "...";
        }

        private static string PrepareLine(string line)
        {
            var text = (line ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            if (text.Length == 0)
            {
                return string.Empty;
            }

            text = ReportSanitizer.Sanitize(text);
            return CutLine(text, MaxLineChars);
        }

        /// <summary>
        /// 1.161.79: cut a line that is longer than maxChars at the last word boundary
        /// before the limit, so the viewer never sees part of a word or a number.
        /// A long run with no space near the limit is cut at the limit.
        /// </summary>
        private static string CutLine(string text, int maxChars)
        {
            if (text.Length <= maxChars)
            {
                return text;
            }

            var limit = maxChars - 3;
            var cut = text.Substring(0, limit).TrimEnd();
            var space = cut.LastIndexOf(' ');
            if (space >= limit / 2)
            {
                cut = cut.Substring(0, space).TrimEnd();
            }

            return cut + "...";
        }

        /// <summary>
        /// 1.161.79: the fold count note of a repeated long line is kept whole: the line
        /// is cut first, then the note is added inside the line limit.
        /// </summary>
        private static string RepeatSummary(string lastText, int count)
        {
            var suffix = " (same error repeated " + count.ToString(CultureInfo.InvariantCulture) +
                         " more time" + (count == 1 ? string.Empty : "s") + "; folded)";
            var room = MaxLineChars - suffix.Length;
            if (lastText.Length > room)
            {
                lastText = CutLine(lastText, room);
            }

            return lastText + suffix;
        }

        private static string RepeatKey(string text)
        {
            if (text.Length >= 9 && text[2] == ':' && text[5] == ':' &&
                char.IsDigit(text[0]) && char.IsDigit(text[1]) &&
                char.IsDigit(text[3]) && char.IsDigit(text[4]) &&
                char.IsDigit(text[6]) && char.IsDigit(text[7]) && text[8] == ' ')
            {
                return text.Substring(9).TrimStart();
            }

            return text;
        }

        private byte[] FitLineBytes(string text, int maxBytes)
        {
            var encoding = new UTF8Encoding(false);
            var bytes = encoding.GetBytes(text + "\n");
            if (bytes.Length <= maxBytes)
            {
                return bytes;
            }

            var chars = Math.Max(1, Math.Min(text.Length, maxBytes / 4));
            while (chars > 1)
            {
                bytes = encoding.GetBytes(text.Substring(0, chars) + "...\n");
                if (bytes.Length <= maxBytes)
                {
                    return bytes;
                }

                chars = Math.Max(1, chars - Math.Max(1, chars / 8));
            }

            return encoding.GetBytes("...\n");
        }

        private string BuildFactsLine()
        {
            lock (_factsLock)
            {
                if (!_hasFacts)
                {
                    return null;
                }

                var version = _factVersion.Length > 0 ? _factVersion : "unknown";
                var song = _factSong.Length > 0 ? _factSong : "none";
                var line = _factLine.Length > 0 ? _factLine : "none";
                var fault = _factFault.Length > 0 ? _factFault : "none";
                return "Liftoff Lyrics " + version + " log | Song: " + song +
                       " | Line: " + line + " | Fault: " + fault;
            }
        }

        private bool FactsPending()
        {
            lock (_factsLock)
            {
                return _hasFacts && _factsPending;
            }
        }

        private bool HasFacts()
        {
            lock (_factsLock)
            {
                return _hasFacts;
            }
        }

        private void MarkFactsWritten()
        {
            lock (_factsLock)
            {
                _factsPending = false;
            }
        }

        private void HandleFailure(Exception exception)
        {
            LastError = exception.Message;
            if (_failureLogged)
            {
                return;
            }

            _failureLogged = true;
            var callback = OnError;
            if (callback == null)
            {
                return;
            }

            try
            {
                var line = ReportSanitizer.Sanitize("Log file could not be written (" + LastError +
                                                   "); the game keeps running.")
                    .Replace('\r', ' ').Replace('\n', ' ');
                callback(line);
            }
            catch (Exception)
            {
                // A logger that fails must not stop the game or the log worker.
            }
        }

        private void RotateLocked()
        {
            if (File.Exists(_path))
            {
                var attributes = File.GetAttributes(_path);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                {
                    throw new UnauthorizedAccessException("the log file is read-only");
                }
            }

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

            if (File.Exists(_path))
            {
                File.Move(_path, old);
            }
        }

        private void WriteTextLocked(string text, bool allowFacts)
        {
            var folder = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var lineBytes = FitLineBytes(text, MaxBytes);
            var fileExists = File.Exists(_path);
            var length = fileExists ? new FileInfo(_path).Length : 0L;
            var factsPending = allowFacts && FactsPending();
            var factsWanted = factsPending && (_writtenInFile || length > 0 || _justRotated);
            var header = factsWanted ? BuildFactsLine() : null;
            var headerBytes = header != null ? FitLineBytes(PrepareLine(header), MaxBytes) : null;
            if (fileExists && length + lineBytes.Length + (headerBytes != null ? headerBytes.Length : 0) > MaxBytes)
            {
                RotateLocked();
                _writtenInFile = false;
                _justRotated = true;
                header = HasFacts() ? BuildFactsLine() : null;
                headerBytes = header != null ? FitLineBytes(PrepareLine(header), MaxBytes) : null;
                if (headerBytes != null && headerBytes.Length + lineBytes.Length > MaxBytes)
                {
                    headerBytes = null;
                }
            }

            using (var stream = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.Read))
            {
                if (headerBytes != null)
                {
                    stream.Write(headerBytes, 0, headerBytes.Length);
                }

                stream.Write(lineBytes, 0, lineBytes.Length);
                stream.Flush();
            }

            if (headerBytes != null)
            {
                MarkFactsWritten();
            }

            _writtenInFile = true;
            _justRotated = false;
        }

        private void FlushRepeatSummary()
        {
            lock (_lock)
            {
                if (_repeatCount <= 0 || _lastText.Length == 0)
                {
                    return;
                }

                var count = _repeatCount;
                _repeatCount = 0;
                try
                {
                    var summary = PrepareLine(RepeatSummary(_lastText, count));
                    if (summary.Length > 0)
                    {
                        WriteTextLocked(summary, true);
                    }
                }
                catch (Exception exception)
                {
                    HandleFailure(exception);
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

                    var text = PrepareLine(line);
                    if (text.Length == 0)
                    {
                        return true;
                    }

                    var key = RepeatKey(text);
                    if (_lastKey.Length > 0 && string.Equals(key, _lastKey, StringComparison.Ordinal))
                    {
                        _repeatCount++;
                        FoldedCount++;
                        return true;
                    }

                    if (_repeatCount > 0 && _lastText.Length > 0)
                    {
                        var count = _repeatCount;
                        var summary = PrepareLine(RepeatSummary(_lastText, count));
                        if (summary.Length > 0)
                        {
                            WriteTextLocked(summary, true);
                        }

                        _repeatCount = 0;
                    }

                    WriteTextLocked(text, true);
                    _lastKey = key;
                    _lastText = text;
                    _failureLogged = false;
                    return true;
                }
                catch (Exception exception)
                {
                    HandleFailure(exception);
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
            @"\b[A-Za-z]:[\\/][^""'<>|\r\n;]*[^\s""'<>|\r\n;.]", RegexOptions.Compiled);

        private static readonly Regex UnixHomePath = new Regex(
            @"(?:/Users/|/home/)[^\s""',;<>|]+", RegexOptions.Compiled);

        private static readonly Regex UnixAbsolutePath = new Regex(
            @"(?<=^|[\s""'(=\[])/(?:[^\s""',;<>|/]+(?:\s+[^\s""',;<>|/]+)*/)+[^\s""',;<>|]+", RegexOptions.Compiled);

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

        private static readonly Regex BearerToken = new Regex(
            @"\bBearer\s+[A-Za-z0-9._\-]{4,}", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex GroqKey = new Regex(
            @"\bgsk_[A-Za-z0-9_\-]{6,}", RegexOptions.Compiled);

        private static readonly Regex SecretField = new Regex(
            @"\b(api[_-]?key|groq[_-]?key|token|secret|password|authorization)\s*[:=]\s*[""']?[^\s""',;<>|]{2,}[""']?",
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
            value = UnixAbsolutePath.Replace(value, FileNameOfPath);
            value = UnixHomePath.Replace(value, FileNameOfPath);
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
            value = BearerToken.Replace(value, "Bearer [key]");
            value = GroqKey.Replace(value, "[key]");
            value = SecretField.Replace(value, "$1=[removed]");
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
