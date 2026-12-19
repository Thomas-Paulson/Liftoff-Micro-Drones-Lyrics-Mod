using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.143.0: how words behave. Normal follows the player and uses the HUD. Tricks
    /// keeps each word fixed on its surface with collision, never docks it to the HUD,
    /// and lets it stay for 10 s before it fades, so you can fly tricks around it.
    /// </summary>
    public static class TextModes
    {
        public const string Normal = "Normal";
        public const string Tricks = "Tricks";
        public const double TricksHoldSeconds = 10.0;

        /// <summary>1.143.3: Tricks words are fully shown at or beyond this distance from the eyes.</summary>
        public const double TricksNearFullMetres = 4.0;

        /// <summary>1.143.3: Tricks words are fully hidden at or inside this distance from the eyes.</summary>
        public const double TricksNearGoneMetres = 2.5;

        /// <summary>
        /// 1.143.3: a Tricks word placed at or beyond this distance from the eyes gets the
        /// near fade. A closer backup word skips it, so it is never invisible when it appears.
        /// </summary>
        public const double TricksNearFadeMinMetres = 5.0;

        /// <summary>
        /// 1.143.3: Tricks near fade. 1 at 4 m or more, smooth fade to 0 at 2.5 m or less, so the
        /// word and its collision box go away before the drone reaches it and you can fly through.
        /// </summary>
        public static double TricksNearAlpha(double distanceToPieceMetres)
        {
            if (double.IsNaN(distanceToPieceMetres) || distanceToPieceMetres <= TricksNearGoneMetres)
            {
                return 0.0;
            }

            if (distanceToPieceMetres >= TricksNearFullMetres)
            {
                return 1.0;
            }

            var t = (distanceToPieceMetres - TricksNearGoneMetres) /
                    (TricksNearFullMetres - TricksNearGoneMetres);
            return t * t * (3.0 - 2.0 * t);
        }

        public static readonly string[] Names = { Normal, Tricks };

        public static bool IsTricks(string value)
        {
            return string.Equals((value ?? string.Empty).Trim(), Tricks, StringComparison.OrdinalIgnoreCase);
        }

        public static bool TryParse(string raw, out string name)
        {
            name = Normal;
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            var text = raw.Trim();
            if (string.Equals(text, Normal, StringComparison.OrdinalIgnoreCase))
            {
                name = Normal;
                return true;
            }

            if (string.Equals(text, Tricks, StringComparison.OrdinalIgnoreCase))
            {
                name = Tricks;
                return true;
            }

            return false;
        }

        public static string Label(string value)
        {
            return IsTricks(value) ? Tricks : Normal;
        }
    }
}
