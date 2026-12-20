using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.156.10: caches the short "Words: ..." state text. The runtime asks every frame
    /// which surface holds the words; the text is only built when the state or count
    /// really changes, so a steady frame makes no string garbage.
    /// </summary>
    public sealed class WordsWhereState
    {
        public const int None = 0;
        public const int Gate = 1;
        public const int Wall = 2;
        public const int Canvas = 3;
        public const int Waiting = 4;

        private int _code = -1;
        private int _count = -1;

        public string Text { get; private set; }

        /// <summary>How many times the text changed since the last reset.</summary>
        public int Changes { get; private set; }

        public WordsWhereState()
        {
            Text = string.Empty;
        }

        /// <summary>True when the state changed and the text was rebuilt.</summary>
        public bool Update(int code, int count)
        {
            if (code == _code && count == _count)
            {
                return false;
            }

            _code = code;
            _count = count;
            Changes++;
            switch (code)
            {
                case Gate:
                    Text = "on a gate (" + count + " gate(s))";
                    break;
                case Wall:
                    Text = "on a wall (" + count + " piece(s))";
                    break;
                case Canvas:
                    Text = "on a world-space Canvas (Canvas text path)";
                    break;
                case Waiting:
                    Text = "no surface for this line yet";
                    break;
                default:
                    Text = string.Empty;
                    break;
            }

            return true;
        }

        /// <summary>Forget the last state, for a scene reset or a forced clear.</summary>
        public void Reset()
        {
            _code = -1;
            _count = -1;
            Text = string.Empty;
        }
    }

    /// <summary>
    /// 1.156.10: caches the "Artist - Title" prediction song key so a steady frame does
    /// not concatenate and trim the same two strings again.
    /// </summary>
    public sealed class SongKeyCache
    {
        private string _artist = string.Empty;
        private string _title = string.Empty;
        private string _key = string.Empty;
        private bool _set;

        public string Key(string artist, string title)
        {
            var nextArtist = artist ?? string.Empty;
            var nextTitle = title ?? string.Empty;
            if (_set && string.Equals(nextArtist, _artist, StringComparison.Ordinal) &&
                string.Equals(nextTitle, _title, StringComparison.Ordinal))
            {
                return _key;
            }

            _artist = nextArtist;
            _title = nextTitle;
            var song = (nextArtist + " - " + nextTitle).Trim();
            if (song == "-" || song.Length == 0)
            {
                song = "unknown song";
            }

            _key = song;
            _set = true;
            return song;
        }
    }
}
