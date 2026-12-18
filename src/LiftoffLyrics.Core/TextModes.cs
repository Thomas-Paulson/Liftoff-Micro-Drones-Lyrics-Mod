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
