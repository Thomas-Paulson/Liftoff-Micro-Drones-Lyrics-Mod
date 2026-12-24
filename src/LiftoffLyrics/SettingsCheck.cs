using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using BepInEx.Logging;
using LiftoffLyrics.Core;

namespace LiftoffLyrics
{
    /// <summary>
    /// Reads every setting at start and puts it back inside a sane range. A value that is
    /// nonsense, out of range or not a number falls back to the shipped default; the change is
    /// said once in the log and written into the first-run report. The game is never stopped.
    /// </summary>
    internal static class SettingsCheck
    {
        /// <summary>Clamp everything. Returns what had to change, in plain words.</summary>
        public static List<string> Apply(Settings settings, ManualLogSource log)
        {
            var notes = new List<string>(8);
            if (settings == null)
            {
                return notes;
            }

            settings.WordHeight.Value = Float(settings.WordHeight, ConfigRules.WordHeight, notes);
            settings.LineSpacing.Value = Float(settings.LineSpacing, ConfigRules.LineSpacing, notes);
            settings.MaxRowsPerSurface.Value = Int(settings.MaxRowsPerSurface, ConfigRules.RowsPerSurface, notes);
            settings.SurfaceMargin.Value = Float(settings.SurfaceMargin, ConfigRules.SurfaceMargin, notes);
            settings.MaxBlockWidth.Value = Float(settings.MaxBlockWidth, ConfigRules.MaxBlockWidth, notes);
            settings.MinBlockWidth.Value = Float(settings.MinBlockWidth, ConfigRules.MinBlockWidth, notes);
            var minDistance = ConfigRules.Fix(ConfigRules.MinDistance, settings.MinDistance.Value, notes);
            var maxDistance = ConfigRules.Fix(ConfigRules.MaxDistance, settings.MaxDistance.Value, notes);
            ConfigRules.FixDistancePair(ref minDistance, ref maxDistance, notes);
            settings.MinDistance.Value = (float)minDistance;
            settings.MaxDistance.Value = (float)maxDistance;
            settings.LineAreaRadius.Value = Float(settings.LineAreaRadius, ConfigRules.LineAreaRadius, notes);
            settings.LineAhead.Value = Float(settings.LineAhead, ConfigRules.LineAhead, notes);
            settings.LineGap.Value = Float(settings.LineGap, ConfigRules.LineGap, notes);
            settings.ViewAngleDegrees.Value = Float(settings.ViewAngleDegrees, ConfigRules.ViewAngle, notes);
            settings.LookaheadLines.Value = Int(settings.LookaheadLines, ConfigRules.LookaheadLines, notes);
            settings.RaysPerSecond.Value = Float(settings.RaysPerSecond, ConfigRules.RaysPerSecond, notes);
            settings.MaxActiveSurfaces.Value = Int(settings.MaxActiveSurfaces, ConfigRules.MaxSurfaces, notes);
            settings.MaxVisibleWords.Value = Int(settings.MaxVisibleWords, ConfigRules.VisibleWords, notes);
            settings.MaxPaintPerScan.Value = Float(settings.MaxPaintPerScan, ConfigRules.MaxPaintPerScan, notes);

            settings.PaintHoldSeconds.Value = Float(settings.PaintHoldSeconds, ConfigRules.PaintHold, notes);
            settings.FadeSeconds.Value = Float(settings.FadeSeconds, ConfigRules.FadeSeconds, notes);
            settings.FadeInSeconds.Value = Float(settings.FadeInSeconds, ConfigRules.FadeInSeconds, notes);
            settings.LineCatchUpSeconds.Value = Float(settings.LineCatchUpSeconds, ConfigRules.LineCatchUp, notes);
            settings.HighlightDim.Value = Float(settings.HighlightDim, ConfigRules.DimUnsung, notes);

            settings.CueWords.Value = Int(settings.CueWords, ConfigRules.CueWords, notes);
            settings.CueChars.Value = Int(settings.CueChars, ConfigRules.CueChars, notes);
            settings.WriteSeconds.Value = Float(settings.WriteSeconds, ConfigRules.WriteSeconds, notes);
            var shortest = ConfigRules.Fix(ConfigRules.DwellMin, settings.DwellShortest.Value, notes);
            var longest = ConfigRules.Fix(ConfigRules.DwellMax, settings.DwellLongest.Value, notes);
            ConfigRules.FixDwellPair(ref shortest, ref longest, notes);
            settings.DwellShortest.Value = (float)shortest;
            settings.DwellLongest.Value = (float)longest;
            settings.TapWindow.Value = Float(settings.TapWindow, ConfigRules.TapWindow, notes);

            settings.NeonTubeRatio.Value = Float(settings.NeonTubeRatio, ConfigRules.TubeRatio, notes);
            settings.OutlineWidth.Value = Float(settings.OutlineWidth, ConfigRules.OutlineWidth, notes);
            // 1.113.0: a NaN curve flatness (or a bad curve value) must fall back, not
            // disable wall placement.
            settings.CurveFlatness.Value = Float(settings.CurveFlatness, ConfigRules.CurveFlatness, notes);
            settings.SceneLightTint.Value = Float(settings.SceneLightTint, ConfigRules.SceneLightTint, notes);
            settings.ShaderGradientStops.Value = Int(settings.ShaderGradientStops,
                ConfigRules.ShaderGradientStops, notes);
            settings.ShaderScrollSpeed.Value = Float(settings.ShaderScrollSpeed,
                ConfigRules.ShaderScroll, notes);
            settings.ShaderGlowPower.Value = Float(settings.ShaderGlowPower,
                ConfigRules.ShaderGlowPower, notes);
            settings.ShaderBevelDepth.Value = Float(settings.ShaderBevelDepth,
                ConfigRules.ShaderBevelDepth, notes);

            settings.OsdHeight.Value = Float(settings.OsdHeight, ConfigRules.OsdHeight, notes);
            settings.OsdDistance.Value = Float(settings.OsdDistance, ConfigRules.OsdDistance, notes);
            settings.OsdOffsetY.Value = Float(settings.OsdOffsetY, ConfigRules.OsdOffsetY, notes);

            settings.MidairWordHeight.Value = Float(settings.MidairWordHeight, ConfigRules.MidairWordHeight, notes);
            settings.MidairColumnWidth.Value = Float(settings.MidairColumnWidth, ConfigRules.MidairColumnWidth, notes);
            settings.MidairGapWidth.Value = Float(settings.MidairGapWidth, ConfigRules.MidairGapWidth, notes);
            settings.MidairRows.Value = Int(settings.MidairRows, ConfigRules.MidairRows, notes);
            settings.MidairFirstDistance.Value = Float(settings.MidairFirstDistance,
                ConfigRules.MidairFirstDistance, notes);
            settings.MidairSpacing.Value = Float(settings.MidairSpacing, ConfigRules.MidairSpacing, notes);
            settings.MidairMaxAge.Value = Float(settings.MidairMaxAge, ConfigRules.MidairMaxAge, notes);
            settings.MaxMidairPanels.Value = Int(settings.MaxMidairPanels, ConfigRules.MaxMidairPanels, notes);
            settings.PredictionConfidence.Value = Float(settings.PredictionConfidence,
                ConfigRules.PredictionConfidence, notes);

            var songFolder = FolderRules.Clean(settings.SongFolder.Value, FolderRules.DefaultSongFolder);
            if (!string.Equals(songFolder, settings.SongFolder.Value ?? string.Empty, StringComparison.Ordinal))
            {
                notes.Add("Song folder: '" + (settings.SongFolder.Value ?? string.Empty) +
                          "' is not a usable folder. " + FolderRules.DefaultSongFolder + " is used.");
                settings.SongFolder.Value = songFolder;
            }

            var lyricsFolder = FolderRules.Clean(settings.LyricsFolder.Value, FolderRules.DefaultLyricsFolder);
            if (!string.Equals(lyricsFolder, settings.LyricsFolder.Value ?? string.Empty, StringComparison.Ordinal))
            {
                notes.Add("Lyrics folder: '" + (settings.LyricsFolder.Value ?? string.Empty) +
                          "' is not a usable folder. " + FolderRules.DefaultLyricsFolder + " is used.");
                settings.LyricsFolder.Value = lyricsFolder;
            }

            settings.ResolveFolders();
            settings.PlainLineSeconds.Value = Double(settings.PlainLineSeconds, ConfigRules.PlainLineSeconds, notes);
            settings.MediaPollSeconds.Value = Float(settings.MediaPollSeconds, ConfigRules.MediaPoll, notes);
            settings.LookupTimeout.Value = Float(settings.LookupTimeout, ConfigRules.LookupTimeout, notes);
            settings.KeepCachedSongs.Value = Int(settings.KeepCachedSongs, ConfigRules.KeepCachedSongs, notes);
            settings.ResolveFolders();

            // Quality drives the pieces and the write speed; a bad name falls back to Normal.
            QualityValues quality;
            if (!QualityPresets.TryParse(settings.Quality.Value, out quality))
            {
                notes.Add("Quality: '" + settings.Quality.Value + "' is not Low, Normal or High. Normal is used.");
                settings.Quality.Value = QualityPresets.Default.Name;
            }

            settings.ApplyQuality();

            // Named choices: a blank or bad name falls back to the shipped default and is reported.
            PresetKind startPreset;
            var startPresetText = (settings.StartPreset.Value ?? string.Empty).Trim();
            if (string.Equals(startPresetText, "Off", StringComparison.OrdinalIgnoreCase))
            {
                settings.StartPreset.Value = "Off";
            }
            else if (!Presets.TryParse(startPresetText, out startPreset))
            {
                notes.Add("Start preset: '" + (settings.StartPreset.Value ?? string.Empty) +
                          "' is not Small, Medium, Large or Off. Medium is used.");
                settings.StartPreset.Value = Presets.Default.Name;
            }
            else
            {
                settings.StartPreset.Value = Presets.Get(startPreset).Name;
            }

            string cleanTextMode;
            if (!TextModes.TryParse(settings.TextMode.Value, out cleanTextMode))
            {
                notes.Add("Text mode: '" + (settings.TextMode.Value ?? string.Empty) +
                          "' is not Normal or Tricks. Normal is used.");
                settings.TextMode.Value = TextModes.Normal;
            }
            else
            {
                settings.TextMode.Value = cleanTextMode;
            }

            WorldStyle cleanStartStyle;
            if (!WorldStyles.TryParse(settings.StartStyle.Value, out cleanStartStyle))
            {
                notes.Add("Word style: '" + (settings.StartStyle.Value ?? string.Empty) +
                          "' is not Neon, Channel, LED, Block, Metal or Off. LED is used.");
                settings.StartStyle.Value = WorldStyles.Name(WorldStyle.Led);
            }
            else
            {
                settings.StartStyle.Value = WorldStyles.Name(cleanStartStyle);
            }

            // The new neon look settings: clamp numbers and fall back to Normal on a bad name.
            settings.NeonTubeThickness.Value = Float(settings.NeonTubeThickness, ConfigRules.NeonTubeThickness, notes);
            settings.NeonGlowStrength.Value = Float(settings.NeonGlowStrength, ConfigRules.NeonGlowStrength, notes);
            NeonLookQuality lookQuality;
            if (!NeonLookProfiles.TryParse(settings.NeonLookQualityName.Value, out lookQuality))
            {
                notes.Add("Neon look quality: '" + settings.NeonLookQualityName.Value +
                          "' is not Low, Normal or High. Normal is used.");
                settings.NeonLookQualityName.Value = "Normal";
            }

            // The line colours: at least one readable colour, never more than eight.
            var palette = PaletteCheck.Fix(settings.Palette.Value, notes);
            if (!string.Equals(palette, settings.Palette.Value, StringComparison.Ordinal))
            {
                settings.Palette.Value = palette;
            }

            settings.PaletteColors = Settings.ParsePalette(palette);

            // The custom shader gradient colours are hex too: bad entries fall back to the
            // shipped colour in that slot, and the config is written back with valid hex.
            var gradient = PaletteCheck.FixGradient(settings.ShaderGradientColours.Value, notes);
            if (!string.Equals(gradient, settings.ShaderGradientColours.Value, StringComparison.Ordinal))
            {
                settings.ShaderGradientColours.Value = gradient;
            }

            // Chosen emphasis and most-recent colours: six lowercase hex digits. A bad
            // value falls back to the shipped default and is reported once in the log.
            var accentRaw = settings.EmphasisAccentColour.Value ?? string.Empty;
            var accentHex = PaletteCheck.SafeColour(accentRaw, PaletteCheck.EmphasisGold);
            if (!PaletteCheck.IsColour(accentRaw))
            {
                notes.Add("Emphasis accent colour: '" + accentRaw + "' is not a hex colour. " +
                          PaletteCheck.EmphasisGold + " is used.");
            }

            if (!string.Equals(accentHex, accentRaw, StringComparison.Ordinal))
            {
                settings.EmphasisAccentColour.Value = accentHex;
            }

            var recentRaw = settings.MostRecentColourHex.Value ?? string.Empty;
            var recentHex = PaletteCheck.SafeColour(recentRaw, PaletteCheck.MostRecentColour);
            if (!PaletteCheck.IsColour(recentRaw))
            {
                notes.Add("Most recent word colour: '" + recentRaw + "' is not a hex colour. " +
                          PaletteCheck.MostRecentColour + " is used.");
            }

            if (!string.Equals(recentHex, recentRaw, StringComparison.Ordinal))
            {
                settings.MostRecentColourHex.Value = recentHex;
            }

            // The song picker memory: a bad song or scroll row falls back safely.
            var cleanSong = SongPickerPrefs.CleanSong(settings.RememberedSong.Value);
            if (!string.Equals(cleanSong, settings.RememberedSong.Value ?? string.Empty, StringComparison.Ordinal))
            {
                notes.Add("Last picked song: the value was bad and was cleared.");
                settings.RememberedSong.Value = cleanSong;
            }

            var cleanScroll = SongPickerPrefs.CleanScroll(settings.SongPickerScroll.Value);
            if (cleanScroll != settings.SongPickerScroll.Value)
            {
                notes.Add("Song picker scroll row: '" + settings.SongPickerScroll.Value +
                          "' is out of range. 0 is used.");
                settings.SongPickerScroll.Value = cleanScroll;
            }

            var cleanRecent = SongPickerPrefs.FormatRecent(
                SongPickerPrefs.ParseRecent(settings.RecentSongs.Value));
            if (!string.Equals(cleanRecent, settings.RecentSongs.Value ?? string.Empty, StringComparison.Ordinal))
            {
                notes.Add("Recent songs: the value was bad and was cleaned.");
                settings.RecentSongs.Value = cleanRecent;
            }

            CheckKeyClash(settings, log);

            if (notes.Count > 0 && log != null)
            {
                log.Warn("Config: " + notes.Count + " value(s) were out of range and were put back: " +
                               notes[0] + (notes.Count > 1 ? " (and " + (notes.Count - 1) + " more, see report.txt)" : string.Empty));
            }

            return notes;
        }

        /// <summary>
        /// Read the other plugins' config files, if they can be read, and say one line when a
        /// key we use is already used by another plugin. Nothing is changed; it is only said.
        /// </summary>
        public static void CheckKeyClash(Settings settings, ManualLogSource log)
        {
            if (settings == null || log == null)
            {
                return;
            }

            string folder = null;
            try
            {
                folder = BepInEx.Paths.ConfigPath;
            }
            catch (Exception)
            {
                folder = null;
            }

            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return;
            }

            string own;
            try
            {
                own = Path.GetFileName(Plugin.PluginGuid + ".cfg");
            }
            catch (Exception)
            {
                return;
            }

            var clashes = new List<string>(4);
            string[] files;
            try
            {
                files = Directory.GetFiles(folder, "*.cfg");
            }
            catch (Exception)
            {
                return;
            }

            var keys = settings.KeyList();
            for (var f = 0; f < files.Length; f++)
            {
                var name = Path.GetFileName(files[f]);
                if (string.Equals(name, own, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string text;
                try
                {
                    text = File.ReadAllText(files[f]);
                }
                catch (Exception)
                {
                    continue;
                }

                for (var k = 0; k < keys.Count; k++)
                {
                    var keyName = keys[k].Value.Value.ToString();
                    if (BindsKey(text, keyName))
                    {
                        clashes.Add(keyName + " is also set in " + name);
                    }
                }
            }

            if (clashes.Count > 0)
            {
                var line = "Keys: another plugin uses a key of ours: " + clashes[0];
                for (var i = 1; i < clashes.Count && i < 4; i++)
                {
                    line += "; " + clashes[i];
                }

                log.Warn(line + ". Our keys are the number pad; see report.txt.");
            }
        }

        /// <summary>True when a config file sets some key to this key name.</summary>
        private static bool BindsKey(string text, string keyName)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(keyName))
            {
                return false;
            }

            var index = 0;
            while (true)
            {
                index = text.IndexOf(keyName, index, StringComparison.Ordinal);
                if (index < 0)
                {
                    return false;
                }

                var lineStart = text.LastIndexOf('\n', index) + 1;
                var equals = text.IndexOf('=', lineStart);
                if (equals >= 0 && equals < index &&
                    text.Substring(equals + 1, index - equals - 1).Trim().Length == 0)
                {
                    var after = index + keyName.Length;
                    var tail = after < text.Length ? text.Substring(after, Math.Min(3, text.Length - after)) : string.Empty;
                    if (tail.TrimStart().StartsWith("\r", StringComparison.Ordinal) ||
                        tail.TrimStart().StartsWith("\n", StringComparison.Ordinal) ||
                        tail.Trim().Length == 0 || tail.TrimStart().StartsWith("#", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }

                index += keyName.Length;
            }
        }

        /// <summary>A one-line for the report: every value read, or what had to change.</summary>
        public static string Summary(List<string> notes)
        {
            if (notes == null || notes.Count == 0)
            {
                return "every value in range";
            }

            var first = notes[0];
            if (first.Length > 90)
            {
                first = first.Substring(0, 90) + "...";
            }

            return notes.Count + " value(s) put back: " + first;
        }

        private static float Float(ConfigEntry<float> entry, ConfigRule rule, List<string> notes)
        {
            var raw = entry.Value;
            var value = ConfigRules.Fix(rule, raw, notes);
            if (!ConfigRules.SameNumber(raw, value))
            {
                entry.Value = (float)value;
            }

            return entry.Value;
        }

        private static double Double(ConfigEntry<double> entry, ConfigRule rule, List<string> notes)
        {
            var raw = entry.Value;
            var value = ConfigRules.Fix(rule, raw, notes);
            if (!ConfigRules.SameNumber(raw, value))
            {
                entry.Value = value;
            }

            return entry.Value;
        }

        private static int Int(ConfigEntry<int> entry, ConfigRule rule, List<string> notes)
        {
            var value = ConfigRules.Fix(rule, entry.Value, notes);
            var whole = (int)Math.Round(value);
            if (whole != entry.Value)
            {
                entry.Value = whole;
            }

            return entry.Value;
        }
    }
}
