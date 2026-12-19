using System;

namespace LiftoffLyrics.Core
{
    public enum WorldStyle
    {
        Neon = 0,
        Channel = 1,
        Led = 2,
        Block = 3,
        Off = 4,
        Metal = 5
    }

    public static class WorldStyles
    {
        public const string DefaultName = "Neon";

        public static int Count
        {
            get { return 6; }
        }

        public static string Name(WorldStyle style)
        {
            switch (style)
            {
                case WorldStyle.Channel:
                    return "Channel";
                case WorldStyle.Led:
                    return "LED";
                case WorldStyle.Off:
                    return "Off";
                case WorldStyle.Block:
                    return "Block";
                case WorldStyle.Metal:
                    return "Metal";
                default:
                    return "Neon";
            }
        }

        public static WorldStyle Next(WorldStyle style)
        {
            // 1.143.0: Metal sits between Block and Off, whatever the enum numbers are.
            switch (style)
            {
                case WorldStyle.Neon:
                    return WorldStyle.Channel;
                case WorldStyle.Channel:
                    return WorldStyle.Led;
                case WorldStyle.Led:
                    return WorldStyle.Block;
                case WorldStyle.Block:
                    return WorldStyle.Metal;
                case WorldStyle.Metal:
                    return WorldStyle.Off;
                default:
                    return WorldStyle.Neon;
            }
        }

        public static bool ShowsWords(WorldStyle style)
        {
            return style != WorldStyle.Off;
        }

        public static bool IsSign(WorldStyle style)
        {
            return style == WorldStyle.Neon || style == WorldStyle.Channel ||
                   style == WorldStyle.Led || style == WorldStyle.Block || style == WorldStyle.Metal;
        }

        public static bool TryParse(string text, out WorldStyle style)
        {
            style = WorldStyle.Neon;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var name = text.Trim();
            if (string.Equals(name, "Neon", StringComparison.OrdinalIgnoreCase))
            {
                style = WorldStyle.Neon;
                return true;
            }

            if (string.Equals(name, "Channel", StringComparison.OrdinalIgnoreCase))
            {
                style = WorldStyle.Channel;
                return true;
            }

            if (string.Equals(name, "LED", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "Led", StringComparison.OrdinalIgnoreCase))
            {
                style = WorldStyle.Led;
                return true;
            }

            if (string.Equals(name, "Block", StringComparison.OrdinalIgnoreCase))
            {
                style = WorldStyle.Block;
                return true;
            }

            if (string.Equals(name, "Metal", StringComparison.OrdinalIgnoreCase))
            {
                style = WorldStyle.Metal;
                return true;
            }

            if (string.Equals(name, "Off", StringComparison.OrdinalIgnoreCase))
            {
                style = WorldStyle.Off;
                return true;
            }

            return false;
        }

        public static string AllNames
        {
            get { return "Neon, Channel, LED, Block, Metal or Off"; }
        }
    }
}