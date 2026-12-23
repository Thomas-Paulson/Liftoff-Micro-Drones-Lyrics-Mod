using System;
using System.Globalization;
using System.IO;

namespace LiftoffLyrics.Core
{
    public enum SettingsFileState
    {
        Missing,
        Current,
        Corrupt,
        OldVersion,
        NewerVersion
    }

    public sealed class SettingsFileResult
    {
        public SettingsFileState State;
        public bool NeedsDefaults;
        public int VersionSeen = -1;
        public string VersionText = string.Empty;
        public string BackupPath = string.Empty;
        public string Message = string.Empty;
        /// <summary>1.156.39: true when the damaged file was replaced by the last good copy.</summary>
        public bool RestoredFromLastGood;
    }

    /// <summary>
    /// Checks the settings file before the plugin reads it. A corrupt file or a file from an
    /// older version is copied to a backup and set aside, so the plugin starts on defaults and
    /// the bad file is kept for the person who reports the fault. This type never throws.
    /// </summary>
    public static class SettingsFileGuard
    {
        public const int CurrentVersion = 1;
        public const string GeneralSection = "1 - General";
        public const string VersionKey = "Settings version";
        public const string LastGoodSuffix = ".good";

        /// <summary>The last complete settings copy, written after every good save.</summary>
        public static string LastGoodPathFor(string path)
        {
            return string.IsNullOrEmpty(path) ? string.Empty : path + LastGoodSuffix;
        }

        public static SettingsFileResult Prepare(string path, Action<string> log)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return new SettingsFileResult
                    {
                        State = SettingsFileState.Missing,
                        Message = "no settings file yet; defaults are used"
                    };
                }

                var read = FileResilience.ReadText(path);
                if (read.State == SafeFileState.Missing)
                {
                    return new SettingsFileResult
                    {
                        State = SettingsFileState.Missing,
                        Message = "no settings file yet; defaults are used"
                    };
                }

                if (read.State == SafeFileState.Empty)
                {
                    SettingsFileResult restored;
                    if (TryRestoreLastGood(path, log, out restored))
                    {
                        return restored;
                    }

                    return Reset(path, SettingsFileState.Corrupt, -1, string.Empty,
                        "The settings file is empty. Defaults are used.", log);
                }

                if (read.State != SafeFileState.Ok)
                {
                    SettingsFileResult restored;
                    if (TryRestoreLastGood(path, log, out restored))
                    {
                        return restored;
                    }

                    return Reset(path, SettingsFileState.Corrupt, -1, string.Empty,
                        "Could not read the settings file (" + read.Message +
                        "). Defaults are used.", log);
                }

                var text = read.Text;
                int version;
                string reason;
                var state = Inspect(text, out version, out reason);
                if (state == SettingsFileState.Current)
                {
                    return new SettingsFileResult
                    {
                        State = state,
                        NeedsDefaults = false,
                        VersionSeen = version,
                        VersionText = version.ToString(CultureInfo.InvariantCulture),
                        Message = "settings version " + version.ToString(CultureInfo.InvariantCulture) + " is current"
                    };
                }

                // A file from a newer build is left exactly as it is. Defaults run for
                // this session so the newer build keeps its settings when it comes back.
                if (state == SettingsFileState.OldVersion && version > CurrentVersion)
                {
                    var newer = new SettingsFileResult
                    {
                        State = SettingsFileState.NewerVersion,
                        NeedsDefaults = true,
                        VersionSeen = version,
                        VersionText = version.ToString(CultureInfo.InvariantCulture),
                        Message = reason + " The file was left unchanged; defaults are used for this session."
                    };
                    if (log != null)
                    {
                        try
                        {
                            log(newer.Message);
                        }
                        catch (Exception)
                        {
                        }
                    }

                    return newer;
                }

                // 1.156.19: an older file is upgraded in place: its known values are kept,
                // missing keys get the shipped default, and only unknown keys are dropped.
                if (state == SettingsFileState.OldVersion && version <= CurrentVersion)
                {
                    return new SettingsFileResult
                    {
                        State = state,
                        NeedsDefaults = false,
                        VersionSeen = version,
                        VersionText = version >= 0
                            ? version.ToString(CultureInfo.InvariantCulture)
                            : string.Empty,
                        Message = reason + " Known values are kept; new settings get their default."
                    };
                }

                SettingsFileResult lastGood;
                if (TryRestoreLastGood(path, log, out lastGood))
                {
                    return lastGood;
                }

                return Reset(path, state, version, version >= 0
                        ? version.ToString(CultureInfo.InvariantCulture)
                        : string.Empty,
                    reason + " Defaults are used.", log);
            }
            catch (Exception exception)
            {
                return new SettingsFileResult
                {
                    State = SettingsFileState.Corrupt,
                    NeedsDefaults = true,
                    Message = "The settings check failed (" + exception.Message + "). Defaults are used."
                };
            }
        }

        /// <summary>Back up and set aside a file that failed during the settings load.</summary>
        public static SettingsFileResult RecoverAfterFailure(string path, string reason)
        {
            try
            {
                var message = "Could not load the settings" +
                              (string.IsNullOrEmpty(reason) ? string.Empty : " (" + reason + ")") +
                              ". Defaults are used.";
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return new SettingsFileResult
                    {
                        State = SettingsFileState.Missing,
                        NeedsDefaults = true,
                        Message = message
                    };
                }

                return Reset(path, SettingsFileState.Corrupt, -1, string.Empty, message, null);
            }
            catch (Exception exception)
            {
                return new SettingsFileResult
                {
                    State = SettingsFileState.Corrupt,
                    NeedsDefaults = true,
                    Message = "Could not load the settings (" + exception.Message + "). Defaults are used."
                };
            }
        }

        /// <summary>
        /// Read the text of a settings file with no disk access. Returns Current, Corrupt or
        /// OldVersion so the upgrade path can be checked offline.
        /// </summary>
        public static SettingsFileState Inspect(string text, out int version, out string reason)
        {
            version = -1;
            reason = string.Empty;
            if (text == null)
            {
                reason = "The settings file is empty or corrupt.";
                return SettingsFileState.Corrupt;
            }

            var raw = text;
            if (raw.Length > 0 && raw[0] == '\uFEFF')
            {
                raw = raw.Substring(1);
            }

            for (var i = 0; i < raw.Length; i++)
            {
                var ch = raw[i];
                if (ch == '\0' || (ch < ' ' && ch != '\r' && ch != '\n' && ch != '\t'))
                {
                    reason = "The settings file has broken characters.";
                    return SettingsFileState.Corrupt;
                }
            }

            var lines = raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var section = string.Empty;
            var entries = 0;
            string versionValue = null;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                if (line[0] == '[')
                {
                    if (line.Length < 3 || line[line.Length - 1] != ']')
                    {
                        reason = "The settings file has a broken section line.";
                        return SettingsFileState.Corrupt;
                    }

                    section = line.Substring(1, line.Length - 2).Trim();
                    if (section.Length == 0 || section.IndexOf('[') >= 0 || section.IndexOf(']') >= 0)
                    {
                        reason = "The settings file has a broken section name.";
                        return SettingsFileState.Corrupt;
                    }

                    continue;
                }

                var equals = line.IndexOf('=');
                if (equals <= 0)
                {
                    reason = "The settings file has a line without a name and value.";
                    return SettingsFileState.Corrupt;
                }

                var key = line.Substring(0, equals).Trim();
                if (key.Length == 0)
                {
                    reason = "The settings file has an empty setting name.";
                    return SettingsFileState.Corrupt;
                }

                entries++;
                if (string.Equals(key, VersionKey, StringComparison.OrdinalIgnoreCase) &&
                    (section.Length == 0 || string.Equals(section, GeneralSection, StringComparison.OrdinalIgnoreCase)))
                {
                    versionValue = line.Substring(equals + 1).Trim();
                }
            }

            if (entries == 0)
            {
                reason = "The settings file has no settings in it.";
                return SettingsFileState.Corrupt;
            }

            if (string.IsNullOrEmpty(versionValue))
            {
                reason = "The settings file has no version, so it is from an older build.";
                return SettingsFileState.OldVersion;
            }

            if (!int.TryParse(versionValue, NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out version))
            {
                version = -1;
                reason = "The settings version '" + versionValue + "' is not a number.";
                return SettingsFileState.Corrupt;
            }

            if (version < CurrentVersion)
            {
                reason = "The settings file is from version " +
                         version.ToString(CultureInfo.InvariantCulture) +
                         "; this build uses version " + CurrentVersion.ToString(CultureInfo.InvariantCulture) + ".";
                return SettingsFileState.OldVersion;
            }

            if (version > CurrentVersion)
            {
                reason = "The settings file is from a newer version " +
                         version.ToString(CultureInfo.InvariantCulture) +
                         "; this build uses version " + CurrentVersion.ToString(CultureInfo.InvariantCulture) + ".";
                return SettingsFileState.OldVersion;
            }

            return SettingsFileState.Current;
        }

        private static SettingsFileResult Reset(string path, SettingsFileState state, int version,
            string versionText, string message, Action<string> log)
        {
            var result = new SettingsFileResult
            {
                State = state,
                NeedsDefaults = true,
                VersionSeen = version,
                VersionText = versionText,
                Message = message
            };

            result.BackupPath = Backup(path, state == SettingsFileState.Corrupt ? ".bad-" : ".old-");
            if (!string.IsNullOrEmpty(result.BackupPath))
            {
                result.Message = message + " The old file is kept as " +
                                 Path.GetFileName(result.BackupPath) + ".";
            }
            else
            {
                result.Message = message + " The old file could not be copied.";
            }

            if (string.IsNullOrEmpty(result.BackupPath))
            {
                result.Message = result.Message +
                                 " The old file is kept; defaults are used in memory.";
            }
            else if (FileResilience.IsReadOnly(path))
            {
                result.Message = result.Message +
                                 " The old file could not be removed; defaults are used in memory.";
            }
            else
            {
                try
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
                catch (Exception)
                {
                    result.Message = result.Message +
                                     " The old file could not be removed; defaults are used in memory.";
                }
            }

            if (log != null)
            {
                try
                {
                    log(result.Message);
                }
                catch (Exception)
                {
                    // A logger that fails must never make the settings load fail.
                }
            }

            return result;
        }

        private static bool TryRestoreLastGood(string path, Action<string> log,
            out SettingsFileResult result)
        {
            result = null;
            try
            {
                var goodPath = LastGoodPathFor(path);
                if (string.IsNullOrEmpty(goodPath) || !File.Exists(goodPath))
                {
                    return false;
                }

                var read = FileResilience.ReadText(goodPath);
                if (read.State != SafeFileState.Ok)
                {
                    return false;
                }

                int version;
                string reason;
                var state = Inspect(read.Text, out version, out reason);
                if (state != SettingsFileState.Current &&
                    !(state == SettingsFileState.OldVersion && version <= CurrentVersion))
                {
                    return false;
                }

                var badBackup = Backup(path, ".bad-");
                if (string.IsNullOrEmpty(badBackup))
                {
                    return false;
                }

                try
                {
                    if (File.Exists(path))
                    {
                        if (FileResilience.IsReadOnly(path))
                        {
                            return false;
                        }

                        File.Delete(path);
                    }
                }
                catch (Exception)
                {
                    return false;
                }

                string error;
                if (!FileResilience.WriteAtomicShared(path, read.Text, out error))
                {
                    return false;
                }

                result = new SettingsFileResult
                {
                    State = state,
                    NeedsDefaults = false,
                    VersionSeen = version,
                    VersionText = version >= 0 ? version.ToString(CultureInfo.InvariantCulture) : string.Empty,
                    BackupPath = badBackup,
                    RestoredFromLastGood = true,
                    Message = "The settings file was half-written or damaged. The last good settings file is used; the damaged file is kept as " +
                              Path.GetFileName(badBackup) + "."
                };
                if (log != null)
                {
                    try
                    {
                        log(result.Message);
                    }
                    catch (Exception)
                    {
                    }
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string Backup(string path, string tag)
        {
            try
            {
                var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                var backup = path + tag + stamp;
                var number = 2;
                while (File.Exists(backup))
                {
                    backup = path + tag + stamp + "-" +
                             number.ToString(CultureInfo.InvariantCulture);
                    number++;
                }

                File.Copy(path, backup, false);
                return File.Exists(backup) ? backup : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
