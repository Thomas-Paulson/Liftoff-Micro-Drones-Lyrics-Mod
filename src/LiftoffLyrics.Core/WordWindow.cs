using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The words that may stand on the wall at one time. Words enter in song order, never
    /// twice. When the window is full, the oldest word starts its fade; when the fade ends,
    /// its mesh is disposed. A word that is already in the window never moves.
    /// </summary>
    public sealed class WordWindow
    {
        public struct Entry
        {
            public int WordIndex;
            public long Key;
            public double ShowAt;
            public double FadeStart;
            public double DisposeAt;
            public bool Fading;
            public object Mesh;
        }

        private readonly List<Entry> _entries = new List<Entry>(16);
        private readonly HashSet<long> _seen = new HashSet<long>();
        private int _lastWord = -1;

        /// <summary>Most words that may be fully visible at once. At least one.</summary>
        public int Limit { get; private set; }

        /// <summary>How long a word fades before its mesh is disposed.</summary>
        public double FadeSeconds { get; private set; }

        /// <summary>Called when a word starts to fade. The caller fades its sign.</summary>
        public Action<Entry> Fade;

        /// <summary>Optional guard: false keeps a word in its own reading time from fading early.</summary>
        public Func<Entry, double, bool> CanFade;

        /// <summary>Called when a faded word leaves the window. The caller disposes its mesh.</summary>
        public Action<Entry> Dispose;

        public WordWindow()
        {
            Limit = 12;
            FadeSeconds = 1.2;
        }

        public int Count
        {
            get { return _entries.Count; }
        }

        /// <summary>Words that are not fading. This is the number the limit applies to.</summary>
        public int VisibleCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _entries.Count; i++)
                {
                    if (!_entries[i].Fading)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public IList<Entry> Entries
        {
            get { return _entries; }
        }

        public void Reset(int limit, double fadeSeconds)
        {
            _entries.Clear();
            _seen.Clear();
            _lastWord = -1;
            Limit = Math.Max(1, limit);
            FadeSeconds = Math.Max(0.0, fadeSeconds);
        }

        public void SetLimit(int limit)
        {
            Limit = Math.Max(1, limit);
        }

        /// <summary>
        /// Add the next word. False when the word is out of order or already in the window.
        /// When the window is full, the oldest word starts to fade first.
        /// </summary>
        public bool Add(int wordIndex, long key, double songTime, object mesh)
        {
            if (Limit <= 0 || wordIndex != _lastWord + 1 || _seen.Contains(key))
            {
                return false;
            }

            if (VisibleCount >= Limit)
            {
                StartFadeOldest(songTime);
                Update(songTime);
            }

            var entry = new Entry
            {
                WordIndex = wordIndex,
                Key = key,
                ShowAt = songTime,
                FadeStart = 0.0,
                DisposeAt = 0.0,
                Fading = false,
                Mesh = mesh
            };
            _entries.Add(entry);
            _seen.Add(key);
            _lastWord = wordIndex;
            return true;
        }

        /// <summary>Start fades for words over the limit, then dispose the ones whose fade ended.</summary>
        public void Update(double songTime)
        {
            while (VisibleCount > Limit)
            {
                if (!StartFadeOldest(songTime))
                {
                    break;
                }
            }

            for (var i = _entries.Count - 1; i >= 0; i--)
            {
                var entry = _entries[i];
                if (!entry.Fading || songTime < entry.DisposeAt)
                {
                    continue;
                }

                _entries.RemoveAt(i);
                _seen.Remove(entry.Key);
                if (Dispose != null)
                {
                    Dispose(entry);
                }
            }
        }

        /// <summary>Remove a word without disposing it. Used when another path retires the piece.</summary>
        public bool Remove(long key)
        {
            for (var i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Key == key)
                {
                    _entries.RemoveAt(i);
                    _seen.Remove(key);
                    return true;
                }
            }

            return false;
        }

        public bool Contains(long key)
        {
            return _seen.Contains(key);
        }

        private bool StartFadeOldest(double songTime)
        {
            for (var i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.Fading)
                {
                    continue;
                }

                if (CanFade != null && !CanFade(entry, songTime))
                {
                    continue;
                }

                entry.Fading = true;
                entry.FadeStart = songTime;
                entry.DisposeAt = songTime + FadeSeconds;
                _entries[i] = entry;
                if (Fade != null)
                {
                    Fade(entry);
                }

                return true;
            }

            return false;
        }
    }
}
