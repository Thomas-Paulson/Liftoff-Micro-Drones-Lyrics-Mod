using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Which words of a song are up on a surface right now. The same words painted on a second
    /// wall are what showed them twice in the level. A piece holds the words of its own page,
    /// taken when the page is placed, so it grows cue by cue inside its own run and no other
    /// piece may take any of them. Words are known by their line and their place in that line,
    /// not by their place in a queue, so a page taken from another part of the song still finds
    /// the same words.
    /// </summary>
    public sealed class PlacedCues
    {
        private readonly HashSet<long> _keys = new HashSet<long>();

        /// <summary>A word is a line and its place in that line.</summary>
        public static long Key(int line, int wordInLine)
        {
            return ((long)line << 24) | (uint)(wordInLine & 0xFFFFFF);
        }

        /// <summary>The words of one page: <paramref name="count"/> of them from <paramref name="firstWord"/>.</summary>
        public static long[] Keys(IList<WordToken> window, int firstWord, int count)
        {
            if (window == null || count <= 0 || firstWord < 0)
            {
                return new long[0];
            }

            var last = firstWord + count;
            if (last > window.Count)
            {
                last = window.Count;
            }

            var keys = new long[last - firstWord];
            for (var i = firstWord; i < last; i++)
            {
                keys[i - firstWord] = Key(window[i].Line, window[i].WordInLine);
            }

            return keys;
        }

        /// <summary>Take a page of words. False when any of them is already up somewhere.</summary>
        public bool TryPlace(long[] keys)
        {
            if (keys == null || keys.Length == 0)
            {
                return false;
            }

            for (var i = 0; i < keys.Length; i++)
            {
                if (_keys.Contains(keys[i]))
                {
                    return false;
                }
            }

            for (var i = 0; i < keys.Length; i++)
            {
                _keys.Add(keys[i]);
            }

            return true;
        }

        /// <summary>Take words <paramref name="count"/> of one line, from <paramref name="firstWord"/>.</summary>
        public bool TryPlace(int line, int firstWord, int count)
        {
            if (count <= 0 || firstWord < 0)
            {
                return false;
            }

            var keys = new long[count];
            for (var i = 0; i < count; i++)
            {
                keys[i] = Key(line, firstWord + i);
            }

            return TryPlace(keys);
        }

        public bool Holds(long key)
        {
            return _keys.Contains(key);
        }

        /// <summary>True when any of these words is already up.</summary>
        public bool Holds(int line, int firstWord, int count)
        {
            for (var i = 0; i < count; i++)
            {
                if (_keys.Contains(Key(line, firstWord + i)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The piece went: its words may be placed again later.</summary>
        public void Forget(long[] keys)
        {
            if (keys == null)
            {
                return;
            }

            for (var i = 0; i < keys.Length; i++)
            {
                _keys.Remove(keys[i]);
            }
        }

        public void Forget(int line, int firstWord, int count)
        {
            for (var i = 0; i < count; i++)
            {
                _keys.Remove(Key(line, firstWord + i));
            }
        }

        public void Clear()
        {
            _keys.Clear();
        }

        /// <summary>
        /// After a seek back, words from the new playhead on may be placed again.
        /// Words before it stay placed.
        /// </summary>
        public void ForgetAfter(int line, int wordInLine)
        {
            if (line < 0)
            {
                _keys.Clear();
                return;
            }

            var toRemove = new List<long>(_keys.Count);
            foreach (var key in _keys)
            {
                var keyLine = (int)(key >> 24);
                var keyWord = (int)(key & 0xFFFFFF);
                if (keyLine > line || (keyLine == line && keyWord >= wordInLine))
                {
                    toRemove.Add(key);
                }
            }

            for (var i = 0; i < toRemove.Count; i++)
            {
                _keys.Remove(toRemove[i]);
            }
        }

        public int Count
        {
            get { return _keys.Count; }
        }
    }
}
