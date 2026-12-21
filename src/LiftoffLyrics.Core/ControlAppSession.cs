using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.156.45: remembers when the game was last seen off, so a status file left
    /// from the old session is never shown again after the game restarts.
    /// </summary>
    public sealed class ControlAppConnectionGate
    {
        public double StatusFloorUnix = -1.0;

        public void SawGameAbsent(double unixNow)
        {
            if (StatusFloorUnix < 0.0 || unixNow > StatusFloorUnix)
            {
                StatusFloorUnix = unixNow;
            }
        }

        public bool IsOldSession(ControlStatus status)
        {
            return status != null && StatusFloorUnix >= 0.0 &&
                   status.UpdatedUnix < StatusFloorUnix;
        }
    }

    /// <summary>
    /// One instance of the desktop control app owns a plugin folder. A second copy
    /// gets no lock and shows one plain line. The OS releases the lock if the app dies.
    /// </summary>
    public sealed class ControlAppInstanceLock : IDisposable
    {
        private Mutex _mutex;
        private bool _owner;

        public bool IsOwner
        {
            get { return _owner; }
        }

        public static ControlAppInstanceLock Acquire(string pluginFolder)
        {
            var result = new ControlAppInstanceLock();
            try
            {
                var full = Path.GetFullPath(string.IsNullOrEmpty(pluginFolder) ? "." : pluginFolder)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .ToUpperInvariant();
                ulong hash = 14695981039346656037UL;
                for (var i = 0; i < full.Length; i++)
                {
                    hash ^= full[i];
                    hash *= 1099511628211UL;
                }

                var name = "LiftoffLyricsControl-" + hash.ToString("x16", CultureInfo.InvariantCulture);
                result._mutex = new Mutex(false, name);
                bool taken;
                try
                {
                    taken = result._mutex.WaitOne(0);
                }
                catch (AbandonedMutexException)
                {
                    // The last owner exited or crashed. This copy owns the lock now.
                    taken = true;
                }

                if (taken)
                {
                    result._owner = true;
                }
                else
                {
                    result._mutex.Dispose();
                    result._mutex = null;
                }
            }
            catch (Exception)
            {
                // A missing OS mutex facility must never stop the app from opening.
                result._owner = true;
                if (result._mutex != null)
                {
                    try
                    {
                        result._mutex.Dispose();
                    }
                    catch (Exception)
                    {
                    }

                    result._mutex = null;
                }
            }

            return result;
        }

        public void Dispose()
        {
            if (_mutex == null)
            {
                return;
            }

            try
            {
                if (_owner)
                {
                    _mutex.ReleaseMutex();
                }
            }
            catch (Exception)
            {
            }

            try
            {
                _mutex.Dispose();
            }
            catch (Exception)
            {
            }

            _mutex = null;
            _owner = false;
        }
    }

    /// <summary>
    /// 1.156.45: a small heartbeat in control\app.txt while the app is open.
    /// The plugin uses it to log one plain line when the app closes. A clean exit
    /// deletes the file; a crash leaves a stale timestamp that the plugin removes.
    /// </summary>
    public sealed class ControlAppPresence
    {
        private readonly string _path;
        private bool _active;
        private double _lastTouchUnix;

        public ControlAppPresence(string controlFolder)
        {
            _path = Path.Combine(controlFolder ?? string.Empty, ControlProtocol.PresenceFileName);
        }

        public string PathName
        {
            get { return _path; }
        }

        public void Start(double unixNow)
        {
            try
            {
                var folder = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                File.WriteAllText(_path, "app=" + ControlProtocol.AppVersion + "\n",
                    new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(_path, DateTime.UtcNow);
                _active = true;
                _lastTouchUnix = unixNow;
            }
            catch (Exception)
            {
                _active = false;
            }
        }

        public void Touch(double unixNow)
        {
            if (!_active)
            {
                return;
            }

            if (unixNow >= _lastTouchUnix && unixNow - _lastTouchUnix < 0.75)
            {
                return;
            }

            try
            {
                if (File.Exists(_path))
                {
                    File.SetLastWriteTimeUtc(_path, DateTime.UtcNow);
                }
                else
                {
                    File.WriteAllText(_path, "app=" + ControlProtocol.AppVersion + "\n",
                        new UTF8Encoding(false));
                }

                _lastTouchUnix = unixNow;
            }
            catch (Exception)
            {
            }
        }

        public void Close()
        {
            if (!_active)
            {
                return;
            }

            _active = false;
            try
            {
                if (File.Exists(_path))
                {
                    File.Delete(_path);
                }
            }
            catch (Exception)
            {
            }
        }
    }

    /// <summary>
    /// 1.156.45: writes one command through a flushed temp file and an atomic move.
    /// The optional partial callback is used only by the headless app test mode to
    /// stop after the first half of the file and prove abandoned temps are cleaned.
    /// </summary>
    public static class ControlCommandWriter
    {
        public static string Write(string commandsFolder, ControlCommand command,
            int processId, ref long counter, Action<string> partial = null)
        {
            if (command == null)
            {
                throw new ArgumentNullException("command");
            }

            var inv = CultureInfo.InvariantCulture;
            Directory.CreateDirectory(commandsFolder);
            counter++;
            var stamp = DateTime.UtcNow.Ticks.ToString("D19", inv);
            var baseName = ControlProtocol.CommandBaseName(stamp, processId, counter,
                Guid.NewGuid().ToString("N"));
            var temp = Path.Combine(commandsFolder, baseName + ".tmp");
            var final = Path.Combine(commandsFolder, baseName + ControlProtocol.CommandExtension);
            command.AppVersion = ControlProtocol.AppVersion;
            var text = ControlProtocol.FormatCommand(command);
            var utf8 = new UTF8Encoding(false);
            try
            {
                if (partial == null)
                {
                    File.WriteAllText(temp, text, utf8);
                }
                else
                {
                    var bytes = utf8.GetBytes(text);
                    var half = Math.Max(1, bytes.Length / 2);
                    using (var stream = new FileStream(temp, FileMode.CreateNew,
                        FileAccess.Write, FileShare.None))
                    {
                        stream.Write(bytes, 0, half);
                        stream.Flush(true);
                        partial(temp);
                        stream.Write(bytes, half, bytes.Length - half);
                        stream.Flush(true);
                    }
                }

                File.Move(temp, final);
                return final;
            }
            catch (Exception)
            {
                try
                {
                    if (File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }
                catch (Exception)
                {
                }

                throw;
            }
        }
    }
}
