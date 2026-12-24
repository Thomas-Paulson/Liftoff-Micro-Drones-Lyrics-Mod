using System;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Shared hex colour helpers. Kept free of other types so the companion app and the
    /// mod read and check colour values in exactly the same way.
    /// </summary>
    public static class ColourHex
    {
        /// <summary>Emphasis colour: gold. Kept beside the palette defaults.</summary>
        public const string EmphasisGold = "ffd23a";

        /// <summary>Emphasis colour: warm white, for pauses, punctuation and caps.</summary>
        public const string EmphasisWarmWhite = "fff1d0";

        /// <summary>The one chosen colour for the optional most-recent-word colour mode.</summary>
        public const string MostRecentColour = "fff1d0";

        /// <summary>
        /// Normal words skip palette colours this close to the emphasis gold, so only
        /// emphasis words look gold. Distance is in 0..1 RGB units.
        /// </summary>
        public const double EmphasisGoldAvoid = 0.24;

        /// <summary>Six lowercase hex digits, or the fallback when the value is missing or bad.</summary>
        public static string SafeColour(string value, string fallback)
        {
            if (!IsColour(value))
            {
                return fallback;
            }

            var text = value.Trim();
            if (text.Length > 0 && text[0] == '#')
            {
                text = text.Substring(1);
            }

            if (text.Length == 8)
            {
                text = text.Substring(2);
            }

            return text.ToLowerInvariant();
        }

        /// <summary>
        /// The colour for an emphasis mark: gold paths take the chosen accent colour,
        /// warm white and other colours stay as they are.
        /// </summary>
        public static string ResolveEmphasisColour(string markHex, string accentHex)
        {
            var accent = SafeColour(accentHex, EmphasisGold);
            if (!string.IsNullOrEmpty(markHex) &&
                string.Equals(markHex.Trim(), EmphasisGold, StringComparison.OrdinalIgnoreCase))
            {
                return accent;
            }

            return markHex;
        }

        /// <summary>True when a colour is close enough to the chosen accent colour to hide it.</summary>
        public static bool NearColour(byte r, byte g, byte b, string accentHex)
        {
            var hex = SafeColour(accentHex, EmphasisGold);
            var tr = int.Parse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var tg = int.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var tb = int.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var dr = (r - tr) / 255.0;
            var dg = (g - tg) / 255.0;
            var db = (b - tb) / 255.0;
            return dr * dr + dg * dg + db * db < EmphasisGoldAvoid * EmphasisGoldAvoid;
        }

        /// <summary>True when this entry is a colour the palette parser can read.</summary>
        public static bool IsColour(string entry)
        {
            if (string.IsNullOrEmpty(entry))
            {
                return false;
            }

            var text = entry.Trim();
            if (text.Length > 0 && text[0] == '#')
            {
                text = text.Substring(1);
            }

            if (text.Length != 6 && text.Length != 8)
            {
                return false;
            }

            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                var hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
