using System;
using BepInEx.Logging;
using LiftoffLyrics.Core;

namespace LiftoffLyrics
{
    /// <summary>
    /// One place for every log line the mod writes. Every message gets the same prefix, so a
    /// run can be checked with a single grep.
    /// </summary>
    internal static class ModLog
    {
        public const string Prefix = LiftoffLyrics.Core.LogPrefix.Value;
        public const string FileName = "LiftoffLyrics.log";

        private static RotatingLogFile _file;
        private static ManualLogSource _source;
        private static string _factVersion = string.Empty;
        private static string _factSong = string.Empty;
        private static string _factLine = string.Empty;
        private static string _factFault = string.Empty;

        /// <summary>1.156.18: set while the short diagnostic session is on.</summary>
        public static bool Diagnostic { get; set; }

        /// <summary>1.156.18: one capped log file with one old copy, beside the reports.</summary>
        public static void SetLogFile(string pluginFolder)
        {
            try
            {
                var previous = _file;
                _file = null;
                if (previous != null)
                {
                    try
                    {
                        previous.Shutdown(1500);
                    }
                    catch (Exception)
                    {
                        // An old log worker that cannot stop must not stop startup.
                    }
                }

                if (string.IsNullOrEmpty(pluginFolder))
                {
                    return;
                }

                _file = new RotatingLogFile(
                    System.IO.Path.Combine(pluginFolder, "logs", FileName),
                    RotatingLogFile.DefaultMaxBytes);
                _file.SetContext(_factVersion, _factSong, _factLine, _factFault);
                _file.OnError = delegate(string line)
                {
                    // 1.156.39: one plain line in the BepInEx log when the log file is
                    // locked, read-only or on a full disk. The game keeps playing.
                    try
                    {
                        var log = _source;
                        if (log != null)
                        {
                            log.Log(LogLevel.Warning, WithPrefix(line));
                        }
                    }
                    catch (Exception)
                    {
                    }
                };
                BackgroundFileWriter.OnError = delegate(string line)
                {
                    try
                    {
                        var log = _source;
                        if (log != null)
                        {
                            log.Log(LogLevel.Warning, WithPrefix(line));
                        }
                    }
                    catch (Exception)
                    {
                    }
                };
            }
            catch (Exception)
            {
                _file = null;
            }
        }

        /// <summary>
        /// 1.156.45: write the last queued log lines and stop the log writer on unload, so
        /// no background thread or open log handle stays alive after the plugin.
        /// </summary>
        public static void Close()
        {
            var sink = _file;
            _file = null;
            if (sink != null)
            {
                try
                {
                    sink.Shutdown(1500);
                }
                catch (Exception)
                {
                    // A log worker that cannot stop must not stop shutdown.
                }
            }
        }

        public static void SetFacts(string version, string song, string line, string fault)
        {
            _factVersion = version ?? string.Empty;
            _factSong = song ?? string.Empty;
            _factLine = line ?? string.Empty;
            _factFault = fault ?? string.Empty;
            ApplyFacts();
        }

        public static void SetSong(string song)
        {
            _factSong = song ?? string.Empty;
            ApplyFacts();
        }

        public static void SetLine(string line)
        {
            _factLine = line ?? string.Empty;
            ApplyFacts();
        }

        private static void ApplyFacts()
        {
            var sink = _file;
            if (sink != null)
            {
                try
                {
                    sink.SetContext(_factVersion, _factSong, _factLine, _factFault);
                }
                catch (Exception)
                {
                    // Facts must never stop the game.
                }
            }
        }

        private static string WithPrefix(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return Prefix;
            }

            return text.StartsWith(Prefix, StringComparison.Ordinal)
                ? text
                : Prefix + text;
        }

        public static void Info(this ManualLogSource log, string text)
        {
            Write(log, LogLevel.Info, text);
        }

        public static void Warn(this ManualLogSource log, string text)
        {
            Write(log, LogLevel.Warning, text);
        }

        public static void Error(this ManualLogSource log, string text)
        {
            Write(log, LogLevel.Error, text);
        }

        private static void Write(ManualLogSource log, LogLevel level, string text)
        {
            var prefixed = WithPrefix(text);
            try
            {
                if (log != null)
                {
                    _source = log;
                }

                if (level == LogLevel.Info && !LogPolicy.InfoAllowed(prefixed, Diagnostic))
                {
                    return;
                }

                var clean = ReportSanitizer.Sanitize(prefixed);
                if (level == LogLevel.Warning || level == LogLevel.Error)
                {
                    _factFault = clean;
                    ApplyFacts();
                }

                if (log != null)
                {
                    log.Log(level, clean);
                }

                var sink = _file;
                if (sink != null)
                {
                    sink.QueueWrite(DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) +
                               " " + level + ": " + clean);
                }
            }
            catch (Exception)
            {
                // A log line never stops the game or another part.
            }
        }
    }
}