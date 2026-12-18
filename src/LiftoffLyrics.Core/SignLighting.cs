using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The lit level of a sign, from the light of the room. In a bright room the tube must
    /// read as a lit sign: its glass is lifted well above the room and the halo is tight.
    /// At night the glass can sit lower while the halo opens up, because the dark does the
    /// work. Same rule for the dots of a LED board, a little brighter than glass.
    /// </summary>
    public struct SignLightingValues
    {
        /// <summary>Multiplier on the glass colour. Above one: the game's bloom catches it.</summary>
        public double GlassGain;

        /// <summary>Size of the halo mesh, as a multiple of the glass.</summary>
        public double HaloScale;

        /// <summary>Opacity of the halo.</summary>
        public double HaloAlpha;

        /// <summary>Multiplier on the dots of a LED board.</summary>
        public double DotGain;
    }

    public static class SignLighting
    {
        public const double DayGlassGain = 2.10;
        public const double NightGlassGain = 1.30;
        public const double DayHaloScale = 1.35;
        public const double NightHaloScale = 2.20;
        public const double DayHaloAlpha = 0.06;
        public const double NightHaloAlpha = 0.42;
        public const double DayDotGain = 2.35;
        public const double NightDotGain = 1.55;

        /// <summary>Night is 0 for a bright room and 1 for a dark one.</summary>
        public static SignLightingValues For(double night)
        {
            var t = Math.Max(0.0, Math.Min(1.0, night));
            var values = new SignLightingValues();
            values.GlassGain = DayGlassGain + (NightGlassGain - DayGlassGain) * t;
            values.HaloScale = DayHaloScale + (NightHaloScale - DayHaloScale) * t;
            values.HaloAlpha = DayHaloAlpha + (NightHaloAlpha - DayHaloAlpha) * t;
            values.DotGain = DayDotGain + (NightDotGain - DayDotGain) * t;
            return values;
        }

        /// <summary>One short line for the log.</summary>
        public static string Describe(double night, double luminance)
        {
            var values = For(night);
            var room = night >= 0.5 ? "dark room" : "bright room";
            return room + " (light " + luminance.ToString("0.00") + "): glass " +
                   values.GlassGain.ToString("0.00") + "x, halo " + values.HaloScale.ToString("0.00") +
                   "x at " + values.HaloAlpha.ToString("0.00") + " alpha, dots " +
                   values.DotGain.ToString("0.00") + "x";
        }
    }
}
