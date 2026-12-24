using System;
using System.IO;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.16: the size and write time of one file. A missing file is its own stamp.
    /// The plugin auto refresh and the companion auto AI both use it.
    /// </summary>
    public struct FileStamp
    {
        public bool Exists;
        public long Length;
        public long WriteTicks;
    }

    public static class AutoRefreshFiles
    {
        /// <summary>Read a file stamp. A missing, bad or busy file is simply "not there".</summary>
        public static FileStamp Stamp(string path)
        {
            var stamp = new FileStamp();
            if (string.IsNullOrEmpty(path))
            {
                return stamp;
            }

            try
            {
                var info = new FileInfo(path);
                if (!info.Exists)
                {
                    return stamp;
                }

                stamp.Exists = true;
                stamp.Length = info.Length;
                stamp.WriteTicks = info.LastWriteTimeUtc.Ticks;
            }
            catch (Exception)
            {
                return new FileStamp();
            }

            return stamp;
        }

        public static bool Same(FileStamp left, FileStamp right)
        {
            if (left.Exists != right.Exists)
            {
                return false;
            }

            if (!left.Exists)
            {
                return true;
            }

            return left.Length == right.Length && left.WriteTicks == right.WriteTicks;
        }

        /// <summary>One plain line, with no break and a short cap. Used for log lines.</summary>
        public static string OneLine(string text, int max)
        {
            var one = (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            while (one.IndexOf("  ", StringComparison.Ordinal) >= 0)
            {
                one = one.Replace("  ", " ");
            }

            if (max > 0 && one.Length > max)
            {
                one = one.Substring(0, max).TrimEnd() + "...";
            }

            return one;
        }
    }

    /// <summary>
    /// 1.161.16: "add AI emphasis automatically" companion option.
    /// The option is off by default. It works once for each song state (lyric file
    /// and stamp), so the same song twice in a row with no change does no work.
    /// A song that already has a saved AI emphasis file needs no new call.
    /// </summary>
    public sealed class AutoAiGate
    {
        private bool _wasOn;
        private bool _hasAttempt;
        private string _lastPath = string.Empty;
        private FileStamp _lastStamp;

        public void ObserveOff()
        {
            _wasOn = false;
            _hasAttempt = false;
            _lastPath = string.Empty;
            _lastStamp = new FileStamp();
        }

        public bool ShouldRun(string lyricPath, FileStamp stamp, bool aiEmphasisOn,
            bool autoOn, bool savedAiMarks)
        {
            if (!aiEmphasisOn || !autoOn)
            {
                ObserveOff();
                return false;
            }

            if (string.IsNullOrEmpty(lyricPath) || !stamp.Exists)
            {
                _wasOn = true;
                return false;
            }

            if (!_wasOn)
            {
                _wasOn = true;
                _hasAttempt = false;
            }

            if (savedAiMarks)
            {
                _lastPath = lyricPath;
                _lastStamp = stamp;
                _hasAttempt = true;
                return false;
            }

            if (_hasAttempt &&
                string.Equals(lyricPath, _lastPath, StringComparison.OrdinalIgnoreCase) &&
                AutoRefreshFiles.Same(stamp, _lastStamp))
            {
                return false;
            }

            _lastPath = lyricPath;
            _lastStamp = stamp;
            _hasAttempt = true;
            return true;
        }
    }

    /// <summary>Plain lines and start command for the companion auto AI path.</summary>
    public static class AutoAiPlan
    {
        public const string LogPrefix = "AI emphasis auto: ";
        public const string RunKeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        public const string RunValueName = "LiftoffLyricsControl";

        /// <summary>One plain log line for any auto AI result or failure. Never holds a key.</summary>
        public static string LogLine(string message)
        {
            var one = AutoRefreshFiles.OneLine(message, 200);
            if (one.Length == 0)
            {
                one = "no result; rule-based emphasis is used.";
            }

            return LogPrefix + one;
        }

        /// <summary>The Windows start command that opens the app in the background.</summary>
        public static string BuildStartCommand(string exePath)
        {
            var path = (exePath ?? string.Empty).Trim();
            if (path.Length == 0)
            {
                return string.Empty;
            }

            return "\"" + path + "\" --background";
        }
    }
}
