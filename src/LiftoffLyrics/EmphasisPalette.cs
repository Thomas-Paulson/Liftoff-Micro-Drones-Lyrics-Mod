using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// Picks normal-word colours. When emphasis colour is on, palette colours that look
    /// like the emphasis gold are skipped, so normal words never steal the gold look.
    /// </summary>
    public static class EmphasisPalette
    {
        public static Color Pick(Color[] palette, int index, bool emphasisOn)
        {
            return Pick(palette, index, emphasisOn, PaletteCheck.EmphasisGold);
        }

        public static Color Pick(Color[] palette, int index, bool emphasisOn, string accentHex)
        {
            if (palette == null || palette.Length == 0)
            {
                return Color.white;
            }

            var start = Mathf.Abs(index);
            if (!emphasisOn)
            {
                return palette[start % palette.Length];
            }

            var usable = 0;
            for (var i = 0; i < palette.Length; i++)
            {
                if (!IsGoldLike(palette[i], accentHex))
                {
                    usable++;
                }
            }

            if (usable == 0)
            {
                return Color.white;
            }

            var slot = start % usable;
            for (var i = 0; i < palette.Length; i++)
            {
                if (IsGoldLike(palette[i], accentHex))
                {
                    continue;
                }

                if (slot == 0)
                {
                    return palette[i];
                }

                slot--;
            }

            return Color.white;
        }

        public static bool IsGoldLike(Color colour)
        {
            var r = (byte)Mathf.Clamp(Mathf.RoundToInt(colour.r * 255f), 0, 255);
            var g = (byte)Mathf.Clamp(Mathf.RoundToInt(colour.g * 255f), 0, 255);
            var b = (byte)Mathf.Clamp(Mathf.RoundToInt(colour.b * 255f), 0, 255);
            return PaletteCheck.NearEmphasisGold(r, g, b);
        }

        public static bool IsGoldLike(Color colour, string accentHex)
        {
            var r = (byte)Mathf.Clamp(Mathf.RoundToInt(colour.r * 255f), 0, 255);
            var g = (byte)Mathf.Clamp(Mathf.RoundToInt(colour.g * 255f), 0, 255);
            var b = (byte)Mathf.Clamp(Mathf.RoundToInt(colour.b * 255f), 0, 255);
            return PaletteCheck.NearColour(r, g, b, accentHex);
        }
    }
}
