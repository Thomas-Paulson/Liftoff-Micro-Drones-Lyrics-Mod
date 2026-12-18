using System.Globalization;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>Raw numbers for the cost report: texture bytes and plain number text.</summary>
    internal static class CostStats
    {
        /// <summary>Bytes of the texture's pixel storage, from width, height and format.</summary>
        public static long TextureBytes(Texture2D texture)
        {
            if (texture == null)
            {
                return 0;
            }

            var format = texture.format.ToString();
            int bytesPerPixel;
            if (format == "Alpha8" || format == "R8")
            {
                bytesPerPixel = 1;
            }
            else if (format == "RGB24")
            {
                bytesPerPixel = 3;
            }
            else if (format == "RGB565" || format == "RGBA4444" || format == "ARGB4444")
            {
                bytesPerPixel = 2;
            }
            else
            {
                bytesPerPixel = 4;
            }

            return (long)texture.width * texture.height * bytesPerPixel;
        }

        public static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Counts renderer components under one root, all of them whether enabled or not, and
        /// the draw calls the enabled ones submit this frame (one per material, at least one).
        /// </summary>
        public static void CountRenderers(GameObject root, out int renderers, out int drawCalls)
        {
            renderers = 0;
            drawCalls = 0;
            if (root == null)
            {
                return;
            }

            var all = root.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < all.Length; i++)
            {
                var renderer = all[i];
                if (renderer == null)
                {
                    continue;
                }

                renderers++;
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                var materials = renderer.sharedMaterials;
                drawCalls += materials != null && materials.Length > 0 ? materials.Length : 1;
            }
        }
    }
}
