using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Checks for the chosen emphasis accent colour and most-recent-word colour:
    /// defaults stay byte for byte as before, a chosen colour reaches every place the
    /// colour is used, a saved colour loads back, and a bad or missing value falls back.
    /// </summary>
    internal static class ColourChoiceCheck
    {
        public static void Run()
        {
            Program.Section("colour choice: emphasis accent and most-recent colours, saved, loaded and safe");
            CheckDefaultsByteForByte();
            CheckChosenColourReachesEveryPlace();
            CheckSavedColourLoadsBack();
            CheckBadValueFallsBack();
        }

        // ---------------------------------------------------------------- defaults

        private static void CheckDefaultsByteForByte()
        {
            var defaultStatus = ControlProtocol.FormatStatus(new ControlStatus());
            ControlStatus parsed;
            var problem = string.Empty;
            var parsedOk = ControlProtocol.TryParseStatus(defaultStatus, out parsed, out problem);
            var gold = new[] { FromHex("f2cc60") };
            var palette = new[] { FromHex("ff8a3d"), FromHex("7ee787"), FromHex("79c0ff"),
                FromHex("ff7b72"), FromHex("f2cc60"), FromHex("e6a0ff") };
            var pickOk = SameRgb(EmphasisPalette.Pick(palette, 4, true), 0xe6, 0xa0, 0xff) &&
                         SameRgb(EmphasisPalette.Pick(gold, 0, true), 0xff, 0xff, 0xff) &&
                         SameRgb(EmphasisPalette.Pick(gold, 0, false), 0xf2, 0xcc, 0x60) &&
                         EmphasisPalette.IsGoldLike(FromHex("ffd23a")) &&
                         !EmphasisPalette.IsGoldLike(FromHex("12ab34"));
            var mark = new EmphasisMark
            {
                Tier = EmphasisTier.Accent,
                Kind = EmphasisKind.Exclamation,
                Score = 3
            };
            var warm = EmphasisEffect.ColourHex(EmphasisKind.Exclamation, EmphasisTier.Accent);
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var sourceOk = settings.Contains("public readonly ConfigEntry<string> EmphasisAccentColour;") &&
                           settings.Contains("public readonly ConfigEntry<string> MostRecentColourHex;") &&
                           settings.Contains("EmphasisAccentColour = config.Bind(style, \"Emphasis accent colour (hex)\",") &&
                           settings.Contains("PaletteCheck.EmphasisGold") &&
                           settings.Contains("MostRecentColourHex = config.Bind(style, \"Most recent word colour (hex)\",") &&
                           settings.Contains("PaletteCheck.MostRecentColour") &&
                           settings.Contains("EmphasisAccentColour.Value = PaletteCheck.SafeColour(EmphasisAccentColour.Value,") &&
                           settings.Contains("MostRecentColourHex.Value = PaletteCheck.SafeColour(MostRecentColourHex.Value,");

            var ok = PaletteCheck.EmphasisGold == "ffd23a" &&
                     PaletteCheck.EmphasisWarmWhite == "fff1d0" &&
                     PaletteCheck.MostRecentColour == "fff1d0" &&
                     ControlSettings.EmphasisColourHexDefault == "ffd23a" &&
                     ControlSettings.MostRecentColourHexDefault == "fff1d0" &&
                     PaletteCheck.SafeColour(null, PaletteCheck.EmphasisGold) == "ffd23a" &&
                     PaletteCheck.SafeColour(string.Empty, PaletteCheck.MostRecentColour) == "fff1d0" &&
                     PaletteCheck.ResolveEmphasisColour(PaletteCheck.EmphasisGold, "ffd23a") == "ffd23a" &&
                     PaletteCheck.ResolveEmphasisColour(PaletteCheck.EmphasisWarmWhite, "ffd23a") ==
                     PaletteCheck.EmphasisWarmWhite &&
                     mark.ColourHex == PaletteCheck.EmphasisWarmWhite &&
                     warm == PaletteCheck.EmphasisWarmWhite &&
                     EmphasisEffect.ColourHex(EmphasisKind.LongHold, EmphasisTier.Strong) == "ffd23a" &&
                     PaletteCheck.NearEmphasisGold(0xf2, 0xcc, 0x60) &&
                     !PaletteCheck.NearEmphasisGold(0x12, 0xab, 0x34) &&
                     pickOk && parsedOk && parsed != null &&
                     parsed.EmphasisColourHex == "ffd23a" &&
                     parsed.MostRecentColourHex == "fff1d0" &&
                     !defaultStatus.Contains("emphasis_colour_hex") &&
                     !defaultStatus.Contains("most_recent_colour_hex") &&
                     defaultStatus.Contains("emphasis_colour=on\nmost_recent_colour=off\nsign_style=") &&
                     sourceOk;
            Program.Check(ok,
                "defaults stay byte for byte as today: emphasis gold ffd23a, warm white fff1d0 in the same slots, " +
                "most recent fff1d0, default palette gold f2cc60 still skipped, and the default status text gains no new bytes");
        }

        // ---------------------------------------------------------------- chosen colour

        private static void CheckChosenColourReachesEveryPlace()
        {
            var gold = PaletteCheck.EmphasisGold;
            var warm = PaletteCheck.EmphasisWarmWhite;
            var accent = PaletteCheck.SafeColour(" #12AB34 ", gold);
            var recent = PaletteCheck.SafeColour("ABCDEF", PaletteCheck.MostRecentColour);
            var two = new[] { FromHex("12ab34"), FromHex("7ee787") };
            var colourOk = accent == "12ab34" && recent == "abcdef" &&
                           PaletteCheck.ResolveEmphasisColour(gold, accent) == "12ab34" &&
                           PaletteCheck.ResolveEmphasisColour(warm, accent) == warm &&
                           PaletteCheck.ResolveEmphasisColour(string.Empty, accent) == string.Empty &&
                           PaletteCheck.NearColour(0x12, 0xab, 0x34, accent) &&
                           !PaletteCheck.NearColour(0xff, 0xd2, 0x3a, accent) &&
                           EmphasisPalette.IsGoldLike(FromHex("12ab34"), accent) &&
                           SameRgb(EmphasisPalette.Pick(two, 0, true, accent), 0x7e, 0xe7, 0x87) &&
                           SameRgb(EmphasisPalette.Pick(two, 0, true), 0x12, 0xab, 0x34);

            ControlSetting accentSetting;
            ControlSetting recentSetting;
            var problem = string.Empty;
            var parseOk = ControlSettings.TryParseSet(ControlSettings.EmphasisColourHexKey, "#12AB34",
                              out accentSetting, out problem) && accentSetting.TextValue == "12ab34" &&
                          ControlSettings.TryParseSet(ControlSettings.MostRecentColourHexKey, "ABCDEF",
                              out recentSetting, out problem) && recentSetting.TextValue == "abcdef" &&
                          ControlSettings.EmphasisColourHexKey == "emphasis_colour_hex" &&
                          ControlSettings.MostRecentColourHexKey == "most_recent_colour_hex";

            var command = new ControlCommand
            {
                Action = ControlProtocol.Set,
                Key = ControlSettings.EmphasisColourHexKey,
                Value = accent
            };
            ControlCommand parsedCommand;
            var commandOk = ControlProtocol.TryParseCommand(ControlProtocol.FormatCommand(command),
                                out parsedCommand, out problem) &&
                            parsedCommand.Key == ControlSettings.EmphasisColourHexKey &&
                            parsedCommand.Value == accent;

            var status = new ControlStatus
            {
                EmphasisColourHex = accent,
                MostRecentColourHex = recent
            };
            var statusText = ControlProtocol.FormatStatus(status);
            ControlStatus read;
            var statusOk = ControlProtocol.TryParseStatus(statusText, out read, out problem) &&
                           statusText.Contains("emphasis_colour_hex=12ab34") &&
                           statusText.Contains("most_recent_colour_hex=abcdef") &&
                           read.EmphasisColourHex == accent && read.MostRecentColourHex == recent &&
                           !ControlProtocol.FormatStatus(new ControlStatus { EmphasisColourHex = accent })
                               .Contains("most_recent_colour_hex");

            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var midair = Norm(Read("src", "LiftoffLyrics", "MidairView.cs"));
            var osd = Norm(Read("src", "LiftoffLyrics", "OsdView.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var mouseSettings = settings;

            var settingsOk = mouseSettings.Contains("EmphasisColourHexNow") &&
                             mouseSettings.Contains("RecentColourHexNow") &&
                             mouseSettings.Contains("PaletteCheck.SafeColour(");
            var place = Between(painter, "var normalColour = fixedColour.HasValue", "patch.Place(hit.Point");
            var wallColour = Between(painter, "private Color ColourFor(", "/// <summary>The split count");
            var recentField = Between(painter, "private Color _recentColour", "private readonly List<PaintPatch>");
            var refresh = Between(painter, "public void RefreshTextLook()", "private EmphasisMark EmphasisFor");
            var painterOk = place.Contains("PaletteCheck.ResolveEmphasisColour(emphasis.ColourHex, accentHex)") &&
                            place.Contains("_settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold") &&
                            recentField.Contains("_settings != null ? _settings.RecentColourHexNow : PaletteCheck.MostRecentColour") &&
                            recentField.Contains("Settings.ParseColour(hex) ?? Color.white") &&
                            wallColour.Contains("EmphasisPalette.Pick(palette, colourIndex,") &&
                            wallColour.Contains("_settings.EmphasisColourHexNow") &&
                            refresh.Contains("patch.RestoreEmphasis(emphasis, emphasisLocalWord);") &&
                            refresh.Contains("patch.RefreshEmphasisColour();") &&
                            refresh.Contains("MarkMostRecent(_mostRecentPatch);");

            var restore = Between(patch, "public void RestoreEmphasis(EmphasisMark emphasis, int localWord)",
                "public void RefreshEmphasisColour()");
            var recolour = Between(patch, "public void RefreshEmphasisColour()", "public void UpdateEmphasis(");
            var patchOk = restore.Contains("accentHex = _settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold") &&
                          restore.Contains("PaletteCheck.ResolveEmphasisColour(emphasis.ColourHex, accentHex)") &&
                          recolour.Contains("accentHex = _settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold") &&
                          recolour.Contains("PaletteCheck.ResolveEmphasisColour(_emphasis.ColourHex, accentHex)") &&
                          recolour.Contains("_sign.SetColour(_colour);") &&
                          recolour.Contains("_brightSign.SetColour(_brightColour);") &&
                          !recolour.Contains("Position =") && !recolour.Contains("Rebuild");

            var midairColour = Between(midair, "private Color ColourFor(", "private GatePanel Rent()");
            var osdColour = Between(osd, "private Color LineColour(", "private float BaseAlpha");
            var lit = Between(osd, "private void SetLitWord(int word, Color normal, int lineIndex)",
                "private string BuildLitText(int word)");
            var viewOk = midairColour.Contains("EmphasisPalette.Pick(palette, lineIndex,") &&
                         midairColour.Contains("_settings.EmphasisColourHexNow") &&
                         osdColour.Contains("EmphasisPalette.Pick(palette, lineIndex,") &&
                         osdColour.Contains("_settings.EmphasisColourHexNow") &&
                         lit.Contains("PaletteCheck.ResolveEmphasisColour(") &&
                         lit.Contains("_phrase.Marks[word].ColourHex, accentHex") &&
                         lit.Contains("_settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold") &&
                         lit.Contains("_settings.RecentColourHexNow") &&
                         lit.Contains("Settings.ParseColour(recentHex) ?? colour");

            var accentCase = Between(runtime, "case ControlSettings.EmphasisColourHexKey:",
                "case ControlSettings.MostRecentColourHexKey:");
            var recentCase = Between(runtime, "case ControlSettings.MostRecentColourHexKey:",
                "case ControlSettings.RememberTimingKey:");
            var runtimeOk = runtime.Contains("status.EmphasisColourHex = _settings.EmphasisColourHexNow;") &&
                            runtime.Contains("status.MostRecentColourHex = _settings.RecentColourHexNow;") &&
                            accentCase.Contains("_settings.EmphasisAccentColour.Value = PaletteCheck.SafeColour(setting.TextValue,") &&
                            accentCase.Contains("_painter.RefreshTextLook();") &&
                            recentCase.Contains("_settings.MostRecentColourHex.Value = PaletteCheck.SafeColour(setting.TextValue,") &&
                            recentCase.Contains("_painter.RefreshTextLook();");

            var formOk = form.Contains("MakeColourButton(look, \"Emphasis colour\", 16, 228, 250, 24,") &&
                         form.Contains("ControlSettings.EmphasisColourHexKey") &&
                         form.Contains("MakeColourButton(look, \"Most recent colour\", 270, 228, 250, 24,") &&
                         form.Contains("ControlSettings.MostRecentColourHexKey") &&
                         form.Contains("new ColorDialog()") &&
                         form.Contains("SendSet(tag.Key, chosen);") &&
                         form.Contains("SetColourButton(_btnEmphasisColour, status.EmphasisColourHex);") &&
                         form.Contains("SetColourButton(_btnRecentColour, status.MostRecentColourHex);");
            var f2Ok = mouse.Contains("\"Accent colour, gold: \" + OnOff(emphasisOn)") &&
                       mouse.Contains("_settings.EmphasisColour.Value = !_settings.EmphasisColour.Value;") &&
                       mouse.Contains("\"Recent word colour: \" + OnOff(recentOn)") &&
                       mouse.Contains("_settings.MostRecentColour.Value = !_settings.MostRecentColour.Value;");

            var ok = colourOk && parseOk && commandOk && statusOk && settingsOk && painterOk &&
                     patchOk && viewOk && runtimeOk && formOk && f2Ok;
            Program.Check(ok,
                "a chosen accent (" + accent + ") and most-recent colour (" + recent + ") reach every place: " +
                "palette gold avoidance, sign placement, restore and recolour on placed words, text-look refresh, " +
                "OSD lit word, most-recent patch and refresh, control status and set commands, companion pickers, " +
                "and F2 keeps its on/off keys");
        }

        // ---------------------------------------------------------------- saved colour loads back

        private static void CheckSavedColourLoadsBack()
        {
            var entries = new List<SettingsTextEntry>
            {
                new SettingsTextEntry
                {
                    Section = "4 - Look", Key = "Emphasis accent colour (hex)", Value = "12ab34"
                },
                new SettingsTextEntry
                {
                    Section = "4 - Look", Key = "Most recent word colour (hex)", Value = "abcdef"
                }
            };
            var savedText = SettingsText.Format(entries);
            var readAccent = SettingsUpgrade.ReadValue(savedText, "4 - Look", "Emphasis accent colour (hex)");
            var readRecent = SettingsUpgrade.ReadValue(savedText, "4 - Look", "Most recent word colour (hex)");
            var readMissing = SettingsUpgrade.ReadValue(savedText, "4 - Look", "No such colour key");
            var textRoundTrip = PaletteCheck.SafeColour(readAccent, PaletteCheck.EmphasisGold) == "12ab34" &&
                                PaletteCheck.SafeColour(readRecent, PaletteCheck.MostRecentColour) == "abcdef" &&
                                PaletteCheck.SafeColour(readMissing, PaletteCheck.EmphasisGold) ==
                                PaletteCheck.EmphasisGold;
            var store = Norm(Read("src", "LiftoffLyrics", "SettingsStore.cs"));
            var storeOk = store.Contains("foreach (var pair in config)") &&
                          store.Contains("pair.Value.GetSerializedValue()") &&
                          store.Contains("SettingsText.Format(entries)");

            var realRoundTrip = true;
            var detail = string.Empty;
#if PLUGIN_SETTINGS_AVAILABLE
            var folder = Path.Combine(Path.GetTempPath(), "ll-colour-saved-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var path = Path.Combine(folder, "com.freebuff.liftofflyrics.cfg");
                var config = new BepInEx.Configuration.ConfigFile(path, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(config);
                var fresh = new LiftoffLyrics.Settings(config, folder);
                var freshDefaults = fresh.EmphasisColourHexNow == "ffd23a" &&
                                    fresh.RecentColourHexNow == "fff1d0";
                fresh.EmphasisAccentColour.Value = "12AB34";
                fresh.MostRecentColourHex.Value = "ABCDEF";
                var notes = LiftoffLyrics.SettingsCheck.Apply(fresh, null);
                string saveError;
                var saved = LiftoffLyrics.SettingsStore.Save(fresh, out saveError);
                var savedFull = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
                var again = new BepInEx.Configuration.ConfigFile(path, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(again);
                var reloaded = new LiftoffLyrics.Settings(again, folder);
                var reloadNotes = LiftoffLyrics.SettingsCheck.Apply(reloaded, null);
                realRoundTrip = freshDefaults && notes != null && saved && string.IsNullOrEmpty(saveError) &&
                                savedFull.Contains("Emphasis accent colour (hex) = 12ab34") &&
                                savedFull.Contains("Most recent word colour (hex) = abcdef") &&
                                reloadNotes != null && reloaded.EmphasisColourHexNow == "12ab34" &&
                                reloaded.RecentColourHexNow == "abcdef";
                if (!realRoundTrip)
                {
                    detail = " [saved=" + saved + " err=" + saveError + " reload=" +
                             reloaded.EmphasisColourHexNow + "/" + reloaded.RecentColourHexNow + "]";
                }
            }
            catch (Exception exception)
            {
                realRoundTrip = false;
                detail = " [threw " + exception.GetType().Name + ": " + exception.Message + "]";
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch
                {
                }
            }
#endif
            Program.Check(textRoundTrip && storeOk && realRoundTrip,
                "a saved colour loads back: the config text reads the chosen hex for both keys and the store " +
                "writes every bound key" +
#if PLUGIN_SETTINGS_AVAILABLE
                "; a real config save and reload returns 12ab34 and abcdef with fresh defaults ffd23a and fff1d0"
#else
                "; the missing key reads empty and falls back to the default"
#endif
                + detail);
        }

        // ---------------------------------------------------------------- bad value falls back

        private static void CheckBadValueFallsBack()
        {
            var gold = PaletteCheck.EmphasisGold;
            var warm = PaletteCheck.MostRecentColour;
            var coreOk = PaletteCheck.SafeColour("purple", gold) == gold &&
                         PaletteCheck.SafeColour("not-a-colour", warm) == warm &&
                         PaletteCheck.SafeColour(null, gold) == gold &&
                         PaletteCheck.SafeColour(string.Empty, warm) == warm &&
                         PaletteCheck.SafeColour("#12AB34", gold) == "12ab34" &&
                         PaletteCheck.ResolveEmphasisColour(gold, "purple") == gold &&
                         PaletteCheck.ResolveEmphasisColour(gold, null) == gold &&
                         PaletteCheck.NearColour(0xff, 0xd2, 0x3a, "purple") &&
                         !PaletteCheck.NearColour(0x12, 0xab, 0x34, "purple");

            ControlSetting setting;
            var problem = string.Empty;
            var parseOk = !ControlSettings.TryParseSet(ControlSettings.EmphasisColourHexKey, "purple",
                              out setting, out problem) &&
                          problem.Contains("hex colour") &&
                          !ControlSettings.TryParseSet(ControlSettings.MostRecentColourHexKey, "zz",
                              out setting, out problem) &&
                          !ControlSettings.TryParseSet(ControlSettings.EmphasisColourHexKey, string.Empty,
                              out setting, out problem);
            var badCommand = new ControlCommand
            {
                Action = ControlProtocol.Set,
                Key = ControlSettings.EmphasisColourHexKey,
                Value = "purple"
            };
            ControlCommand ignored;
            var commandOk = !ControlProtocol.TryParseCommand(ControlProtocol.FormatCommand(badCommand),
                out ignored, out problem);

            var goodText = ControlProtocol.FormatStatus(new ControlStatus());
            var badText = goodText + "emphasis_colour_hex=purple\nmost_recent_colour_hex=zz\n";
            ControlStatus parsed;
            var statusOk = ControlProtocol.TryParseStatus(badText, out parsed, out problem) &&
                           parsed.EmphasisColourHex == gold && parsed.MostRecentColourHex == warm;

            var badSavedText = "[4 - Look]\r\nEmphasis accent colour (hex) = purple\r\n" +
                               "Most recent word colour (hex) = zz\r\n";
            var badRead = SettingsUpgrade.ReadValue(badSavedText, "4 - Look", "Emphasis accent colour (hex)");
            var badReadRecent = SettingsUpgrade.ReadValue(badSavedText, "4 - Look",
                "Most recent word colour (hex)");
            var textOk = PaletteCheck.SafeColour(badRead, gold) == gold &&
                         PaletteCheck.SafeColour(badReadRecent, warm) == warm &&
                         PaletteCheck.SafeColour(
                             SettingsUpgrade.ReadValue(badSavedText, "4 - Look", "Missing key"), gold) == gold;

            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var check = Norm(Read("src", "LiftoffLyrics", "SettingsCheck.cs"));
            var sourceOk = settings.Contains("EmphasisAccentColour.Value = PaletteCheck.SafeColour(EmphasisAccentColour.Value,") &&
                           settings.Contains("MostRecentColourHex.Value = PaletteCheck.SafeColour(MostRecentColourHex.Value,") &&
                           check.Contains("var accentHex = PaletteCheck.SafeColour(accentRaw, PaletteCheck.EmphasisGold);") &&
                           check.Contains("var recentHex = PaletteCheck.SafeColour(recentRaw, PaletteCheck.MostRecentColour);");

            var realOk = true;
            var detail = string.Empty;
#if PLUGIN_SETTINGS_AVAILABLE
            var folder = Path.Combine(Path.GetTempPath(), "ll-colour-bad-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var path = Path.Combine(folder, "com.freebuff.liftofflyrics.cfg");
                File.WriteAllText(path,
                    "[1 - General]\r\nSettings version = 1\r\n" +
                    "[4 - Look]\r\nEmphasis colour = true\r\nMost recent word colour = false\r\n" +
                    "Emphasis accent colour (hex) = purple\r\n" +
                    "Most recent word colour (hex) = not-a-colour\r\n");
                var config = new BepInEx.Configuration.ConfigFile(path, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(config);
                LiftoffLyrics.Settings loaded = null;
                var threw = string.Empty;
                try
                {
                    loaded = new LiftoffLyrics.Settings(config, folder);
                }
                catch (Exception exception)
                {
                    threw = exception.GetType().Name;
                }

                var notes = loaded != null ? LiftoffLyrics.SettingsCheck.Apply(loaded, null) : null;
                string saveError;
                var saved = loaded != null && LiftoffLyrics.SettingsStore.Save(loaded, out saveError);
                var savedFull = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
                var missingPath = Path.Combine(folder, "fresh.cfg");
                var freshConfig = new BepInEx.Configuration.ConfigFile(missingPath, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(freshConfig);
                var fresh = new LiftoffLyrics.Settings(freshConfig, folder);
                realOk = threw.Length == 0 && loaded != null && notes != null && saved &&
                         loaded.EmphasisColourHexNow == gold && loaded.RecentColourHexNow == warm &&
                         savedFull.Contains("Emphasis accent colour (hex) = " + gold) &&
                         savedFull.Contains("Most recent word colour (hex) = " + warm) &&
                         fresh.EmphasisColourHexNow == gold && fresh.RecentColourHexNow == warm;
                if (!realOk)
                {
                    detail = " [threw=" + threw + " notes=" + (notes == null ? -1 : notes.Count) +
                             " accent=" + (loaded != null ? loaded.EmphasisColourHexNow : "?") + "]";
                }
            }
            catch (Exception exception)
            {
                realOk = false;
                detail = " [threw " + exception.GetType().Name + ": " + exception.Message + "]";
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch
                {
                }
            }
#endif
            Program.Check(coreOk && parseOk && commandOk && statusOk && textOk && sourceOk && realOk,
                "a bad or missing colour value falls back to the default and never breaks loading: " +
                "purple and zz become ffd23a and fff1d0, bad set commands and status values are refused or replaced, " +
                "and missing keys use the defaults" + detail);
        }

        private static Color FromHex(string hex)
        {
            var r = int.Parse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var g = int.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var b = int.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }

        private static bool SameRgb(Color colour, int r, int g, int b)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(colour.r * 255f), 0, 255) == r &&
                   (byte)Mathf.Clamp(Mathf.RoundToInt(colour.g * 255f), 0, 255) == g &&
                   (byte)Mathf.Clamp(Mathf.RoundToInt(colour.b * 255f), 0, 255) == b;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var stop = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return stop > at ? text.Substring(at, stop - at) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }
    }
}
