using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics
{
    /// <summary>
    /// Small file bridge for the desktop control app. It lives under
    /// &lt;plugin folder&gt;\control\. The app drops one .cmd file per action into commands\;
    /// this class polls that folder four times a second, checks each file, applies it once
    /// and deletes it. It writes status.txt as a whole file through a temp file, so the app
    /// never sees a half-written status. A missing or bad file changes nothing.
    /// </summary>
    internal sealed class ControlBridge
    {
        private const double PollSeconds = 0.5;
        // 1.161.83: the same command sent twice within one poll is one press, not two.
        private const double RepeatWindowSeconds = 0.5;
        private const int MaxCommandsPerPoll = 16;
        private readonly string _folder;
        private readonly string _commandsFolder;
        private readonly string _statusPath;
        private readonly string _presencePath;
        private readonly UTF8Encoding _utf8 = new UTF8Encoding(false);
        private readonly HashSet<string> _done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly StringBuilder _statusBuffer = new StringBuilder(1024);
        private readonly object _writeLock = new object();
        private Thread _writerThread;
        private string _pendingStatus;
        private string _writeError;
        private volatile bool _hasWriteError;
        private volatile bool _stopping;
        private double _nextPoll;
        private double _lastTickUnix;
        private readonly DateTime _startedUtc;
        private readonly Func<DateTime> _utcNow;
        private bool _staleCommandLogged;
        private bool _foldersReady;
        private bool _folderErrorLogged;
        private bool _statusErrorLogged;
        private bool _commandErrorLogged;
        private bool _invalidCommandLogged;
        private bool _applyErrorLogged;
        private bool _appWasPresent;
        private bool _appCloseLogged;
        private bool _hasLastCommand;
        private string _lastCommandKey = string.Empty;
        private string _lastCommandSender = string.Empty;
        private DateTime _lastCommandStampUtc;

        public ControlBridge(string pluginFolder, Func<DateTime> utcNow = null)
        {
            var root = string.IsNullOrEmpty(pluginFolder) ? "." : pluginFolder;
            _folder = Path.Combine(root, ControlProtocol.FolderName);
            _commandsFolder = Path.Combine(_folder, ControlProtocol.CommandsFolderName);
            _statusPath = Path.Combine(_folder, ControlProtocol.StatusFileName);
            _presencePath = Path.Combine(_folder, ControlProtocol.PresenceFileName);
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _startedUtc = _utcNow();
        }

        public string ControlFolder
        {
            get { return _folder; }
        }

        /// <summary>The last plain control-file problem, or empty when all is well.</summary>
        public string LastProblem { get; private set; }

        public void Tick(double unixNow, Func<ControlStatus> buildStatus,
            Func<ControlCommand, bool> applyCommand, Action<string> note)
        {
            if (_stopping)
            {
                return;
            }

            // 1.118.0: a wall-clock step back (NTP, resume, manual clock change) resets the
            // cooldown instead of freezing status and commands until the old time returns.
            if (unixNow < _lastTickUnix - PollSeconds * 2.0)
            {
                _nextPoll = 0.0;
            }

            _lastTickUnix = unixNow;
            if (unixNow < _nextPoll)
            {
                return;
            }

            _nextPoll = unixNow + PollSeconds;
            if (!EnsureFolders(note))
            {
                return;
            }

            CleanupPartialCommands();
            CheckAppPresence(note);
            ProcessCommands(applyCommand, note);

            ReportStatusError(note);
            if (buildStatus == null)
            {
                return;
            }

            try
            {
                ControlProtocol.FormatStatus(buildStatus(), _statusBuffer);
                QueueStatus(_statusBuffer.ToString());
            }
            catch (Exception exception)
            {
                NoteStatusError(exception.Message, note);
            }
        }

        /// <summary>
        /// Hand the latest status to the background writer. Only the newest text waits, so a
        /// slow disk never stacks writes or holds the game frame. The file content, order and
        /// atomic replace are the same as a direct write. 1.71.0.
        /// </summary>
        private void QueueStatus(string text)
        {
            lock (_writeLock)
            {
                if (_stopping)
                {
                    return;
                }

                _pendingStatus = text;
                if (_writerThread == null)
                {
                    _writerThread = new Thread(StatusWriterLoop);
                    _writerThread.IsBackground = true;
                    _writerThread.Name = "LiftoffLyrics control status";
                    _writerThread.Start();
                }

                Monitor.Pulse(_writeLock);
            }
        }

        /// <summary>
        /// 1.156.21: stop the status writer thread on plugin shutdown. It writes no
        /// further status and is joined briefly, so no thread lives past the plugin.
        /// </summary>
        public void Dispose()
        {
            Thread thread;
            lock (_writeLock)
            {
                if (_stopping)
                {
                    return;
                }

                _stopping = true;
                _pendingStatus = null;
                Monitor.PulseAll(_writeLock);
                thread = _writerThread;
                _writerThread = null;
            }

            if (thread != null && thread.IsAlive)
            {
                try
                {
                    thread.Join(1000);
                }
                catch (Exception)
                {
                    // A thread that cannot be joined is a background thread and does no more work.
                }
            }
        }

        private void StatusWriterLoop()
        {
            while (!_stopping)
            {
                string text;
                lock (_writeLock)
                {
                    while (_pendingStatus == null && !_stopping)
                    {
                        Monitor.Wait(_writeLock);
                    }

                    if (_stopping)
                    {
                        break;
                    }

                    text = _pendingStatus;
                    _pendingStatus = null;
                }

                try
                {
                    WriteStatus(text);
                }
                catch (Exception exception)
                {
                    lock (_writeLock)
                    {
                        _writeError = exception.Message;
                        _hasWriteError = true;
                    }
                }
            }
        }

        private void ReportStatusError(Action<string> note)
        {
            if (!_hasWriteError)
            {
                return;
            }

            string message;
            lock (_writeLock)
            {
                message = _writeError;
                _writeError = null;
                _hasWriteError = false;
            }

            if (!string.IsNullOrEmpty(message))
            {
                NoteStatusError(message, note);
            }
        }

        private void NoteStatusError(string message, Action<string> note)
        {
            if (_statusErrorLogged)
            {
                return;
            }

            _statusErrorLogged = true;
            LastProblem = "Control status: " + message + ". The other parts keep going.";
            if (note != null)
            {
                note(LastProblem);
            }
        }

        private bool EnsureFolders(Action<string> note)
        {
            if (_foldersReady)
            {
                return true;
            }

            try
            {
                Directory.CreateDirectory(_folder);
                Directory.CreateDirectory(_commandsFolder);
                _foldersReady = true;
                return true;
            }
            catch (Exception exception)
            {
                if (!_folderErrorLogged)
                {
                    _folderErrorLogged = true;
                    LastProblem = "Control folder could not be made: " + exception.Message +
                                  ". The game controls still work.";
                    if (note != null)
                    {
                        note(LastProblem);
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// 1.156.45: remove a command temp file left by an app that died mid-write.
        /// A young temp is left alone so a live app can finish its move; a stale one
        /// cannot belong to a writer and is deleted. A partial .cmd is already ignored.
        /// </summary>
        private void CleanupPartialCommands()
        {
            string[] temps;
            try
            {
                temps = Directory.GetFiles(_commandsFolder, "*.tmp");
            }
            catch (Exception)
            {
                return;
            }

            if (temps == null || temps.Length == 0)
            {
                return;
            }

            var now = _utcNow();
            for (var i = 0; i < temps.Length; i++)
            {
                try
                {
                    var age = (now - File.GetLastWriteTimeUtc(temps[i])).TotalSeconds;
                    if (age >= ControlProtocol.AbandonedTempSeconds)
                    {
                        File.Delete(temps[i]);
                    }
                }
                catch (Exception)
                {
                    // A temp still held by a live writer is tried again next poll.
                }
            }
        }

        /// <summary>
        /// 1.156.45: one plain log line when the app heartbeat disappears. A clean
        /// app exit deletes app.txt; a crash leaves a stale file that is removed here.
        /// The game keeps running in both cases.
        /// </summary>
        private void CheckAppPresence(Action<string> note)
        {
            var present = false;
            try
            {
                if (File.Exists(_presencePath))
                {
                    var age = (_utcNow() - File.GetLastWriteTimeUtc(_presencePath)).TotalSeconds;
                    if (age >= -60.0 && age <= ControlProtocol.AppPresenceStaleSeconds)
                    {
                        present = true;
                    }
                    else if (age > ControlProtocol.AppPresenceStaleSeconds)
                    {
                        try
                        {
                            File.Delete(_presencePath);
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            if (present)
            {
                _appWasPresent = true;
                _appCloseLogged = false;
                return;
            }

            if (_appWasPresent)
            {
                _appWasPresent = false;
                if (!_appCloseLogged)
                {
                    _appCloseLogged = true;
                    LastProblem = ControlProtocol.AppClosedNote;
                    if (note != null)
                    {
                        note(LastProblem);
                    }
                }
            }
        }

        private void ProcessCommands(Func<ControlCommand, bool> applyCommand, Action<string> note)
        {
            if (applyCommand == null)
            {
                return;
            }

            string[] files;
            try
            {
                files = Directory.GetFiles(_commandsFolder, "*" + ControlProtocol.CommandExtension);
            }
            catch (Exception exception)
            {
                if (!_commandErrorLogged)
                {
                    _commandErrorLogged = true;
                    LastProblem = "Control commands could not be read: " + exception.Message + ".";
                    if (note != null)
                    {
                        note(LastProblem);
                    }
                }

                return;
            }

            if (files == null || files.Length == 0)
            {
                return;
            }

            Array.Sort(files, StringComparer.Ordinal);
            if (_done.Count > 512)
            {
                // Keep undeletable paths so a command can never run twice.
                _done.RemoveWhere(p => !File.Exists(p));
            }

            var handled = 0;
            for (var i = 0; i < files.Length && handled < MaxCommandsPerPoll; i++)
            {
                var path = files[i];
                if (_done.Contains(path))
                {
                    continue;
                }

                string raw;
                try
                {
                    var read = FileResilience.ReadText(path, 65536);
                    if (read.State == SafeFileState.Busy || read.State == SafeFileState.Missing)
                    {
                        // The app is writing the file right now. Leave it for the next poll.
                        continue;
                    }

                    if (read.State != SafeFileState.Ok)
                    {
                        NoteInvalidCommand(read.Message, note);
                        DeleteOldInvalid(path);
                        continue;
                    }

                    raw = read.Text;
                }
                catch (IOException)
                {
                    // The app is writing the file right now. Leave it for the next poll.
                    continue;
                }
                catch (UnauthorizedAccessException)
                {
                    continue;
                }
                catch (Exception exception)
                {
                    // 1.156.31: one unreadable command file never stops the other commands
                    // or the frame; the next poll tries the link again.
                    if (!_commandErrorLogged)
                    {
                        _commandErrorLogged = true;
                        LastProblem = "Control command could not be read: " + exception.Message + ".";
                        if (note != null)
                        {
                            note(LastProblem);
                        }
                    }

                    continue;
                }

                ControlCommand command;
                string problem;
                if (!ControlProtocol.TryParseCommand(raw, out command, out problem))
                {
                    NoteInvalidCommand(problem, note);
                    DeleteOldInvalid(path);
                    continue;
                }

                handled++;
                _done.Add(path);
                // 1.118.0: a command left from an earlier game session must not run now.
                var stale = false;
                var stamp = DateTime.MinValue;
                var hasStamp = false;
                try
                {
                    // 1.121.0: after a backward wall-clock step, a new command is recent in
                    // current time even when its timestamp is before the old start time.
                    stamp = File.GetLastWriteTimeUtc(path);
                    hasStamp = true;
                    stale = stamp < _startedUtc.AddSeconds(-2.0) &&
                            stamp < _utcNow().AddSeconds(-2.0);
                }
                catch (Exception)
                {
                }

                if (stale)
                {
                    if (!_staleCommandLogged)
                    {
                        _staleCommandLogged = true;
                        LastProblem = "Control command ignored: it was left from an earlier session.";
                        if (note != null)
                        {
                            note(LastProblem);
                        }
                    }

                    try
                    {
                        File.Delete(path);
                        _done.Remove(path);
                    }
                    catch (Exception)
                    {
                    }

                    continue;
                }

                // 1.161.83: a fast double click or a repeated send from one app instance
                // writes two identical command files. Run the first and drop the copy.
                var commandKey = CommandKey(command);
                var sender = CommandSender(path);
                if (hasStamp && IsRepeatCommand(commandKey, sender, stamp))
                {
                    try
                    {
                        File.Delete(path);
                        _done.Remove(path);
                    }
                    catch (Exception)
                    {
                        // The path stays in _done, so the copy still never runs.
                    }

                    continue;
                }

                var rejected = false;
                var applyThrew = false;
                try
                {
                    if (!applyCommand(command))
                    {
                        rejected = true;
                        if (!_applyErrorLogged)
                        {
                            _applyErrorLogged = true;
                            LastProblem = "Control command '" + command.Action +
                                          "' was ignored: the value or action is not valid.";
                            if (note != null)
                            {
                                note(LastProblem);
                            }
                        }
                    }
                    else
                    {
                        _applyErrorLogged = false;
                    }
                }
                catch (Exception exception)
                {
                    // 1.156.31: a fault in the link is caught here, logged once, and the next
                    // command still runs. The fault path does not write a backup file.
                    rejected = true;
                    applyThrew = true;
                    if (!_applyErrorLogged)
                    {
                        _applyErrorLogged = true;
                        LastProblem = "Control command '" + command.Action + "' failed: " + exception.Message + ".";
                        if (note != null)
                        {
                            note(LastProblem);
                        }
                    }
                }

                if (hasStamp)
                {
                    _lastCommandKey = commandKey;
                    _lastCommandSender = sender;
                    _lastCommandStampUtc = stamp;
                    _hasLastCommand = true;
                }

                try
                {
                    if (rejected && !applyThrew)
                    {
                        FileResilience.BackupBad(path);
                    }

                    File.Delete(path);
                    _done.Remove(path);
                }
                catch (Exception)
                {
                    // The path stays in _done, so a file that cannot be deleted never repeats
                    // a command. The game stays smooth.
                }
            }
        }

        private bool IsRepeatCommand(string key, string sender, DateTime stamp)
        {
            if (!_hasLastCommand || string.IsNullOrEmpty(sender) ||
                !string.Equals(sender, _lastCommandSender, StringComparison.Ordinal) ||
                !string.Equals(key, _lastCommandKey, StringComparison.Ordinal))
            {
                return false;
            }

            var seconds = (stamp - _lastCommandStampUtc).TotalSeconds;
            return seconds >= 0.0 && seconds <= RepeatWindowSeconds;
        }

        private static string CommandKey(ControlCommand command)
        {
            return (command.Action ?? string.Empty) + "\n" + (command.Key ?? string.Empty) + "\n" +
                   (command.Value ?? string.Empty) + "\n" + (command.AppVersion ?? string.Empty);
        }

        /// <summary>The app instance id in cmd-&lt;stamp&gt;-&lt;pid&gt;-&lt;counter&gt;-&lt;unique&gt;.cmd.</summary>
        private static string CommandSender(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path ?? string.Empty);
            var parts = name.Split('-');
            return parts.Length >= 5 ? parts[2] : string.Empty;
        }

        private void NoteInvalidCommand(string problem, Action<string> note)
        {
            if (_invalidCommandLogged)
            {
                return;
            }

            _invalidCommandLogged = true;
            LastProblem = "Control command ignored: " + problem +
                          ". The file is old or bad; it is removed after 10 s.";
            if (note != null)
            {
                note(LastProblem);
            }
        }

        private static void DeleteOldInvalid(string path)
        {
            try
            {
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < TimeSpan.FromSeconds(10.0))
                {
                    return;
                }

                FileResilience.BackupBad(path);
                File.Delete(path);
            }
            catch (Exception)
            {
                // A file that cannot be removed must not stop the poll.
            }
        }

        private void WriteStatus(string text)
        {
            if (File.Exists(_statusPath))
            {
                var old = FileResilience.ReadText(_statusPath, 65536);
                if (old.State == SafeFileState.Corrupt || old.State == SafeFileState.Empty)
                {
                    var backup = FileResilience.BackupBad(_statusPath);
                    if (string.IsNullOrEmpty(backup))
                    {
                        throw new IOException("the corrupt status file could not be backed up");
                    }
                }

                if (FileResilience.IsReadOnly(_statusPath))
                {
                    throw new IOException("status file is read-only");
                }
            }

            var temp = _statusPath + ".tmp";
            var bytes = _utf8.GetBytes(text ?? string.Empty);
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (!File.Exists(_statusPath))
            {
                File.Move(temp, _statusPath);
                return;
            }

            try
            {
                File.Replace(temp, _statusPath, null);
            }
            catch (Exception)
            {
                File.Copy(temp, _statusPath, true);
                try
                {
                    File.Delete(temp);
                }
                catch (Exception)
                {
                    // The next status write overwrites the temp file.
                }
            }
        }
    }
}
