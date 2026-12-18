using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// What a camera is, in plain numbers, so the choice of camera can be tested without Unity.
    /// </summary>
    public struct CameraFacts
    {
        public string Name;
        public string Tag;
        public bool Enabled;
        public double Depth;
        public int CullingMask;
    }

    /// <summary>
    /// Which camera shows what the pilot sees. Camera.main is not enough: in Liftoff it answered
    /// 'UIOverlayCamera', a camera over the interface at a place of its own, so words were painted
    /// from the wrong eye and never where he looked.
    /// </summary>
    public static class CameraChoice
    {
        /// <summary>Layer 0 is the level: a camera that cannot see it cannot show the level.</summary>
        public const int LevelLayer = 0;

        /// <summary>Names a camera that draws the interface, not the level.</summary>
        public static bool LooksLikeUi(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            var lower = name.ToLowerInvariant();
            return lower.Contains("ui") || lower.Contains("overlay") || lower.Contains("canvas") ||
                   lower.Contains("cursor") || lower.Contains("hud");
        }

        /// <summary>
        /// The index of the camera to paint from, or -1 when there is none. A camera wins when it
        /// is on, it is not an interface camera, it can see the level, and its depth is the highest.
        /// </summary>
        public static int Pick(IList<CameraFacts> cameras, int mainIndex)
        {
            if (cameras == null || cameras.Count == 0)
            {
                return -1;
            }

            var best = -1;
            var bestDepth = double.MinValue;
            for (var i = 0; i < cameras.Count; i++)
            {
                var camera = cameras[i];
                if (!camera.Enabled || LooksLikeUi(camera.Name))
                {
                    continue;
                }

                if ((camera.CullingMask & (1 << LevelLayer)) == 0)
                {
                    continue;
                }

                if (camera.Depth >= bestDepth)
                {
                    bestDepth = camera.Depth;
                    best = i;
                }
            }

            if (best >= 0)
            {
                return best;
            }

            // Nothing fits the rule: the game's own main camera is better than no camera, unless
            // it is the interface camera that caused this in the first place.
            if (mainIndex >= 0 && mainIndex < cameras.Count && !LooksLikeUi(cameras[mainIndex].Name))
            {
                return mainIndex;
            }

            return -1;
        }

        /// <summary>The cameras for the log, so the pick can be read back.</summary>
        public static string Describe(IList<CameraFacts> cameras, int chosen)
        {
            if (cameras == null || cameras.Count == 0)
            {
                return "no camera";
            }

            var parts = new List<string>(cameras.Count);
            for (var i = 0; i < cameras.Count; i++)
            {
                var camera = cameras[i];
                parts.Add((i == chosen ? "*" : "") + "'" + camera.Name + "'" +
                          (camera.Enabled ? "" : " (off)") + " depth " + camera.Depth.ToString("0.#") +
                          " mask " + camera.CullingMask.ToString("X"));
            }

            return string.Join("; ", parts);
        }
    }
}
