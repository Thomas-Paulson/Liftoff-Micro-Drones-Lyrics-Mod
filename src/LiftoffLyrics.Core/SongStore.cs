using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>What is remembered for one song: its tap shift, and the look he chose.</summary>
    public struct SongEntry
    {
        public double TapShift;
        public int Taps;

        /// <summary>"Block", "Neon", "LED", "Off", or empty for no saved style.</summary>
        public string Style;

        /// <summary>The line colour as hex, or empty for the normal palette.</summary>
        public string Colour;

        // 1.156.31: the rest of the look is saved for each song too.
        public string Palette;
        public bool Emphasis;
        public bool HasEmphasis;
        public bool Recent;
        public bool HasRecent;
        public float FitBox;
        public bool HasFitBox;
        public bool Unused;
        public bool LocalFile;

        public bool HasTap
        {
            get { return Taps > 0; }
        }

        public bool HasLook
        {
            get
            {
                return !string.IsNullOrEmpty(Style) || !string.IsNullOrEmpty(Colour) ||
                       !string.IsNullOrEmpty(Palette) || HasEmphasis || HasRecent || HasFitBox;
            }
        }

        public bool IsEmpty
        {
            get { return !HasTap && !HasLook; }
        }

        /// <summary>The saved look is applied only while the entry is still in use.</summary>
        public bool HasSavedLook
        {
            get { return HasLook && !Unused; }
        }
    }

    /// <summary>Where a song's own tap shift and look are kept. A store that forgets at exit is used when saving is off.</summary>
    public interface ISongStore
    {
        SongEntry Get(string artist, string title);

        void SetTap(string artist, string title, double seconds, int taps);

        void ClearTap(string artist, string title);

        void SetLook(string artist, string title, string style, string colour);

        /// <summary>1.137.0: true when the last tap or look write reached Songs.txt.</summary>
        bool LastSaveOk { get; }

        /// <summary>1.139.0: true when a tap clear for this song has not reached Songs.txt.</summary>
        bool HasPendingTapClear(string artist, string title);

        /// <summary>1.140.0: true when this song's saved tap reached Songs.txt or came from it.</summary>
        bool IsTapSaved(string artist, string title);
    }

    public sealed class EmptySongStore : ISongStore
    {
        public SongEntry Get(string artist, string title)
        {
            return new SongEntry();
        }

        public void SetTap(string artist, string title, double seconds, int taps)
        {
        }

        public void ClearTap(string artist, string title)
        {
        }

        public void SetLook(string artist, string title, string style, string colour)
        {
        }

        public bool LastSaveOk
        {
            get { return true; }
        }

        public bool HasPendingTapClear(string artist, string title)
        {
            return false;
        }

        public bool IsTapSaved(string artist, string title)
        {
            return true;
        }
    }

    /// <summary>
    /// One small text file next to the plugin: what he chose for each song. The key is the
    /// cleaned artist and title, the same key the timing file uses, so a YouTube title and the
    /// same song from Spotify are the same song here.
    /// One line per song, fields separated by tabs:
    ///   artist|title    tap=0.12    taps=3    style=Neon    colour=ff8a3d
    /// </summary>
    public sealed class SongStore : ISongStore
    {
        public const string FileName = "Songs.txt";
        // 1.125.0 format marker for saved tap shifts. Old files have no marker and
        // cannot be told apart from 1.123.0/1.124.0 files, so values are kept unchanged.
        public const string FormatMarker = "# format 2: Positive tap = words later.";
        private const int MaxLines = 400;
        private const int MaxPaletteChars = 128;

        public const double MaxTapSeconds = 10.0;
        private readonly Dictionary<string, SongEntry> _values =
            new Dictionary<string, SongEntry>(StringComparer.Ordinal);
        // 1.139.0: keys whose tap clear did not reach Songs.txt. A retry must write
        // even when the memory entry is already gone, and status must not claim saved.
        private readonly HashSet<string> _pendingTapClear = new HashSet<string>(StringComparer.Ordinal);
        // 1.141.0: separate unsaved keys for tap and look writes. A failed look write
        // for a song must not make its restored tap look unsaved.
        private readonly HashSet<string> _unsavedTapKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _unsavedLookKeys = new HashSet<string>(StringComparer.Ordinal);

        private readonly string _path;
        private readonly Action<string> _log;
        private bool _saveWarned;
        private bool _capNoted;

        public SongStore(string path)
            : this(path, null)
        {
        }

        public SongStore(string path, Action<string> log)
        {
            _path = path;
            _log = log;
            Load();
        }

        public string LastMessage { get; private set; }

        /// <summary>1.137.0: true when the last tap or look write reached Songs.txt.</summary>
        public bool LastSaveOk { get; private set; }

        public bool UsedDefault { get; private set; }

        /// <summary>1.125.0: true when an unmarked file held at least one saved tap shift.</summary>
        public bool LegacyFormatNotice { get; private set; }

        public string PathName
        {
            get { return _path; }
        }

        public int Count
        {
            get { return _values.Count; }
        }

        /// <summary>Read the file, if there is one. A broken line is skipped, not fatal.</summary>
        public int Load()
        {
            _values.Clear();
            _pendingTapClear.Clear();
            _unsavedTapKeys.Clear();
            _unsavedLookKeys.Clear();
            _capNoted = false;
            LastMessage = string.Empty;
            UsedDefault = false;
            LegacyFormatNotice = false;
            LastSaveOk = true;
            try
            {
                if (string.IsNullOrEmpty(_path))
                {
                    Note("Songs: Songs.txt path is empty; the normal look is used.");
                    UsedDefault = true;
                    return 0;
                }

                var read = FileResilience.ReadText(_path);
                if (read.State == SafeFileState.Missing)
                {
                    Note("Songs: Songs.txt not found; the normal look is used.");
                    UsedDefault = true;
                    return 0;
                }

                if (read.State == SafeFileState.Empty)
                {
                    Quarantine("Songs: Songs.txt is empty; the normal look is used.");
                    return 0;
                }

                if (read.State != SafeFileState.Ok)
                {
                    Quarantine("Songs: Songs.txt is corrupt (" + read.Message +
                               "); the normal look is used.");
                    return 0;
                }

                var lines = read.Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                var badLines = 0;
                var validLines = 0;
                var duplicates = 0;
                var hasMarker = false;
                var hasTap = false;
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

                    var parts = line.Split('\t');
                    if (parts.Length < 2)
                    {
                        badLines++;
                        continue;
                    }

                    var key = TitleClean.StoredKey(parts[0]);
                    if (key.Length == 0)
                    {
                        badLines++;
                        continue;
                    }

                    var entry = new SongEntry();
                    var lineBad = false;
                    for (var p = 1; p < parts.Length; p++)
                    {
                        var field = parts[p].Trim();
                        var equals = field.IndexOf('=');
                        if (equals <= 0)
                        {
                            lineBad = true;
                            continue;
                        }

                        var name = field.Substring(0, equals).Trim().ToLowerInvariant();
                        var value = field.Substring(equals + 1).Trim();
                        if (!Apply(ref entry, name, value))
                        {
                            lineBad = true;
                        }
                    }

                    if (!lineBad && !entry.IsEmpty)
                    {
                        SongEntry old;
                        if (_values.TryGetValue(key, out old))
                        {
                            Merge(ref old, entry);
                            entry = old;
                            duplicates++;
                        }

                        _values[key] = entry;
                        validLines++;
                        if (entry.HasTap)
                        {
                            hasTap = true;
                        }
                    }
                    else
                    {
                        badLines++;
                    }
                }

                if (badLines > 0)
                {
                    var backup = FileResilience.BackupBad(_path);
                    var kept = string.IsNullOrEmpty(backup)
                        ? "the old file could not be copied"
                        : "the old file is kept as " + Path.GetFileName(backup);
                    if (validLines > 0)
                    {
                        // Rewrite the good lines now. Keeping them only in memory lost them on exit.
                        Save();
                        Note("Songs: Songs.txt has bad data; good lines are kept. " + kept + ".");
                    }
                    else
                    {
                        TryRemove();
                        Note("Songs: Songs.txt has bad data; no good lines were kept. " + kept + ".");
                        UsedDefault = true;
                    }
                }
                else if (duplicates > 0)
                {
                    // One line per song, in a stable order. Duplicate lines are merged.
                    Save();
                    Note("Songs: Songs.txt had duplicate song lines; one line per song is kept.");
                }
                else if (validLines == 0)
                {
                    Note("Songs: Songs.txt has no saved songs; the normal look is used.");
                    UsedDefault = true;
                }

                LegacyFormatNotice = !hasMarker && hasTap;
            }
            catch (Exception exception)
            {
                Note("Songs: Songs.txt could not be read (" + exception.Message +
                     "); the normal look is used.");
                UsedDefault = true;
            }

            return _values.Count;
        }

        private static void Merge(ref SongEntry old, SongEntry newer)
        {
            if (newer.HasTap)
            {
                old.TapShift = newer.TapShift;
                old.Taps = newer.Taps;
            }

            if (!string.IsNullOrEmpty(newer.Style))
            {
                old.Style = newer.Style;
            }

            if (!string.IsNullOrEmpty(newer.Colour))
            {
                old.Colour = newer.Colour;
            }

            if (!string.IsNullOrEmpty(newer.Palette))
            {
                old.Palette = newer.Palette;
            }

            if (newer.HasEmphasis)
            {
                old.Emphasis = newer.Emphasis;
                old.HasEmphasis = true;
            }

            if (newer.HasRecent)
            {
                old.Recent = newer.Recent;
                old.HasRecent = true;
            }

            if (newer.HasFitBox)
            {
                old.FitBox = newer.FitBox;
                old.HasFitBox = true;
            }

            if (newer.Unused)
            {
                old.Unused = true;
            }

            if (newer.LocalFile)
            {
                old.LocalFile = true;
            }
        }

        private static bool Apply(ref SongEntry entry, string name, string value)
        {
            if (name == "tap")
            {
                double seconds;
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) ||
                    double.IsNaN(seconds) || double.IsInfinity(seconds) ||
                    Math.Abs(seconds) > MaxTapSeconds)
                {
                    return false;
                }

                entry.TapShift = seconds;
                return true;
            }

            if (name == "taps")
            {
                int taps;
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out taps))
                {
                    return false;
                }

                entry.Taps = Math.Max(0, Math.Min(10000, taps));
                return true;
            }

            if (name == "style")
            {
                var clean = CleanField(value, 16);
                if (clean.Length == 0)
                {
                    return false;
                }

                entry.Style = clean;
                return true;
            }

            if (name == "colour" || name == "color")
            {
                var clean = CleanField(value, 16);
                if (clean.Length == 0)
                {
                    return false;
                }

                entry.Colour = clean;
                return true;
            }

            if (name == "palette")
            {
                var clean = CleanField(value, MaxPaletteChars);
                if (clean.Length == 0)
                {
                    return false;
                }

                var parts = clean.Split(',', ';');
                var good = new List<string>();
                for (var i = 0; i < parts.Length; i++)
                {
                    var token = parts[i].Trim();
                    if (token.Length == 0)
                    {
                        continue;
                    }

                    if (!PaletteCheck.IsColour(token) || good.Count >= PaletteCheck.MaxColours)
                    {
                        return false;
                    }

                    good.Add(token);
                }

                if (good.Count == 0)
                {
                    return false;
                }

                entry.Palette = string.Join(",", good.ToArray());
                return true;
            }

            if (name == "emphasis" || name == "recent" || name == "unused" || name == "local")
            {
                bool flag;
                if (!TryBool(value, out flag))
                {
                    return false;
                }

                if (name == "emphasis")
                {
                    entry.Emphasis = flag;
                    entry.HasEmphasis = true;
                }
                else if (name == "recent")
                {
                    entry.Recent = flag;
                    entry.HasRecent = true;
                }
                else if (name == "unused")
                {
                    entry.Unused = flag;
                }
                else
                {
                    entry.LocalFile = flag;
                }

                return true;
            }

            if (name == "fitbox" || name == "fit_box")
            {
                float width;
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out width) ||
                    float.IsNaN(width) || float.IsInfinity(width) ||
                    width < (float)ConfigRules.MaxBlockWidth.Min ||
                    width > (float)ConfigRules.MaxBlockWidth.Max)
                {
                    return false;
                }

                entry.FitBox = width;
                entry.HasFitBox = true;
                return true;
            }

            return false;
        }

        private static bool TryBool(string value, out bool flag)
        {
            flag = false;
            var text = (value ?? string.Empty).Trim();
            if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) || text == "1" ||
                string.Equals(text, "on", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "yes", StringComparison.OrdinalIgnoreCase))
            {
                flag = true;
                return true;
            }

            if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase) || text == "0" ||
                string.Equals(text, "off", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "no", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        public SongEntry Get(string artist, string title)
        {
            SongEntry entry;
            return _values.TryGetValue(TitleClean.Key(artist, title), out entry) ? entry : new SongEntry();
        }

        public void SetTap(string artist, string title, double seconds, int taps)
        {
            LastSaveOk = false;
            var key = TitleClean.Key(artist, title);
            if (key.Length == 0)
            {
                return;
            }

            if (double.IsNaN(seconds) || double.IsInfinity(seconds))
            {
                seconds = 0.0;
            }

            if (seconds > MaxTapSeconds)
            {
                seconds = MaxTapSeconds;
            }
            else if (seconds < -MaxTapSeconds)
            {
                seconds = -MaxTapSeconds;
            }

            SongEntry entry;
            _values.TryGetValue(key, out entry);
            entry.TapShift = Math.Round(seconds, 2);
            entry.Taps = Math.Max(0, Math.Min(10000, taps));
            Store(key, entry);
            if (!LastSaveOk)
            {
                _unsavedTapKeys.Add(key);
            }
        }

        public void ClearTap(string artist, string title)
        {
            LastSaveOk = false;
            var key = TitleClean.Key(artist, title);
            if (key.Length == 0)
            {
                LastSaveOk = true;
                return;
            }

            SongEntry entry;
            var hasEntry = _values.TryGetValue(key, out entry);
            var pending = _pendingTapClear.Contains(key);
            if (!hasEntry && !pending)
            {
                // 1.138.0: no tap on disk means nothing needs a write.
                LastSaveOk = true;
                return;
            }

            if (!hasEntry)
            {
                // 1.139.0: the memory entry is gone from an earlier failed clear, but
                // the stale tap is still in Songs.txt. Retry the write.
                if (Save())
                {
                    _pendingTapClear.Remove(key);
                }
                else
                {
                    _pendingTapClear.Add(key);
                    _unsavedTapKeys.Add(key);
                }

                return;
            }

            if (!entry.HasTap && !pending)
            {
                LastSaveOk = true;
                return;
            }

            entry.TapShift = 0.0;
            entry.Taps = 0;
            if (entry.IsEmpty)
            {
                _values.Remove(key);
                if (Save())
                {
                    _pendingTapClear.Remove(key);
                }
                else
                {
                    _pendingTapClear.Add(key);
                    _unsavedTapKeys.Add(key);
                }
            }
            else
            {
                _values[key] = entry;
                if (Save())
                {
                    _pendingTapClear.Remove(key);
                }
                else
                {
                    _pendingTapClear.Add(key);
                    _unsavedTapKeys.Add(key);
                }
            }
        }

        public bool HasPendingTapClear(string artist, string title)
        {
            var key = TitleClean.Key(artist, title);
            return key.Length > 0 && _pendingTapClear.Contains(key);
        }

        public bool IsTapSaved(string artist, string title)
        {
            var key = TitleClean.Key(artist, title);
            if (key.Length == 0)
            {
                return true;
            }

            return !_unsavedTapKeys.Contains(key) && !_pendingTapClear.Contains(key);
        }

        public void SetLook(string artist, string title, string style, string colour)
        {
            LastSaveOk = false;
            var key = TitleClean.Key(artist, title);
            if (key.Length == 0)
            {
                return;
            }

            SongEntry entry;
            _values.TryGetValue(key, out entry);
            entry.Style = CleanField(style, 16);
            entry.Colour = CleanField(colour, 16);
            entry.Unused = false;
            Store(key, entry);
            if (!LastSaveOk)
            {
                _unsavedLookKeys.Add(key);
            }
        }

        /// <summary>
        /// 1.156.31: save the whole per-song look: style, accent colour, palette, emphasis,
        /// recent-word colour and fit box. The local flag lets a later folder scan mark the
        /// entry unused when that song file is renamed or removed.
        /// </summary>
        public void SetLook(string artist, string title, string style, string colour, string palette,
            bool emphasis, bool recent, double fitBox, bool local)
        {
            LastSaveOk = false;
            var key = TitleClean.Key(artist, title);
            if (key.Length == 0)
            {
                return;
            }

            SongEntry entry;
            _values.TryGetValue(key, out entry);
            entry.Style = CleanField(style, 16);
            entry.Colour = CleanField(colour, 16);
            entry.Palette = CleanPalette(palette);
            entry.HasEmphasis = true;
            entry.Emphasis = emphasis;
            entry.HasRecent = true;
            entry.Recent = recent;
            if (fitBox < ConfigRules.MaxBlockWidth.Min)
            {
                fitBox = ConfigRules.MaxBlockWidth.Min;
            }
            else if (fitBox > ConfigRules.MaxBlockWidth.Max)
            {
                fitBox = ConfigRules.MaxBlockWidth.Max;
            }

            entry.HasFitBox = true;
            entry.FitBox = (float)fitBox;
            entry.LocalFile = local;
            entry.Unused = false;
            Store(key, entry);
            if (!LastSaveOk)
            {
                _unsavedLookKeys.Add(key);
            }
        }

        private static string CleanPalette(string palette)
        {
            var clean = CleanField(palette, MaxPaletteChars);
            if (clean.Length == 0)
            {
                return string.Empty;
            }

            var parts = clean.Split(',', ';');
            var good = new List<string>();
            for (var i = 0; i < parts.Length; i++)
            {
                var token = parts[i].Trim();
                if (token.Length > 0 && PaletteCheck.IsColour(token) && good.Count < PaletteCheck.MaxColours)
                {
                    good.Add(token);
                }
            }

            return good.Count > 0 ? string.Join(",", good.ToArray()) : string.Empty;
        }

        /// <summary>1.156.31: keep the entry but mark it unused. It is never applied to another song.</summary>
        public bool MarkUnused(string artist, string title)
        {
            var key = TitleClean.Key(artist, title);
            if (key.Length == 0)
            {
                LastSaveOk = true;
                return true;
            }

            SongEntry entry;
            if (!_values.TryGetValue(key, out entry) || !entry.HasLook)
            {
                LastSaveOk = true;
                return true;
            }

            if (entry.Unused)
            {
                LastSaveOk = true;
                return true;
            }

            entry.Unused = true;
            _values[key] = entry;
            LastSaveOk = Save();
            if (!LastSaveOk)
            {
                _unsavedLookKeys.Add(key);
            }

            return LastSaveOk;
        }

        /// <summary>
        /// 1.156.31: mark local song entries whose song key is no longer in the folder as
        /// unused. Entries from other sources are left alone. The entry stays in Songs.txt.
        /// </summary>
        public int MarkUnusedForMissing(ICollection<string> liveKeys)
        {
            if (_values.Count == 0 || liveKeys == null)
            {
                return 0;
            }

            var keys = new List<string>(_values.Keys);
            var changed = 0;
            for (var i = 0; i < keys.Count; i++)
            {
                SongEntry entry;
                if (!_values.TryGetValue(keys[i], out entry) || entry.Unused || !entry.LocalFile ||
                    !entry.HasLook || liveKeys.Contains(keys[i]))
                {
                    continue;
                }

                entry.Unused = true;
                _values[keys[i]] = entry;
                _unsavedLookKeys.Add(keys[i]);
                changed++;
            }

            if (changed > 0)
            {
                LastSaveOk = Save();
                if (LastSaveOk)
                {
                    Note("Songs: " + changed + " song file(s) left the folder; their entries are marked unused.");
                }
                else
                {
                    for (var i = 0; i < keys.Count; i++)
                    {
                        SongEntry entry;
                        if (_values.TryGetValue(keys[i], out entry) && entry.Unused)
                        {
                            _unsavedLookKeys.Add(keys[i]);
                        }
                    }
                }
            }

            return changed;
        }

        public bool HasSavedLook(string artist, string title)
        {
            return Get(artist, title).HasSavedLook;
        }

        private void Store(string key, SongEntry entry)
        {
            if (entry.IsEmpty)
            {
                if (_values.Remove(key))
                {
                    Save();
                }
                else
                {
                    LastSaveOk = true;
                }

                return;
            }

            var evicted = string.Empty;
            var evictedEntry = new SongEntry();
            if (!_values.ContainsKey(key) && _values.Count >= MaxLines)
            {
                foreach (var existing in _values.Keys)
                {
                    evicted = existing;
                    break;
                }

                if (evicted.Length > 0)
                {
                    evictedEntry = _values[evicted];
                    _values.Remove(evicted);
                    if (!_capNoted)
                    {
                        _capNoted = true;
                        Note("Songs: Songs.txt keeps up to " + MaxLines +
                             " songs; one old entry was removed.");
                    }
                }
            }

            _values[key] = entry;
            if (!Save() && evicted.Length > 0)
            {
                _values[evicted] = evictedEntry;
                if (evictedEntry.HasTap)
                {
                    _unsavedTapKeys.Add(evicted);
                }

                if (evictedEntry.HasLook)
                {
                    _unsavedLookKeys.Add(evicted);
                }
            }
        }

        /// <summary>Write the file. A failure is not fatal: the words still work this session.</summary>
        public bool Save()
        {
            try
            {
                if (string.IsNullOrEmpty(_path))
                {
                    return false;
                }

                var folder = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                var sb = new StringBuilder(256);
                sb.AppendLine("# Liftoff Lyrics - what you chose for each song.");
                sb.AppendLine(FormatMarker);
                sb.AppendLine("# One line per song, tab separated: song key, then tap=<seconds>, taps=<count>,");
                sb.AppendLine("# style=<Block, Neon or LED>, colour=<hex>, palette=<hex list>, emphasis=<on/off>,");
                sb.AppendLine("# recent=<on/off>, fitbox=<metres>, local=<on/off>, unused=<on/off>.");
                sb.AppendLine("# Safe to delete: a song then uses the normal look.");
                var keys = new List<string>(_values.Keys);
                keys.Sort(StringComparer.Ordinal);
                for (var i = 0; i < keys.Count; i++)
                {
                    var key = keys[i];
                    var entry = _values[key];
                    sb.Append(key);
                    if (entry.HasTap)
                    {
                        sb.Append('\t').Append("tap=")
                            .Append(entry.TapShift.ToString("0.00", CultureInfo.InvariantCulture));
                        sb.Append('\t').Append("taps=").Append(entry.Taps);
                    }

                    if (!string.IsNullOrEmpty(entry.Style))
                    {
                        sb.Append('\t').Append("style=").Append(entry.Style);
                    }

                    if (!string.IsNullOrEmpty(entry.Colour))
                    {
                        sb.Append('\t').Append("colour=").Append(entry.Colour);
                    }

                    if (!string.IsNullOrEmpty(entry.Palette))
                    {
                        sb.Append('\t').Append("palette=").Append(entry.Palette);
                    }

                    if (entry.HasEmphasis)
                    {
                        sb.Append('\t').Append("emphasis=").Append(entry.Emphasis ? "on" : "off");
                    }

                    if (entry.HasRecent)
                    {
                        sb.Append('\t').Append("recent=").Append(entry.Recent ? "on" : "off");
                    }

                    if (entry.HasFitBox)
                    {
                        sb.Append('\t').Append("fitbox=")
                            .Append(entry.FitBox.ToString("0.###", CultureInfo.InvariantCulture));
                    }

                    if (entry.LocalFile)
                    {
                        sb.Append('\t').Append("local=on");
                    }

                    if (entry.Unused)
                    {
                        sb.Append('\t').Append("unused=on");
                    }

                    sb.AppendLine();
                }

                string error;
                if (FileResilience.WriteAtomic(_path, sb.ToString(), out error))
                {
                    _saveWarned = false;
                    LegacyFormatNotice = false;
                    LastSaveOk = true;
                    _pendingTapClear.Clear();
                    _unsavedTapKeys.Clear();
                    _unsavedLookKeys.Clear();
                    return true;
                }

                LastSaveOk = false;

                if (!_saveWarned)
                {
                    _saveWarned = true;
                    Note("Songs: Songs.txt could not be saved (" + error +
                         "); the look is kept for this session only.");
                }

                return false;
            }
            catch (Exception exception)
            {
                if (!_saveWarned)
                {
                    _saveWarned = true;
                    Note("Songs: Songs.txt could not be saved (" + exception.Message +
                         "); the look is kept for this session only.");
                }

                LastSaveOk = false;
                return false;
            }
        }

        private static string CleanField(string value, int max)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var clean = value.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            return clean.Length > max ? clean.Substring(0, max) : clean;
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
                    // A logger that fails must not stop the song memory.
                }
            }
        }
    }
}
