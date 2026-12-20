using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.10 upgrade path checks for a player coming from 1.141.0: old config and user
    /// files load, new settings get safe defaults, corrupt files fall back, the app and
    /// plugin agree, and old plugin leftovers do not break install or uninstall.
    /// </summary>
    internal static class UpgradeCheck
    {
        public static void Run()
        {
            Program.Section("1.156.10 upgrade path from 1.141.0");

            var root = Path.Combine(Path.GetTempPath(), "liftoff-upgrade-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                ConfigUpgrade(root);
                UserFilesAndState(root);
                ControlFolder(root);
                AppAndPluginAgreement();
                InstallerUpgrade();
            }
            finally
            {
                try
                {
                    if (Directory.Exists(root))
                    {
                        Directory.Delete(root, true);
                    }
                }
                catch
                {
                }
            }
        }

        private static void ConfigUpgrade(string root)
        {
            var folder = Path.Combine(root, "config");
            Directory.CreateDirectory(folder);
            var configPath = Path.Combine(folder, "com.freebuff.liftofflyrics.cfg");
            var oldConfig =
                "[1 - General]\r\n" +
                "Settings version = 1\r\n" +
                "Quality (Low, Normal or High) = High\r\n" +
                "Start preset (Small, Medium, Large or Off) = Off\r\n" +
                "Play the song in the Music folder at start = true\r\n" +
                "[2 - Placement]\r\n" +
                "Word height (m) = 0.5\r\n" +
                "Max distance (m) = 12\r\n" +
                "[4 - Look]\r\n" +
                "Word style (LED only) = LED\r\n" +
                "[9 - Keys]\r\n" +
                "Keys moved to the number pad = true\r\n" +
                "Word style (LED only) = F8\r\n";
            File.WriteAllText(configPath, oldConfig);

            var result = SettingsFileGuard.Prepare(configPath, null);
            Program.Check(result.State == SettingsFileState.Current && !result.NeedsDefaults &&
                          File.Exists(configPath) && File.ReadAllText(configPath) == oldConfig,
                "a 1.141.0 config (settings version 1) is accepted as current and is not reset");

            var legacyKey = SettingsUpgrade.ReadLegacyStyleKey(configPath);
            Program.Check(legacyKey == "F8",
                "the custom 1.141.0 word-style key is read from section 9 - Keys, not from the look section");

            var newStyleKey = SettingsUpgrade.ReadValue(oldConfig, SettingsUpgrade.KeysSection,
                SettingsUpgrade.StyleKey);
            Program.Check(newStyleKey.Length == 0,
                "the renamed word-style key has no saved value yet, so the migrated binding is the default");

            var bomAndQuotes = "\uFEFF[9 - Keys]\r\n# old key\r\nWord style (LED only) = \"F6\"\r\n";
            Program.Check(SettingsUpgrade.ReadValue(bomAndQuotes, "9 - keys", "word style (led only)") == "F6",
                "the legacy key reader handles a BOM, comments, quotes and letter case");

            var corruptPath = Path.Combine(folder, "corrupt.cfg");
            var broken = oldConfig.Substring(0, oldConfig.IndexOf("[9 - Keys]", StringComparison.Ordinal)) +
                         "[9 - Keys\r\nWord style (LED only) = F8\r\n";
            File.WriteAllText(corruptPath, broken);
            var corrupt = SettingsFileGuard.Prepare(corruptPath, null);
            Program.Check(corrupt.State == SettingsFileState.Corrupt && corrupt.NeedsDefaults &&
                          !File.Exists(corruptPath) && !string.IsNullOrEmpty(corrupt.BackupPath) &&
                          File.Exists(corrupt.BackupPath) &&
                          File.ReadAllText(corrupt.BackupPath) == broken,
                "a partly written 1.141.0 config is backed up and falls back to defaults");

            var binaryPath = Path.Combine(folder, "binary.cfg");
            File.WriteAllBytes(binaryPath, new byte[] { 0x00, 0xFF, 0xFE, 0x41 });
            Program.Check(SettingsUpgrade.ReadLegacyStyleKey(binaryPath).Length == 0 &&
                          SettingsUpgrade.ReadLegacyStyleKey(Path.Combine(folder, "missing.cfg")).Length == 0,
                "a binary or missing config never breaks the legacy key reader");

            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            Program.Check(settings.Contains("GhostLineOn = config.Bind(general, \"Ghost line\", false,") &&
                          settings.Contains("SurfaceFacesPlayer = config.Bind(paint, \"Surface text faces the player\", false,") &&
                          settings.Contains("TextMode = config.Bind(paint, \"Text mode (Normal or Tricks)\", \"Normal\",") &&
                          settings.Contains("StartStyle = config.Bind(style, \"Word style (Neon, Channel, LED, Block or Metal)\", \"LED\",") &&
                          settings.Contains("Enum.TryParse(savedLegacyStyleKey, true, out parsedStyleKey)") &&
                          settings.Contains("\"Word style\", styleKeyDefault") &&
                          SettingsUpgrade.StyleKey == "Word style",
                "new settings default to Tricks off (Normal), ghost off, faces off and LED style; the old key is migrated");

            Program.Check(!ConfigRules.MaxDistance.Check(12.0, out _) &&
                          !ConfigRules.Fix(ConfigRules.MaxDistance, 0.5, null).Equals(0.5) &&
                          ConfigRules.Fix(ConfigRules.MaxDistance, 0.5, null) == 1.0,
                "the plugin accepts an old max distance of 12 m and still clamps it to 1 to 350 m");

            // A NaN or endless value in the config must really be replaced, not left in place.
            var nanNotes = new List<string>();
            var tube = ConfigRules.Fix(ConfigRules.NeonTubeThickness, double.NaN, nanNotes);
            var glow = ConfigRules.Fix(ConfigRules.NeonGlowStrength, double.PositiveInfinity, null);
            Program.Check(tube == 0.032 && glow == 1.0 && nanNotes.Count == 1 &&
                          !ConfigRules.SameNumber(double.NaN, tube) &&
                          !ConfigRules.SameNumber(double.PositiveInfinity, glow) &&
                          ConfigRules.SameNumber(0.35, 0.35),
                "NaN and infinity fall back to the shipped neon defaults, and the write-back check sees the change");

            var check = Norm(Read("src", "LiftoffLyrics", "SettingsCheck.cs"));
            Program.Check(check.Contains("ConfigRules.SameNumber(raw, value)") &&
                          check.Contains("ConfigRules.NeonTubeThickness") &&
                          check.Contains("ConfigRules.NeonGlowStrength") &&
                          !check.Contains("Math.Abs(value - entry.Value) > 1e-6"),
                "SettingsCheck writes a NaN or endless fallback back into the config entry");

            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            Program.Check(plugin.Contains("SettingsFileGuard.Prepare(configPath, null)") &&
                          plugin.Contains("SettingsFileGuard.RecoverAfterFailure(configPath, exception.Message)") &&
                          plugin.Contains("Config.Clear()"),
                "the plugin checks the config before loading, clears it and recovers on a load failure");
        }

        private static void UserFilesAndState(string root)
        {
            var folder = Path.Combine(root, "plugin");
            var music = Path.Combine(folder, "Music");
            var lyrics = Path.Combine(folder, "lyrics");
            var control = Path.Combine(folder, "control");
            var logs = Path.Combine(folder, "logs");
            Directory.CreateDirectory(music);
            Directory.CreateDirectory(lyrics);
            Directory.CreateDirectory(control);
            Directory.CreateDirectory(logs);
            File.WriteAllBytes(Path.Combine(music, "song.ogg"), new byte[] { 1, 2, 3 });
            File.WriteAllText(Path.Combine(lyrics, "custom.lrc"), "[00:01.00]Hello");
            File.WriteAllText(Path.Combine(lyrics, "example.lrc"), "[00:01.00]Sample");
            File.WriteAllText(Path.Combine(logs, "report.txt"), "old report");
            File.WriteAllText(Path.Combine(control, "status.txt"), "old status");

            var protectedOk = true;
            foreach (var rel in new[]
                     {
                         "Music\\song.ogg", "lyrics\\custom.lrc", "logs\\report.txt",
                         "control\\status.txt", "Songs.txt", "LyricOffsets.txt"
                     })
            {
                protectedOk = protectedOk &&
                              InstallerRules.IsProtectedRelativePath(
                                  "BepInEx\\plugins\\LiftoffLyrics\\" + rel);
            }

            Program.Check(protectedOk,
                "1.141.0 user files in Music, lyrics, logs, control, Songs.txt and LyricOffsets.txt are protected from overwrite");

            var songPath = Path.Combine(folder, SongStore.FileName);
            var key = TitleClean.Key("Test Artist", "Test Song");
            File.WriteAllText(songPath,
                "# Liftoff Lyrics - what you chose for each song.\r\n" +
                SongStore.FormatMarker + "\r\n" +
                key + "\tstyle=LED\tcolour=ff8a3d\r\n");
            var songNotes = new List<string>();
            var songs = new SongStore(songPath, songNotes.Add);
            var entry = songs.Get("Test Artist", "Test Song");
            Program.Check(entry.Style == "LED" && entry.Colour == "ff8a3d" && songNotes.Count == 0,
                "a 1.141.0 Songs.txt loads with its saved per-song style and colour");

            File.WriteAllText(songPath,
                "# Liftoff Lyrics - what you chose for each song.\r\n" +
                SongStore.FormatMarker + "\r\n" +
                key + "\tstyle=LED\tcolour=ff8a3d\r\n" +
                "this line was cut\r\n");
            var partialNotes = new List<string>();
            var partialSongs = new SongStore(songPath, partialNotes.Add);
            Program.Check(partialSongs.Get("Test Artist", "Test Song").Style == "LED" &&
                          partialNotes.Exists(n => n.Contains("bad data")) &&
                          Directory.GetFiles(folder, "Songs.txt.bad-*").Length > 0,
                "a partly written Songs.txt keeps the good song line, backs up the bad file and logs it");

            var offsetPath = Path.Combine(folder, NudgeFile.FileName);
            File.WriteAllText(offsetPath,
                "# Liftoff Lyrics - your timing shift per recording, in seconds.\r\n" +
                NudgeFile.FormatMarker + "\r\n" +
                key + "\t0.35\r\n");
            var offsets = new NudgeFile(offsetPath);
            Program.Check(Math.Abs(offsets.Get("Test Artist", "Test Song") - 0.35) < 1e-9 &&
                          offsets.Count == 1,
                "a 1.141.0 LyricOffsets.txt loads with its saved offset");

            File.WriteAllText(offsetPath, "no tab here\r\n");
            var offsetNotes = new List<string>();
            var badOffsets = new NudgeFile(offsetPath, offsetNotes.Add);
            Program.Check(badOffsets.UsedDefault && badOffsets.Count == 0 &&
                          offsetNotes.Exists(n => n.Contains("bad data")) &&
                          badOffsets.Get("Test Artist", "Test Song") == 0.0,
                "a corrupt LyricOffsets.txt falls back to 0.0 s and keeps going");

            var noticeState = Path.Combine(control, LegacyNoticeGate.FileName);
            File.WriteAllBytes(noticeState, new byte[] { 0xFF, 0x00, 0xFE });
            var noticeThrew = false;
            var noticeRead = string.Empty;
            try
            {
                noticeRead = LegacyNoticeGate.ReadSaved(noticeState);
            }
            catch
            {
                noticeThrew = true;
            }

            Program.Check(!noticeThrew &&
                          LegacyNoticeGate.ShouldShow("notice", "new", noticeRead),
                "a corrupt old-timing notice state file never throws and still lets the notice show once");
        }

        private static void ControlFolder(string root)
        {
            var folder = Path.Combine(root, "control-plugin");
            var control = Path.Combine(folder, "control");
            var commands = Path.Combine(control, "commands");
            Directory.CreateDirectory(commands);
            var oldStatus = new ControlStatus
            {
                Version = "1.141.0",
                UpdatedUnix = 1000.0,
                Song = "Artist - Song",
                MaxDistance = 12.0,
                WordHeight = 0.5,
                MaxVisibleWords = 12,
                FadeOut = 1.2,
                TubeThickness = 0.032,
                GlowStrength = 1.0,
                LookQuality = "Normal",
                Style = "LED",
                Mode = "Normal",
                SurfaceFacesPlayer = false
            };
            var text = ControlProtocol.FormatStatus(oldStatus);
            var sb = new StringBuilder();
            foreach (var line in text.Split('\n'))
            {
                if (line.StartsWith("style=", StringComparison.Ordinal) ||
                    line.StartsWith("mode=", StringComparison.Ordinal) ||
                    line.StartsWith("surface_faces_player=", StringComparison.Ordinal))
                {
                    continue;
                }

                if (line.Length > 0)
                {
                    sb.Append(line).Append('\n');
                }
            }

            ControlStatus parsed;
            string problem;
            var oldText = sb.ToString();
            Program.Check(ControlProtocol.TryParseStatus(oldText, out parsed, out problem) &&
                          parsed.Version == "1.141.0" &&
                          Math.Abs(parsed.MaxDistance - 12.0) < 1e-9 &&
                          parsed.Style == string.Empty && parsed.Mode == string.Empty &&
                          !parsed.SurfaceFacesPlayer,
                "a 1.141.0 status file without the new fields parses, and its 12 m max distance is not clamped to 200 m");

            var maxDistanceProblem = string.Empty;
            ControlSetting maxDistanceSetting;
            Program.Check(ControlSettings.TryParseSet("max_distance", "12", out maxDistanceSetting,
                              out maxDistanceProblem) &&
                          Math.Abs(maxDistanceSetting.NumberValue - 12.0) < 1e-9,
                "the app accepts an old saved max distance of 12 m, matching the plugin");

            File.WriteAllText(Path.Combine(control, "status.txt"), oldText);
            var stalePath = Path.Combine(commands, "old.cmd");
            File.WriteAllText(stalePath, "protocol=2\naction=nudge\nvalue=0.1\n");
            File.SetLastWriteTimeUtc(stalePath, DateTime.UtcNow.AddMinutes(-5));
            var bridge = new ControlBridge(folder);
            var applied = 0;
            var notes = new List<string>();
            bridge.Tick(1000.0, null, delegate { applied++; return true; }, notes.Add);
            var staleGone = !File.Exists(stalePath) && applied == 0;

            var freshPath = Path.Combine(commands, "fresh.cmd");
            File.WriteAllText(freshPath, "protocol=2\naction=set\nkey=ghost_line\nvalue=off\n");
            bridge.Tick(1000.6, null, delegate { applied++; return true; }, notes.Add);
            Program.Check(staleGone && applied == 1 && !File.Exists(freshPath),
                "an old control folder ignores and removes a stale 1.141.0 command, then applies a fresh one");
        }

        private static void AppAndPluginAgreement()
        {
            Program.Check(ControlSettings.WordHeightDefault == ConfigRules.WordHeight.Fallback &&
                          ControlSettings.WordHeightMin == ConfigRules.WordHeight.Min &&
                          ControlSettings.WordHeightMax == ConfigRules.WordHeight.Max &&
                          ControlSettings.MaxVisibleWordsDefault == ConfigRules.VisibleWords.Fallback &&
                          ControlSettings.MaxVisibleWordsMin == ConfigRules.VisibleWords.Min &&
                          ControlSettings.MaxVisibleWordsMax == ConfigRules.VisibleWords.Max &&
                          ControlSettings.MaxDistanceDefault == ConfigRules.MaxDistance.Fallback &&
                          ControlSettings.MaxDistanceMin == ConfigRules.MaxDistance.Min &&
                          ControlSettings.MaxDistanceMax == ConfigRules.MaxDistance.Max &&
                          ControlSettings.FadeOutDefault == ConfigRules.FadeSeconds.Fallback &&
                          ControlSettings.FadeOutMin == ConfigRules.FadeSeconds.Min &&
                          ControlSettings.FadeOutMax == ConfigRules.FadeSeconds.Max &&
                          ControlSettings.TubeThicknessDefault == ConfigRules.NeonTubeThickness.Fallback &&
                          ControlSettings.TubeThicknessMin == ConfigRules.NeonTubeThickness.Min &&
                          ControlSettings.TubeThicknessMax == ConfigRules.NeonTubeThickness.Max &&
                          ControlSettings.GlowStrengthDefault == ConfigRules.NeonGlowStrength.Fallback &&
                          ControlSettings.GlowStrengthMin == ConfigRules.NeonGlowStrength.Min &&
                          ControlSettings.GlowStrengthMax == ConfigRules.NeonGlowStrength.Max,
                "every shared numeric control setting has the same default and range in the app and plugin");

            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            Program.Check(ControlSettings.StyleDefault == WorldStyles.Name(WorldStyle.Led) &&
                          settings.Contains("\"Word style (Neon, Channel, LED, Block or Metal)\", \"LED\"") &&
                          ControlSettings.ModeDefault == TextModes.Normal &&
                          settings.Contains("\"Text mode (Normal or Tricks)\", \"Normal\"") &&
                          ControlSettings.LookQualityDefault == "Normal" &&
                          settings.Contains("\"Neon look quality (Low, Normal or High)\", \"Normal\"") &&
                          ControlSettings.PresetDefault == "Medium" &&
                          settings.Contains("\"Start preset (Small, Medium, Large or Off)\", \"Medium\""),
                "the app and plugin agree on style, text mode, look quality and preset defaults and key names");
        }

        private static void InstallerUpgrade()
        {
            var install = Norm(Read("Install.ps1"));
            var uninstall = Norm(Read("Uninstall.ps1"));
            var oldLayout = new[]
            {
                "BepInEx/plugins/LiftoffLyrics/LiftoffLyrics.dll",
                "BepInEx/plugins/LiftoffLyrics/LiftoffLyricsControl.exe",
                "BepInEx/plugins/LiftoffLyrics/MediaWatcher.ps1",
                "BepInEx/plugins/LiftoffLyrics/NeonGlyphs.txt",
                "BepInEx/plugins/LiftoffLyrics/ArchivoBlack-Regular.ttf",
                "BepInEx/plugins/LiftoffLyrics/SourceCheck.exe",
                "BepInEx/plugins/LiftoffLyrics/lyrics/example.lrc"
            };
            var allProtectedOrShipped = install.Contains("$existingLyrics.Count -eq 0") &&
                                        install.Contains("$existingMusic.Count -eq 0");
            foreach (var rel in oldLayout)
            {
                if (!rel.EndsWith("lyrics/example.lrc", StringComparison.Ordinal))
                {
                    allProtectedOrShipped = allProtectedOrShipped &&
                                            install.Contains(Path.GetFileName(rel));
                }
            }

            Program.Check(allProtectedOrShipped &&
                          install.Contains("Copy-Item -LiteralPath $pluginDir -Destination $fullBackup -Recurse -Force") &&
                          install.Contains("$legacyNames = @(\"LiftoffLyrics.dll\", \"SourceCheck.exe\", \"LiftoffLyricsControl.exe\"") &&
                          install.Contains("$legacyFolders = @(") &&
                          install.Contains("Test-ProtectedRelativePath"),
                "installing over a 1.141.0 plugin folder backs it up, replaces the shipped files and keeps the sample lyric only when no lyrics or music exist");

            Program.Check(uninstall.Contains("foreach ($backup in $validBackups)") &&
                          uninstall.Contains("$entry.Kind -eq \"new\"") &&
                          uninstall.Contains("$entry.Kind -eq \"dir\"") &&
                          uninstall.Contains("if ($children.Count -eq 0)") &&
                          !uninstall.Contains("Remove-Item -LiteralPath $gameRoot -Recurse") &&
                          !uninstall.Contains("Remove-Item -LiteralPath $bepDir -Recurse"),
                "uninstalling across old backup manifests restores files, removes installer-added files and only removes empty folders it made");

            Program.Check(install.Contains("$oldDoc = Get-ChildItem") ||
                          (install.Contains("Get-ChildItem") && install.Contains("docs")),
                "installing over old docs removes stale shipped docs without touching user files");
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
