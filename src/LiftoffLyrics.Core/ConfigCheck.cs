using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// One setting and the range it is allowed to live in. A value that is nonsense, out of
    /// range or not a number falls back to the shipped default, and the change is said once.
    /// </summary>
    public struct ConfigRule
    {
        public string Name;
        public double Min;
        public double Max;
        public double Fallback;
        public bool Whole;

        /// <summary>True when the value had to change. <paramref name="used"/> is what to use.</summary>
        public bool Check(double raw, out double used)
        {
            used = raw;

            if (double.IsNaN(raw) || double.IsInfinity(raw))
            {
                used = Fallback;
                return true;
            }

            if (raw < Min)
            {
                used = Min;
                return true;
            }

            if (raw > Max)
            {
                used = Max;
                return true;
            }

            if (Whole)
            {
                var rounded = Math.Round(raw);
                if (Math.Abs(rounded - raw) > 1e-9)
                {
                    used = rounded;
                    return true;
                }
            }

            return false;
        }

        public string Range
        {
            get
            {
                return Show(Min) + " to " + Show(Max) + (Whole ? " (whole numbers)" : string.Empty) +
                       ", default " + Show(Fallback);
            }
        }

        public static string Show(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Every number a person can change, and its safe range. The numbers are the shipped
    /// defaults, so a file with a stray zero or a huge number lands back on the default.
    /// </summary>
    public static class ConfigRules
    {
        public static readonly ConfigRule WordHeight = Rule("Word height (m)", 0.10, 1.20, 0.35);
        public static readonly ConfigRule LineSpacing = Rule("Row spacing", 1.0, 2.0, 1.15);
        public static readonly ConfigRule RowsPerSurface = Whole("Rows per surface", 1, 6, 3);
        public static readonly ConfigRule SurfaceMargin = Rule("Surface margin (m)", 0.0, 2.0, 0.25);
        public static readonly ConfigRule MaxBlockWidth = Rule("Max block width (m)", 0.5, 12.0, 2.8);
        public static readonly ConfigRule MinBlockWidth = Rule("Min block width (m)", 0.1, 3.0, 0.55);
        public static readonly ConfigRule MinDistance = Rule("Min distance (m)", 1.0, 15.0, 1.0);
        public static readonly ConfigRule MaxDistance = Rule("Max distance (m)", 1.0, 350.0, 200.0);
        public static readonly ConfigRule LineAreaRadius = Rule("Line area radius (m)", 1.0, 15.0, 4.0);
        public static readonly ConfigRule LineAhead = Rule("Next line ahead (m)", 1.0, 40.0, 6.0);
        public static readonly ConfigRule LineGap = Rule("Gap between lines (m)", 0.5, 30.0, 4.0);
        public static readonly ConfigRule ViewAngle = Rule("View fan (degrees)", 20.0, 180.0, 90.0);
        public static readonly ConfigRule LookaheadLines = Whole("Lookahead lines", 1, 6, 2);
        public static readonly ConfigRule RaysPerSecond = Rule("Rays per second", 100.0, 4000.0, 600.0);

        /// <summary>How far a curved surface may fall away from the piece, in metres.</summary>
        public static readonly ConfigRule CurveFlatness = Rule("Curve flatness (m)", 0.01, 0.30, 0.05);
        public static readonly ConfigRule MaxSurfaces = Whole("Max surfaces with words", 1, 24, 14);
        public static readonly ConfigRule VisibleWords = Whole("Visible words", 1, 24, 12);
        public static readonly ConfigRule MaxPaintPerScan = Whole("New surfaces per scan", 1, 3, 2);

        /// <summary>Prediction confidence share: the default is 60 percent of past visits.</summary>
        public static readonly ConfigRule PredictionConfidence = Rule("Prediction confidence", 0.50, 0.95, 0.60);

        public static readonly ConfigRule PaintHold = Rule("Keep words after the line ends (s)", 0.0, 10.0, 2.5);
        public static readonly ConfigRule FadeSeconds = Rule("Fade out (s)", 0.05, 3.0, 1.2);
        public static readonly ConfigRule FadeInSeconds = Rule("Fade in (s)", 0.10, 0.60, 0.25);
        public static readonly ConfigRule LineCatchUp = Rule("Line catch up (s)", 0.5, 3.0, 1.5);

        /// <summary>How much an unsung word is dimmed. The top keeps a quarter of the paint.</summary>
        public static readonly ConfigRule DimUnsung = Rule("Dim unsung words", 0.0, 0.75, 0.45);

        public static readonly ConfigRule CueWords = Whole("Words per cue", 1, 6, 3);
        public static readonly ConfigRule CueChars = Whole("Characters per cue", 6, 40, 15);
        public static readonly ConfigRule WriteSeconds = Rule("Letter write time (s)", 0.01, 1.0, 0.12);
        public static readonly ConfigRule DwellMin = Rule("Shortest time a piece stays (s)", 0.3, 3.0, 1.2);
        public static readonly ConfigRule DwellMax = Rule("Longest time a piece stays (s)", 1.0, 8.0, 8.0);
        public static readonly ConfigRule TapWindow = Rule("Tap window (s)", 0.2, 3.0, 0.9);

        public static readonly ConfigRule TubeRatio = Rule("Neon tube radius", 0.010, 0.080, 0.030);
        public static readonly ConfigRule NeonTubeThickness = Rule("Neon tube thickness", 0.012, 0.060, 0.032);
        public static readonly ConfigRule NeonGlowStrength = Rule("Neon glow strength", 0.0, 2.0, 1.0);
        public static readonly ConfigRule OutlineWidth = Rule("Outline width", 0.0, 0.6, 0.18);
        public static readonly ConfigRule SceneLightTint = Rule("Scene light tint", 0.0, 1.0, 0.45);

        public static readonly ConfigRule ShaderGradientStops =
            Whole("Custom shader gradient stops", 2, 4, CustomShaderDefaults.Stops);
        public static readonly ConfigRule ShaderScroll = Rule("Custom shader scroll speed", 0.0, 1.0,
            CustomShaderDefaults.ScrollSpeed);
        public static readonly ConfigRule ShaderGlowPower = Rule("Custom shader glow power", 1.0, 12.0,
            CustomShaderDefaults.GlowPower);
        public static readonly ConfigRule ShaderBevelDepth = Rule("Custom shader bevel depth", 0.0, 0.5,
            CustomShaderDefaults.BevelDepth);

        public static readonly ConfigRule OsdHeight = Rule("On-screen text height", 0.005, 0.2, 0.022);
        public static readonly ConfigRule OsdDistance = Rule("On-screen distance (m)", 0.1, 3.0, 0.5);
        public static readonly ConfigRule OsdOffsetY = Rule("On-screen height offset (m)", -1.0, 1.0, -0.13);

        public static readonly ConfigRule MidairWordHeight = Rule("Gate word height (m)", 0.15, 2.0, 0.55);
        public static readonly ConfigRule MidairColumnWidth = Rule("Gate column width (m)", 0.4, 10.0, 3.6);
        public static readonly ConfigRule MidairGapWidth = Rule("Gate centre gap (m)", 0.9, 6.0, 2.2);
        public static readonly ConfigRule MidairRows = Whole("Rows per gate column", 1, 4, 2);
        public static readonly ConfigRule MidairFirstDistance = Rule("First gate distance (m)", 3.0, 40.0, 9.0);
        public static readonly ConfigRule MidairSpacing = Rule("Gate spacing (m)", 5.0, 60.0, 13.0);
        public static readonly ConfigRule MidairMaxAge = Rule("Gate lifetime (s)", 3.0, 120.0, 25.0);
        public static readonly ConfigRule MaxMidairPanels = Whole("Max gates at once", 1, 6, 4);

        public static readonly ConfigRule PlainLineSeconds = Rule("Seconds per line for plain .txt", 0.5, 15.0, 3.4);
        public static readonly ConfigRule MediaPoll = Rule("Media poll (s)", 0.5, 5.0, 0.5);
        public static readonly ConfigRule LookupTimeout = Rule("Lookup timeout (s)", 1.0, 5.0, 5.0);
        public static readonly ConfigRule KeepCachedSongs = Whole("Keep cached songs", 0, 10000, 200);

        /// <summary>Every rule, in the order the report lists them.</summary>
        public static List<ConfigRule> All()
        {
            return new List<ConfigRule>
            {
                WordHeight, LineSpacing, RowsPerSurface, SurfaceMargin, MaxBlockWidth, MinBlockWidth,
                MinDistance, MaxDistance, LineAreaRadius, LineAhead, LineGap, ViewAngle, LookaheadLines, RaysPerSecond,
                CurveFlatness,
                MaxSurfaces, VisibleWords, MaxPaintPerScan, PaintHold, FadeSeconds, FadeInSeconds, LineCatchUp, DimUnsung, CueWords, CueChars,
                WriteSeconds, DwellMin, DwellMax, TapWindow, TubeRatio, NeonTubeThickness, NeonGlowStrength, OutlineWidth,
                SceneLightTint, ShaderGradientStops, ShaderScroll, ShaderGlowPower, ShaderBevelDepth,
                OsdHeight, OsdDistance, OsdOffsetY, MidairWordHeight, MidairColumnWidth,
                MidairGapWidth, MidairRows, MidairFirstDistance, MidairSpacing, MidairMaxAge,
                MaxMidairPanels, PlainLineSeconds, MediaPoll, LookupTimeout, KeepCachedSongs
            };
        }

        /// <summary>
        /// Clamp one value and say what changed. <paramref name="notes"/> may be null.
        /// </summary>
        public static double Fix(ConfigRule rule, double raw, List<string> notes)
        {
            double used;
            if (!rule.Check(raw, out used))
            {
                return raw;
            }

            if (notes != null)
            {
                notes.Add(rule.Name + ": " + ConfigRule.Show(raw) + " is outside " + rule.Range +
                          ", using " + ConfigRule.Show(used));
            }

            return used;
        }

        /// <summary>
        /// True when a fixed value is close enough to what was loaded. A NaN or endless value
        /// is never the same, so a fallback is written back instead of being dropped.
        /// </summary>
        public static bool SameNumber(double raw, double used)
        {
            return !double.IsNaN(raw) && !double.IsNaN(used) && Math.Abs(raw - used) <= 1e-9;
        }

        /// <summary>
        /// Read a stored true/false setting safely. Any other text uses the fallback, so a
        /// bad config value keeps the shipped default (on for emphasis, off for most recent).
        /// </summary>
        public static bool ParseBool(string raw, bool fallback)
        {
            var text = (raw ?? string.Empty).Trim();
            if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) || text == "1" ||
                string.Equals(text, "on", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "yes", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase) || text == "0" ||
                string.Equals(text, "off", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "no", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return fallback;
        }

        /// <summary>The shortest stay must be under the longest one.</summary>
        public static void FixDwellPair(ref double shortest, ref double longest, List<string> notes)
        {
            if (longest >= shortest)
            {
                return;
            }

            var fixedLongest = Math.Max(shortest, DwellMax.Fallback);
            if (notes != null)
            {
                notes.Add("Longest time a piece stays: " + ConfigRule.Show(longest) +
                          " is under the shortest " + ConfigRule.Show(shortest) + ", using " +
                          ConfigRule.Show(fixedLongest));
            }

            longest = fixedLongest;
        }

        /// <summary>The far limit must not sit under the near limit.</summary>
        public static void FixDistancePair(ref double minDistance, ref double maxDistance, List<string> notes)
        {
            if (maxDistance >= minDistance)
            {
                return;
            }

            var fixedMax = Math.Max(minDistance, MaxDistance.Fallback);
            if (notes != null)
            {
                notes.Add("Max distance (m): " + ConfigRule.Show(maxDistance) +
                          " is under the min distance " + ConfigRule.Show(minDistance) + ", using " +
                          ConfigRule.Show(fixedMax));
            }

            maxDistance = fixedMax;
        }

        private static ConfigRule Rule(string name, double min, double max, double fallback)
        {
            var rule = new ConfigRule();
            rule.Name = name;
            rule.Min = min;
            rule.Max = max;
            rule.Fallback = fallback;
            rule.Whole = false;
            return rule;
        }

        private static ConfigRule Whole(string name, int min, int max, int fallback)
        {
            var rule = new ConfigRule();
            rule.Name = name;
            rule.Min = min;
            rule.Max = max;
            rule.Fallback = fallback;
            rule.Whole = true;
            return rule;
        }
    }

    /// <summary>The line colours: every entry must be six or eight hex digits.</summary>
    public static class PaletteCheck
    {
        public const string DefaultPalette = "ff8a3d,7ee787,79c0ff,ff7b72,f2cc60,e6a0ff";

        /// <summary>Emphasis colour: gold. Kept beside the palette defaults.</summary>
        public const string EmphasisGold = ColourHex.EmphasisGold;

        /// <summary>Emphasis colour: warm white, for pauses, punctuation and caps.</summary>
        public const string EmphasisWarmWhite = ColourHex.EmphasisWarmWhite;

        /// <summary>The one chosen colour for the optional most-recent-word colour mode.</summary>
        public const string MostRecentColour = ColourHex.MostRecentColour;

        /// <summary>Six lowercase hex digits, or the fallback when the value is missing or bad.</summary>
        public static string SafeColour(string value, string fallback)
        {
            return ColourHex.SafeColour(value, fallback);
        }

        /// <summary>
        /// The colour for an emphasis mark: gold paths take the chosen accent colour,
        /// warm white and other colours stay as they are.
        /// </summary>
        public static string ResolveEmphasisColour(string markHex, string accentHex)
        {
            return ColourHex.ResolveEmphasisColour(markHex, accentHex);
        }

        /// <summary>
        /// Normal words skip palette colours this close to the emphasis gold, so only
        /// emphasis words look gold. Distance is in 0..1 RGB units.
        /// </summary>
        public const double EmphasisGoldAvoid = ColourHex.EmphasisGoldAvoid;

        /// <summary>True when a colour is close enough to emphasis gold to hide it.</summary>
        public static bool NearEmphasisGold(byte r, byte g, byte b)
        {
            return NearColour(r, g, b, EmphasisGold);
        }

        /// <summary>True when a colour is close enough to the chosen accent colour to hide it.</summary>
        public static bool NearColour(byte r, byte g, byte b, string accentHex)
        {
            return ColourHex.NearColour(r, g, b, accentHex);
        }

        public const int MaxColours = 8;

        /// <summary>True when this entry is a colour the palette parser can read.</summary>
        public static bool IsColour(string entry)
        {
            return ColourHex.IsColour(entry);
        }

        /// <summary>How many entries read, how many do not.</summary>
        public static int Count(string value, out int valid, out int bad)
        {
            valid = 0;
            bad = 0;
            if (string.IsNullOrEmpty(value))
            {
                return 0;
            }

            var parts = value.Split(',', ';');
            for (var i = 0; i < parts.Length; i++)
            {
                var entry = parts[i].Trim();
                if (entry.Length == 0)
                {
                    continue;
                }

                if (IsColour(entry))
                {
                    valid++;
                }
                else
                {
                    bad++;
                }
            }

            return valid + bad;
        }

        /// <summary>
        /// A palette the parser can use: bad entries dropped, the number of colours capped,
        /// and the shipped palette when nothing readable is left.
        /// </summary>
        public static string Fix(string value, List<string> notes)
        {
            int valid;
            int bad;
            Count(value, out valid, out bad);
            if (valid == 0)
            {
                if (notes != null && !string.IsNullOrEmpty(value))
                {
                    notes.Add("Line colours: no readable colour in '" + value + "', using " +
                              DefaultPalette);
                }

                return DefaultPalette;
            }

            var kept = new List<string>(MaxColours);
            var parts = value.Split(',', ';');
            for (var i = 0; i < parts.Length && kept.Count < MaxColours; i++)
            {
                var entry = parts[i].Trim();
                if (!IsColour(entry))
                {
                    continue;
                }

                kept.Add(entry[0] == '#' ? entry.Substring(1) : entry);
            }

            var fixedValue = string.Join(",", kept.ToArray());
            if (notes != null)
            {
                if (bad > 0)
                {
                    notes.Add("Line colours: " + bad + " entry(ies) were not a colour and were dropped.");
                }

                if (parts.Length > MaxColours)
                {
                    notes.Add("Line colours: only the first " + MaxColours + " are used.");
                }
            }

            return fixedValue;
        }

        /// <summary>
        /// The custom shader gradient colours: up to four hex entries, comma separated.
        /// A missing or bad entry keeps the shipped colour in the same slot, as the shader
        /// reader already does, and the config is written back with readable hex only.
        /// </summary>
        public static string FixGradient(string value, List<string> notes)
        {
            var defaults = CustomShaderDefaults.Colours.Split(',');
            var result = new string[defaults.Length];
            var parts = (value ?? string.Empty).Split(',');
            var bad = 0;
            var extra = 0;
            for (var i = 0; i < defaults.Length; i++)
            {
                var entry = i < parts.Length ? parts[i].Trim() : string.Empty;
                if (entry.Length > 0 && IsColour(entry))
                {
                    result[i] = entry[0] == '#' ? entry.Substring(1) : entry;
                }
                else
                {
                    if (entry.Length > 0)
                    {
                        bad++;
                    }

                    result[i] = defaults[i];
                }
            }

            for (var i = defaults.Length; i < parts.Length; i++)
            {
                if (parts[i].Trim().Length > 0)
                {
                    extra++;
                }
            }

            var fixedValue = string.Join(",", result);
            if (notes != null)
            {
                if (bad > 0)
                {
                    notes.Add("Custom shader gradient colours: " + bad +
                              " entry(ies) were not a colour and the shipped colour was used.");
                }

                if (extra > 0)
                {
                    notes.Add("Custom shader gradient colours: only the first " + defaults.Length +
                              " colours are used.");
                }
            }

            return fixedValue;
        }

        /// <summary>The colours as 0..1 triples, for the report.</summary>
        public static string Describe(string value)
        {
            var text = new StringBuilder(48);
            var parts = (value ?? string.Empty).Split(',', ';');
            var written = 0;
            for (var i = 0; i < parts.Length; i++)
            {
                var entry = parts[i].Trim();
                if (!IsColour(entry))
                {
                    continue;
                }

                if (written > 0)
                {
                    text.Append(", ");
                }

                text.Append('#').Append(entry[0] == '#' ? entry.Substring(1) : entry);
                written++;
            }

            return written == 0 ? "none" : text.ToString();
        }
    }
}
