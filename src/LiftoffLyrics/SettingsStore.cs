using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx.Configuration;
using LiftoffLyrics.Core;

namespace LiftoffLyrics
{
    /// <summary>
    /// 1.156.19: every save of the settings file goes through here. The file is written as
    /// one whole file through the shared atomic writer, only the known keys are written,
    /// and a read-only, locked or missing folder never throws into the game.
    /// </summary>
    internal static class SettingsStore
    {
        public const string SaveFailedPrefix = "Could not save the config file: ";

        /// <summary>Stop BepInEx from writing the file on every value change.</summary>
        public static void PrepareInMemory(ConfigFile config)
        {
            try
            {
                if (config != null)
                {
                    config.SaveOnConfigSet = false;
                }
            }
            catch (Exception)
            {
                // A config that refuses this setting still loads; saves are caught later.
            }
        }

        /// <summary>
        /// 1.161.60: the config reader keeps the values of the damaged file it loaded at
        /// start even after Clear(). The settings file check has already copied the damaged
        /// file aside, so write an empty file and read again. The next bind then gives
        /// defaults instead of the damaged file's values.
        /// </summary>
        public static void ResetAfterDamagedFile(ConfigFile config, string path)
        {
            try
            {
                if (config != null)
                {
                    config.Clear();
                }
            }
            catch (Exception)
            {
                // A config that cannot be cleared still reads again below.
            }

            try
            {
                if (config == null || string.IsNullOrEmpty(path) ||
                    FileResilience.IsReadOnly(path))
                {
                    return;
                }

                File.WriteAllText(path, string.Empty);
                config.Reload();
            }
            catch (Exception)
            {
                // A missing folder or a config that cannot be read again keeps the load going.
            }
        }

        public static bool Save(Settings settings, out string error)
        {
            error = null;
            try
            {
                if (settings == null || settings.Source == null)
                {
                    error = "settings are not available";
                    return false;
                }

                PrepareInMemory(settings.Source);
                if (settings.SettingsVersion.Value != SettingsFileGuard.CurrentVersion)
                {
                    settings.SettingsVersion.Value = SettingsFileGuard.CurrentVersion;
                }

                var path = settings.Source.ConfigFilePath;
                if (string.IsNullOrEmpty(path))
                {
                    error = "the config file path is empty";
                    return false;
                }

                var text = Serialize(settings.Source);
                if (!FileResilience.WriteAtomicShared(path, text, out error))
                {
                    if (string.IsNullOrEmpty(error))
                    {
                        error = "the file could not be written";
                    }

                    return false;
                }

                // 1.156.39: keep the last complete file so a half-written config on the
                // next start is replaced by these good settings instead of defaults.
                var goodPath = SettingsFileGuard.LastGoodPathFor(path);
                string goodError;
                if (!FileResilience.WriteAtomicShared(goodPath, text, out goodError))
                {
                    error = "the last good settings copy could not be saved: " +
                            (string.IsNullOrEmpty(goodError) ? "the file could not be written" : goodError);
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        /// <summary>Build the config text from the entries this build knows.</summary>
        public static string Serialize(ConfigFile config)
        {
            var entries = new List<SettingsTextEntry>();
            if (config == null)
            {
                return string.Empty;
            }

            foreach (var pair in config)
            {
                if (pair.Key == null || pair.Value == null)
                {
                    continue;
                }

                var entry = new SettingsTextEntry
                {
                    Section = pair.Key.Section ?? string.Empty,
                    Key = pair.Key.Key ?? string.Empty,
                    Value = pair.Value.GetSerializedValue() ?? string.Empty,
                    DescriptionBlock = DescriptionOf(pair.Value)
                };
                entries.Add(entry);
            }

            return SettingsText.Format(entries);
        }

        private static string DescriptionOf(ConfigEntryBase entry)
        {
            try
            {
                using (var memory = new MemoryStream())
                {
                    using (var writer = new StreamWriter(memory, new UTF8Encoding(false), 1024, true))
                    {
                        entry.WriteDescription(writer);
                        writer.Flush();
                    }

                    return Encoding.UTF8.GetString(memory.ToArray());
                }
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
