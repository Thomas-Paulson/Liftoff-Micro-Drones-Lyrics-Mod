namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Follows the loaded Unity scene. <see cref="Observe"/> returns true once for each new
    /// scene or scene count, and ignores the loading state so a half-loaded map is not reset
    /// twice. All state is plain values, so the offline tests can drive it without the game.
    /// </summary>
    public sealed class SceneWatch
    {
        private bool _has;
        private int _handle = -1;
        private int _sceneCount = -1;

        public bool HasScene
        {
            get { return _has; }
        }

        public int Handle
        {
            get { return _handle; }
        }

        public int SceneCount
        {
            get { return _sceneCount; }
        }

        public bool Observe(int handle, int sceneCount, bool loading)
        {
            if (loading || handle < 0)
            {
                return false;
            }

            if (!_has)
            {
                Remember(handle, sceneCount);
                return false;
            }

            if (handle == _handle && sceneCount == _sceneCount)
            {
                return false;
            }

            Remember(handle, sceneCount);
            return true;
        }

        public void Remember(int handle, int sceneCount)
        {
            _handle = handle;
            _sceneCount = sceneCount;
            _has = handle >= 0;
        }

        public void Forget()
        {
            _has = false;
            _handle = -1;
            _sceneCount = -1;
        }
    }

    /// <summary>
    /// A wall-hit cache that belongs to one scene only. A cached hit is accepted only when the
    /// stamp names the current scene; any other scene clears it, so a wall point from one map
    /// can never be reused in another.
    /// </summary>
    public sealed class SceneCacheStamp
    {
        private int _scene = -1;
        private bool _hasItems;

        public int Scene
        {
            get { return _scene; }
        }

        public bool HasItems
        {
            get { return _hasItems; }
        }

        public void Begin(int scene)
        {
            _scene = scene;
            _hasItems = false;
        }

        public void Store(int scene)
        {
            if (scene < 0)
            {
                Clear();
                return;
            }

            _scene = scene;
            _hasItems = true;
        }

        public bool BelongsTo(int scene)
        {
            return _hasItems && scene >= 0 && _scene == scene;
        }

        public bool Accept(int scene)
        {
            if (BelongsTo(scene))
            {
                return true;
            }

            Clear();
            return false;
        }

        public void Clear()
        {
            _hasItems = false;
            _scene = -1;
        }
    }
}
