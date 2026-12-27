using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Where a per-song timing shift is kept. Small, so tests can use a plain file.</summary>
    public interface INudgeStore
    {
        double Get(string artist, string title);

        void Set(string artist, string title, double seconds);

        void Clear(string artist, string title);
    }

    /// <summary>
    /// 1.116.0: optional length-aware store used by NudgeFile. Old stores and test doubles
    /// keep working through the three song-only methods above.
    /// </summary>
    public interface IRecordingNudgeStore : INudgeStore
    {
        double Get(string artist, string title, double audioLength);

        void Set(string artist, string title, double audioLength, double seconds);

        void Clear(string artist, string title, double audioLength);

        bool HasRecording(string artist, string title, double audioLength);
    }

    /// <summary>Length-aware access that falls back to the old song-only methods.</summary>
    public static class RecordingOffsets
    {
        public static double Get(INudgeStore store, string artist, string title, double audioLength)
        {
            if (store == null)
            {
                return 0.0;
            }

            var recording = store as IRecordingNudgeStore;
            return recording != null
                ? recording.Get(artist, title, audioLength)
                : store.Get(artist, title);
        }

        public static void Set(INudgeStore store, string artist, string title, double audioLength,
            double seconds)
        {
            if (store == null)
            {
                return;
            }

            var recording = store as IRecordingNudgeStore;
            if (recording != null)
            {
                recording.Set(artist, title, audioLength, seconds);
            }
            else
            {
                store.Set(artist, title, seconds);
            }
        }

        public static void Clear(INudgeStore store, string artist, string title, double audioLength)
        {
            if (store == null)
            {
                return;
            }

            var recording = store as IRecordingNudgeStore;
            if (recording != null)
            {
                recording.Clear(artist, title, audioLength);
            }
            else
            {
                store.Clear(artist, title);
            }
        }

        public static bool HasRecording(INudgeStore store, string artist, string title,
            double audioLength)
        {
            var recording = store as IRecordingNudgeStore;
            return recording != null && recording.HasRecording(artist, title, audioLength);
        }
    }

    /// <summary>A store that forgets everything at exit. Used when saving is turned off.</summary>
    public sealed class EmptyNudgeStore : INudgeStore
    {
        public double Get(string artist, string title)
        {
            return 0.0;
        }

        public void Set(string artist, string title, double seconds)
        {
        }

        public void Clear(string artist, string title)
        {
        }
    }

    /// <summary>
    /// The per-song timing shift, in one small text file next to the plugin. A lyric file
    /// often fits a different recording of the same song, so a nudge he makes once must
    /// still be there the next time that song plays.
    /// The key is the cleaned artist and title, so a YouTube title with the noise words and
    /// the same song from Spotify are the same song here.
    /// A missing, empty, corrupt or read-only file gives the default 0.0 s and one plain
    /// line. A corrupt file is kept as name.bad-&lt;time&gt; before it is replaced. 1.89.0.
    /// </summary>
    public sealed class NudgeFile : IRecordingNudgeStore
    {
        public const string FileName = "LyricOffsets.txt";
        // 1.125.0 format marker. Files from 1.122.0 and earlier and files from 1.123.0
        // and 1.124.0 share the same unmarked layout and cannot be told apart safely,
        // so values are never flipped. The marker makes future saves unmistakable.
        public const string FormatMarker = "# format 2: Positive = words later.";
        // 1.114.0: align can save an intro-sized offset (up to 600 s). A single
        // nudge command stays within its own 10 s step limit.
        public const double MaxOffsetSeconds = IntroAlign.MaxOffsetSeconds;
        private const int MaxLines = 400;
        private readonly Dictionary<string, double> _values = new Dictionary<string, double>(StringComparer.Ordinal);
        // 1.138.0: keys whose last write did not reach the file. Memory keeps the value
        // for the session, but status and report must not call it saved.
        private readonly HashSet<string> _unsaved = new HashSet<string>(StringComparer.Ordinal);
        private readonly string _path;
        private readonly Action<string> _log;
        private bool _saveWarned;
        private bool _capNoted;
        private bool _hasGoodLoad;
        private bool _reloadWarned;
        private bool _hasSignature;
        private bool _signatureExists;
        private DateTime _signatureWriteUtc;
        private long _signatureLength;
        private FileInfo _signatureInfo;

        public NudgeFile(string path)
            : this(path, null)
        {
        }

        public NudgeFile(string path, Action<string> log)
        {
            _path = path;
            _log = log;
            LastSaveOk = true;
            Load();
        }

        public string PathName
        {
            get { return _path; }
        }

        public int Count
        {
            get { return _values.Count; }
        }

        /// <summary>The last plain line about the file, or empty when the file was good.</summary>
        public string LastMessage { get; private set; }

        /// <summary>True when the file was missing, empty or corrupt and defaults are in use.</summary>
        public bool UsedDefault { get; private set; }

        /// <summary>True when the last Set, Clear or Save wrote the file, or had nothing to write.</summary>
        public bool LastSaveOk { get; private set; }

        /// <summary>1.125.0: true when non-empty entries were read from a file with no format marker.</summary>
        public bool LegacyFormatNotice { get; private set; }

        /// <summary>Read the file, if there is one. A broken line is skipped, not fatal.</summary>
        public int Load()
        {
            return LoadInternal(false);
        }

        private int LoadInternal(bool reload)
        {
            var keepLastGood = reload && _hasGoodLoad;
            var oldValues = keepLastGood ? new Dictionary<string, double>(_values) : null;
            var oldUnsaved = keepLastGood ? new HashSet<string>(_unsaved) : null;
            var oldUsedDefault = UsedDefault;
            var oldLastMessage = LastMessage;
            var oldLegacy = LegacyFormatNotice;
            var oldCapNoted = _capNoted;
            _values.Clear();
            _unsaved.Clear();
            _capNoted = false;
            LastMessage = string.Empty;
            UsedDefault = false;
            LegacyFormatNotice = false;
            var retry = false;
            try
            {
                if (string.IsNullOrEmpty(_path))
                {
                    _hasGoodLoad = false;
                    Note("Timing: LyricOffsets.txt path is empty; offsets default to 0.0 s.");
                    UsedDefault = true;
                    return 0;
                }

                var read = FileResilience.ReadText(_path);
                if (read.State == SafeFileState.Missing)
                {
                    _hasGoodLoad = false;
                    Note("Timing: LyricOffsets.txt not found; offsets default to 0.0 s.");
                    UsedDefault = true;
                    return 0;
                }

                if (read.State == SafeFileState.Busy || read.State == SafeFileState.Unreadable)
                {
                    retry = true;
                    if (keepLastGood)
                    {
                        RestoreOld(oldValues, oldUnsaved, oldUsedDefault, oldLastMessage, oldLegacy, oldCapNoted);
                        return KeepLastGood("Timing: LyricOffsets.txt is busy or locked; saved offsets are kept and loading will retry.");
                    }

                    _hasGoodLoad = false;
                    UsedDefault = true;
                    if (!_reloadWarned)
                    {
                        _reloadWarned = true;
                        Note("Timing: LyricOffsets.txt could not be read (" + read.Message +
                             "); offsets default to 0.0 s. Loading will retry.");
                    }
                    else
                    {
                        LastMessage = "Timing: LyricOffsets.txt could not be read; offsets default to 0.0 s. Loading will retry.";
                    }

                    return 0;
                }

                if (read.State == SafeFileState.Empty)
                {
                    if (keepLastGood)
                    {
                        retry = true;
                        RestoreOld(oldValues, oldUnsaved, oldUsedDefault, oldLastMessage, oldLegacy, oldCapNoted);
                        return KeepLastGood("Timing: LyricOffsets.txt is being written; saved offsets are kept and loading will retry.");
                    }

                    _hasGoodLoad = false;
                    Quarantine("Timing: LyricOffsets.txt is empty; offsets default to 0.0 s.");
                    return 0;
                }

                if (read.State != SafeFileState.Ok)
                {
                    if (keepLastGood)
                    {
                        retry = true;
                        RestoreOld(oldValues, oldUnsaved, oldUsedDefault, oldLastMessage, oldLegacy, oldCapNoted);
                        return KeepLastGood("Timing: LyricOffsets.txt is being written; saved offsets are kept and loading will retry.");
                    }

                    _hasGoodLoad = false;
                    Quarantine("Timing: LyricOffsets.txt is corrupt (" + read.Message +
                               "); offsets default to 0.0 s.");
                    return 0;
                }

                var lines = read.Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                var badLines = 0;
                var validLines = 0;
                var firstBad = string.Empty;
                var hasMarker = false;
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].Trim();
                    if (line.Length == 0 || line[0] == '#')
                    {
                        if (line == FormatMarker)
                        {
                            hasMarker = true;
                        }

                        continue;
                    }

                    var tab = line.IndexOf('\t');
                    if (tab <= 0 || tab >= line.Length - 1)
                    {
                        badLines++;
                        if (firstBad.Length == 0)
                        {
                            firstBad = "line " + (i + 1).ToString(CultureInfo.InvariantCulture) +
                                       " has no tab";
                        }

                        continue;
                    }

                    var key = TitleClean.StoredKey(line.Substring(0, tab));
                    double seconds;
                    if (!double.TryParse(line.Substring(tab + 1).Trim(), NumberStyles.Float,
                            CultureInfo.InvariantCulture, out seconds) ||
                        double.IsNaN(seconds) || double.IsInfinity(seconds))
                    {
                        badLines++;
                        if (firstBad.Length == 0)
                        {
                            firstBad = "line " + (i + 1).ToString(CultureInfo.InvariantCulture) +
                                       " is not a number";
                        }

                        continue;
                    }

                    if (key.Length == 0)
                    {
                        badLines++;
                        if (firstBad.Length == 0)
                        {
                            firstBad = "line " + (i + 1).ToString(CultureInfo.InvariantCulture) +
                                       " has no song key";
                        }

                        continue;
                    }

                    if (Math.Abs(seconds) > MaxOffsetSeconds)
                    {
                        badLines++;
                        if (firstBad.Length == 0)
                        {
                            firstBad = "line " + (i + 1).ToString(CultureInfo.InvariantCulture) +
                                       " is out of range; 0.0 s default used";
                        }

                        continue;
                    }

                    if (Math.Abs(seconds) < 0.005)
                    {
                        // A later zero line clears an earlier copy of the same key.
                        _values.Remove(key);
                        continue;
                    }

                    _values[key] = seconds;
                    validLines++;
                }

                var cutShort = !read.Text.EndsWith("\n", StringComparison.Ordinal) &&
                               !read.Text.EndsWith("\r", StringComparison.Ordinal);
                if (keepLastGood && badLines > 0 && (validLines > 0 || cutShort))
                {
                    retry = true;
                    RestoreOld(oldValues, oldUnsaved, oldUsedDefault, oldLastMessage, oldLegacy, oldCapNoted);
                    return KeepLastGood("Timing: LyricOffsets.txt is incomplete; saved offsets are kept and loading will retry.");
                }

                if (badLines > 0)
                {
                    var backup = FileResilience.BackupBad(_path);
                    var kept = string.IsNullOrEmpty(backup)
                        ? "the old file could not be copied"
                        : "the old file is kept as " + Path.GetFileName(backup);
                    if (validLines == 0)
                    {
                        TryRemove();
                        Note("Timing: LyricOffsets.txt has bad data (" + firstBad +
                             "); offsets default to 0.0 s. " + kept + ".");
                        UsedDefault = true;
                        _hasGoodLoad = false;
                    }
                    else
                    {
                        // Rewrite the good lines now. Keeping them only in memory lost them on exit.
                        Save();
                        Note("Timing: LyricOffsets.txt has bad data (" + firstBad +
                             "); good lines are kept. " + kept + ".");
                    }
                }
                else if (validLines == 0)
                {
                    Note("Timing: LyricOffsets.txt has no saved offsets; offsets default to 0.0 s.");
                    UsedDefault = true;
                }

                LegacyFormatNotice = !hasMarker && _values.Count > 0;
                _hasGoodLoad = true;
                _reloadWarned = false;
            }
            catch (Exception exception)
            {
                if (keepLastGood)
                {
                    retry = true;
                    RestoreOld(oldValues, oldUnsaved, oldUsedDefault, oldLastMessage, oldLegacy, oldCapNoted);
                    return KeepLastGood("Timing: LyricOffsets.txt could not be read; saved offsets are kept and loading will retry.");
                }

                _hasGoodLoad = false;
                Note("Timing: LyricOffsets.txt could not be read (" + exception.Message +
                     "); offsets default to 0.0 s.");
                UsedDefault = true;
            }
            finally
            {
                if (!retry)
                {
                    RememberSignature();
                }
            }

            return _values.Count;
        }

        private void RestoreOld(Dictionary<string, double> oldValues, HashSet<string> oldUnsaved,
            bool oldUsedDefault, string oldLastMessage, bool oldLegacy, bool oldCapNoted)
        {
            _values.Clear();
            if (oldValues != null)
            {
                foreach (var pair in oldValues)
                {
                    _values[pair.Key] = pair.Value;
                }
            }

            _unsaved.Clear();
            if (oldUnsaved != null)
            {
                foreach (var key in oldUnsaved)
                {
                    _unsaved.Add(key);
                }
            }

            UsedDefault = oldUsedDefault;
            LastMessage = oldLastMessage;
            LegacyFormatNotice = oldLegacy;
            _capNoted = oldCapNoted;
        }

        private int KeepLastGood(string message)
        {
            if (!_reloadWarned)
            {
                _reloadWarned = true;
                Note(message);
            }
            else
            {
                LastMessage = message;
            }

            return _values.Count;
        }

        /// <summary>
        /// 1.102.0: reload only when the file changed on disk. A failed save leaves the
        /// session values alone; a fixed or newly written file is picked up without a restart.
        /// </summary>
        public bool ReloadIfChanged()
        {
            if (string.IsNullOrEmpty(_path))
            {
                return false;
            }

            bool exists;
            DateTime write;
            long length;
            if (!ReadSignature(out exists, out write, out length))
            {
                return false;
            }

            if (_hasSignature && exists == _signatureExists &&
                (!exists || (write == _signatureWriteUtc && length == _signatureLength)))
            {
                return false;
            }

            LoadInternal(true);
            return true;
        }

        private void RememberSignature()
        {
            bool exists;
            DateTime write;
            long length;
            if (ReadSignature(out exists, out write, out length))
            {
                _hasSignature = true;
                _signatureExists = exists;
                _signatureWriteUtc = write;
                _signatureLength = length;
            }
        }

        private bool ReadSignature(out bool exists, out DateTime write, out long length)
        {
            exists = false;
            write = DateTime.MinValue;
            length = 0;
            try
            {
                // 1.161.5: refresh one FileInfo instead of making a new one on every 1 s check.
                var info = _signatureInfo;
                if (info == null)
                {
                    info = new FileInfo(_path);
                    _signatureInfo = info;
                }
                else
                {
                    info.Refresh();
                }

                if (!info.Exists)
                {
                    return true;
                }

                exists = true;
                write = info.LastWriteTimeUtc;
                length = info.Length;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public double Get(string artist, string title)
        {
            double seconds;
            return _values.TryGetValue(TitleClean.Key(artist, title), out seconds) ? seconds : 0.0;
        }

        /// <summary>
        /// 1.116.0: prefer this recording's saved offset; fall back to the old song-only line.
        /// </summary>
        public double Get(string artist, string title, double audioLength)
        {
            var song = OffsetKey.Song(artist, title);
            if (song.Length == 0)
            {
                return 0.0;
            }

            double seconds;
            var recording = OffsetKey.Recording(artist, title, audioLength);
            if (recording.Length > 0 && recording != song &&
                _values.TryGetValue(recording, out seconds))
            {
                return seconds;
            }

            return _values.TryGetValue(song, out seconds) ? seconds : 0.0;
        }

        public void Set(string artist, string title, double seconds)
        {
            SetKey(TitleClean.Key(artist, title), null, seconds);
        }

        public void Set(string artist, string title, double audioLength, double seconds)
        {
            SetKey(OffsetKey.Recording(artist, title, audioLength),
                OffsetKey.Song(artist, title), seconds);
        }

        private void SetKey(string key, string fallback, double seconds)
        {
            LastSaveOk = true;
            if (key.Length == 0)
            {
                return;
            }

            if (double.IsNaN(seconds) || double.IsInfinity(seconds))
            {
                return;
            }

            if (seconds > MaxOffsetSeconds)
            {
                seconds = MaxOffsetSeconds;
            }
            else if (seconds < -MaxOffsetSeconds)
            {
                seconds = -MaxOffsetSeconds;
            }

            if (Math.Abs(seconds) < 0.005)
            {
                // 1.116.0: going back to 0.0 s also removes the old song-only fallback;
                // otherwise that older line would come back on the next play.
                var changed = _values.Remove(key);
                var fallbackChanged = false;
                if (!string.IsNullOrEmpty(fallback) && fallback != key && _values.Remove(fallback))
                {
                    fallbackChanged = true;
                    changed = true;
                }

                var dirty = _unsaved.Contains(key) ||
                            (!string.IsNullOrEmpty(fallback) && fallback != key &&
                             _unsaved.Contains(fallback));
                if ((changed || dirty) && !Save())
                {
                    _unsaved.Add(key);
                    if (fallbackChanged ||
                        (!string.IsNullOrEmpty(fallback) && fallback != key))
                    {
                        _unsaved.Add(fallback);
                    }
                }

                return;
            }

            var evicted = string.Empty;
            var evictedValue = 0.0;
            if (!_values.ContainsKey(key) && _values.Count >= MaxLines)
            {
                foreach (var existing in _values.Keys)
                {
                    evicted = existing;
                    break;
                }

                if (evicted.Length > 0)
                {
                    evictedValue = _values[evicted];
                    _values.Remove(evicted);
                    if (!_capNoted)
                    {
                        _capNoted = true;
                        Note("Timing: LyricOffsets.txt keeps up to " + MaxLines +
                             " entries; one old entry was removed.");
                    }
                }
            }

            _values[key] = Math.Round(seconds, 2);
            if (!Save())
            {
                _unsaved.Add(key);
                if (evicted.Length > 0)
                {
                    _values[evicted] = evictedValue;
                    _unsaved.Add(evicted);
                }
            }
        }

        public void Clear(string artist, string title)
        {
            LastSaveOk = true;
            var key = TitleClean.Key(artist, title);
            if (key.Length == 0)
            {
                return;
            }

            // Clearing a whole song removes its old song key and every recording key for it,
            // so no stale offset for that song stays in LyricOffsets.txt.
            var touched = new HashSet<string>(StringComparer.Ordinal);
            var dirty = _unsaved.Contains(key);
            if (dirty || _values.Remove(key))
            {
                touched.Add(key);
            }

            var prefix = key + "|";
            var remove = new List<string>();
            foreach (var existing in _values.Keys)
            {
                if (existing.StartsWith(prefix, StringComparison.Ordinal))
                {
                    remove.Add(existing);
                }
            }

            for (var i = 0; i < remove.Count; i++)
            {
                _values.Remove(remove[i]);
                touched.Add(remove[i]);
            }

            foreach (var unsaved in _unsaved)
            {
                if (unsaved.StartsWith(prefix, StringComparison.Ordinal))
                {
                    touched.Add(unsaved);
                }
            }

            if (touched.Count > 0 && !Save())
            {
                foreach (var touchedKey in touched)
                {
                    _unsaved.Add(touchedKey);
                }

                LastSaveOk = false;
            }
        }

        /// <summary>
        /// 1.116.0: clear this recording's key and the old song-only fallback, so Numpad 9
        /// and Reset leave this audio raw. Other recordings of the same song keep their own
        /// saved offsets. With no usable length, every saved key for the song is cleared.
        /// </summary>
        public void Clear(string artist, string title, double audioLength)
        {
            LastSaveOk = true;
            var song = OffsetKey.Song(artist, title);
            if (song.Length == 0)
            {
                return;
            }

            var touched = new HashSet<string>(StringComparer.Ordinal);
            var removed = new List<string>();
            if (OffsetKey.HasLength(audioLength))
            {
                var recording = OffsetKey.Recording(artist, title, audioLength);
                if (recording.Length > 0 && recording != song)
                {
                    if (_values.Remove(song))
                    {
                        removed.Add(song);
                    }

                    if (_values.Remove(recording))
                    {
                        removed.Add(recording);
                    }

                    if (_unsaved.Contains(song))
                    {
                        touched.Add(song);
                    }

                    if (_unsaved.Contains(recording))
                    {
                        touched.Add(recording);
                    }
                }
                else
                {
                    if (_values.Remove(song))
                    {
                        removed.Add(song);
                    }

                    if (_unsaved.Contains(song))
                    {
                        touched.Add(song);
                    }
                }
            }
            else
            {
                if (_values.Remove(song))
                {
                    removed.Add(song);
                }

                if (_unsaved.Contains(song))
                {
                    touched.Add(song);
                }

                var prefix = song + "|";
                var remove = new List<string>();
                foreach (var key in _values.Keys)
                {
                    if (key.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        remove.Add(key);
                    }
                }

                for (var i = 0; i < remove.Count; i++)
                {
                    _values.Remove(remove[i]);
                    removed.Add(remove[i]);
                }

                foreach (var key in _unsaved)
                {
                    if (key.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        touched.Add(key);
                    }
                }
            }

            for (var i = 0; i < removed.Count; i++)
            {
                touched.Add(removed[i]);
            }

            if (touched.Count > 0 && !Save())
            {
                foreach (var key in touched)
                {
                    _unsaved.Add(key);
                }

                LastSaveOk = false;
            }
        }

        /// <summary>1.138.0: true when the stored value for this recording reached the file.</summary>
        public bool IsSaved(string artist, string title, double audioLength)
        {
            var song = OffsetKey.Song(artist, title);
            if (song.Length == 0)
            {
                return true;
            }

            var recording = OffsetKey.Recording(artist, title, audioLength);
            if (recording.Length > 0 && recording != song)
            {
                if (_unsaved.Contains(recording))
                {
                    return false;
                }

                if (_values.ContainsKey(recording))
                {
                    return true;
                }
            }

            return !_unsaved.Contains(song);
        }

        public bool HasRecording(string artist, string title, double audioLength)
        {
            if (!OffsetKey.HasLength(audioLength))
            {
                return false;
            }

            var song = OffsetKey.Song(artist, title);
            var recording = OffsetKey.Recording(artist, title, audioLength);
            return song.Length > 0 && recording != song && _values.ContainsKey(recording);
        }

        /// <summary>Write the file. A failure is not fatal: the words still work this session.</summary>
        public bool Save()
        {
            try
            {
                if (string.IsNullOrEmpty(_path))
                {
                    // 1.161.73: the save did not write, so Set must not keep LastSaveOk true.
                    LastSaveOk = false;
                    return false;
                }

                var sb = new StringBuilder(256);
                sb.AppendLine("# Liftoff Lyrics - your timing shift per recording, in seconds.");
                sb.AppendLine(FormatMarker);
                sb.AppendLine("# One line: song key or song key|length <tab> seconds. Safe to delete.");
                foreach (var pair in _values)
                {
                    sb.Append(pair.Key).Append('\t')
                        .Append(pair.Value.ToString("0.00", CultureInfo.InvariantCulture)).AppendLine();
                }

                string error;
                if (FileResilience.WriteAtomicShared(_path, sb.ToString(), out error))
                {
                    _saveWarned = false;
                    _hasGoodLoad = true;
                    _reloadWarned = false;
                    LastSaveOk = true;
                    _unsaved.Clear();
                    LegacyFormatNotice = false;
                    RememberSignature();
                    return true;
                }

                LastSaveOk = false;

                if (!_saveWarned)
                {
                    _saveWarned = true;
                    Note("Timing: LyricOffsets.txt could not be saved (" + error +
                         "); offsets are kept for this session only.");
                }

                return false;
            }
            catch (Exception exception)
            {
                LastSaveOk = false;
                if (!_saveWarned)
                {
                    _saveWarned = true;
                    Note("Timing: LyricOffsets.txt could not be saved (" + exception.Message +
                         "); offsets are kept for this session only.");
                }

                return false;
            }
        }

        private void Quarantine(string message)
        {
            string backup;
            string detail;
            FileResilience.QuarantineBad(_path, out backup, out detail);
            Note(message + " " + detail + ".");
            UsedDefault = true;
        }

        private void TryRemove()
        {
            try
            {
                if (File.Exists(_path) && !FileResilience.IsReadOnly(_path))
                {
                    File.Delete(_path);
                }
            }
            catch (Exception)
            {
                // A read-only file stays in place; the in-memory values still work.
            }
        }

        private void Note(string message)
        {
            LastMessage = message;
            if (_log != null)
            {
                try
                {
                    _log(message);
                }
                catch (Exception)
                {
                    // A logger that fails must not stop the timing file.
                }
            }
        }
    }
}
