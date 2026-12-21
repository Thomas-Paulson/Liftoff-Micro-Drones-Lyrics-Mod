using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    public enum SongSortOrder
    {
        Title,
        Artist,
        Length
    }

    /// <summary>Fixed sizes and row positions for the picker. The draw and the tests use these.</summary>
    public static class SongPickerLayout
    {
        public const float RowHeight = 32f;
        public const int VisibleRows = 9;
        public const float ScrollEase = 16f;
        public const float StickDeadzone = 0.35f;
        public const float StickFirstDelay = 0.35f;
        public const float StickRepeatSeconds = 0.16f;

        /// <summary>A held stick speeds up from the first repeat to this fast repeat.</summary>
        public const float StickFastRepeatSeconds = 0.06f;
        public const float StickAccelSeconds = 0.90f;

        /// <summary>The last rows before either end slow the repeat by this fraction at the end.</summary>
        public const float StickSlowRows = 2.0f;
        public const float StickEndMinScale = 0.35f;

        /// <summary>The first row at or above the top of the list.</summary>
        public static int FirstRow(float scroll)
        {
            return Math.Max(0, (int)Math.Floor(scroll));
        }

        /// <summary>The pixel offset of one screen row, with the smooth fraction kept.</summary>
        public static float RowTop(int screenRow, float scroll)
        {
            var first = FirstRow(scroll);
            var fraction = scroll - first;
            return (screenRow - first - fraction) * RowHeight;
        }

        /// <summary>Where the highlight box sits for the selected row on screen, or -1 when off view.</summary>
        public static float HighlightTop(int selected, float scroll)
        {
            var first = FirstRow(scroll);
            var row = selected - first;
            if (selected < 0 || row < 0 || row >= VisibleRows)
            {
                return -1f;
            }

            return RowTop(selected, scroll);
        }
    }

    /// <summary>Row text: title, artist, length and the playing or loading marker.</summary>
    public static class SongPickerFormat
    {
        public static string SortName(SongSortOrder sort)
        {
            if (sort == SongSortOrder.Artist)
            {
                return "Artist";
            }

            return sort == SongSortOrder.Length ? "Length" : "Title";
        }

        public static string RowLabel(SongInfo song, bool selected, bool playing, bool loading)
        {
            if (song == null)
            {
                return string.Empty;
            }

            var title = string.IsNullOrEmpty(song.Title) ? song.FileName : song.Title;
            var artist = string.IsNullOrEmpty(song.Artist) ? SongName.UnknownArtist : song.Artist;
            var marker = loading ? "  [loading]" : (playing ? "  [playing]" : string.Empty);
            return (selected ? "> " : "  ") + title + "  -  " + artist + "   " + song.LengthText + marker;
        }

        /// <summary>The typed filter line shown at the top of the list.</summary>
        public static string FilterLine(string filter)
        {
            var shown = string.IsNullOrEmpty(filter) ? "(none)" : filter + "_";
            return "Filter: " + shown;
        }

        public static string SearchLine(string filter, SongSortOrder sort)
        {
            return FilterLine(filter) + "    Sort: " + SortName(sort);
        }

        /// <summary>Clear line when nothing matches the typed filter.</summary>
        public static string EmptyLine(string filter)
        {
            return string.IsNullOrEmpty(filter)
                ? "No songs in the song folder."
                : "No songs match \"" + filter + "\".";
        }

        /// <summary>The shown row count, e.g. "3 of 14 songs".</summary>
        public static string CountLine(int visible, int total)
        {
            return visible + " of " + total + (total == 1 ? " song" : " songs");
        }
    }

    /// <summary>Safe values for the remembered song, scroll row and recent list in the settings file.</summary>
    public static class SongPickerPrefs
    {
        public const int MaxSongLength = 400;
        public const int MaxScrollRow = 100000;
        public const int MaxRecent = 10;
        public const char RecentSeparator = '|';

        /// <summary>A clean song path, or empty when the value is missing or bad.</summary>
        public static string CleanSong(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (value.Length > MaxSongLength)
            {
                return string.Empty;
            }

            for (var i = 0; i < value.Length; i++)
            {
                var ch = value[i];
                if (ch < ' ' || ch == 127)
                {
                    return string.Empty;
                }
            }

            var trimmed = value.Trim();
            if (trimmed.Length == 0 || trimmed.Length > MaxSongLength)
            {
                return string.Empty;
            }

            return trimmed;
        }

        /// <summary>A scroll row inside the safe range; a negative or nonsense value falls back to 0.</summary>
        public static int CleanScroll(int value)
        {
            if (value < 0 || value > MaxScrollRow)
            {
                return 0;
            }

            return value;
        }

        /// <summary>The saved recent song paths, newest first, cleaned and without repeats.</summary>
        public static List<string> ParseRecent(string value)
        {
            var paths = new List<string>(MaxRecent);
            if (string.IsNullOrEmpty(value))
            {
                return paths;
            }

            var parts = value.Split(RecentSeparator);
            for (var i = 0; i < parts.Length && paths.Count < MaxRecent; i++)
            {
                var clean = CleanSong(parts[i]);
                if (clean.Length == 0 || ContainsPath(paths, clean))
                {
                    continue;
                }

                paths.Add(clean);
            }

            return paths;
        }

        /// <summary>A safe value for the settings file: at most ten paths, newest first.</summary>
        public static string FormatRecent(IList<string> paths)
        {
            if (paths == null || paths.Count == 0)
            {
                return string.Empty;
            }

            var clean = new List<string>(MaxRecent);
            for (var i = 0; i < paths.Count && clean.Count < MaxRecent; i++)
            {
                var path = CleanSong(paths[i]);
                if (path.Length == 0 || ContainsPath(clean, path))
                {
                    continue;
                }

                clean.Add(path);
            }

            return string.Join(RecentSeparator.ToString(), clean.ToArray());
        }

        private static bool ContainsPath(List<string> paths, string path)
        {
            for (var i = 0; i < paths.Count; i++)
            {
                if (string.Equals(paths[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// The whole song picker as pure state: the list with its filter and sort, the selected
    /// row, the smooth scroll and the playing and loading marks. Nothing here touches a file;
    /// the catalog arrives from the background loader and the draw only reads this state.
    /// </summary>
    public sealed class SongPickerState
    {
        private readonly List<SongInfo> _all = new List<SongInfo>();
        private readonly List<SongInfo> _visible = new List<SongInfo>();
        private readonly Dictionary<string, SongInfo> _byPath =
            new Dictionary<string, SongInfo>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _recentPaths = new List<string>(SongPickerPrefs.MaxRecent);
        private readonly HashSet<string> _recentShown =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private float _scroll;
        private float _scrollTarget;
        private bool _stickHeld;
        private int _stickDirection;
        private double _stickNext;
        private double _stickHold;
        private string _playingPath = string.Empty;
        private string _loadingPath = string.Empty;
        private string _note = string.Empty;

        public SongPickerState()
        {
            Filter = string.Empty;
        }

        public bool Open { get; private set; }

        public string Filter { get; private set; }

        public SongSortOrder Sort { get; private set; }

        /// <summary>The selected row in the visible list, or -1 when no row is shown.</summary>
        public int Selected { get; private set; }

        public int Total
        {
            get { return _all.Count; }
        }

        public int VisibleCount
        {
            get { return _visible.Count; }
        }

        /// <summary>The shown top row as the smooth float value.</summary>
        public float Scroll
        {
            get { return _scroll; }
        }

        /// <summary>The row the smooth scroll is moving towards.</summary>
        public float ScrollTarget
        {
            get { return _scrollTarget; }
        }

        /// <summary>The remembered top row, rounded and clamped.</summary>
        public int ScrollRow
        {
            get { return (int)Math.Round(ClampScroll(_scrollTarget)); }
        }

        public float MaxScroll
        {
            get { return Math.Max(0f, _visible.Count - SongPickerLayout.VisibleRows); }
        }

        /// <summary>A short status line while the catalog loads or is empty.</summary>
        public string Note
        {
            get { return _note; }
            set { _note = value ?? string.Empty; }
        }

        public string SortName
        {
            get { return SongPickerFormat.SortName(Sort); }
        }

        /// <summary>The row count text for the list, e.g. "3 of 14 songs".</summary>
        public string CountText
        {
            get { return SongPickerFormat.CountLine(VisibleCount, Total); }
        }

        public bool IsPlaying(string path)
        {
            return SamePath(path, _playingPath);
        }

        public bool IsLoading(string path)
        {
            return SamePath(path, _loadingPath);
        }

        /// <summary>The remembered recent songs, newest first.</summary>
        public IList<string> RecentPaths
        {
            get { return _recentPaths; }
        }

        public int RecentCount
        {
            get { return _recentPaths.Count; }
        }

        public SongInfo SelectedSong
        {
            get { return Selected >= 0 && Selected < _visible.Count ? _visible[Selected] : null; }
        }

        public SongInfo SongAt(int visibleIndex)
        {
            return visibleIndex >= 0 && visibleIndex < _visible.Count ? _visible[visibleIndex] : null;
        }

        /// <summary>1.156.19: true when the current catalog still holds this song path.</summary>
        public bool HasSong(string path)
        {
            var clean = SongPickerPrefs.CleanSong(path);
            return clean.Length > 0 && _byPath.ContainsKey(clean);
        }

        public SongInfo AllSongAt(int index)
        {
            return index >= 0 && index < _all.Count ? _all[index] : null;
        }

        public void OpenPicker()
        {
            Open = true;
        }

        /// <summary>Closing keeps the filter, the selection and the scroll place.</summary>
        public void Close()
        {
            Open = false;
        }

        /// <summary>Take a new catalog without changing the selected song when it is still there.</summary>
        public void SetCatalog(IList<SongInfo> songs)
        {
            var previous = SelectedSong;
            var previousPath = previous != null ? previous.Path : string.Empty;
            var previousScroll = _scrollTarget;
            _all.Clear();
            _byPath.Clear();
            if (songs != null)
            {
                for (var i = 0; i < songs.Count; i++)
                {
                    var song = songs[i];
                    if (song != null)
                    {
                        _all.Add(song);
                        if (!string.IsNullOrEmpty(song.Path))
                        {
                            _byPath[song.Path] = song;
                        }
                    }
                }
            }

            for (var i = _recentPaths.Count - 1; i >= 0; i--)
            {
                if (!_byPath.ContainsKey(_recentPaths[i]))
                {
                    _recentPaths.RemoveAt(i);
                }
            }

            SortAll();
            Rebuild(previousPath, false);
            if (string.IsNullOrEmpty(previousPath))
            {
                SetScroll(previousScroll);
            }
            else
            {
                _scrollTarget = ClampScroll(_scrollTarget);
                EnsureVisible();
            }
        }

        /// <summary>Replace the recent list from saved paths, newest first. The list does not touch a file.</summary>
        public void SetRecents(IList<string> paths)
        {
            var keepPath = SelectedSong != null ? SelectedSong.Path : string.Empty;
            _recentPaths.Clear();
            if (paths != null)
            {
                for (var i = 0; i < paths.Count && _recentPaths.Count < SongPickerPrefs.MaxRecent; i++)
                {
                    var path = SongPickerPrefs.CleanSong(paths[i]);
                    if (path.Length > 0 && !SamePathInRecent(path))
                    {
                        _recentPaths.Add(path);
                    }
                }
            }

            Rebuild(keepPath, false);
            if (SelectedSong == null && _visible.Count > 0)
            {
                Selected = 0;
            }

            EnsureVisible();
        }

        /// <summary>Move a played song to the front of the ten-song recent list.</summary>
        public void RememberPlayed(string path)
        {
            var clean = SongPickerPrefs.CleanSong(path);
            if (clean.Length == 0)
            {
                return;
            }

            for (var i = _recentPaths.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_recentPaths[i], clean, StringComparison.OrdinalIgnoreCase))
                {
                    _recentPaths.RemoveAt(i);
                }
            }

            _recentPaths.Insert(0, clean);
            while (_recentPaths.Count > SongPickerPrefs.MaxRecent)
            {
                _recentPaths.RemoveAt(_recentPaths.Count - 1);
            }

            if (_all.Count > 0)
            {
                Rebuild(clean, false);
                if (SelectedSong == null && _visible.Count > 0)
                {
                    Selected = 0;
                }

                EnsureVisible();
            }
        }

        /// <summary>
        /// Put the list back where the last session left it. A missing song falls back to the
        /// first row and the top of the list; an out-of-range scroll is clamped and the
        /// selected row is always kept in view.
        /// </summary>
        public void Restore(string rememberedSong, int rememberedScroll)
        {
            var path = SongPickerPrefs.CleanSong(rememberedSong);
            var row = SongPickerPrefs.CleanScroll(rememberedScroll);
            var index = -1;
            if (path.Length > 0)
            {
                for (var i = 0; i < _visible.Count; i++)
                {
                    if (SamePath(_visible[i].Path, path))
                    {
                        index = i;
                        break;
                    }
                }
            }

            if (index < 0)
            {
                Selected = _visible.Count > 0 ? 0 : -1;
                SetScroll(0f);
                return;
            }

            Selected = index;
            SetScroll(row);
            EnsureVisible();
            _scroll = ClampScroll(_scrollTarget);
        }

        public void Move(int delta)
        {
            if (_visible.Count == 0)
            {
                return;
            }

            var next = Selected + delta;
            if (next < 0)
            {
                next = 0;
            }
            else if (next >= _visible.Count)
            {
                next = _visible.Count - 1;
            }

            Selected = next;
            EnsureVisible();
        }

        /// <summary>
        /// The stick or a held key. A positive axis means up the list, as Unity's Vertical axis
        /// does. The first push moves once, then the hold time ramps the repeat from slow to
        /// fast. Near either end of the list the repeat slows down again so a short list is
        /// easy to stop on a row.
        /// </summary>
        public void Stick(float axis, double deltaSeconds)
        {
            if (float.IsNaN(axis) || Math.Abs(axis) <= SongPickerLayout.StickDeadzone)
            {
                _stickHeld = false;
                _stickDirection = 0;
                _stickHold = 0.0;
                return;
            }

            var direction = axis > 0f ? -1 : 1;
            if (!_stickHeld || direction != _stickDirection)
            {
                _stickHeld = true;
                _stickDirection = direction;
                _stickHold = 0.0;
                _stickNext = SongPickerLayout.StickFirstDelay;
                Move(direction);
                return;
            }

            if (deltaSeconds <= 0.0)
            {
                return;
            }

            _stickHold += deltaSeconds;
            _stickNext -= deltaSeconds;
            var guard = 0;
            while (_stickNext <= 0.0 && guard++ < 8)
            {
                Move(direction);
                _stickNext += StickRepeat(direction);
            }

            if (guard >= 8)
            {
                _stickNext = 0.0;
            }
        }

        /// <summary>Seconds until the next held-stick move: ramps in, then slows near an end.</summary>
        public double StickRepeat(int direction)
        {
            var ramp = _stickHold / SongPickerLayout.StickAccelSeconds;
            if (ramp < 0.0)
            {
                ramp = 0.0;
            }
            else if (ramp > 1.0)
            {
                ramp = 1.0;
            }

            var repeat = SongPickerLayout.StickRepeatSeconds +
                         (SongPickerLayout.StickFastRepeatSeconds - SongPickerLayout.StickRepeatSeconds) * ramp;
            var edgeRows = direction < 0
                ? Selected
                : Math.Max(0, _visible.Count - 1 - Selected);
            var slow = SongPickerLayout.StickSlowRows;
            var scale = edgeRows >= slow
                ? 1.0
                : SongPickerLayout.StickEndMinScale +
                  (1.0 - SongPickerLayout.StickEndMinScale) * (edgeRows / slow);
            return repeat / scale;
        }

        /// <summary>Ease the shown scroll towards its target. Called from Update, not OnGUI.</summary>
        public void Tick(double deltaSeconds)
        {
            if (deltaSeconds <= 0.0)
            {
                return;
            }

            if (deltaSeconds > 0.1)
            {
                deltaSeconds = 0.1;
            }

            var gap = _scrollTarget - _scroll;
            if (Math.Abs(gap) < 0.0005f)
            {
                _scroll = _scrollTarget;
                return;
            }

            var step = 1f - (float)Math.Exp(-deltaSeconds * SongPickerLayout.ScrollEase);
            _scroll += gap * step;
            _scroll = ClampScroll(_scroll);
        }

        public void TypeChar(char c)
        {
            if (c < ' ' || c >= 127)
            {
                return;
            }

            if (Filter.Length >= 24)
            {
                return;
            }

            Filter = Filter + c;
            ResetStick();
            Rebuild(string.Empty, true);
            Selected = _visible.Count > 0 ? 0 : -1;
            SetScroll(0f);
        }

        public void Backspace()
        {
            if (Filter.Length == 0)
            {
                return;
            }

            Filter = Filter.Substring(0, Filter.Length - 1);
            ResetStick();
            Rebuild(string.Empty, true);
            Selected = _visible.Count > 0 ? 0 : -1;
            SetScroll(0f);
        }

        public void ClearFilter()
        {
            if (Filter.Length == 0)
            {
                return;
            }

            Filter = string.Empty;
            ResetStick();
            Rebuild(string.Empty, true);
            Selected = _visible.Count > 0 ? 0 : -1;
            SetScroll(0f);
        }

        public void ToggleSort()
        {
            var previous = SelectedSong;
            var previousPath = previous != null ? previous.Path : string.Empty;
            Sort = Sort == SongSortOrder.Title
                ? SongSortOrder.Artist
                : (Sort == SongSortOrder.Artist ? SongSortOrder.Length : SongSortOrder.Title);
            ResetStick();
            SortAll();
            Rebuild(previousPath, false);
            if (SelectedSong == null && _visible.Count > 0)
            {
                Selected = 0;
            }

            EnsureVisible();
        }

        /// <summary>The song under the highlight, or null when the list is empty.</summary>
        public SongInfo PickSelected()
        {
            return SelectedSong;
        }

        public void MarkPlaying(string path)
        {
            _playingPath = path ?? string.Empty;
        }

        public void MarkLoading(string path)
        {
            _loadingPath = path ?? string.Empty;
        }

        private void ResetStick()
        {
            _stickHeld = false;
            _stickDirection = 0;
            _stickHold = 0.0;
            _stickNext = 0.0;
        }

        private void SetScroll(float rows)
        {
            _scrollTarget = ClampScroll(rows);
            _scroll = _scrollTarget;
        }

        private float ClampScroll(float rows)
        {
            var max = MaxScroll;
            if (float.IsNaN(rows) || rows < 0f)
            {
                return 0f;
            }

            return rows > max ? max : rows;
        }

        private void EnsureVisible()
        {
            if (Selected < 0 || _visible.Count == 0)
            {
                _scrollTarget = 0f;
                return;
            }

            var first = SongPickerLayout.FirstRow(_scrollTarget);
            if (Selected < first)
            {
                _scrollTarget = Selected;
            }
            else if (Selected >= first + SongPickerLayout.VisibleRows)
            {
                _scrollTarget = Selected - SongPickerLayout.VisibleRows + 1;
            }

            _scrollTarget = ClampScroll(_scrollTarget);
        }

        private void SortAll()
        {
            _all.Sort(CompareSongs);
        }

        private bool SamePathInRecent(string path)
        {
            for (var i = 0; i < _recentPaths.Count; i++)
            {
                if (string.Equals(_recentPaths[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private void Rebuild(string keepPath, bool filterChanged)
        {
            _visible.Clear();
            var needle = (Filter ?? string.Empty).Trim();
            if (needle.Length == 0)
            {
                _recentShown.Clear();
                for (var i = 0; i < _recentPaths.Count; i++)
                {
                    SongInfo recent;
                    if (_byPath.TryGetValue(_recentPaths[i], out recent) && _recentShown.Add(recent.Path))
                    {
                        _visible.Add(recent);
                    }
                }

                for (var i = 0; i < _all.Count; i++)
                {
                    var song = _all[i];
                    if (_recentShown.Count == 0 || !_recentShown.Contains(song.Path))
                    {
                        _visible.Add(song);
                    }
                }
            }
            else
            {
                for (var i = 0; i < _all.Count; i++)
                {
                    var song = _all[i];
                    if ((song.Title ?? string.Empty).IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        (song.Artist ?? string.Empty).IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _visible.Add(song);
                    }
                }
            }

            var selected = 0;
            if (!string.IsNullOrEmpty(keepPath))
            {
                for (var i = 0; i < _visible.Count; i++)
                {
                    if (SamePath(_visible[i].Path, keepPath))
                    {
                        selected = i;
                        break;
                    }
                }
            }
            else if (!filterChanged && Selected >= 0 && Selected < _visible.Count)
            {
                selected = Selected;
            }

            Selected = _visible.Count > 0 ? selected : -1;
        }

        private int CompareSongs(SongInfo a, SongInfo b)
        {
            int result;
            if (Sort == SongSortOrder.Artist)
            {
                result = string.Compare(a.Artist ?? string.Empty, b.Artist ?? string.Empty,
                    StringComparison.OrdinalIgnoreCase);
                if (result == 0)
                {
                    result = string.Compare(a.Title ?? string.Empty, b.Title ?? string.Empty,
                        StringComparison.OrdinalIgnoreCase);
                }
            }
            else if (Sort == SongSortOrder.Length)
            {
                var aLength = a.LengthSeconds > 0.0 ? a.LengthSeconds : double.MaxValue;
                var bLength = b.LengthSeconds > 0.0 ? b.LengthSeconds : double.MaxValue;
                result = aLength.CompareTo(bLength);
                if (result == 0)
                {
                    result = string.Compare(a.Title ?? string.Empty, b.Title ?? string.Empty,
                        StringComparison.OrdinalIgnoreCase);
                }

                if (result == 0)
                {
                    result = string.Compare(a.Artist ?? string.Empty, b.Artist ?? string.Empty,
                        StringComparison.OrdinalIgnoreCase);
                }
            }
            else
            {
                result = string.Compare(a.Title ?? string.Empty, b.Title ?? string.Empty,
                    StringComparison.OrdinalIgnoreCase);
                if (result == 0)
                {
                    result = string.Compare(a.Artist ?? string.Empty, b.Artist ?? string.Empty,
                        StringComparison.OrdinalIgnoreCase);
                }
            }

            if (result == 0)
            {
                result = string.Compare(a.Path ?? string.Empty, b.Path ?? string.Empty,
                    StringComparison.OrdinalIgnoreCase);
            }

            return result;
        }

        private static bool SamePath(string a, string b)
        {
            return !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
