using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
#if PLUGIN_SETTINGS_AVAILABLE
using BepInEx.Configuration;
#endif
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 overnight round. Real old config files (1.156.x and 1.161.6) are bound
    /// through the plugin Settings code with BepInEx ConfigFile, and old LyricOffsets.txt
    /// and Songs.txt files are loaded through the Core stores. The missing, empty and
    /// failing Groq key cases use the real AI path and a local HTTP 401 reply. No real
    /// Groq network call is made.
    /// </summary>
    internal static class UpgradeNoKeySafetyCheck
    {
        private const string FakeKey = "gsk_nokey_safety_fake_secret_do_not_leak";
        private const string SampleLrc =
            "[ar:Check Artist]\r\n" +
            "[ti:Safety Song]\r\n" +
            "[00:00.50]WOW!! alpha beta gamma\r\n" +
            "[00:03.00]plain words number one here\r\n" +
            "[00:06.00]plain words number two here\r\n" +
            "[00:09.00]plain words number three here\r\n" +
            "[00:12.00]plain words number four here\r\n" +
            "[00:15.00]plain words number five here\r\n";

        public static void Run()
        {
            Program.Section("1.161.16 overnight check: old config, LyricOffsets and Songs upgrade; no or bad AI key safety");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.161.16 overnight upgrade and no-key safety check");
            report.AppendLine();
#if PLUGIN_SETTINGS_AVAILABLE
            OldConfigUpgradeChecks(report);
#endif
            OldLyricOffsetsAndSongsChecks(report);
#if PLUGIN_SETTINGS_AVAILABLE
            RememberedSpotsSurviveOldConfigCheck(report);
#else
            Program.Skip("BepInEx.dll 5.4 is not present; real old-config binding checks skipped");
#endif
            MissingAndBadKeySafetyChecks(report);

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "upgrade-nokey-1.161.16.txt"), report.ToString());
            Program.Note("wrote testout/upgrade-nokey-1.161.16.txt");
        }

        // ------------------------------------------------------------------ old config

        private static bool Close(float a, float b)
        {
            return Math.Abs(a - b) < 0.0001f;
        }

#if PLUGIN_SETTINGS_AVAILABLE
        private sealed class ConfigCase
        {
            public string Path = string.Empty;
            public string PreparedState = string.Empty;
            public bool NeedsDefaults;
            public string Threw = string.Empty;
            public LiftoffLyrics.Settings Settings;
            public List<string> Notes;
            public bool Saved;
            public string SaveError = string.Empty;
            public string SavedText = string.Empty;
            public string GoodText = string.Empty;
            public bool ReloadPreparedCurrent;
            public LiftoffLyrics.Settings Reloaded;
            public List<string> ReloadNotes;
            public bool Resaved;
            public string ResaveError = string.Empty;
            public LiftoffLyrics.Settings Third;
            public List<string> ThirdNotes;
            public bool ThirdStable;
        }

        private static ConfigCase RunConfigCase(string root, string name, string text)
        {
            var result = new ConfigCase();
            var dir = Path.Combine(root, name);
            Directory.CreateDirectory(dir);
            result.Path = Path.Combine(dir, "com.freebuff.liftofflyrics.cfg");
            File.WriteAllText(result.Path, text, new UTF8Encoding(false));
            try
            {
                // Same order as Plugin.LoadSettingsSafe: make the ConfigFile, stop
                // BepInEx saving on every set, prepare the file, bind, check, save.
                var config = new ConfigFile(result.Path, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(config);
                var prepared = SettingsFileGuard.Prepare(result.Path, null);
                result.PreparedState = prepared.State.ToString();
                result.NeedsDefaults = prepared.NeedsDefaults;
                if (prepared.NeedsDefaults)
                {
                    result.Threw = "prepare asked for defaults: " + prepared.Message;
                    return result;
                }

                result.Settings = new LiftoffLyrics.Settings(config, dir);
                result.Notes = LiftoffLyrics.SettingsCheck.Apply(result.Settings, null);
                result.Saved = LiftoffLyrics.SettingsStore.Save(result.Settings, out result.SaveError);
                if (File.Exists(result.Path))
                {
                    result.SavedText = File.ReadAllText(result.Path);
                }

                var goodPath = SettingsFileGuard.LastGoodPathFor(result.Path);
                if (File.Exists(goodPath))
                {
                    result.GoodText = File.ReadAllText(goodPath);
                }

                if (!result.Saved)
                {
                    return result;
                }

                var again = SettingsFileGuard.Prepare(result.Path, null);
                result.ReloadPreparedCurrent = again.State == SettingsFileState.Current && !again.NeedsDefaults;
                if (!result.ReloadPreparedCurrent)
                {
                    return result;
                }

                var config2 = new ConfigFile(result.Path, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(config2);
                result.Reloaded = new LiftoffLyrics.Settings(config2, dir);
                result.ReloadNotes = LiftoffLyrics.SettingsCheck.Apply(result.Reloaded, null);
                result.Resaved = LiftoffLyrics.SettingsStore.Save(result.Reloaded, out result.ResaveError);
                if (result.Resaved)
                {
                    var config3 = new ConfigFile(result.Path, false);
                    LiftoffLyrics.SettingsStore.PrepareInMemory(config3);
                    result.Third = new LiftoffLyrics.Settings(config3, dir);
                    result.ThirdNotes = LiftoffLyrics.SettingsCheck.Apply(result.Third, null);
                    result.ThirdStable = string.Equals(LiftoffLyrics.SettingsStore.Serialize(config3),
                        File.ReadAllText(result.Path), StringComparison.Ordinal);
                }
            }
            catch (Exception exception)
            {
                result.Threw = exception.GetType().Name + ": " + exception.Message;
            }

            return result;
        }

        private static void OldConfigUpgradeChecks(StringBuilder report)
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-upgrade-cfg-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var old156 = RunConfigCase(root, "old156", OldConfigText(true));
                var old1616 = RunConfigCase(root, "old1616", OldConfigText(false));
                var oldStyle = RunConfigCase(root, "old-style-key", LegacyStyleOnlyConfig());

                var kept156 = old156.Threw.Length == 0 && old156.PreparedState == "OldVersion" &&
                              !old156.NeedsDefaults && old156.Notes != null && old156.Notes.Count == 0 &&
                              KeptOldValues(old156.Settings, true);
                Program.Check(kept156,
                    "old 1.156.x config binds without throwing, keeps every saved setting and picker path, " +
                    "adds the newer keys as their defaults and needs no clamp note" +
                    (old156.Threw.Length > 0 ? " (threw: " + old156.Threw + ")" : string.Empty));

                var kept1616 = old1616.Threw.Length == 0 && old1616.PreparedState == "Current" &&
                               !old1616.NeedsDefaults && old1616.Notes != null && old1616.Notes.Count == 0 &&
                               KeptOldValues(old1616.Settings, false);
                Program.Check(kept1616,
                    "old 1.161.6 config with Settings version = 1 binds without throwing, keeps the saved " +
                    "Sign style, AI emphasis, keys and picker memory, and gets the newer switches off by default" +
                    (old1616.Threw.Length > 0 ? " (threw: " + old1616.Threw + ")" : string.Empty));

                var savedOk = true;
                var savedDetail = string.Empty;
                for (var i = 0; i < 2; i++)
                {
                    var item = i == 0 ? old156 : old1616;
                    var label = i == 0 ? "1.156.x" : "1.161.6";
                    var clean = item.Threw.Length == 0 && item.Saved && string.IsNullOrEmpty(item.SaveError) &&
                                item.SavedText.Length > 0 && item.GoodText == item.SavedText &&
                                item.ReloadPreparedCurrent && item.Reloaded != null &&
                                item.ReloadNotes != null && item.ReloadNotes.Count == 0 &&
                                item.Resaved && string.IsNullOrEmpty(item.ResaveError) &&
                                item.Third != null && item.ThirdNotes != null && item.ThirdNotes.Count == 0 &&
                                item.ThirdStable;
                    var noUnknown = item.SavedText.IndexOf("Old removed key", StringComparison.Ordinal) < 0 &&
                                    item.SavedText.IndexOf("Old removed look key", StringComparison.Ordinal) < 0 &&
                                    item.SavedText.IndexOf("Removed old binding", StringComparison.Ordinal) < 0 &&
                                    item.SavedText.IndexOf("Word style (LED only)", StringComparison.Ordinal) < 0 &&
                                    item.SavedText.IndexOf("Old section", StringComparison.Ordinal) < 0 &&
                                    item.SavedText.IndexOf("Old option", StringComparison.Ordinal) < 0;
                    var hasCurrent = item.SavedText.IndexOf("Settings version = 1", StringComparison.Ordinal) >= 0 &&
                                     item.SavedText.IndexOf("Word style = F6", StringComparison.Ordinal) >= 0 &&
                                     item.SavedText.IndexOf("Last picked song = D:\\Music\\Beyonc\u00e9 - D\u00e9j\u00e0 Vu.ogg",
                                         StringComparison.Ordinal) >= 0;
                    var sameValues = item.Reloaded != null && KeptOldValues(item.Reloaded, i == 0) &&
                                     item.Third != null && KeptOldValues(item.Third, i == 0);
                    var ok = clean && noUnknown && hasCurrent && sameValues;
                    savedOk = savedOk && ok;
                    if (!ok)
                    {
                        savedDetail += " [" + label + ": saved=" + item.Saved + " err=" + item.SaveError +
                                       " reload=" + item.ReloadPreparedCurrent + " stable=" + item.ThirdStable +
                                       " unknownDrop=" + noUnknown + " reloaded=" + (item.Reloaded != null) +
                                       " values=" + sameValues + " notes=" + (item.ReloadNotes == null ? -1 : item.ReloadNotes.Count) +
                                       " resaved=" + item.Resaved + " thirdNotes=" +
                                       (item.ThirdNotes == null ? -1 : item.ThirdNotes.Count) + "]";
                    }
                }

                Program.Check(savedOk,
                    "the saved config from both old versions drops every unknown old key and section, writes " +
                    "Settings version = 1 and every known key, matches its .good copy, and reopens cleanly with " +
                    "no notes, every value kept and the same text on a second save" + savedDetail);

                var legacy = oldStyle.Threw.Length == 0 && oldStyle.PreparedState == "OldVersion" &&
                             oldStyle.Settings != null && oldStyle.Settings.KeyStyle.Value == KeyCode.F8 &&
                             oldStyle.Notes != null && oldStyle.Notes.Count == 0 &&
                             oldStyle.Saved && oldStyle.SavedText.IndexOf("Word style = F8", StringComparison.Ordinal) >= 0 &&
                             oldStyle.SavedText.IndexOf("Word style (LED only)", StringComparison.Ordinal) < 0 &&
                             oldStyle.SavedText.IndexOf("Removed old binding", StringComparison.Ordinal) < 0 &&
                             oldStyle.Reloaded != null && oldStyle.Reloaded.KeyStyle.Value == KeyCode.F8 &&
                             oldStyle.ReloadNotes != null && oldStyle.ReloadNotes.Count == 0;
                Program.Check(legacy,
                    "a config with only the old Word style (LED only) key carries that key to Word style, " +
                    "drops the old key and keeps the binding after a reload" +
                    (oldStyle.Threw.Length > 0 ? " (threw: " + oldStyle.Threw + ")" : string.Empty));

                report.AppendLine("Old config checks:");
                report.AppendLine("  old156: kept=" + kept156 + " saved=" + old156.Saved + " resaveStable=" + old156.ThirdStable);
                report.AppendLine("  old1616: kept=" + kept1616 + " saved=" + old1616.Saved + " resaveStable=" + old1616.ThirdStable);
                report.AppendLine("  legacy Word style (LED only): kept=" + legacy);
                report.AppendLine();
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                }
            }
        }

        private static bool KeptOldValues(LiftoffLyrics.Settings s, bool one156)
        {
            if (s == null)
            {
                return false;
            }

            var picker = "D:\\Music\\Beyonc\u00e9 - D\u00e9j\u00e0 Vu.ogg";
            var recent = picker + "|D:\\Music\\Other - Two.ogg";
            return s.Quality.Value == "High" && s.StartPreset.Value == "Off" &&
                   Close(s.WordHeight.Value, 0.42f) && s.MaxRowsPerSurface.Value == 2 &&
                   Close(s.MaxDistance.Value, 35f) && s.CueWords.Value == 4 && s.CueChars.Value == 18 &&
                   Close(s.TapWindow.Value, 0.7f) && Close(s.PaintHoldSeconds.Value, 3.0f) &&
                   Close(s.HighlightDim.Value, 0.50f) && s.StartStyle.Value == "Neon" &&
                   s.SignStyleName.Value == (one156 ? "Neon" : "Rooftop") &&
                   s.Palette.Value == "e6a0ff,79c0ff" && s.PaletteColors != null && s.PaletteColors.Length == 2 &&
                   s.EmphasisColour.Value && s.MostRecentColour.Value && s.AiEmphasis.Value &&
                   s.MidairOnStart.Value && Close(s.LookupTimeout.Value, 4f) && s.KeepCachedSongs.Value == 200 &&
                   s.KeyStyle.Value == KeyCode.F6 && s.KeyLater.Value == KeyCode.F12 &&
                   s.KeysMovedToNumberPad.Value && s.KeysMovedForPanel.Value &&
                   s.RememberedSong.Value == picker && s.RecentSongs.Value == recent &&
                   s.SongPickerScroll.Value == 3 &&
                   s.SongFolder.Value == "Music" && s.LyricsFolder.Value == "lyrics" &&
                   s.CacheFolder.Value == "lyrics" &&
                   !s.RememberSpots.Value && !s.NextLinePreview.Value && !s.RememberSongLook.Value &&
                   !s.NudgeLine.Value && !s.KeepCentreClear.Value && !s.QuietWhilePaused.Value &&
                   !s.HoldFinishedLines.Value && s.KeyStatusCard.Value == KeyCode.BackQuote;
        }

        private static void AddSection(StringBuilder sb, string section, params string[] lines)
        {
            sb.Append('[').Append(section).Append("]\r\n");
            for (var i = 0; i < lines.Length; i++)
            {
                sb.Append(lines[i]).Append("\r\n");
            }

            sb.Append("\r\n");
        }

        private static string OldConfigText(bool one156)
        {
            var sb = new StringBuilder();

            var general = new List<string>();
            if (!one156)
            {
                general.Add("Settings version = 1");
            }

            general.Add("Quality (Low, Normal or High) = High");
            general.Add("Start preset (Small, Medium, Large or Off) = Off");
            general.Add("Paint on surfaces at start = true");
            general.Add("Use Harmony camera hooks (advanced) = false");
            general.Add("Play the song in the Music folder at start = false");
            general.Add("On-screen lyrics at start = false");
            general.Add("Rays per second = 600");
            general.Add("Curve flatness (m) = 0.05");
            general.Add("Max surfaces with words = 20");
            general.Add("Visible words = 12");
            general.Add("Profile frames = false");
            general.Add("Diagnostic log = false");
            general.Add("New surfaces per scan = 2");
            general.Add("Placement debug overlay at start = false");
            general.Add("Predictive placement = true");
            general.Add("Prediction confidence = 0.60");
            general.Add("Ghost line = false");
            general.Add("Tap sync at start = false");
            general.Add("Old removed key = hello =");
            AddSection(sb, "1 - General", general.ToArray());

            AddSection(sb, "2 - Placement",
                "Word height (m) = 0.42",
                "HUD docking = true",
                "Occlusion HUD docking (over 35% hidden) = true",
                "Surface text faces the player = false",
                "Text mode (Normal or Tricks) = Normal",
                "Rows per surface = 2",
                "Row spacing = 1.2",
                "Surface margin (m) = 0.3",
                "Max block width (m) = 3.2",
                "Min block width (m) = 0.6",
                "Min distance (m) = 1",
                "Max distance (m) = 35",
                "Line area radius (m) = 4",
                "Next line ahead (m) = 6",
                "Gap between lines (m) = 4",
                "View fan (degrees) = 90",
                "Lookahead lines = 2");

            AddSection(sb, "3 - Timing",
                "Words per cue = 4",
                "Characters per cue = 18",
                "Letter write time (s) = 0.08",
                "Shortest time a piece stays (s) = 1.1",
                "Longest time a piece stays (s) = 7.5",
                "Tap window (s) = 0.7",
                "Keep words after the line ends (s) = 3.0",
                "Fade out (s) = 1.2",
                "Fade in (s) = 0.25",
                "Line catch up (s) = 1.5",
                "Dim unsung words (0 to 0.75) = 0.50",
                "Bright current word = true");

            var look = new List<string>();
            look.Add("Word style (Neon, Channel, LED, Block or Metal) = Neon");
            if (!one156)
            {
                look.Add("Sign style (Neon, Rooftop, Industrial, Marquee or Bracket) = Rooftop");
            }

            look.Add("Neon tube radius (fraction of word height) = 0.030");
            look.Add("Neon tube thickness (fraction of word height) = 0.032");
            look.Add("Neon glow strength = 1.0");
            look.Add("Neon backing plate = true");
            look.Add("Neon shadow and wall spill = true");
            look.Add("Neon look quality (Low, Normal or High) = Normal");
            look.Add("Neon stroke table = NeonGlyphs.txt");
            look.Add("Line colours = e6a0ff,79c0ff");
            look.Add("Emphasis colour = true");
            look.Add("Most recent word colour = true");
            look.Add("AI emphasis (uses Groq) = true");
            look.Add("Outline width = 0.18");
            look.Add("Scene light tint = 0.45");
            look.Add("Letter glow (TextMeshPro) = true");
            look.Add("Top-to-bottom letter gradient = false");
            look.Add("Per-letter colour offset = false");
            look.Add("Slow colour cycle = false");
            look.Add("Custom TMP shader = false");
            look.Add("Custom shader gradient stops = 4");
            look.Add("Custom shader gradient colours = 55cfa6,a9f66c,72f6a4,ffd23a");
            look.Add("Custom shader scroll speed = 0.08");
            look.Add("Custom shader glow power = 4.45");
            look.Add("Custom shader bevel depth = 0.10");
            look.Add("Old removed look key = 99");
            AddSection(sb, "4 - Look", look.ToArray());

            AddSection(sb, "5 - Text",
                "Use the game font = true",
                "Windows font name = Arial Black",
                "Outline font file =",
                "On-screen text height (m at 0.5 m) = 0.028",
                "On-screen distance (m) = 0.5",
                "On-screen height offset (m) = -0.13");

            AddSection(sb, "6 - Midair gates",
                "Midair gates at start = true",
                "Max gates at once = 4",
                "Word height (m) = 0.42",
                "Column width (m) = 3.6",
                "Centre gap (m) = 2.2",
                "Rows per column = 2",
                "First gate distance (m) = 9",
                "Gate spacing (m) = 13",
                "Gate lifetime (s) = 25");

            AddSection(sb, "7 - Lyrics",
                "Song folder = Music",
                "Lyrics folder = lyrics",
                "Seconds per line for plain .txt = 3.4",
                "Start the media watcher script = true",
                "Read the Windows media session directly = true",
                "Media poll (s) = 0.5",
                "Remember timing per song = true");

            AddSection(sb, "8 - Online lyrics",
                "Look up lyrics online = true",
                "Cache folder = lyrics",
                "Keep cached songs = 200",
                "Lookup timeout (s) = 4");

            var keys = new List<string>();
            keys.Add("Keys moved to the number pad = true");
            keys.Add("Keys moved for the panel = true");
            keys.Add("Toggle surface paint = Keypad1");
            keys.Add("Toggle on-screen lyrics = Keypad2");
            keys.Add("Toggle midair gates = Keypad3");
            keys.Add("Next lyric file = Keypad6");
            keys.Add("This song starts now = KeypadPlus");
            keys.Add("Words 100 ms earlier = Keypad7");
            keys.Add("Words 100 ms later = F12");
            keys.Add("Word style = F6");
            keys.Add("Forget the timing for this song = Keypad9");
            keys.Add("Next preset = KeypadDivide");
            keys.Add("Play or pause the local song = KeypadMinus");
            keys.Add("Flat-screen test view = KeypadMultiply");
            keys.Add("The diagnostic panel = Keypad5");
            keys.Add("Write the first run report = F7");
            keys.Add("Run the 12 second demo proof = KeypadPeriod");
            keys.Add("All words off and on (cost meter) = KeypadEquals");
            keys.Add("The settings menu = Keypad0");
            keys.Add("The song picker = F8");
            keys.Add("The placement debug overlay = F9");
            keys.Add("The placement self-test screen = F10");
            keys.Add("The mouse control window = F2");
            keys.Add("Tap the beat = F1");
            keys.Add("Align first line to now = F3");
            if (one156)
            {
                keys.Add("Word style (LED only) = F8");
            }

            keys.Add("Removed old binding = F4");
            AddSection(sb, "9 - Keys", keys.ToArray());

            AddSection(sb, "10 - Song picker",
                "Last picked song = D:\\Music\\Beyonc\u00e9 - D\u00e9j\u00e0 Vu.ogg",
                "Song picker scroll row = 3",
                "Recent songs = D:\\Music\\Beyonc\u00e9 - D\u00e9j\u00e0 Vu.ogg|D:\\Music\\Other - Two.ogg");

            AddSection(sb, "Old section", "Old option = 7");
            return sb.ToString();
        }

        private static string LegacyStyleOnlyConfig()
        {
            var sb = new StringBuilder();
            AddSection(sb, "1 - General", "Quality (Low, Normal or High) = Normal");
            AddSection(sb, "9 - Keys", "Word style (LED only) = F8", "Removed old binding = F4");
            return sb.ToString();
        }
#endif

        // ------------------------------------------------------------------ old user files

        private static void OldLyricOffsetsAndSongsChecks(StringBuilder report)
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-upgrade-data-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var old156Songs = "# Liftoff Lyrics - what you chose for each song.\r\n" +
                                  "# format 2: Positive tap = words later.\r\n" +
                                  "artist|song one\ttap=0.15\ttaps=2\tstyle=Block\tcolour=ff8a3d\r\n" +
                                  "artist|song two\ttap=-0.20\ttaps=3\tstyle=LED\tcolour=79c0ff\r\n" +
                                  "beyonc\u00e9|d\u00e9j\u00e0 vu\tstyle=Neon\tcolour=e6a0ff\r\n";
                var old1616Songs = "# Liftoff Lyrics - what you chose for each song.\r\n" +
                                   "# format 2: Positive tap = words later.\r\n" +
                                   "artist|song one\ttap=0.15\ttaps=2\tstyle=Block\tcolour=ff8a3d\tpalette=ff8a3d,79c0ff\temphasis=on\trecent=off\tfitbox=3.5\tlocal=on\r\n" +
                                   "artist|song two\ttap=-0.20\ttaps=3\tstyle=LED\tcolour=79c0ff\tpalette=e6a0ff\temphasis=off\trecent=on\tfitbox=2.8\tlocal=on\tunused=on\r\n";

                var songs156Path = Path.Combine(root, "old156-Songs.txt");
                File.WriteAllText(songs156Path, old156Songs, new UTF8Encoding(false));
                var songs156 = LoadSongsCase(songs156Path, old156Songs, 3);
                var songs1616Path = Path.Combine(root, "old1616-Songs.txt");
                File.WriteAllText(songs1616Path, old1616Songs, new UTF8Encoding(false));
                var songs1616 = LoadSongsCase(songs1616Path, old1616Songs, 2);
                var unicode = songs156.Store.Get("Beyonc\u00e9", "D\u00e9j\u00e0 Vu");
                var songsOk = songs156.Ok && songs1616.Ok && songs156.Reload.Ok && songs1616.Reload.Ok &&
                              unicode.Style == "Neon" && unicode.Colour == "e6a0ff" && !unicode.HasTap &&
                              songs1616.Store.Get("Artist", "Song One").HasEmphasis &&
                              songs1616.Store.Get("Artist", "Song One").Emphasis &&
                              songs1616.Store.Get("Artist", "Song One").HasRecent &&
                              !songs1616.Store.Get("Artist", "Song One").Recent &&
                              songs1616.Store.Get("Artist", "Song One").HasFitBox &&
                              Close(songs1616.Store.Get("Artist", "Song One").FitBox, 3.5f) &&
                              songs1616.Store.Get("Artist", "Song One").Palette == "ff8a3d,79c0ff" &&
                              songs1616.Store.Get("Artist", "Song One").LocalFile &&
                              !songs1616.Store.Get("Artist", "Song One").Unused &&
                              songs1616.Store.Get("Artist", "Song Two").Unused &&
                              !songs1616.Store.Get("Artist", "Song Two").HasSavedLook &&
                              songs1616.Reload.Store.Get("Artist", "Song One").HasEmphasis &&
                              songs1616.Reload.Store.Get("Artist", "Song One").Palette == "ff8a3d,79c0ff" &&
                              songs1616.Reload.Store.Get("Artist", "Song Two").Unused &&
                              Close(songs1616.Reload.Store.Get("Artist", "Song One").FitBox, 3.5f);
                Program.Check(songsOk,
                    "old 1.156.x and 1.161.6 Songs.txt load every saved song and field (tap, taps, style, colour, " +
                    "palette, emphasis, recent, fit box, local and unused) with no note, no backup and no rewrite on " +
                    "load, and keep every value after save and reload");

                var unmarkedSongs = "artist|old song\ttap=0.25\ttaps=1\tstyle=Neon\tcolour=ff8a3d\r\n";
                var unmarkedSongsPath = Path.Combine(root, "unmarked-Songs.txt");
                File.WriteAllText(unmarkedSongsPath, unmarkedSongs, new UTF8Encoding(false));
                var legacySongs = new SongStore(unmarkedSongsPath);
                var legacyNotice = legacySongs.LegacyFormatNotice;
                var legacySongsUnchanged = File.ReadAllText(unmarkedSongsPath) == unmarkedSongs;
                var legacySongsSaved = legacySongs.Save();
                var legacySongsReload = new SongStore(unmarkedSongsPath);
                var legacySongEntry = legacySongsReload.Get("Artist", "Old Song");
                var unmarkedOffsets = "artist|old song\t0.25\r\nartist|old song two|200\t-0.40\r\n";
                var unmarkedOffsetsPath = Path.Combine(root, "unmarked-LyricOffsets.txt");
                File.WriteAllText(unmarkedOffsetsPath, unmarkedOffsets, new UTF8Encoding(false));
                var legacyOffsets = new NudgeFile(unmarkedOffsetsPath);
                var legacyOffsetNotice = legacyOffsets.LegacyFormatNotice;
                var legacyOffsetsUnchanged = File.ReadAllText(unmarkedOffsetsPath) == unmarkedOffsets;
                var legacyOffsetsSaved = legacyOffsets.Save();
                var legacyOffsetsReload = new NudgeFile(unmarkedOffsetsPath);
                Program.Check(legacyNotice && legacySongsUnchanged &&
                              legacySongsSaved && legacySongEntry.Style == "Neon" &&
                              legacySongEntry.Colour == "ff8a3d" &&
                              Math.Abs(legacySongEntry.TapShift - 0.25) < 1e-9 && legacySongEntry.Taps == 1 &&
                              !new SongStore(unmarkedSongsPath).LegacyFormatNotice &&
                              legacyOffsetNotice && legacyOffsetsUnchanged && legacyOffsetsSaved &&
                              Math.Abs(legacyOffsetsReload.Get("Artist", "Old Song") - 0.25) < 1e-9 &&
                              Math.Abs(legacyOffsetsReload.Get("Artist", "Old Song Two", 200) + 0.40) < 1e-9 &&
                              !new NudgeFile(unmarkedOffsetsPath).LegacyFormatNotice,
                    "unmarked old 1.156.x Songs.txt and LyricOffsets.txt keep their values unchanged on load, " +
                    "are marked with format 2 on the next save and still hold the same values after reload");

                var oldOffsets = "# Liftoff Lyrics - your timing shift per recording, in seconds.\r\n" +
                                 "# format 2: Positive = words later.\r\n" +
                                 "# One line: song key or song key|length <tab> seconds. Safe to delete.\r\n" +
                                 "artist|song one\t0.15\r\n" +
                                 "artist|song two|240\t-1.25\r\n" +
                                 "beyonc\u00e9|d\u00e9j\u00e0 vu\t2.00\r\n";
                var offsets156Path = Path.Combine(root, "old156-LyricOffsets.txt");
                File.WriteAllText(offsets156Path, oldOffsets, new UTF8Encoding(false));
                var offsets156 = LoadOffsetsCase(offsets156Path, oldOffsets);
                var offsets1616Path = Path.Combine(root, "old1616-LyricOffsets.txt");
                File.WriteAllText(offsets1616Path, oldOffsets, new UTF8Encoding(false));
                var offsets1616 = LoadOffsetsCase(offsets1616Path, oldOffsets);
                Program.Check(offsets156.Ok && offsets1616.Ok && offsets156.Reload.Ok && offsets1616.Reload.Ok,
                    "old 1.156.x and 1.161.6 LyricOffsets.txt keep the song key, recording length key and unicode " +
                    "offset entries, with no note, no backup and no rewrite on load, and keep every value after " +
                    "save and reload");

                report.AppendLine("Old user files:");
                report.AppendLine("  Songs 1.156.x/1.161.6 ok=" + songs156.Ok + "/" + songs1616.Ok);
                report.AppendLine("  unmarked legacy Songs/Offsets ok=" + legacyNotice + "/" + legacyOffsetNotice);
                report.AppendLine("  LyricOffsets 1.156.x/1.161.6 ok=" + offsets156.Ok + "/" + offsets1616.Ok);
                report.AppendLine();
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                }
            }
        }

        private sealed class SongsCase
        {
            public SongStore Store;
            public bool Ok;
            public SongsCase Reload;
        }

        private static SongsCase LoadSongsCase(string path, string original, int expectedCount)
        {
            var notes = new List<string>();
            var store = new SongStore(path, notes.Add);
            var result = new SongsCase();
            result.Store = store;
            var unchanged = File.ReadAllText(path) == original;
            var noBackups = Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + ".bad-*").Length == 0;
            var first = store.Get("Artist", "Song One");
            var second = store.Get("Artist", "Song Two");
            var ok = notes.Count == 0 && !store.UsedDefault && !store.LegacyFormatNotice && unchanged &&
                     noBackups && store.Count == expectedCount &&
                     first.Style == "Block" && first.Colour == "ff8a3d" && first.HasTap &&
                     Math.Abs(first.TapShift - 0.15) < 1e-9 && first.Taps == 2 &&
                     second.Style == "LED" && second.Colour == "79c0ff" && second.HasTap &&
                     Math.Abs(second.TapShift + 0.20) < 1e-9 && second.Taps == 3;
            var saved = store.Save();
            var reloadNotes = new List<string>();
            var savedReload = new SongStore(path, reloadNotes.Add);
            var reloadFirst = savedReload.Get("Artist", "Song One");
            var reloadSecond = savedReload.Get("Artist", "Song Two");
            var reloadOk = saved && reloadNotes.Count == 0 && savedReload.Count == expectedCount &&
                           !savedReload.UsedDefault && !savedReload.LegacyFormatNotice &&
                           savedReload.LastMessage.Length == 0 && !File.Exists(path + ".reload") &&
                           reloadFirst.Style == "Block" && reloadFirst.Colour == "ff8a3d" &&
                           reloadFirst.HasTap && Math.Abs(reloadFirst.TapShift - 0.15) < 1e-9 &&
                           reloadFirst.Taps == 2 && reloadSecond.Style == "LED" &&
                           reloadSecond.Colour == "79c0ff" && reloadSecond.HasTap &&
                           Math.Abs(reloadSecond.TapShift + 0.20) < 1e-9 && reloadSecond.Taps == 3;
            result.Ok = ok;
            var reload = new SongsCase();
            reload.Store = savedReload;
            reload.Ok = reloadOk;
            result.Reload = reload;
            return result;
        }

        private sealed class OffsetsCase
        {
            public NudgeFile Store;
            public bool Ok;
            public OffsetsCase Reload;
        }

        private static OffsetsCase LoadOffsetsCase(string path, string original)
        {
            var notes = new List<string>();
            var store = new NudgeFile(path, notes.Add);
            var result = new OffsetsCase();
            result.Store = store;
            var unchanged = File.ReadAllText(path) == original;
            var noBackups = Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + ".bad-*").Length == 0;
            var ok = notes.Count == 0 && !store.UsedDefault && !store.LegacyFormatNotice && unchanged &&
                     noBackups && store.Count == 3 &&
                     Math.Abs(store.Get("Artist", "Song One") - 0.15) < 1e-9 &&
                     Math.Abs(store.Get("Artist", "Song Two", 240) + 1.25) < 1e-9 &&
                     Math.Abs(store.Get("Artist", "Song Two")) < 1e-9 &&
                     Math.Abs(store.Get("Beyonc\u00e9", "D\u00e9j\u00e0 Vu") - 2.0) < 1e-9;
            var saved = store.Save();
            var reloadStore = new NudgeFile(path);
            result.Ok = ok;
            var reload = new OffsetsCase();
            reload.Store = reloadStore;
            reload.Ok = saved && reloadStore.Count == 3 && !reloadStore.UsedDefault &&
                        !reloadStore.LegacyFormatNotice &&
                        Math.Abs(reloadStore.Get("Artist", "Song One") - 0.15) < 1e-9 &&
                        Math.Abs(reloadStore.Get("Artist", "Song Two", 240) + 1.25) < 1e-9 &&
                        Math.Abs(reloadStore.Get("Beyonc\u00e9", "D\u00e9j\u00e0 Vu") - 2.0) < 1e-9;
            result.Reload = reload;
            return result;
        }

        // ------------------------------------------------------------------ remembered spots

        private static LineSpot SampleSpot(double x, double y, double z)
        {
            return new LineSpot
            {
                Kind = "wall",
                Name = "front wall right",
                SurfaceType = SurfaceType.Wall,
                ColliderId = 6,
                SurfacePoint = new Vec3(x, y, z),
                Point = new Vec3(x, y, z + 0.02),
                Normal = new Vec3(0, 0, -1),
                Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0),
                CapHeight = 0.35,
                RowHeight = 0.40,
                LinePitch = 1.15,
                FreeWidth = 2.0,
                FreeHeight = 1.0,
                Width = 1.10,
                Height = 0.55
            };
        }

        private static bool SameBytes(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }

            for (var i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }

            return true;
        }

#if PLUGIN_SETTINGS_AVAILABLE
        private static void RememberedSpotsSurviveOldConfigCheck(StringBuilder report)
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-upgrade-spots-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var oldCase = RunConfigCase(root, "cfg", OldConfigText(false));
                var data = Path.Combine(root, "data");
                Directory.CreateDirectory(data);
                var songKey = TitleClean.StoredKey(TitleClean.Key("Safety Artist", "Remembered Song"));
                var spotPath = SpotCache.FilePath(data);
                var cache = new SpotCache();
                var song = new SongSpots { Key = songKey, Map = "Modern Map" };
                song.Lines.Add(new SavedLineSpot
                {
                    Line = 0,
                    Text = "remembered line words",
                    Spot = SampleSpot(0.5, 2.0, 9.0)
                });
                cache.Put(song);
                string error;
                var spotSaved = SpotCache.Save(spotPath, cache, out error);
                var lookPath = Path.Combine(data, SongLookStore.FileName);
                var looks = new SongLookStore();
                looks.Put(new SongLookRecord
                {
                    Key = songKey,
                    Preset = "Large",
                    HasScale = true,
                    Scale = 0.50,
                    HasDistance = true,
                    Distance = 150.0
                });
                var lookSaved = SongLookStore.Save(lookPath, looks, out error);
                var spotBefore = File.ReadAllBytes(spotPath);
                var lookBefore = File.ReadAllBytes(lookPath);
                var logs = new List<string>();
                var spots = new SpotMemory(data, logs.Add);
                var lookMemory = new SongLookMemory(data, logs.Add);
                var spotsEnabled = oldCase.Settings != null && oldCase.Settings.RememberSpots.Value;
                var lookEnabled = oldCase.Settings != null && oldCase.Settings.RememberSongLook.Value;
                for (var i = 0; i < 600; i++)
                {
                    spots.Update("Remembered Song", "Safety Artist", "Modern Map", spotsEnabled);
                    lookMemory.Update("Remembered Song", "Safety Artist", lookEnabled);
                }

                spots.Shutdown();
                lookMemory.Shutdown();
                var unchanged = File.Exists(spotPath) && File.Exists(lookPath) &&
                                SameBytes(File.ReadAllBytes(spotPath), spotBefore) &&
                                SameBytes(File.ReadAllBytes(lookPath), lookBefore);
                var loadedCache = SpotCache.Load(spotPath);
                var loadedLooks = SongLookStore.Load(lookPath);
                var cachedSong = loadedCache.Get(songKey);
                var loadedLook = loadedLooks.Get(songKey);
                var kept = cachedSong != null && cachedSong.Lines.Count == 1 &&
                           cachedSong.Lines[0].Text == "remembered line words" &&
                           loadedLook != null && loadedLook.Preset == "Large" &&
                           loadedLook.HasScale && Close((float)loadedLook.Scale, 0.50f) &&
                           loadedLook.HasDistance && Close((float)loadedLook.Distance, 150f);
                Program.Check(oldCase.Threw.Length == 0 && oldCase.Settings != null && spotSaved && lookSaved &&
                              !spotsEnabled && !lookEnabled && logs.Count == 0 && unchanged && kept,
                    "an old 1.161.6 config (no Remember lyric spots or Remember song look key) leaves existing " +
                    "LineSpots.txt and SongLooks.txt byte-for-byte intact over 600 frames, with no read, write, " +
                    "drop or log line; both files still hold their remembered spots and song look");
                report.AppendLine("Remembered spots with old config: unchanged=" + unchanged + " kept=" + kept +
                                  " logs=" + logs.Count);
                report.AppendLine();
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                }
            }
        }
#endif

        // ------------------------------------------------------------------ no or bad AI key

        private static bool EndsRuleBased(string message)
        {
            return !string.IsNullOrEmpty(message) && message.IndexOf('\r') < 0 &&
                   message.IndexOf('\n') < 0 && message.Length <= 160 &&
                   message.EndsWith("rule-based emphasis is used.", StringComparison.Ordinal);
        }

        private static bool NoEmphFiles(string lyricPath)
        {
            return !File.Exists(EmphasisExport.JsonPathFor(lyricPath)) &&
                   !File.Exists(EmphasisExport.TxtPathFor(lyricPath));
        }

        private static string WriteSafetyLrc(string root, string name)
        {
            var folder = Path.Combine(root, name + "-lyrics");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "Check Artist - Safety Song.lrc");
            File.WriteAllText(path, SampleLrc, new UTF8Encoding(false));
            return path;
        }

        private static bool WordsStillAppear(string lyricPath, List<string> logs, int frames, StringBuilder detail)
        {
            var folder = Path.GetDirectoryName(lyricPath);
            var library = new LyricLibrary(folder, null, logs.Add) { PlainLineSeconds = 3.4 };
            library.Refresh();
            var track = library.Load(lyricPath, 3.4);
            if (track == null || track.Count < 3)
            {
                detail.Append(" trackBad=" + (track == null ? "null" : track.Count.ToString(CultureInfo.InvariantCulture)) +
                              " problem=" + library.LastProblem);
                return false;
            }

            var rules = Emphasis.Analyse(track);
            var plan = Emphasis.For(track);
            detail.Append(" lines=" + track.Count.ToString(CultureInfo.InvariantCulture) +
                          " ruleWords=" + rules.EmphasisedWords.ToString(CultureInfo.InvariantCulture) +
                          " plan=" + (plan == null ? "null" : plan.Source + "/" +
                              plan.EmphasisedWords.ToString(CultureInfo.InvariantCulture)));
            if (plan == null || plan.Source != "rules" || rules.EmphasisedWords < 1 ||
                plan.EmphasisedWords != rules.EmphasisedWords || !NoEmphFiles(lyricPath))
            {
                return false;
            }

            var conductor = new LyricConductor
            {
                LookaheadLines = 2,
                LeadSeconds = 0.05,
                CueRules = CueRules.Defaults(),
                SeekThreshold = 2.0,
                FindLyrics = delegate(string artist, string title) { return track; }
            };
            var snapshot = new NowPlayingSnapshot
            {
                Title = "Safety Song",
                Artist = "Check Artist",
                Playing = true,
                Position = 0.6,
                Duration = 20.0,
                HasPosition = true,
                UpdatedUnix = 50.0
            };
            conductor.Poll(snapshot, 50.0, 50.0, 0.4);
            var queued = conductor.Queue.Remaining > 0 && conductor.Queue.CurrentLine == 0 &&
                         conductor.LineIndex == 0 &&
                         conductor.Queue.Window.Exists(delegate(WordToken token) { return token.Text == "alpha"; });
            detail.Append(" queue=" + conductor.Queue.Remaining.ToString(CultureInfo.InvariantCulture) +
                          " line=" + conductor.LineIndex.ToString(CultureInfo.InvariantCulture) +
                          " current=" + conductor.Queue.CurrentLine.ToString(CultureInfo.InvariantCulture) +
                          " queued=" + queued);
            var ticksOk = true;
            try
            {
                for (var i = 0; i < frames; i++)
                {
                    conductor.Tick(1.0 / 60.0);
                }
            }
            catch (Exception exception)
            {
                ticksOk = false;
                detail.Append(" tickException=" + exception.GetType().Name);
            }

            var loadsOk = true;
            for (var i = 0; i < 200; i++)
            {
                var again = library.Load(lyricPath, 3.4);
                if (again == null || again.Count < 3 || Emphasis.For(again).Source != "rules")
                {
                    loadsOk = false;
                    detail.Append(" loadBadAt=" + i.ToString(CultureInfo.InvariantCulture) +
                                  " again=" + (again == null ? "null" : again.Count.ToString(CultureInfo.InvariantCulture)) +
                                  " source=" + (again == null ? "-" : Emphasis.For(again).Source));
                    break;
                }
            }

            detail.Append(" ticks=" + ticksOk + " loads=" + loadsOk + " logs=" + logs.Count);
            return queued && ticksOk && loadsOk && conductor.Track != null;
        }

        private static void MissingAndBadKeySafetyChecks(StringBuilder report)
        {
            var temp = Path.Combine(Path.GetTempPath(), "ll-nokey-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var oldPost = EmphasisAi.Post;
            var messages = new List<string>();
            try
            {
                var emptyAppData = Path.Combine(temp, "appdata-empty");
                Directory.CreateDirectory(emptyAppData);
                var keyAppData = Path.Combine(temp, "appdata-key");
                var keyFolder = Path.Combine(keyAppData, EmphasisAi.KeyFolderName);
                Directory.CreateDirectory(keyFolder);
                var keyPath = Path.Combine(keyFolder, EmphasisAi.KeyFileName);
                var postCalls = 0;
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    postCalls++;
                    response = string.Empty;
                    error = "network error";
                    return false;
                };

                // No key file at all.
                Environment.SetEnvironmentVariable("APPDATA", emptyAppData);
                var noKeyPath = WriteSafetyLrc(temp, "missing");
                var noKeyResolved = EmphasisAi.ResolveKey();
                postCalls = 0;
                var noKeyWatch = Stopwatch.StartNew();
                string noKeyMessage;
                var noKeyCall = EmphasisAi.MakeMarksFromFile(noKeyPath, out noKeyMessage);
                noKeyWatch.Stop();
                var noKeyLogs = new List<string>();
                var noKeyDetail = new StringBuilder();
                var noKeyWords = WordsStillAppear(noKeyPath, noKeyLogs, 600, noKeyDetail);
                messages.Add("missing key: " + noKeyMessage + " |" + noKeyDetail);
                Program.Check(!noKeyCall && noKeyResolved.Length == 0 && postCalls == 0 &&
                              noKeyMessage != null && noKeyMessage.IndexOf("No Groq key", StringComparison.Ordinal) >= 0 &&
                              EndsRuleBased(noKeyMessage) && noKeyMessage.Length <= 160 &&
                              noKeyWatch.Elapsed.TotalSeconds < 2.0 && noKeyWords && noKeyLogs.Count == 0 &&
                              NoEmphFiles(noKeyPath),
                    "no Groq key: words still load and queue, AI emphasis stays off (rules only, no .emph file), " +
                    "the message is one short plain line, the call returns at once, 600 frames and 200 reloads " +
                    "log nothing and no network call is made");

                // Empty (whitespace-only) key file.
                File.WriteAllText(keyPath, "   \t\r\n\n", new UTF8Encoding(false));
                Environment.SetEnvironmentVariable("APPDATA", keyAppData);
                var emptyResolved = EmphasisAi.ResolveKey();
                var emptyPath = WriteSafetyLrc(temp, "empty");
                postCalls = 0;
                var emptyWatch = Stopwatch.StartNew();
                string emptyMessage;
                var emptyCall = EmphasisAi.MakeMarksFromFile(emptyPath, out emptyMessage);
                emptyWatch.Stop();
                var emptyLogs = new List<string>();
                var emptyDetail = new StringBuilder();
                var emptyWords = WordsStillAppear(emptyPath, emptyLogs, 600, emptyDetail);
                messages.Add("empty key: " + emptyMessage + " |" + emptyDetail);
                Program.Check(!emptyCall && emptyResolved.Length == 0 && postCalls == 0 &&
                              emptyMessage != null && emptyMessage.IndexOf("No Groq key", StringComparison.Ordinal) >= 0 &&
                              EndsRuleBased(emptyMessage) && emptyMessage.Length <= 160 &&
                              emptyWatch.Elapsed.TotalSeconds < 2.0 && emptyWords && emptyLogs.Count == 0 &&
                              NoEmphFiles(emptyPath),
                    "an empty key file: words still load and queue, AI emphasis stays off (rules only, no .emph " +
                    "file), the message is one short plain line, the call returns at once and no frame log or " +
                    "network call happens");

                // A key that fails: the real PostJson path against a local server that answers HTTP 401.
                File.WriteAllText(keyPath, FakeKey + "\n", new UTF8Encoding(false));
                Environment.SetEnvironmentVariable("APPDATA", keyAppData);
                var resolved = EmphasisAi.ResolveKey();
                var failPath = WriteSafetyLrc(temp, "failed");
                MethodInfo postJson = null;
                try
                {
                    postJson = typeof(EmphasisAi).GetMethod("PostJson",
                        BindingFlags.NonPublic | BindingFlags.Static);
                }
                catch (Exception)
                {
                }

                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                var port = ((IPEndPoint)listener.LocalEndpoint).Port;
                var requestHeaders = string.Empty;
                var requestBody = string.Empty;
                var requests = 0;
                var serverError = string.Empty;
                var server = new Thread(delegate()
                {
                    try
                    {
                        using (var client = listener.AcceptTcpClient())
                        {
                            client.ReceiveTimeout = 5000;
                            var stream = client.GetStream();
                            var collected = new MemoryStream();
                            var buffer = new byte[8192];
                            var headerEnd = -1;
                            var contentLength = 0;
                            var sentContinue = false;
                            while (true)
                            {
                                var read = stream.Read(buffer, 0, buffer.Length);
                                if (read <= 0)
                                {
                                    break;
                                }

                                collected.Write(buffer, 0, read);
                                var bytesNow = collected.ToArray();
                                if (headerEnd < 0)
                                {
                                    var ascii = Encoding.ASCII.GetString(bytesNow);
                                    headerEnd = ascii.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                                    if (headerEnd >= 0)
                                    {
                                        requestHeaders = ascii.Substring(0, headerEnd);
                                        var lengthAt = requestHeaders.IndexOf("Content-Length:",
                                            StringComparison.OrdinalIgnoreCase);
                                        if (lengthAt >= 0)
                                        {
                                            var lineEnd = requestHeaders.IndexOf("\r\n", lengthAt,
                                                StringComparison.Ordinal);
                                            var text = lineEnd > lengthAt
                                                ? requestHeaders.Substring(lengthAt + 15,
                                                    lineEnd - lengthAt - 15).Trim()
                                                : string.Empty;
                                            int.TryParse(text, NumberStyles.Integer,
                                                CultureInfo.InvariantCulture, out contentLength);
                                        }

                                        if (!sentContinue && requestHeaders.IndexOf("Expect: 100-continue",
                                                StringComparison.OrdinalIgnoreCase) >= 0)
                                        {
                                            var cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                                            stream.Write(cont, 0, cont.Length);
                                            stream.Flush();
                                            sentContinue = true;
                                        }
                                    }
                                }

                                if (headerEnd >= 0 && bytesNow.Length - (headerEnd + 4) >= contentLength)
                                {
                                    break;
                                }
                            }

                            var all = collected.ToArray();
                            if (headerEnd >= 0)
                            {
                                requestBody = Encoding.UTF8.GetString(all, headerEnd + 4,
                                    Math.Max(0, all.Length - headerEnd - 4));
                            }

                            requests++;
                            var bodyText = "{\"error\":{\"message\":\"Invalid API Key\"}}";
                            var bodyBytes = Encoding.UTF8.GetBytes(bodyText);
                            var head = "HTTP/1.1 401 Unauthorized\r\nContent-Type: application/json\r\n" +
                                       "Content-Length: " + bodyBytes.Length.ToString(CultureInfo.InvariantCulture) +
                                       "\r\nConnection: close\r\n\r\n";
                            var headBytes = Encoding.ASCII.GetBytes(head);
                            stream.Write(headBytes, 0, headBytes.Length);
                            stream.Write(bodyBytes, 0, bodyBytes.Length);
                            stream.Flush();
                        }
                    }
                    catch (Exception exception)
                    {
                        serverError = exception.GetType().Name + ": " + exception.Message;
                    }
                    finally
                    {
                        try
                        {
                            listener.Stop();
                        }
                        catch (Exception)
                        {
                        }
                    }
                });
                server.IsBackground = true;
                server.Start();
                var localUrl = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) +
                               "/openai/v1/chat/completions";
                var realOk = false;
                var returnedError = string.Empty;
                var sentKey = string.Empty;
                postCalls = 0;
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    postCalls++;
                    sentKey = key;
                    try
                    {
                        var args = new object[] { localUrl, key, body, null, null };
                        realOk = postJson != null && (bool)postJson.Invoke(null, args);
                        response = args[3] as string ?? string.Empty;
                        error = args[4] as string ?? string.Empty;
                    }
                    catch (Exception exception)
                    {
                        response = string.Empty;
                        error = "network error";
                        returnedError = exception.GetType().Name;
                    }

                    returnedError = error;
                    return realOk;
                };
                var failWatch = Stopwatch.StartNew();
                string failMessage;
                var failCall = EmphasisAi.MakeMarksFromFile(failPath, out failMessage);
                failWatch.Stop();
                server.Join(4000);
                if (server.IsAlive)
                {
                    try
                    {
                        listener.Stop();
                    }
                    catch (Exception)
                    {
                    }
                }

                var failLogs = new List<string>();
                var failDetail = new StringBuilder();
                var failWords = WordsStillAppear(failPath, failLogs, 600, failDetail);
                messages.Add("failed key: " + failMessage + " |" + failDetail);
                var failMessageClean = failMessage != null && EndsRuleBased(failMessage) &&
                                       failMessage.Length <= 160 &&
                                       failMessage.IndexOf(FakeKey, StringComparison.Ordinal) < 0 &&
                                       failMessage.IndexOf("Invalid API Key", StringComparison.Ordinal) < 0 &&
                                       failMessage.IndexOf("HTTP 401", StringComparison.Ordinal) >= 0;
                Program.Check(postJson != null && !failCall && resolved == FakeKey && sentKey == FakeKey &&
                              postCalls == 1 && requests == 1 && string.IsNullOrEmpty(serverError) &&
                              requestHeaders.IndexOf("Authorization: Bearer " + FakeKey,
                                  StringComparison.OrdinalIgnoreCase) >= 0 &&
                              requestBody.IndexOf("\"model\"", StringComparison.Ordinal) >= 0 &&
                              !realOk && returnedError == "HTTP 401" &&
                              failMessageClean && failWatch.Elapsed.TotalSeconds < 5.0 &&
                              failWords && failLogs.Count == 0 && NoEmphFiles(failPath),
                    "a key that fails with HTTP 401: exactly one request is sent, the real HTTP client returns " +
                    "one short plain error naming only HTTP 401 (never the key or reply body) in under 5 s, " +
                    "words still load and queue, AI emphasis stays off (rules only, no .emph file), and 600 " +
                    "frames and 200 reloads make no retry, log line or extra request");

                // A bad emphasis sidecar is the only file the plugin reads for AI marks:
                // it must log one line, never one per frame/reload.
                var badSidecar = EmphasisExport.JsonPathFor(noKeyPath);
                File.WriteAllText(badSidecar, "{ this is not json", new UTF8Encoding(false));
                var badLogs = new List<string>();
                var badLibrary = new LyricLibrary(Path.GetDirectoryName(noKeyPath), null, badLogs.Add)
                {
                    PlainLineSeconds = 3.4
                };
                badLibrary.Refresh();
                var badLoadsOk = true;
                for (var i = 0; i < 300; i++)
                {
                    var badTrack = badLibrary.Load(noKeyPath, 3.4);
                    if (badTrack == null || badTrack.Count < 3 || badTrack.Emphasis == null ||
                        badTrack.Emphasis.Source != "rules")
                    {
                        badLoadsOk = false;
                        break;
                    }
                }

                Program.Check(badLoadsOk && badLogs.Count == 1 &&
                              badLogs[0].IndexOf("rule-based emphasis used", StringComparison.Ordinal) >= 0,
                    "a bad .emph.json sidecar logs one plain fallback line over 300 loads, not one per frame, " +
                    "and the words still load with rule-based emphasis");
                try
                {
                    File.Delete(badSidecar);
                }
                catch (Exception)
                {
                }

                var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
                var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
                var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
                var headless = Read("app", "LiftoffLyricsControl", "HeadlessProgram.cs");
                var runStart = form.IndexOf("private void RunMakeAiMarks()", StringComparison.Ordinal);
                var runEnd = runStart >= 0 ? form.IndexOf("private void RunExportData()", runStart, StringComparison.Ordinal) : -1;
                var pollStart = form.IndexOf("private void PollStatus()", StringComparison.Ordinal);
                var pollEnd = pollStart >= 0 ? form.IndexOf("private void ", pollStart + 10, StringComparison.Ordinal) : -1;
                var runBody = runStart >= 0 && runEnd > runStart ? form.Substring(runStart, runEnd - runStart) : string.Empty;
                var pollBody = pollStart >= 0 && pollEnd > pollStart ? form.Substring(pollStart, pollEnd - pollStart) : string.Empty;
                var labelAssignments = CountOf(form, "_lblAiStatus.Text =");
                var labelAssignmentsInRun = CountOf(runBody, "_lblAiStatus.Text =");
                var sourceOk = runStart >= 0 && runEnd > runStart && labelAssignments == labelAssignmentsInRun &&
                               labelAssignmentsInRun == 3 &&
                               pollBody.Length > 0 && pollBody.IndexOf("_lblAiStatus", StringComparison.Ordinal) < 0 &&
                               pollBody.IndexOf("MakeMarksFromFile", StringComparison.Ordinal) < 0 &&
                               form.IndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal) ==
                               form.LastIndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal) &&
                               plugin.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                               runtime.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                               headless.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                               plugin.IndexOf("api.groq.com", StringComparison.Ordinal) < 0 &&
                               runtime.IndexOf("api.groq.com", StringComparison.Ordinal) < 0;
                Program.Check(sourceOk,
                    "the failed AI message is written only in the Make AI marks button handler, PollStatus never " +
                    "rewrites it or calls Groq, and the plugin, runtime and headless app never touch the AI path");

                report.AppendLine("AI key safety under no or bad key:");
                for (var i = 0; i < messages.Count; i++)
                {
                    report.AppendLine("  " + messages[i]);
                }

                report.AppendLine("  failed request count: " + requests + ", post calls: " + postCalls +
                                  ", server error: " + (serverError.Length == 0 ? "none" : serverError));
                report.AppendLine();
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
                try
                {
                    if (Directory.Exists(temp))
                    {
                        Directory.Delete(temp, true);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static int CountOf(string text, string value)
        {
            var count = 0;
            var index = 0;
            while (text != null && value != null && value.Length > 0)
            {
                index = text.IndexOf(value, index, StringComparison.Ordinal);
                if (index < 0)
                {
                    break;
                }

                count++;
                index += value.Length;
            }

            return count;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
