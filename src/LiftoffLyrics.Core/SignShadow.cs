namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Which signs cast and receive real shadows. A wall sign sits on a surface, so it takes
    /// the room's light and casts a shadow. A mid-air word has no surface, so it does neither.
    /// The Off style draws no sign and keeps every shadow off.
    /// </summary>
    public static class SignShadow
    {
        public static bool Casts(WorldStyle style, bool wallSign)
        {
            return style != WorldStyle.Off && wallSign;
        }

        public static bool Receives(WorldStyle style, bool wallSign)
        {
            return style != WorldStyle.Off && wallSign;
        }
    }
}
