using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The words that still have to be painted, in song order. Surfaces take a page each;
    /// whatever does not fit stays in the queue for the next surface.
    /// </summary>
    public sealed class WordQueue
    {
        /// <summary>Hard cap for one queued window, so a very long line cannot grow the queue without limit.</summary>
        public const int MaxQueuedWords = 256;

        private readonly List<WordToken> _tokens = new List<WordToken>();
        private int _cursor;
        private int _version;

        /// <summary>1.95.0: changes on every queue change, so callers can cache per-front-word work.</summary>
        public int Version
        {
            get { return _version; }
        }

        /// <summary>How many times the words now in front have already been split by a blocker.</summary>
        public int SplitDepth;

        public int Count
        {
            get { return _tokens.Count; }
        }

        public int Cursor
        {
            get { return _cursor; }
        }

        public int Remaining
        {
            get { return _tokens.Count - _cursor; }
        }

        public bool IsEmpty
        {
            get { return Remaining <= 0; }
        }

        /// <summary>Start a new word window (current line plus the next few).</summary>
        public void Reset(List<WordToken> tokens)
        {
            _tokens.Clear();
            if (tokens != null)
            {
                var take = System.Math.Min(tokens.Count, MaxQueuedWords);
                for (var i = 0; i < take; i++)
                {
                    _tokens.Add(tokens[i]);
                }
            }

            _cursor = 0;
            SplitDepth = 0;
            _version++;
        }

        /// <summary>
        /// What <see cref="Take"/> would give right now, without taking it. The painter needs
        /// the words before it can measure the box they would take on screen.
        /// </summary>
        public TextPage Peek(SurfaceCapacity capacity, IWordMeasure measure)
        {
            return SurfaceFitter.Fit(_tokens, _cursor, capacity, measure);
        }

        /// <summary>Take as many words as fit on one surface.</summary>
        public TextPage Take(SurfaceCapacity capacity, IWordMeasure measure)
        {
            var page = SurfaceFitter.Fit(_tokens, _cursor, capacity, measure);
            if (page.WordCount > 0)
            {
                _cursor += page.WordCount;
                _version++;
            }

            return page;
        }

        /// <summary>Drop words of lines older than <paramref name="minLine"/>: too late to paint them.</summary>
        public int SkipTo(int minLine)
        {
            var skipped = 0;
            while (_cursor < _tokens.Count && _tokens[_cursor].Line < minLine)
            {
                _cursor++;
                skipped++;
            }

            if (skipped > 0)
            {
                _version++;
            }

            return skipped;
        }

        /// <summary>
        /// 1.72.0: drop every cue that is already gone when a song starts or the listener
        /// seeks: a cue older than the usual 1.2 s late limit. The cut follows the same
        /// cue rules as the painter. A cue at exactly <paramref name="songTime"/> is due
        /// now, not gone; a cue inside the late limit is still due.
        /// </summary>
        public int SkipBefore(double songTime, LyricTrack track, CueRules rules)
        {
            if (_cursor >= _tokens.Count || track == null)
            {
                return 0;
            }

            if (rules.MaxWords <= 0 || rules.MaxChars <= 0)
            {
                rules = CueRules.Defaults();
            }

            var sheet = CueSheet.Build(_tokens, _cursor, _tokens.Count - _cursor, track, rules);
            var drop = 0;
            for (var i = 0; i < sheet.Bounds.Count; i++)
            {
                if (sheet.Times[i] + PieceRules.LateCueSeconds + 1e-9 < songTime)
                {
                    drop = sheet.Bounds[i];
                }
                else
                {
                    break;
                }
            }

            if (drop > _tokens.Count - _cursor)
            {
                drop = _tokens.Count - _cursor;
            }

            if (drop > 0)
            {
                _cursor += drop;
                _version++;
            }

            return drop;
        }

        /// <summary>
        /// Drop cues that would land after <paramref name="songTime"/>: used when the player
        /// stops mid-line, so the words left after the end of the audio can never fire.
        /// </summary>
        public int TrimAfter(double songTime, LyricTrack track, CueRules rules)
        {
            if (_cursor >= _tokens.Count || track == null)
            {
                return 0;
            }

            if (rules.MaxWords <= 0 || rules.MaxChars <= 0)
            {
                rules = CueRules.Defaults();
            }

            var remaining = _tokens.Count - _cursor;
            var sheet = CueSheet.Build(_tokens, _cursor, remaining, track, rules);
            var keep = remaining;
            for (var i = 0; i < sheet.Bounds.Count; i++)
            {
                if (sheet.Times[i] > songTime + 1e-9)
                {
                    keep = i == 0 ? 0 : sheet.Bounds[i - 1];
                    break;
                }
            }

            if (keep < 0)
            {
                keep = 0;
            }

            if (keep >= remaining)
            {
                return 0;
            }

            var removed = remaining - keep;
            _tokens.RemoveRange(_cursor + keep, removed);
            _version++;
            return removed;
        }

        /// <summary>Move the cursor forward without building a page (used by the gate view).</summary>
        public int Advance(int count)
        {
            if (count <= 0 || _cursor >= _tokens.Count)
            {
                return 0;
            }

            var take = System.Math.Min(count, _tokens.Count - _cursor);
            _cursor += take;
            if (take > 0)
            {
                _version++;
            }

            return take;
        }

        public int CurrentLine
        {
            get { return _cursor < _tokens.Count ? _tokens[_cursor].Line : -1; }
        }

        public List<WordToken> Window
        {
            get { return _tokens; }
        }
    }
}
