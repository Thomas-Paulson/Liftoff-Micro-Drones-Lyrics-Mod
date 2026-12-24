using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.7: read-only view of remembered line spots for the current song and map.
    /// The painter asks for a saved spot only when the feature is on and spots exist.
    /// </summary>
    public interface ISavedSpotSource
    {
        bool HasSavedSpots { get; }
        bool TryGetSavedSpot(int line, string text, out LineSpot spot);
    }

    /// <summary>One lyric line and the spot it used.</summary>
    public sealed class SavedLineSpot
    {
        public int Line;
        public string Text = string.Empty;
        public LineSpot Spot;

        public SavedLineSpot Clone()
        {
            return new SavedLineSpot
            {
                Line = Line,
                Text = Text ?? string.Empty,
                Spot = Spot != null ? Spot.Clone() : null
            };
        }
    }

    /// <summary>All remembered line spots for one song on one map.</summary>
    public sealed class SongSpots
    {
        public string Key = string.Empty;
        public string Map = string.Empty;
        public readonly List<SavedLineSpot> Lines = new List<SavedLineSpot>();

        public SongSpots Clone()
        {
            var copy = new SongSpots { Key = Key ?? string.Empty, Map = Map ?? string.Empty };
            for (var i = 0; i < Lines.Count; i++)
            {
                if (Lines[i] != null)
                {
                    copy.Lines.Add(Lines[i].Clone());
                }
            }

            return copy;
        }
    }

    /// <summary>
    /// One small text cache file next to Songs.txt: remembered line spots keyed by the
    /// cleaned artist and title, with the map name recorded for each song. A missing, bad
    /// or too-large file never throws: bad lines are skipped and the normal placement runs.
    /// </summary>
    public sealed class SpotCache
    {
        public const string FileName = "LineSpots.txt";
        public const string Header = "# LiftoffLyrics lyric spots v1";
        public const int MaxSongs = 60;
        public const int MaxSpotsPerSong = 40;
        private const int MaxTextChars = 120;

        private readonly Dictionary<string, SongSpots> _songs =
            new Dictionary<string, SongSpots>(StringComparer.Ordinal);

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

        public SongSpots Get(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            SongSpots song;
            return _songs.TryGetValue(key, out song) ? song : null;
        }

        /// <summary>Store one song. The newest song is kept last and the oldest goes over the cap.</summary>
        public void Put(SongSpots song)
        {
            if (song == null || string.IsNullOrEmpty(song.Key) || song.Lines.Count == 0)
            {
                return;
            }

            var clean = CleanSong(song);
            if (clean.Lines.Count == 0)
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

        public SpotCache Clone()
        {
            var copy = new SpotCache();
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

        /// <summary>Remove one song from the cache, for a reset that returns it to fresh placement.</summary>
        public bool Remove(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            var removed = _songs.Remove(key);
            _order.Remove(key);
            return removed;
        }

        /// <summary>Record a placed line's spot. Uses the same shape as the predictive cache.</summary>
        public static LineSpot ToLineSpot(string text, SurfaceHitData hit)
        {
            var normal = Vec3.Normalize(hit.Normal);
            var right = Vec3.Normalize(hit.Right);
            var up = Vec3.Normalize(hit.Up);
            return new LineSpot
            {
                LineKey = TitleClean.Normalize(CleanText(text)),
                Text = CleanText(text),
                Kind = string.IsNullOrEmpty(hit.Kind) ? "surface" : CleanText(hit.Kind),
                Name = CleanText(hit.Name),
                SurfaceType = hit.SurfaceType,
                ColliderId = hit.ColliderId,
                SurfacePoint = hit.SurfacePoint,
                Point = hit.Point,
                Normal = normal,
                Right = right,
                Up = up,
                CapHeight = Clamp(hit.CapHeight, 0.02, 10.0, 0.35),
                RowHeight = Clamp(hit.RowHeight, 0.02, 10.0, 0.4),
                LinePitch = hit.CapHeight > 0.01
                    ? Clamp(hit.RowHeight / hit.CapHeight, 1.0, 4.0, 1.15)
                    : 1.15,
                FreeWidth = Clamp(hit.FreeWidth, 0.0, 100.0, 0.0),
                FreeHeight = Clamp(hit.FreeHeight, 0.0, 100.0, 0.0),
                Width = Clamp(hit.Width, 0.02, 100.0, 0.02),
                Height = Clamp(hit.Height, 0.02, 100.0, 0.02),
                Count = 1,
                QualitySum = 1.0
            };
        }

        public static string BuildText(SpotCache cache)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(4096);
            sb.AppendLine(Header);
            if (cache == null)
            {
                return sb.ToString();
            }

            for (var s = 0; s < cache._order.Count; s++)
            {
                var song = cache.Get(cache._order[s]);
                if (song == null || song.Lines.Count == 0)
                {
                    continue;
                }

                sb.Append("song\t").Append(OneLine(song.Key)).Append('\t')
                    .Append(OneLine(song.Map)).Append('\t')
                    .Append(song.Lines.Count.ToString(inv)).AppendLine();
                for (var i = 0; i < song.Lines.Count; i++)
                {
                    var line = song.Lines[i];
                    if (line == null || line.Spot == null)
                    {
                        continue;
                    }

                    var spot = line.Spot;
                    sb.Append("spot\t").Append(line.Line.ToString(inv)).Append('\t')
                        .Append(OneLine(line.Text)).Append('\t')
                        .Append(OneLine(spot.Kind)).Append('\t')
                        .Append(OneLine(spot.Name)).Append('\t')
                        .Append(((int)spot.SurfaceType).ToString(inv)).Append('\t')
                        .Append(spot.ColliderId.ToString(inv)).Append('\t')
                        .Append(Point(spot.SurfacePoint, inv)).Append('\t')
                        .Append(Point(spot.Point, inv)).Append('\t')
                        .Append(Point(spot.Normal, inv)).Append('\t')
                        .Append(Point(spot.Right, inv)).Append('\t')
                        .Append(Point(spot.Up, inv)).Append('\t')
                        .Append(spot.CapHeight.ToString("0.####", inv)).Append('\t')
                        .Append(spot.RowHeight.ToString("0.####", inv)).Append('\t')
                        .Append(spot.LinePitch.ToString("0.####", inv)).Append('\t')
                        .Append(spot.FreeWidth.ToString("0.####", inv)).Append('\t')
                        .Append(spot.FreeHeight.ToString("0.####", inv)).Append('\t')
                        .Append(spot.Width.ToString("0.####", inv)).Append('\t')
                        .Append(spot.Height.ToString("0.####", inv)).AppendLine();
                }
            }

            return sb.ToString();
        }

        public static bool Save(string path, SpotCache cache, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrEmpty(path))
            {
                error = "no path";
                return false;
            }

            try
            {
                return SaveText(path, BuildText(cache), out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        /// <summary>Write the snapshot on the background writer, never on the frame thread.</summary>
        public static void SaveBackground(string path, SpotCache snapshot)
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
                    if (!SaveText(path, BuildText(snapshot), out error))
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

        /// <summary>Load the cache file. Never throws; a missing or bad file gives an empty cache.</summary>
        public static SpotCache Load(string path)
        {
            SpotCache cache;
            bool retry;
            TryLoad(path, out cache, out retry);
            return cache ?? new SpotCache();
        }

        /// <summary>
        /// 1.161.16: load and say when the file is only busy or cut short, so the live
        /// memory can keep the last good spots and try again instead of starting empty.
        /// </summary>
        public static bool TryLoad(string path, out SpotCache cache, out bool retry)
        {
            cache = new SpotCache();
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
            SongSpots current = null;
            var songs = new List<SongSpots>();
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
                    if (string.Equals(raw, Header, StringComparison.Ordinal))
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
                var parts = raw.Split('\t');
                if (parts.Length == 0)
                {
                    lastLineValid = false;
                    continue;
                }

                if (string.Equals(parts[0], "song", StringComparison.Ordinal))
                {
                    if (parts.Length < 4)
                    {
                        current = null;
                        lastLineValid = false;
                        continue;
                    }

                    var key = CleanText(parts[1]);
                    var map = CleanText(parts[2]);
                    int declared;
                    int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out declared);
                    if (key.Length == 0 || map.Length == 0 || declared <= 0)
                    {
                        current = null;
                        lastLineValid = false;
                        continue;
                    }

                    var song = new SongSpots { Key = key, Map = map };
                    current = song;
                    songs.Add(song);
                    lastLineValid = true;
                    continue;
                }

                if (!string.Equals(parts[0], "spot", StringComparison.Ordinal) || current == null)
                {
                    lastLineValid = false;
                    continue;
                }

                SavedLineSpot line;
                lastLineValid = TryLine(parts, out line);
                if (lastLineValid && current.Lines.Count < MaxSpotsPerSong)
                {
                    current.Lines.Add(line);
                }
            }

            // Keep only songs with at least one valid spot; Put enforces the song cap.
            for (var i = 0; i < songs.Count; i++)
            {
                if (songs[i].Lines.Count > 0)
                {
                    cache.Put(songs[i]);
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

        private static bool TryLine(string[] p, out SavedLineSpot line)
        {
            line = null;
            if (p.Length < 19)
            {
                return false;
            }

            try
            {
                var inv = CultureInfo.InvariantCulture;
                int number, typeValue, collider;
                if (!int.TryParse(p[1], NumberStyles.Integer, inv, out number) ||
                    number < 0 || number > 10000 ||
                    !int.TryParse(p[5], NumberStyles.Integer, inv, out typeValue) ||
                    typeValue < 0 || typeValue > (int)SurfaceType.Air ||
                    !int.TryParse(p[6], NumberStyles.Integer, inv, out collider))
                {
                    return false;
                }

                Vec3 surface, point, normal, right, up;
                if (!TryPoint(p[7], out surface) || !TryPoint(p[8], out point) ||
                    !TryPoint(p[9], out normal) || !TryPoint(p[10], out right) ||
                    !TryPoint(p[11], out up))
                {
                    return false;
                }

                double cap, row, pitch, freeW, freeH, width, height;
                if (!TryDouble(p[12], out cap) || !TryDouble(p[13], out row) ||
                    !TryDouble(p[14], out pitch) || !TryDouble(p[15], out freeW) ||
                    !TryDouble(p[16], out freeH) || !TryDouble(p[17], out width) ||
                    !TryDouble(p[18], out height))
                {
                    return false;
                }

                if (normal.SqrLength < 0.5 || right.SqrLength < 0.5 || up.SqrLength < 0.5)
                {
                    return false;
                }

                var kind = CleanText(p[3]);
                line = new SavedLineSpot
                {
                    Line = number,
                    Text = CleanText(p[2]),
                    Spot = new LineSpot
                    {
                        LineKey = TitleClean.Normalize(CleanText(p[2])),
                        Text = CleanText(p[2]),
                        Kind = kind.Length == 0 ? "surface" : kind,
                        Name = CleanText(p[4]),
                        SurfaceType = (SurfaceType)typeValue,
                        ColliderId = collider,
                        SurfacePoint = surface,
                        Point = point,
                        Normal = Vec3.Normalize(normal),
                        Right = Vec3.Normalize(right),
                        Up = Vec3.Normalize(up),
                        CapHeight = Clamp(cap, 0.02, 10.0, 0.35),
                        RowHeight = Clamp(row, 0.02, 10.0, 0.4),
                        LinePitch = Clamp(pitch, 1.0, 4.0, 1.15),
                        FreeWidth = Clamp(freeW, 0.0, 100.0, 0.0),
                        FreeHeight = Clamp(freeH, 0.0, 100.0, 0.0),
                        Width = Clamp(width, 0.02, 100.0, 0.02),
                        Height = Clamp(height, 0.02, 100.0, 0.02),
                        Count = 1,
                        QualitySum = 1.0
                    }
                };
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static SongSpots CleanSong(SongSpots source)
        {
            var clean = new SongSpots { Key = CleanText(source.Key), Map = CleanText(source.Map) };
            if (clean.Key.Length == 0 || clean.Map.Length == 0)
            {
                return clean;
            }

            for (var i = 0; i < source.Lines.Count && clean.Lines.Count < MaxSpotsPerSong; i++)
            {
                var line = source.Lines[i];
                if (line == null || line.Spot == null || line.Line < 0 || line.Line > 10000)
                {
                    continue;
                }

                clean.Lines.Add(line.Clone());
            }

            return clean;
        }

        private static bool TryPoint(string text, out Vec3 point)
        {
            point = Vec3.Zero;
            var parts = (text ?? string.Empty).Split(',');
            if (parts.Length != 3)
            {
                return false;
            }

            double x, y, z;
            if (!TryDouble(parts[0], out x) || !TryDouble(parts[1], out y) || !TryDouble(parts[2], out z))
            {
                return false;
            }

            if (Math.Abs(x) > 100000.0 || Math.Abs(y) > 100000.0 || Math.Abs(z) > 100000.0)
            {
                return false;
            }

            point = new Vec3(x, y, z);
            return true;
        }

        private static bool TryDouble(string text, out double value)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static double Clamp(double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return fallback;
            }

            return value < min ? min : (value > max ? max : value);
        }

        private static string Point(Vec3 value, CultureInfo inv)
        {
            return value.X.ToString("0.####", inv) + "," +
                   value.Y.ToString("0.####", inv) + "," +
                   value.Z.ToString("0.####", inv);
        }

        private static string OneLine(string text)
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

        private static string CleanText(string text)
        {
            return OneLine(text);
        }
    }

    /// <summary>
    /// Remembers the line spots from a song once and reads them back for the next run.
    /// Off by default: while disabled this class never reads or writes the cache file.
    /// Writes go through the background file writer at most once per song.
    /// </summary>
    public sealed class SpotMemory : ISavedSpotSource
    {
        private readonly string _filePath;
        private readonly Action<string> _log;
        private readonly Func<string, SpotCache> _load;
        private readonly Action<string, SpotCache> _save;
        private string _rawArtist = string.Empty;
        private string _rawTitle = string.Empty;
        private string _cleanKey = string.Empty;

        private SpotCache _cache;
        private SongSpots _current;
        private bool _active;
        private bool _dirty;
        private bool _savedForSong;
        private string _songKey = string.Empty;
        private string _map = string.Empty;
        private string _title = string.Empty;
        private string _artist = string.Empty;
        private int _loadedLines;
        private bool _loadRetryLogged;
        private SongSpots _carrySave;

        public SpotMemory(string folder, Action<string> log)
            : this(folder, log, null, null)
        {
        }

        public SpotMemory(string folder, Action<string> log, Func<string, SpotCache> load,
            Action<string, SpotCache> save)
        {
            _filePath = SpotCache.FilePath(folder);
            _log = log;
            _load = load;
            _save = save ?? delegate(string path, SpotCache snapshot)
            {
                SpotCache.SaveBackground(path, snapshot);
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

        public bool HasSavedSpots
        {
            get
            {
                return _active && _current != null && _loadedLines > 0 &&
                       string.Equals(_current.Map, _map, StringComparison.Ordinal);
            }
        }

        public string LastLogLine { get; private set; }

        public int LoadedLines
        {
            get { return _loadedLines; }
        }

        /// <summary>
        /// Called each frame. When enabled, load the file once and switch songs on a new key
        /// or map, logging one plain line per song load. When disabled, no file is touched.
        /// </summary>
        public void Update(string title, string artist, string mapName, bool enabled)
        {
            if (!enabled)
            {
                if (_active)
                {
                    SaveCurrent();
                    ClearCurrent();
                    _active = false;
                    _cache = null;
                    _carrySave = null;
                }

                return;
            }

            if (!_active)
            {
                if (_load == null)
                {
                    SpotCache loaded;
                    bool retry;
                    SpotCache.TryLoad(_filePath, out loaded, out retry);
                    if (retry)
                    {
                        if (!_loadRetryLogged)
                        {
                            _loadRetryLogged = true;
                            Log("Spot cache: LineSpots.txt is busy or incomplete; saved spots are kept and loading will retry.");
                        }

                        return;
                    }

                    _cache = loaded ?? new SpotCache();
                    _loadRetryLogged = false;
                }
                else
                {
                    try
                    {
                        _cache = _load(_filePath) ?? new SpotCache();
                    }
                    catch (Exception)
                    {
                        _cache = new SpotCache();
                    }
                }

                _active = true;
            }

            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist))
            {
                return;
            }

            var rawArtist = artist ?? string.Empty;
            var rawTitle = title ?? string.Empty;
            if (!string.Equals(rawArtist, _rawArtist, StringComparison.Ordinal) ||
                !string.Equals(rawTitle, _rawTitle, StringComparison.Ordinal))
            {
                _rawArtist = rawArtist;
                _rawTitle = rawTitle;
                _cleanKey = TitleClean.StoredKey(TitleClean.Key(rawArtist, rawTitle));
            }

            var nextKey = _cleanKey;
            if (nextKey.Length == 0)
            {
                nextKey = "unknown song";
            }

            var nextMap = string.IsNullOrWhiteSpace(mapName) ? "unknown map" : mapName.Trim();
            if (string.Equals(nextKey, _songKey, StringComparison.Ordinal) &&
                string.Equals(nextMap, _map, StringComparison.Ordinal))
            {
                return;
            }

            var oldCurrent = _current != null ? _current.Clone() : null;
            var wroteOld = SaveCurrent();
            var songChanged = !string.Equals(nextKey, _songKey, StringComparison.Ordinal);
            if (songChanged)
            {
                _savedForSong = false;
                ReloadForSongChange(wroteOld ? oldCurrent : null);
            }

            _songKey = nextKey;
            _map = nextMap;
            _title = OneLine(title);
            _artist = OneLine(artist);
            _dirty = false;

            var saved = _cache != null ? _cache.Get(_songKey) : null;
            if (saved != null && string.Equals(saved.Map, _map, StringComparison.Ordinal) &&
                saved.Lines.Count > 0)
            {
                _current = saved.Clone();
                _loadedLines = _current.Lines.Count;
                Log("Spot cache: recorded spots used for '" + _title + "' by " + _artist +
                    " on map '" + OneLine(_map) + "': " + _loadedLines.ToString(CultureInfo.InvariantCulture) +
                    " line spot(s).");
            }
            else
            {
                _current = new SongSpots { Key = _songKey, Map = _map };
                _loadedLines = 0;
                Log("Spot cache: fresh placement ran for '" + _title + "' by " + _artist +
                    " on map '" + OneLine(_map) + "' (no recorded spots for this map).");
            }
        }

        public bool TryGetSavedSpot(int line, string text, out LineSpot spot)
        {
            spot = null;
            if (!HasSavedSpots || _current == null)
            {
                return false;
            }

            var clean = OneLine(text);
            for (var i = 0; i < _current.Lines.Count; i++)
            {
                var item = _current.Lines[i];
                if (item == null || item.Spot == null || item.Line != line)
                {
                    continue;
                }

                if (!string.Equals(OneLine(item.Text), clean, StringComparison.Ordinal))
                {
                    continue;
                }

                spot = item.Spot.Clone();
                return true;
            }

            return false;
        }

        /// <summary>Remember one placed line's spot. Same spot again does not dirty the cache.</summary>
        public bool NoteLinePlaced(int line, string text, SurfaceHitData hit)
        {
            if (!_active || _current == null || hit.Fallback || line < 0)
            {
                return false;
            }

            var spot = SpotCache.ToLineSpot(text, hit);
            if (spot == null)
            {
                return false;
            }

            return NoteLinePlaced(line, text, spot);
        }

        public bool NoteLinePlaced(int line, string text, LineSpot spot)
        {
            if (!_active || _current == null || spot == null || line < 0)
            {
                return false;
            }

            var clean = OneLine(text);
            SavedLineSpot existing = null;
            for (var i = 0; i < _current.Lines.Count; i++)
            {
                var item = _current.Lines[i];
                if (item != null && item.Line == line &&
                    string.Equals(OneLine(item.Text), clean, StringComparison.Ordinal))
                {
                    existing = item;
                    break;
                }
            }

            if (existing == null)
            {
                if (_current.Lines.Count >= SpotCache.MaxSpotsPerSong)
                {
                    return false;
                }

                _current.Lines.Add(new SavedLineSpot
                {
                    Line = line,
                    Text = clean,
                    Spot = spot.Clone()
                });
                _dirty = true;
                return true;
            }

            if (SameSpot(existing.Spot, spot))
            {
                return false;
            }

            existing.Spot = spot.Clone();
            _dirty = true;
            return true;
        }

        /// <summary>Queue the cache write for this song, at most once per song. Never on the frame thread.</summary>
        public bool Save()
        {
            if (!_active || _current == null || !_dirty || _savedForSong)
            {
                return false;
            }

            return WriteCache();
        }

        /// <summary>
        /// 1.161.16: save a nudge or a reset now through the same background writer, even
        /// after the song's first spot save. The snapshot is cloned before queuing.
        /// </summary>
        public bool SaveNow()
        {
            if (!_active || _current == null || !_dirty)
            {
                return false;
            }

            return WriteCache();
        }

        private bool WriteCache()
        {
            if (_cache == null)
            {
                _cache = new SpotCache();
            }

            if (_current.Lines.Count > 0)
            {
                _cache.Put(_current.Clone());
            }
            else
            {
                _cache.Remove(_songKey);
            }

            _dirty = false;
            _savedForSong = true;
            if (string.IsNullOrEmpty(_filePath))
            {
                return false;
            }

            try
            {
                _save(_filePath, _cache.Clone());
                return true;
            }
            catch (Exception)
            {
                // A failed write never stops play or shows an error.
                return false;
            }
        }

        /// <summary>Forget one line's saved spot so its next placement is fresh.</summary>
        public bool RemoveSpot(int line, string text)
        {
            if (!_active || _current == null || line < 0)
            {
                return false;
            }

            var clean = OneLine(text);
            for (var i = _current.Lines.Count - 1; i >= 0; i--)
            {
                var item = _current.Lines[i];
                if (item == null || item.Line != line ||
                    !string.Equals(OneLine(item.Text), clean, StringComparison.Ordinal))
                {
                    continue;
                }

                _current.Lines.RemoveAt(i);
                _loadedLines = _current.Lines.Count;
                _dirty = true;
                return true;
            }

            return false;
        }

        /// <summary>Forget every saved line spot for this song on this map.</summary>
        public bool ClearCurrentSongSpots()
        {
            if (!_active || _current == null || _current.Lines.Count == 0)
            {
                return false;
            }

            _current.Lines.Clear();
            _loadedLines = 0;
            _dirty = true;
            return true;
        }

        public void ResetForSongChange()
        {
            if (!_active)
            {
                return;
            }

            var old = _current != null ? _current.Clone() : null;
            var wrote = SaveNow();
            _carrySave = wrote && old != null && old.Lines.Count > 0 ? old : null;
            ClearCurrent();
            _savedForSong = false;
        }

        public void Shutdown()
        {
            if (!_active)
            {
                return;
            }

            SaveCurrent();
            _active = false;
            ClearCurrent();
            _cache = null;
            _carrySave = null;
        }

        /// <summary>
        /// Read the file again when the song changes, so a clear in the companion app
        /// takes effect on the next song and old spots are not written back. A save
        /// queued for the song that just ended is kept in memory until it reaches disk.
        /// </summary>
        private void ReloadForSongChange(SongSpots justSaved)
        {
            if (_load != null)
            {
                _carrySave = null;
                return;
            }

            SpotCache fresh;
            bool retry;
            SpotCache.TryLoad(_filePath, out fresh, out retry);
            if (!retry)
            {
                _cache = fresh ?? new SpotCache();
                if (justSaved != null && justSaved.Lines.Count > 0)
                {
                    _cache.Put(justSaved);
                }

                if (_carrySave != null && _carrySave.Lines.Count > 0)
                {
                    _cache.Put(_carrySave);
                }
            }

            _carrySave = null;
        }

        private bool SaveCurrent()
        {
            if (!_active || _current == null)
            {
                return false;
            }

            return SaveNow();
        }

        private void ClearCurrent()
        {
            _current = null;
            _songKey = string.Empty;
            _map = string.Empty;
            _title = string.Empty;
            _artist = string.Empty;
            _dirty = false;
            _loadedLines = 0;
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
                    // A logger must never stop placement.
                }
            }
        }

        private static bool SameSpot(LineSpot a, LineSpot b)
        {
            if (a == null || b == null)
            {
                return false;
            }

            return (a.SurfacePoint - b.SurfacePoint).SqrLength < 1e-6 &&
                   Vec3.Dot(a.Normal, b.Normal) > 0.9999 &&
                   Vec3.Dot(a.Right, b.Right) > 0.9999 &&
                   Vec3.Dot(a.Up, b.Up) > 0.9999 &&
                   Math.Abs(a.Width - b.Width) < 1e-3 &&
                   Math.Abs(a.Height - b.Height) < 1e-3 &&
                   string.Equals(a.Kind, b.Kind, StringComparison.Ordinal);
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
