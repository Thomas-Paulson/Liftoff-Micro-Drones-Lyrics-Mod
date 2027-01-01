using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.16: one song's hand-set look choices. Empty fields mean he did not set
    /// that choice by hand, so the normal default or preset stays in force.
    /// </summary>
    public sealed class SongLookRecord
    {
        public string Key = string.Empty;
        public string Preset = string.Empty;
        public bool HasScale;
        public double Scale;
        public bool HasDistance;
        public double Distance;

        /// <summary>1.161.83: fields a newer build wrote that this build does not know. Kept as text on save.</summary>
        public readonly List<string> ExtraFields = new List<string>();

        public bool HasPreset
        {
            get { return !string.IsNullOrEmpty(Preset); }
        }

        public bool IsEmpty
        {
            get { return !HasPreset && !HasScale && !HasDistance; }
        }

        public SongLookRecord Clone()
        {
            var copy = new SongLookRecord
            {
                Key = Key ?? string.Empty,
                Preset = Preset ?? string.Empty,
                HasScale = HasScale,
                Scale = Scale,
                HasDistance = HasDistance,
                Distance = Distance
            };
            for (var i = 0; i < ExtraFields.Count; i++)
            {
                var extra = SongLookStore.CleanExtraField(ExtraFields[i]);
                if (extra.Length > 0 && copy.ExtraFields.Count < SongLookStore.MaxExtraFields)
                {
                    copy.ExtraFields.Add(extra);
                }
            }

            return copy;
        }
    }

    /// <summary>
    /// The look plan after precedence is applied. When a plan field is false the
    /// running value stays as the mod would normally use it (default or active override).
    /// </summary>
    public sealed class SongLookPlan
    {
        public bool HasPreset;
        public string Preset = string.Empty;
        public bool HasScale;
        public double Scale;
        public bool HasDistance;
        public double Distance;

        public bool IsEmpty
        {
            get { return !HasPreset && !HasScale && !HasDistance; }
        }
    }

    /// <summary>
    /// 1.161.16: clear precedence for the saved per-song look. Off, AI emphasis or an
    /// active preset wins. A saved value is restored only when the mod would otherwise
    /// use the default and only for values he set by hand.
    /// </summary>
    public static class SongLookPrecedence
    {
        public static SongLookPlan Plan(SongLookRecord saved, bool enabled, bool aiEmphasisActive,
            bool presetActive, bool presetAtDefault, bool scaleAtDefault, bool distanceAtDefault)
        {
            var plan = new SongLookPlan();
            if (!enabled || saved == null || aiEmphasisActive || presetActive)
            {
                return plan;
            }

            if (saved.HasPreset && presetAtDefault)
            {
                plan.HasPreset = true;
                plan.Preset = saved.Preset;
            }

            if (saved.HasScale && scaleAtDefault)
            {
                plan.HasScale = true;
                plan.Scale = saved.Scale;
            }

            if (saved.HasDistance && distanceAtDefault)
            {
                plan.HasDistance = true;
                plan.Distance = saved.Distance;
            }

            return plan;
        }
    }

    /// <summary>
    /// One small text cache file next to Songs.txt and LineSpots.txt: the preset, max
    /// distance and word height (sign scale) he set by hand for each song. Same caps
    /// as the spot cache. A missing, corrupt or too-large file never throws and gives
    /// an empty cache, so the normal defaults run.
    /// </summary>
    public sealed class SongLookStore
    {
        public const string FileName = "SongLooks.txt";
        public const string Header = "# LiftoffLyrics song looks v1";
        public const int MaxSongs = SpotCache.MaxSongs;
        private const int MaxTextChars = 120;
        private const int MaxPresetChars = 16;
        internal const int MaxExtraFields = 16;
        internal const string HeaderPrefix = "# LiftoffLyrics song looks v";

        /// <summary>1.161.83: keep an unknown field as plain text for a newer build, never as a setting.</summary>
        internal static string CleanExtraField(string field)
        {
            if (string.IsNullOrEmpty(field))
            {
                return string.Empty;
            }

            var clean = CleanField(field, MaxTextChars);
            var equals = clean.IndexOf('=');
            return equals > 0 ? clean : string.Empty;
        }

        /// <summary>1.161.83: the current header, or a higher version header from a newer build.</summary>
        internal static bool IsSupportedHeader(string line)
        {
            if (string.Equals(line, Header, StringComparison.Ordinal))
            {
                return true;
            }

            if (string.IsNullOrEmpty(line) ||
                !line.StartsWith(HeaderPrefix, StringComparison.Ordinal))
            {
                return false;
            }

            int version;
            return int.TryParse(line.Substring(HeaderPrefix.Length).Trim(), NumberStyles.Integer,
                       CultureInfo.InvariantCulture, out version) && version >= 1;
        }

        private readonly Dictionary<string, SongLookRecord> _songs =
            new Dictionary<string, SongLookRecord>(StringComparer.Ordinal);

        // Oldest first, so a new song over the cap drops the oldest song.
        private readonly List<string> _order = new List<string>();

        public int Count
        {
            get { return _songs.Count; }
        }

        public IEnumerable<string> Keys
        {
            get { return _order; }
        }

        public static string FilePath(string folder)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return string.Empty;
            }

            return Path.Combine(folder, FileName);
        }

        public SongLookRecord Get(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            SongLookRecord song;
            return _songs.TryGetValue(key, out song) ? song : null;
        }

        /// <summary>Store one song. The newest song is kept last and the oldest goes over the cap.</summary>
        public void Put(SongLookRecord song)
        {
            if (song == null || string.IsNullOrEmpty(song.Key))
            {
                return;
            }

            var clean = Clean(song);
            if (clean == null || clean.IsEmpty)
            {
                return;
            }

            if (_songs.ContainsKey(clean.Key))
            {
                _songs.Remove(clean.Key);
                _order.Remove(clean.Key);
            }

            _songs[clean.Key] = clean;
            _order.Add(clean.Key);
            while (_order.Count > MaxSongs)
            {
                var oldest = _order[0];
                _order.RemoveAt(0);
                _songs.Remove(oldest);
            }
        }

        public SongLookStore Clone()
        {
            var copy = new SongLookStore();
            for (var i = 0; i < _order.Count; i++)
            {
                var song = Get(_order[i]);
                if (song != null)
                {
                    copy.Put(song);
                }
            }

            return copy;
        }

        public static string BuildText(SongLookStore store)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(2048);
            sb.AppendLine(Header);
            if (store == null)
            {
                return sb.ToString();
            }

            for (var i = 0; i < store._order.Count; i++)
            {
                var song = store.Get(store._order[i]);
                if (song == null || song.IsEmpty)
                {
                    continue;
                }

                sb.Append("look\t").Append(CleanKey(song.Key));
                if (song.HasPreset)
                {
                    sb.Append("\tpreset=").Append(OneLine(song.Preset));
                }

                if (song.HasScale)
                {
                    sb.Append("\tscale=").Append(song.Scale.ToString("0.####", inv));
                }

                if (song.HasDistance)
                {
                    sb.Append("\tdistance=").Append(song.Distance.ToString("0.###", inv));
                }

                for (var e = 0; e < song.ExtraFields.Count; e++)
                {
                    var extra = CleanExtraField(song.ExtraFields[e]);
                    if (extra.Length > 0)
                    {
                        sb.Append('\t').Append(extra);
                    }
                }

                sb.AppendLine();
            }

            return sb.ToString();
        }

        public static bool Save(string path, SongLookStore store, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrEmpty(path))
            {
                error = "no path";
                return false;
            }

            try
            {
                // 1.161.83: another game copy or the companion may have saved other songs
                // since this copy loaded the file. Read those rows first, then put this
                // snapshot over them, so a close second save keeps both and its own key wins.
                var merged = MergeWithFile(path, store);
                return SaveText(path, BuildText(merged), out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private static SongLookStore MergeWithFile(string path, SongLookStore snapshot)
        {
            var merged = new SongLookStore();
            SongLookStore current = null;
            var retry = false;
            for (var attempt = 0; attempt < 5; attempt++)
            {
                TryLoad(path, out current, out retry);
                if (!retry)
                {
                    break;
                }

                Thread.Sleep(1 + attempt * 2);
            }

            if (current != null && !retry)
            {
                foreach (var key in current.Keys)
                {
                    var song = current.Get(key);
                    if (song != null)
                    {
                        merged.Put(song.Clone());
                    }
                }
            }

            if (snapshot != null)
            {
                foreach (var key in snapshot.Keys)
                {
                    var song = snapshot.Get(key);
                    if (song != null)
                    {
                        merged.Put(song.Clone());
                    }
                }
            }

            return merged;
        }

        /// <summary>Write the snapshot on the background writer, never on the frame thread.</summary>
        public static void SaveBackground(string path, SongLookStore snapshot)
        {
            if (string.IsNullOrEmpty(path) || snapshot == null)
            {
                return;
            }

            BackgroundFileWriter.Queue(delegate
            {
                string error;
                try
                {
                    // Merge with the file here, on the writer, so a save queued after
                    // another writer's save still keeps that writer's rows.
                    if (!Save(path, snapshot, out error))
                    {
                        BackgroundFileWriter.ReportError(error);
                    }
                }
                catch (Exception exception)
                {
                    BackgroundFileWriter.ReportError(exception.Message);
                }
            });
        }

        private static bool SaveText(string path, string text, out string error)
        {
            return FileResilience.WriteAtomicShared(path, text, out error);
        }

        /// <summary>Load the look file. Never throws; a missing or bad file gives an empty cache.</summary>
        public static SongLookStore Load(string path)
        {
            SongLookStore store;
            bool retry;
            TryLoad(path, out store, out retry);
            return store ?? new SongLookStore();
        }

        /// <summary>
        /// 1.161.16: load and say when the file is only busy or cut short, so the live
        /// memory can keep the last good look and try again instead of starting empty.
        /// </summary>
        public static bool TryLoad(string path, out SongLookStore store, out bool retry)
        {
            store = new SongLookStore();
            retry = false;
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            var read = FileResilience.ReadText(path);
            if (read.State == SafeFileState.Busy || read.State == SafeFileState.Unreadable)
            {
                retry = true;
                return false;
            }

            if (read.State != SafeFileState.Ok)
            {
                return false;
            }

            var text = read.Text;
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var headerOk = false;
            var lastLineValid = true;
            var sawLine = false;
            for (var i = 0; i < lines.Length; i++)
            {
                var raw = lines[i];
                if (raw == null)
                {
                    continue;
                }

                raw = raw.Trim();
                if (raw.Length == 0)
                {
                    continue;
                }

                if (raw[0] == '#')
                {
                    if (IsSupportedHeader(raw))
                    {
                        headerOk = true;
                    }

                    continue;
                }

                if (!headerOk)
                {
                    return false;
                }

                sawLine = true;
                SongLookRecord record;
                lastLineValid = TryLine(raw, out record);
                if (lastLineValid && store.Count < MaxSongs)
                {
                    store.Put(record);
                }
            }

            if (headerOk && sawLine && !lastLineValid &&
                !text.EndsWith("\n", StringComparison.Ordinal) && !text.EndsWith("\r", StringComparison.Ordinal))
            {
                retry = true;
                return false;
            }

            return true;
        }

        private static bool TryLine(string raw, out SongLookRecord record)
        {
            record = null;
            var parts = raw.Split('\t');
            if (parts.Length < 3 || !string.Equals(parts[0], "look", StringComparison.Ordinal))
            {
                return false;
            }

            var key = TitleClean.StoredKey(CleanKey(parts[1]));
            if (key.Length == 0)
            {
                return false;
            }

            var item = new SongLookRecord { Key = key };
            for (var p = 2; p < parts.Length; p++)
            {
                var field = parts[p].Trim();
                var equals = field.IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }

                var name = field.Substring(0, equals).Trim().ToLowerInvariant();
                var value = field.Substring(equals + 1).Trim();
                if (name == "preset")
                {
                    PresetKind kind;
                    if (Presets.TryParse(value, out kind))
                    {
                        item.Preset = Presets.Get(kind).Name;
                    }
                }
                else if (name == "scale")
                {
                    double scale;
                    if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out scale) &&
                        !double.IsNaN(scale) && !double.IsInfinity(scale))
                    {
                        item.HasScale = true;
                        item.Scale = Clamp(scale, ControlSettings.WordHeightMin,
                            ControlSettings.WordHeightMax, ControlSettings.WordHeightDefault);
                    }
                }
                else if (name == "distance")
                {
                    double distance;
                    if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out distance) &&
                        !double.IsNaN(distance) && !double.IsInfinity(distance))
                    {
                        item.HasDistance = true;
                        item.Distance = Clamp(distance, ControlSettings.MaxDistanceMin,
                            ControlSettings.MaxDistanceMax, ControlSettings.MaxDistanceDefault);
                    }
                }
                else
                {
                    // 1.161.83: an unknown field from a newer build is kept for its next
                    // save, but never used as a look value and never logged.
                    var extra = CleanExtraField(field);
                    if (extra.Length > 0 && item.ExtraFields.Count < MaxExtraFields)
                    {
                        item.ExtraFields.Add(extra);
                    }
                }
            }

            if (item.IsEmpty)
            {
                return false;
            }

            record = item;
            return true;
        }

        private static SongLookRecord Clean(SongLookRecord source)
        {
            var clean = new SongLookRecord
            {
                Key = TitleClean.StoredKey(CleanKey(source.Key))
            };
            if (clean.Key.Length == 0)
            {
                return null;
            }

            PresetKind kind;
            if (source.HasPreset && Presets.TryParse(source.Preset, out kind))
            {
                clean.Preset = CleanField(Presets.Get(kind).Name, MaxPresetChars);
            }

            if (source.HasScale && !double.IsNaN(source.Scale) && !double.IsInfinity(source.Scale))
            {
                clean.HasScale = true;
                clean.Scale = Clamp(source.Scale, ControlSettings.WordHeightMin,
                    ControlSettings.WordHeightMax, ControlSettings.WordHeightDefault);
            }

            if (source.HasDistance && !double.IsNaN(source.Distance) && !double.IsInfinity(source.Distance))
            {
                clean.HasDistance = true;
                clean.Distance = Clamp(source.Distance, ControlSettings.MaxDistanceMin,
                    ControlSettings.MaxDistanceMax, ControlSettings.MaxDistanceDefault);
            }

            for (var i = 0; i < source.ExtraFields.Count; i++)
            {
                var extra = CleanExtraField(source.ExtraFields[i]);
                if (extra.Length > 0 && clean.ExtraFields.Count < MaxExtraFields)
                {
                    clean.ExtraFields.Add(extra);
                }
            }

            return clean;
        }

        private static double Clamp(double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return fallback;
            }

            return value < min ? min : (value > max ? max : value);
        }

        private static string CleanField(string text, int max)
        {
            var clean = CleanText(text);
            if (clean.Length <= max)
            {
                return clean;
            }

            return clean.Substring(0, max).Trim();
        }

        private static string OneLine(string text)
        {
            return CleanField(text, MaxTextChars);
        }

        private static string CleanText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length && sb.Length < MaxTextChars; i++)
            {
                var c = text[i];
                sb.Append(c == '\t' || c == '\r' || c == '\n' ? ' ' : c);
            }

            return sb.ToString().Trim();
        }

        // 1.161.83: a song key is a lookup key, not shown text. Keep the whole key so a
        // long title still matches its saved look and two long titles do not share a key.
        private static string CleanKey(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                sb.Append(c == '\t' || c == '\r' || c == '\n' ? ' ' : c);
            }

            return sb.ToString().Trim();
        }
    }

    /// <summary>
    /// Remembers the hand-set look choices for each song. Off by default: while off it
    /// never reads or writes the look file and does no per-frame work. Writes go through
    /// the background file writer. Only values set by hand are stored, never values a
    /// preset or the mod filled in for him.
    /// </summary>
    public sealed class SongLookMemory
    {
        private readonly string _filePath;
        private readonly Action<string> _log;
        private readonly Func<string, SongLookStore> _load;
        private readonly Action<string, SongLookStore> _save;
        private SongLookStore _store;
        private SongLookRecord _current;
        private string _key = string.Empty;
        private string _title = string.Empty;
        private string _artist = string.Empty;
        private string _rawTitle = string.Empty;
        private string _rawArtist = string.Empty;
        private bool _active;
        private bool _loadRetryLogged;
        private SongLookRecord _carrySave;

        public SongLookMemory(string folder, Action<string> log)
            : this(folder, log, null, null)
        {
        }

        public SongLookMemory(string folder, Action<string> log, Func<string, SongLookStore> load,
            Action<string, SongLookStore> save)
        {
            _filePath = SongLookStore.FilePath(folder);
            _log = log;
            _load = load;
            _save = save ?? delegate(string path, SongLookStore snapshot)
            {
                SongLookStore.SaveBackground(path, snapshot);
            };
        }

        public string FilePath
        {
            get { return _filePath; }
        }

        public bool Active
        {
            get { return _active; }
        }

        public string SongKey
        {
            get { return _key; }
        }

        public SongLookRecord Current
        {
            get { return _current; }
        }

        public bool HasSavedLook
        {
            get { return _active && _current != null && !_current.IsEmpty; }
        }

        public string LastLogLine { get; private set; }

        public int LoadCount { get; private set; }

        public int SaveCount { get; private set; }

        /// <summary>
        /// Called each frame while the feature is on. Loads the file once, switches songs
        /// on a new key, and logs one plain line per song. While off, nothing is read or
        /// written and any active state is cleared.
        /// </summary>
        public void Update(string title, string artist, bool enabled)
        {
            if (!enabled)
            {
                if (_active)
                {
                    Disable();
                }

                return;
            }

            var rawTitle = title ?? string.Empty;
            var rawArtist = artist ?? string.Empty;
            var noSong = string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist);
            // 1.161.83: read the file again only when the song changes, like the spot
            // memory. Before, this reload used "_active && _load == null", which is true on
            // every call while the feature is on (every frame), so SongLooks.txt was read
            // each frame and the store was replaced each time.
            var songChanged = !string.Equals(rawTitle, _rawTitle, StringComparison.Ordinal) ||
                              !string.Equals(rawArtist, _rawArtist, StringComparison.Ordinal);
            if (!_active)
            {
                if (_load == null)
                {
                    SongLookStore loaded;
                    bool retry;
                    SongLookStore.TryLoad(_filePath, out loaded, out retry);
                    if (retry)
                    {
                        if (!_loadRetryLogged)
                        {
                            _loadRetryLogged = true;
                            Log("Song look cache: SongLooks.txt is busy or incomplete; saved looks are kept and loading will retry.");
                        }

                        return;
                    }

                    _store = loaded ?? new SongLookStore();
                    _loadRetryLogged = false;
                }
                else
                {
                    try
                    {
                        LoadCount++;
                        _store = _load(_filePath) ?? new SongLookStore();
                    }
                    catch (Exception)
                    {
                        _store = new SongLookStore();
                    }
                }

                _active = true;
            }
            else if (_load == null && !noSong && songChanged)
            {
                SongLookStore fresh;
                bool retry;
                SongLookStore.TryLoad(_filePath, out fresh, out retry);
                if (!retry)
                {
                    _store = fresh ?? new SongLookStore();
                    if (_carrySave != null && !_carrySave.IsEmpty)
                    {
                        _store.Put(_carrySave);
                    }
                }

                _carrySave = null;
            }

            if (noSong)
            {
                return;
            }

            if (_current != null &&
                string.Equals(rawTitle, _rawTitle, StringComparison.Ordinal) &&
                string.Equals(rawArtist, _rawArtist, StringComparison.Ordinal))
            {
                return;
            }

            var key = TitleClean.StoredKey(TitleClean.Key(rawArtist, rawTitle));
            if (key.Length == 0)
            {
                return;
            }

            _rawTitle = rawTitle;
            _rawArtist = rawArtist;
            _key = key;
            _title = OneLine(title);
            _artist = OneLine(artist);
            var saved = _store != null ? _store.Get(key) : null;
            if (saved != null && !saved.IsEmpty)
            {
                _current = saved.Clone();
                Log("Song look cache: saved look used for '" + _title + "' by " + _artist + ".");
            }
            else
            {
                _current = new SongLookRecord { Key = key };
                Log("Song look cache: no saved look for '" + _title + "' by " + _artist +
                    "'; the normal look is used.");
            }
        }

        public void ResetForSongChange()
        {
            _key = string.Empty;
            _title = string.Empty;
            _artist = string.Empty;
            _rawTitle = string.Empty;
            _rawArtist = string.Empty;
            _current = null;
        }

        public void Disable()
        {
            _active = false;
            _store = null;
            _current = null;
            _key = string.Empty;
            _title = string.Empty;
            _artist = string.Empty;
            _rawTitle = string.Empty;
            _rawArtist = string.Empty;
            _carrySave = null;
        }

        public void Shutdown()
        {
            Disable();
        }

        /// <summary>Remember a preset he picked by hand. It replaces older manual overrides.</summary>
        public bool NotePresetChanged(string presetName)
        {
            if (!_active || _current == null || string.IsNullOrEmpty(presetName))
            {
                return false;
            }

            PresetKind kind;
            if (!Presets.TryParse(presetName, out kind))
            {
                return false;
            }

            var name = Presets.Get(kind).Name;
            if (string.Equals(_current.Preset, name, StringComparison.Ordinal) &&
                !_current.HasScale && !_current.HasDistance)
            {
                return false;
            }

            _current.Preset = name;
            _current.HasScale = false;
            _current.Scale = 0.0;
            _current.HasDistance = false;
            _current.Distance = 0.0;
            return Persist();
        }

        /// <summary>Remember a sign scale (word height) he set by hand.</summary>
        public bool NoteScaleChanged(double value)
        {
            if (!_active || _current == null || double.IsNaN(value) || double.IsInfinity(value))
            {
                return false;
            }

            var clean = Clamp(value, ControlSettings.WordHeightMin,
                ControlSettings.WordHeightMax, ControlSettings.WordHeightDefault);
            if (_current.HasScale && Math.Abs(_current.Scale - clean) < 0.0001)
            {
                return false;
            }

            _current.HasScale = true;
            _current.Scale = clean;
            return Persist();
        }

        /// <summary>Remember a max search distance he set by hand.</summary>
        public bool NoteDistanceChanged(double value)
        {
            if (!_active || _current == null || double.IsNaN(value) || double.IsInfinity(value))
            {
                return false;
            }

            var clean = Clamp(value, ControlSettings.MaxDistanceMin,
                ControlSettings.MaxDistanceMax, ControlSettings.MaxDistanceDefault);
            if (_current.HasDistance && Math.Abs(_current.Distance - clean) < 0.0001)
            {
                return false;
            }

            _current.HasDistance = true;
            _current.Distance = clean;
            return Persist();
        }

        private bool Persist()
        {
            if (!_active || _current == null || _current.IsEmpty)
            {
                return false;
            }

            if (_store == null)
            {
                _store = new SongLookStore();
            }

            _store.Put(_current.Clone());
            SaveCount++;
            if (string.IsNullOrEmpty(_filePath))
            {
                return false;
            }

            try
            {
                _carrySave = _current.Clone();
                _save(_filePath, _store.Clone());
                return true;
            }
            catch (Exception)
            {
                // A failed write never stops play or shows an error.
                return false;
            }
        }

        private void Log(string line)
        {
            LastLogLine = line;
            if (_log != null)
            {
                try
                {
                    _log(line);
                }
                catch (Exception)
                {
                    // A logger must never stop play.
                }
            }
        }

        private static double Clamp(double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return fallback;
            }

            return value < min ? min : (value > max ? max : value);
        }

        private static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var clean = text.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            return clean.Length > 120 ? clean.Substring(0, 120) : clean;
        }
    }
}
