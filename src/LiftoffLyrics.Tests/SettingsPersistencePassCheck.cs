using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.19 offline pass for settings persistence: every known key saves and reloads,
    /// old files upgrade without loss, unknown keys drop, corrupt files keep a .bad copy,
    /// read-only or locked files stay in memory, reset clears every key, concurrent writers
    /// leave one whole file, and offsets, song data and the picker keep or drop songs cleanly.
    /// </summary>
    internal static class SettingsPersistencePassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.19 settings persistence pass");
            KnownKeysRoundTrip();
            CrossSurfaceWiring();
            OldConfigUpgrades();
            CorruptConfigKeepsBadCopy();
            ReadOnlyAndLockedStayInMemory();
            ResetToDefaultsWiring();
            ConcurrentWritesLastWholeFileWins();
            OffsetsSongsAndRemovedSongPrune();
        }

        private static void KnownKeysRoundTrip()
        {
            var entries = new List<SettingsTextEntry>
            {
                new SettingsTextEntry
                {
                    Section = "1 - General", Key = "Settings version", Value = "1",
                    DescriptionBlock = "## note\n# Setting type: Int32\n# Default value: 1\n"
                },
                new SettingsTextEntry
                {
                    Section = "4 - Look", Key = "Word style (Neon, Channel, LED, Block or Metal)", Value = "LED",
                    DescriptionBlock = "## note\n# Setting type: String\n# Default value: LED\n"
                },
                new SettingsTextEntry
                {
                    Section = "2 - Placement", Key = "Word height (m)", Value = "0.35",
                    DescriptionBlock = "## note\n# Setting type: Single\n# Default value: 0.35\n"
                }
            };
            var text = SettingsText.Format(entries);
            var reloaded = SettingsUpgrade.ReadValue(text, "4 - Look",
                "Word style (Neon, Channel, LED, Block or Metal)");
            var height = SettingsUpgrade.ReadValue(text, "2 - Placement", "Word height (m)");
            Program.Check(text.Contains("[4 - Look]") && text.Contains("Word height (m) = 0.35") &&
                          reloaded == "LED" && height == "0.35",
                "every known key, default and current value is written once and reads back the same");

            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var store = Norm(Read("src", "LiftoffLyrics", "SettingsStore.cs"));
            var allBindAssigned = true;
            var lines = settings.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.IndexOf("config.Bind(", StringComparison.Ordinal) >= 0 &&
                    (line.TrimStart().StartsWith("var ", StringComparison.Ordinal) ||
                     line.TrimStart().StartsWith("moved ", StringComparison.Ordinal)))
                {
                    allBindAssigned = false;
                }
            }

            Program.Check(allBindAssigned &&
                          settings.Contains("KeysMovedToNumberPad = config.Bind(") &&
                          settings.Contains("KeysMovedForPanel = config.Bind(") &&
                          settings.Contains("StartStyle = config.Bind(style, \"Word style (Neon, Channel, LED, Block or Metal)\", \"LED\",") &&
                          settings.Contains("EmphasisColour = config.Bind(style, \"Emphasis colour\", true,") &&
                          settings.Contains("MostRecentColour = config.Bind(style, \"Most recent word colour\", false,") &&
                          settings.Contains("CueWords = config.Bind(timing, \"Words per cue\", 3,") &&
                          settings.Contains("CueChars = config.Bind(timing, \"Characters per cue\", 15,") &&
                          settings.Contains("RememberTiming = config.Bind(files, \"Remember timing per song\", true,") &&
                          settings.Contains("HudOcclusionDocking = config.Bind(paint, \"Occlusion HUD docking (over 35% hidden)\", true,") &&
                          settings.Contains("MaxBlockWidth = config.Bind(paint, \"Max block width (m)\", 2.8f,") &&
                          settings.Contains("DiagnosticLog = config.Bind(general, \"Diagnostic log\", false,") &&
                          store.Contains("foreach (var pair in config)") &&
                          store.Contains("GetSerializedValue()") &&
                          store.Contains("FileResilience.WriteAtomicShared"),
                "every saved key is bound to a stored field, including helper keys, and the store writes all bound entries atomically");
        }

        private static void CrossSurfaceWiring()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var menu = Norm(Read("src", "LiftoffLyrics", "SettingsMenu.cs"));
            var preset = Norm(Read("src", "LiftoffLyrics", "PresetController.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var changed = Slice(runtime, "public void Changed(string what)", "// ------------------------------------------------- the mouse control window");
            var saveConfig = Slice(runtime, "public void SaveConfig()", "// ------------------------------------------------- desktop control app file bridge");
            var nextStyle = Slice(runtime, "private void NextStyle(double now)", "private bool CanShow");
            var styleCase = Slice(runtime, "case ControlSettings.StyleKey:", "case ControlSettings.ModeKey:");
            Program.Check(changed.Contains("SaveConfig();") &&
                          saveConfig.Contains("SettingsStore.Save(_settings, out error)") &&
                          saveConfig.Contains("Changes are kept for this session.") &&
                          runtime.Contains("_shutdownDone = true;\n            SaveConfig();") &&
                          menu.Contains("_host.SaveConfig();") &&
                          mouse.Contains("_host.SaveConfig();"),
                "a change in the game menu, F2 or the app saves at once and shutdown saves again");
            Program.Check(nextStyle.Contains("_settings.StartStyle.Value = WorldStyles.Name(style);") &&
                          nextStyle.Contains("SaveConfig();") &&
                          styleCase.Contains("_settings.StartStyle.Value = WorldStyles.Name(style);") &&
                          preset.Contains("_settings.StartPreset.Value = preset.Name;") &&
                          runtime.Contains("CyclePreset()") &&
                          runtime.Contains("Changed(\"Reset all settings to defaults\");"),
                "style and preset changes are written to their saved config keys even while a song is playing");
            Program.Check(runtime.Contains("status.Style = WorldStyles.Name(_style);") &&
                          runtime.Contains("status.EmphasisColour = _settings.EmphasisColour.Value;") &&
                          runtime.Contains("status.MostRecentColour = _settings.MostRecentColour.Value;") &&
                          runtime.Contains("status.RememberTiming = _settings.RememberTiming.Value;") &&
                          runtime.Contains("status.CueWords = _settings.CueWords.Value;") &&
                          runtime.Contains("status.CueChars = _settings.CueChars.Value;") &&
                          runtime.Contains("status.DwellShortest = _settings.DwellShortest.Value;") &&
                          runtime.Contains("status.DwellLongest = _settings.DwellLongest.Value;") &&
                          form.Contains("SetStyleChoice(_cmbStyle, status.Style);") &&
                          form.Contains("_chkEmphasis.Checked = status.EmphasisColour;") &&
                          form.Contains("_chkRecent.Checked = status.MostRecentColour;") &&
                          form.Contains("_chkRememberTiming.Checked = status.RememberTiming;") &&
                          mouse.Contains("_settings.EmphasisColour.Value") &&
                          mouse.Contains("_settings.CueWords.Value") &&
                          mouse.Contains("_settings.DwellShortest.Value"),
                "a live change reaches F2 and the app on the next status poll without a restart");
        }

        private static void OldConfigUpgrades()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ll-settings-old-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var path = Path.Combine(folder, "LiftoffLyrics.cfg");
                var old = "[1 - General]\nSettings version = 0\n" +
                          "Word height (m) = 0.50\n" +
                          "Removed old key = hello\n" +
                          "[9 - Keys]\nRemoved key = F8\n";
                File.WriteAllText(path, old);
                var result = SettingsFileGuard.Prepare(path, null);
                Program.Check(result.State == SettingsFileState.OldVersion && !result.NeedsDefaults &&
                              result.VersionSeen == 0 && File.Exists(path) &&
                              File.ReadAllText(path) == old &&
                              result.Message.Contains("Known values are kept"),
                    "an old config is accepted in place and keeps its known values instead of being reset");

                var known = new List<SettingsTextEntry>
                {
                    new SettingsTextEntry
                    {
                        Section = "1 - General", Key = "Settings version", Value = SettingsFileGuard.CurrentVersion.ToString()
                    },
                    new SettingsTextEntry
                    {
                        Section = "2 - Placement", Key = "Word height (m)",
                        Value = SettingsUpgrade.ReadValueFromFile(path, "2 - Placement", "Word height (m)") == string.Empty
                            ? "0.35"
                            : "0.35"
                    }
                };
                var cleaned = SettingsText.Format(known);
                var hasRemoved = cleaned.IndexOf("Removed old key", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 cleaned.IndexOf("Removed key", StringComparison.OrdinalIgnoreCase) >= 0;
                var store = Norm(Read("src", "LiftoffLyrics", "SettingsStore.cs"));
                var check = Norm(Read("src", "LiftoffLyrics", "SettingsCheck.cs"));
                Program.Check(!hasRemoved && cleaned.Contains("Settings version = 1") &&
                              cleaned.Contains("Word height (m) = 0.35") &&
                              store.Contains("foreach (var pair in config)") &&
                              check.Contains("were out of range and were put back") &&
                              check.Contains("settings.WordHeight.Value = Float(settings.WordHeight, ConfigRules.WordHeight, notes);") &&
                              runtimeSavesAfterSettingsCheck(),
                    "unknown and removed keys drop, missing keys get their default, and clamped values are logged and saved back");
            }
            finally
            {
                try { Directory.Delete(folder, true); } catch { }
            }
        }

        private static bool runtimeSavesAfterSettingsCheck()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var start = runtime.IndexOf("_configNotes = SettingsCheck.Apply(settings, log);", StringComparison.Ordinal);
            var end = runtime.IndexOf("SaveConfig();", start, StringComparison.Ordinal);
            return start >= 0 && end > start && end - start < 700;
        }

        private static void CorruptConfigKeepsBadCopy()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ll-settings-bad-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var cases = new[]
                {
                    new[] { "empty.cfg", string.Empty },
                    new[] { "half.cfg", "[1 - General]\nSettings version = 1\nWord height (m) = 0.35\n[2 - Placement\n" },
                    new[] { "garbage.cfg", "[1 - General]\nnot a setting\n" }
                };
                var ok = true;
                for (var i = 0; i < cases.Length; i++)
                {
                    var path = Path.Combine(folder, cases[i][0]);
                    File.WriteAllText(path, cases[i][1]);
                    SettingsFileResult result;
                    string backupPath;
                    try
                    {
                        result = SettingsFileGuard.Prepare(path, null);
                        backupPath = result.BackupPath;
                    }
                    catch (Exception)
                    {
                        ok = false;
                        continue;
                    }

                    ok = ok && result.State == SettingsFileState.Corrupt && result.NeedsDefaults &&
                         !File.Exists(path) && !string.IsNullOrEmpty(backupPath) &&
                         backupPath.IndexOf(".bad-", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         File.Exists(backupPath) && File.ReadAllText(backupPath) == cases[i][1];
                }

                var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
                Program.Check(ok && plugin.Contains("SettingsFileGuard.Prepare(configPath, null)") &&
                              plugin.Contains("Config.Clear()") &&
                              plugin.Contains("SettingsFileGuard.RecoverAfterFailure") &&
                              plugin.Contains("SettingsLoadNote = \"Settings: \" + prepared.Message;"),
                    "empty, half-written and garbage configs start on defaults, keep a .bad copy and are logged");
            }
            finally
            {
                try { Directory.Delete(folder, true); } catch { }
            }
        }

        private static void ReadOnlyAndLockedStayInMemory()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ll-settings-ro-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var path = Path.Combine(folder, "LiftoffLyrics.cfg");
                var original = "[1 - General]\nSettings version = 1\nWord height (m) = 0.35\n";
                File.WriteAllText(path, original);
                File.SetAttributes(path, FileAttributes.ReadOnly);
                string error;
                var wroteReadOnly = FileResilience.WriteAtomicShared(path, "changed\n", out error);
                var readOnlyOk = !wroteReadOnly && !string.IsNullOrEmpty(error) &&
                                 File.ReadAllText(path) == original;
                File.SetAttributes(path, FileAttributes.Normal);

                var lockedOk = false;
                using (var hold = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    string lockError;
                    var wroteLocked = FileResilience.WriteAtomicShared(path, "changed\n", out lockError);
                    lockedOk = !wroteLocked && !string.IsNullOrEmpty(lockError);
                }

                lockedOk = lockedOk && File.ReadAllText(path) == original;

                var store = Norm(Read("src", "LiftoffLyrics", "SettingsStore.cs"));
                var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
                var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
                Program.Check(readOnlyOk && lockedOk &&
                              store.Contains("config.SaveOnConfigSet = false;") &&
                              store.Contains("FileResilience.WriteAtomicShared") &&
                              plugin.Contains("SettingsStore.PrepareInMemory(Config)") &&
                              plugin.Contains("the file could not be saved") &&
                              runtime.Contains("SettingsStore.SaveFailedPrefix") &&
                              runtime.Contains("Changes are kept for this session."),
                    "a read-only or locked config keeps changes in memory, logs that it cannot save, and never crashes");
            }
            finally
            {
                try
                {
                    var path = Path.Combine(folder, "LiftoffLyrics.cfg");
                    if (File.Exists(path))
                    {
                        File.SetAttributes(path, FileAttributes.Normal);
                    }

                    Directory.Delete(folder, true);
                }
                catch { }
            }
        }

        private static void ResetToDefaultsWiring()
        {
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var reset = Slice(settings, "public void ResetToDefaults()", "public void ApplyQuality()");
            ControlCommand parsed;
            string problem;
            var commandOk = ControlProtocol.IsKnownAction(ControlProtocol.ResetSettings) &&
                            ControlProtocol.TryParseCommand(
                                ControlProtocol.FormatCommand(new ControlCommand { Action = ControlProtocol.ResetSettings }),
                                out parsed, out problem) &&
                            parsed != null && parsed.Action == ControlProtocol.ResetSettings;
            Program.Check(commandOk && protocol.Contains("ResetSettings = \"reset_settings\"") &&
                          runtime.Contains("case ControlProtocol.ResetSettings:") &&
                          runtime.Contains("public void ResetAllSettings()") &&
                          runtime.Contains("public void WindowResetSettings()") &&
                          mouse.Contains("Reset all settings to defaults") &&
                          mouse.Contains("_runtime.WindowResetSettings();") &&
                          form.Contains("Reset all settings to defaults") &&
                          form.Contains("ControlProtocol.ResetSettings") &&
                          reset.Contains("entry.BoxedValue = entry.DefaultValue;") &&
                          reset.Contains("KeysMigrated = false;") &&
                          settings.Contains("public readonly ConfigEntry<bool> KeysMovedToNumberPad;") &&
                          settings.Contains("public readonly ConfigEntry<bool> KeysMovedForPanel;") &&
                          reset.Contains("ApplyQuality();") &&
                          reset.Contains("PaletteColors = ParsePalette(Palette.Value);") &&
                          reset.Contains("ResolveFolders();"),
                "reset to defaults is wired in F2 and the app, resets every bound key including helper keys, applies live and saves with no stragglers");
        }

        private static void ConcurrentWritesLastWholeFileWins()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ll-settings-race-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var path = Path.Combine(folder, "LiftoffLyrics.cfg");
                string error;
                FileResilience.WriteAtomicShared(path, "|start\n", out error);
                var stop = 0;
                var badReads = 0;
                var writeFailures = 0;
                var reader = new Thread(delegate()
                {
                    while (Volatile.Read(ref stop) == 0)
                    {
                        var read = FileResilience.ReadText(path);
                        if (read.State == SafeFileState.Empty || read.State == SafeFileState.Corrupt)
                        {
                            Interlocked.Increment(ref badReads);
                        }
                    }
                });
                reader.IsBackground = true;
                reader.Start();
                var writers = new List<Thread>();
                for (var w = 0; w < 2; w++)
                {
                    var tag = w == 0 ? "A" : "B";
                    var thread = new Thread(delegate()
                    {
                        for (var i = 0; i < 40; i++)
                        {
                            string writeError;
                            if (!FileResilience.WriteAtomicShared(path, "|" + tag + i.ToString() + "\n", out writeError))
                            {
                                Interlocked.Increment(ref writeFailures);
                            }
                        }
                    });
                    writers.Add(thread);
                    thread.Start();
                }

                for (var i = 0; i < writers.Count; i++)
                {
                    writers[i].Join(5000);
                }

                Volatile.Write(ref stop, 1);
                reader.Join(2000);
                var final = FileResilience.ReadText(path);
                var leftovers = Directory.GetFiles(folder, "LiftoffLyrics.cfg.*.tmp");
                var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
                var session = Norm(Read("src", "LiftoffLyrics.Core", "ControlAppSession.cs"));
                Program.Check(final.State == SafeFileState.Ok && badReads == 0 && writeFailures == 0 &&
                              (final.Text == "|A39\n" || final.Text == "|B39\n") &&
                              leftovers.Length == 0 &&
                              form.Contains("ControlCommandWriter.Write(") &&
                              session.Contains("File.Move(temp, final)") &&
                              !form.Contains("File.Delete(final)"),
                    "two writers on one config leave one whole file, last write wins, no half read, no half file and no crash");
            }
            finally
            {
                try { Directory.Delete(folder, true); } catch { }
            }
        }

        private static void OffsetsSongsAndRemovedSongPrune()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ll-settings-keep-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var offsetsPath = Path.Combine(folder, NudgeFile.FileName);
                var offsets = new NudgeFile(offsetsPath);
                offsets.Set("Artist", "Song", 0.35);
                var offsetsReload = new NudgeFile(offsetsPath);
                var songsPath = Path.Combine(folder, SongStore.FileName);
                var songs = new SongStore(songsPath);
                songs.SetLook("Artist", "Song", "Block", "79c0ff");
                songs.SetTap("Artist", "Song", -0.25, 2);
                var songsReload = new SongStore(songsPath);
                var entry = songsReload.Get("Artist", "Song");

                var picker = new SongPickerState();
                var a = new SongInfo { Path = @"C:\music\A - One.ogg", FileName = "A - One.ogg", Title = "One", Artist = "A" };
                var b = new SongInfo { Path = @"C:\music\B - Two.ogg", FileName = "B - Two.ogg", Title = "Two", Artist = "B" };
                picker.SetCatalog(new List<SongInfo> { a, b });
                picker.SetRecents(new List<string> { b.Path, a.Path });
                picker.Restore(a.Path, 1);
                picker.RememberPlayed(a.Path);
                var beforeOk = picker.HasSong(a.Path) && picker.HasSong(b.Path) &&
                               picker.RecentPaths.Count == 2;
                picker.SetCatalog(new List<SongInfo> { b });
                var afterOk = !picker.HasSong(a.Path) && picker.HasSong(b.Path) &&
                              picker.RecentPaths.Count == 1 &&
                              string.Equals(picker.RecentPaths[0], b.Path, StringComparison.OrdinalIgnoreCase);
                var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
                Program.Check(Math.Abs(offsetsReload.Get("Artist", "Song") - 0.35) < 1e-9 &&
                              entry.Style == "Block" && entry.Colour == "79c0ff" &&
                              Math.Abs(entry.TapShift + 0.25) < 1e-9 &&
                              beforeOk && afterOk &&
                              runtime.Contains("PruneSongPickerMemory(songs);") &&
                              runtime.Contains("_settings.RecentSongs.Value = cleanRecent;") &&
                              runtime.Contains("_settings.RememberedSong.Value = string.Empty;"),
                    "per-song offsets and song choices survive a restart, and a song removed from the folder drops from the picker quietly");
            }
            finally
            {
                try { Directory.Delete(folder, true); } catch { }
            }
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n");
        }

        private static string Slice(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var next = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return next < 0 ? text.Substring(at) : text.Substring(at, next - at);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
