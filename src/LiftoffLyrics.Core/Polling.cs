using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The no-patches camera route. Whenever the game runs Update, it reads the main camera
    /// first; if that camera is missing or is an interface camera, it takes the fallback
    /// level camera. The class has no Unity types, so a headless check can feed it stand-in
    /// cameras and prove that every Update reads the main camera.
    /// </summary>
    public sealed class PollingRoute<T> where T : class
    {
        private readonly Func<T, bool> _usable;

        public PollingRoute(Func<T, bool> usable)
        {
            _usable = usable;
        }

        public int UpdateReads { get; private set; }
        public int MainCameraReads { get; private set; }
        public int FallbackReads { get; private set; }
        public T LastCamera { get; private set; }

        public T ReadInUpdate(Func<T> readMainCamera, Func<T> readFallback)
        {
            UpdateReads++;
            T main = null;
            if (readMainCamera != null)
            {
                MainCameraReads++;
                main = readMainCamera();
            }

            if (main != null && (_usable == null || _usable(main)))
            {
                LastCamera = main;
                return main;
            }

            if (readFallback != null)
            {
                FallbackReads++;
                var picked = readFallback();
                if (picked != null && (_usable == null || _usable(picked)))
                {
                    LastCamera = picked;
                    return picked;
                }
            }

            return null;
        }
    }
}
