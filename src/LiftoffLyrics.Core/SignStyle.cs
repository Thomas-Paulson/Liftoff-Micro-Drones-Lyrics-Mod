using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.157.0: the physical sign-object style. Neon is the current look and the default, so
    /// every old config and the F6 word styles keep working unchanged. The other values build
    /// a real sign object for the word: a rooftop scaffold sign, big industrial channel
    /// letters, a vintage bulb marquee or a neon tube on a wall bracket.
    /// </summary>
    public enum SignStyle
    {
        Neon = 0,
        Rooftop = 1,
        Industrial = 2,
        Marquee = 3,
        Bracket = 4,
        /// <summary>1.159.0: one thick painted metal letter with a raised painted rim and an inset off-white plastic face.</summary>
        Painted = 5
    }

    public static class SignStyles
    {
        public const string DefaultName = "Neon";
        public const int Count = 6;

        public static readonly string[] Names =
        {
            "Neon", "Rooftop", "Industrial", "Marquee", "Bracket", "Painted"
        };

        public static string Name(SignStyle style)
        {
            switch (style)
            {
                case SignStyle.Rooftop:
                    return "Rooftop";
                case SignStyle.Industrial:
                    return "Industrial";
                case SignStyle.Marquee:
                    return "Marquee";
                case SignStyle.Bracket:
                    return "Bracket";
                case SignStyle.Painted:
                    return "Painted";
                default:
                    return "Neon";
            }
        }

        /// <summary>True for every style that builds one of the new physical sign objects.</summary>
        public static bool IsSignObject(SignStyle style)
        {
            return style == SignStyle.Rooftop || style == SignStyle.Industrial ||
                   style == SignStyle.Marquee || style == SignStyle.Bracket ||
                   style == SignStyle.Painted;
        }

        /// <summary>Strict parse: true only for a known name. Used by the control app.</summary>
        public static bool TryParse(string text, out SignStyle style)
        {
            style = SignStyle.Neon;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var name = text.Trim();
            for (var i = 0; i < Names.Length; i++)
            {
                if (string.Equals(Names[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    style = (SignStyle)i;
                    return true;
                }
            }

            return false;
        }

        /// <summary>A bad or empty value falls back to the current look, Neon.</summary>
        public static SignStyle ParseOrDefault(string text)
        {
            SignStyle style;
            return TryParse(text, out style) ? style : SignStyle.Neon;
        }

        public static string Describe(SignStyle style)
        {
            switch (style)
            {
                case SignStyle.Rooftop:
                    return "steel scaffold frame, lattice braces, feet and bolted letter boards";
                case SignStyle.Industrial:
                    return "deep channel letters, steel trim lip, acrylic back and neon tube inside";
                case SignStyle.Marquee:
                    return "painted metal can, chipped paint, border bulbs and bulb letters";
                case SignStyle.Bracket:
                    return "thick round neon tubes on a steel wall bracket with clips and transformer";
                case SignStyle.Painted:
                    return "one thick extruded metal letter with weathered blue paint, a raised painted rim and an inset white plastic face";
                default:
                    return "current look (Neon, Channel, LED, Block, Metal or Off on F6)";
            }
        }

        public static string AllNames
        {
            get { return "Neon, Rooftop, Industrial, Marquee, Bracket or Painted"; }
        }
    }
}
