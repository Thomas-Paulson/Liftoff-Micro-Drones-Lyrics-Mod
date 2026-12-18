using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Keeps a fixed number of text objects and reuses them. No allocation once the pool
    /// is warm, which is what keeps the plugin cheap in VR.
    /// </summary>
    public sealed class TextPool<T> where T : class
    {
        private readonly Func<T> _create;
        private readonly Stack<T> _retained = new Stack<T>();
        private readonly List<T> _active = new List<T>();

        public TextPool(Func<T> create, int maxRetained)
        {
            if (create == null)
            {
                throw new ArgumentNullException("create");
            }

            _create = create;
            MaxRetained = Math.Max(1, maxRetained);
        }

        public int MaxRetained { get; set; }

        public int ActiveCount
        {
            get { return _active.Count; }
        }

        public int RetainedCount
        {
            get { return _retained.Count; }
        }

        public int CreatedCount { get; private set; }

        public T ActiveAt(int index)
        {
            return _active[index];
        }

        public T Acquire()
        {
            T item;
            if (_retained.Count > 0)
            {
                item = _retained.Pop();
            }
            else
            {
                item = _create();
                CreatedCount++;
            }

            _active.Add(item);
            return item;
        }

        /// <summary>Returns false when the item was not active (double release).</summary>
        public bool Release(T item)
        {
            if (item == null)
            {
                return false;
            }

            if (!_active.Remove(item))
            {
                return false;
            }

            if (_retained.Count < MaxRetained)
            {
                _retained.Push(item);
            }

            return true;
        }

        public void ReleaseAll()
        {
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                Release(_active[i]);
            }
        }

        public void Shrink()
        {
            _retained.Clear();
        }
    }
}
