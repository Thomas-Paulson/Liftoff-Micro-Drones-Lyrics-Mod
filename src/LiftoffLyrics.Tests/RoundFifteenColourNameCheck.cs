using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.67 check for the "Current colour" value shown by the companion app and the
    /// F2/F6 menu. LyricRuntime.ColourName returned palette[index] directly, while
    /// SurfacePainter.ColourFor draws Normal words through EmphasisPalette.Pick, which
    /// skips palette entries that look like the emphasis gold when emphasis colour is on.
    /// With the default palette (ff8a3d,7ee787,79c0ff,ff7b72,f2cc60,e6a0ff), slot 4 is
    /// f2cc60 (near the emphasis gold), so the shown colour was the gold the words never use.
    /// </summary>
    internal static class RoundFifteenColourNameCheck
    {
        public static void Run()
        {
            Program.Section("Shown line colour matches the colour the words use (1.161.67)");
            var source = File.Exists("src/LiftoffLyrics/LyricRuntime.cs")
                ? File.ReadAllText("src/LiftoffLyrics/LyricRuntime.cs")
                : string.Empty;
            var start = source.IndexOf("public string ColourName", StringComparison.Ordinal);
            var end = source.IndexOf("public string PresetName", start, StringComparison.Ordinal);
            var body = start >= 0 && end > start
                ? source.Substring(start, end - start)
                : string.Empty;

            var usesPick = body.Contains("EmphasisPalette.Pick(") &&
                           body.Contains("ActiveEmphasis") &&
                           body.Contains("EmphasisColourHexNow");
            var rawIndex = body.Contains("Settings.HexColour(palette[index])");
            Program.Check(usesPick && !rawIndex,
                "ColourName picks the shown colour through EmphasisPalette.Pick with the live " +
                "emphasis setting and accent, not the raw palette entry (usesPick " + usesPick +
                ", rawIndex " + rawIndex + ")");

            // The default palette has one entry near the emphasis gold: slot 4 is skipped,
            // so usable slot 4 is the 6th entry, not the 5th.
            var entries = "ff8a3d,7ee787,79c0ff,ff7b72,f2cc60,e6a0ff".Split(',');
            var goldLike = new bool[entries.Length];
            for (var i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                goldLike[i] = PaletteCheck.NearColour(
                    Convert.ToByte(e.Substring(0, 2), 16),
                    Convert.ToByte(e.Substring(2, 2), 16),
                    Convert.ToByte(e.Substring(4, 2), 16),
                    PaletteCheck.EmphasisGold);
            }

            var usable = -1;
            var picked = string.Empty;
            for (var i = 0; i < entries.Length; i++)
            {
                if (goldLike[i])
                {
                    continue;
                }

                usable++;
                if (usable == 4)
                {
                    picked = entries[i];
                }
            }

            Program.Check(goldLike[4] && picked == "e6a0ff" && entries[4] == "f2cc60",
                "the default palette's slot 4 is near the emphasis gold (f2cc60) and the words " +
                "use e6a0ff there, so the raw entry was the wrong shown colour (goldLike " +
                goldLike[4] + ", picked " + picked + ")");
        }
    }
}
