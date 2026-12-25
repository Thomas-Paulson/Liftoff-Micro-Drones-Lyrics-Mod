using System;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// Entry point. Nothing is drawn until the runtime finds a song and the user turns
    /// a mode on, so the menus stay clean.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.freebuff.liftofflyrics";
        public const string PluginName = "Liftoff Lyrics";
        public const string PluginVersion = "1.161.47";

        private LyricRuntime _runtime;
        private GameObject _host;

        public static Plugin Instance { get; private set; }

        public string PluginFolder { get; private set; }

        /// <summary>The game folder: the report goes beside the game exe, not in the plugin folder.</summary>
        public string GameRoot { get; private set; }

        /// <summary>The last twenty lines this mod logged, for the support report.</summary>
        public RecentLog LogRing { get; private set; }

        /// <summary>What happened when the settings file was loaded, for the event ring.</summary>
        public string SettingsLoadNote { get; private set; }

        /// <summary>
        /// The game calls this. Nothing thrown from here may reach the game, so the whole
        /// start-up sits inside one catch: a fault writes one line and the game carries on
        /// without the mod for that session.
        /// </summary>
        private void Awake()
        {
            try
            {
                Instance = this;
                PluginFolder = Path.GetDirectoryName(Info.Location);
                if (string.IsNullOrEmpty(PluginFolder))
                {
                    PluginFolder = Paths.PluginPath;
                }

                GameRoot = GameRootFrom(PluginFolder);
                try
                {
                    var root = Paths.GameRootPath;
                    if (!string.IsNullOrEmpty(root))
                    {
                        GameRoot = root;
                    }
                }
                catch (Exception)
                {
                    // The climb from the plugin folder above already found a root.
                }

                LogRing = new RecentLog(DiagnosticsReportFile.MaxLogLines);
                ModLog.Diagnostic = false;
                ModLog.SetLogFile(PluginFolder);
                try
                {
                    Logger.LogEvent += OnLog;
                }
                catch (Exception)
                {
                    // No log ring: the report says so and the game carries on.
                }

                var settings = LoadSettingsSafe();

                _host = new GameObject("LiftoffLyrics");
                DontDestroyOnLoad(_host);
                _host.hideFlags = HideFlags.HideAndDontSave;
                _runtime = _host.AddComponent<LyricRuntime>();
                _runtime.Initialise(this, settings, Logger);

                if (!string.IsNullOrEmpty(SettingsLoadNote))
                {
                    Logger.Warn(SettingsLoadNote);
                }

                Logger.Info(PluginName + " " + PluginVersion + " loaded. Song folder: " + settings.SongFolderPath +
                            "; lyrics folder: " + settings.LyricsFolderPath);
                ModLog.SetFacts(PluginVersion, string.Empty, string.Empty, string.Empty);
            }
            catch (Exception exception)
            {
                // The BepInEx start hook is an entry point too. Everything it says goes to
                // the log and to a small report.txt, even when the runtime was never made.
                WriteFault("start", exception);
                try
                {
                    Logger.Error("Liftoff Lyrics could not start: " + exception.Message +
                                    ". The game runs without it; report.txt says what was found. " +
                                    "Reinstall the plugin if it keeps happening, then restart the game.\n" +
                                    exception);
                }
                catch (Exception)
                {
                    // A logger that fails must not take the game down.
                }
            }
        }

        /// <summary>
        /// Load the settings without ever failing the plugin. A corrupt or older file is backed
        /// up and defaults are used. A file that still fails is replaced by a fresh config file,
        /// so the game and the words keep going.
        /// </summary>
        private Settings LoadSettingsSafe()
        {
            SettingsLoadNote = string.Empty;
            SettingsStore.PrepareInMemory(Config);
            var configPath = string.Empty;
            try
            {
                configPath = Config != null ? Config.ConfigFilePath : string.Empty;
            }
            catch (Exception)
            {
                configPath = string.Empty;
            }

            var newerConfig = false;
            try
            {
                var prepared = SettingsFileGuard.Prepare(configPath, null);
                if (prepared.State == SettingsFileState.NewerVersion)
                {
                    newerConfig = true;
                    SettingsLoadNote = "Settings: " + prepared.Message;
                }
                else if (prepared.State == SettingsFileState.Missing)
                {
                    SettingsLoadNote = "Settings: no settings file yet; defaults are used.";
                }
                else if (prepared.NeedsDefaults)
                {
                    SettingsLoadNote = "Settings: " + prepared.Message;
                    try
                    {
                        Config.Clear();
                    }
                    catch (Exception)
                    {
                        // A config that cannot be cleared is replaced below if it still fails.
                    }
                }
                else if ((prepared.State == SettingsFileState.OldVersion || prepared.RestoredFromLastGood) &&
                         !string.IsNullOrEmpty(prepared.Message))
                {
                    SettingsLoadNote = "Settings: " + prepared.Message;
                    if (prepared.RestoredFromLastGood)
                    {
                        try
                        {
                            // Read the restored file again; the damaged text was already
                            // loaded into the config object before the check ran.
                            Config.Reload();
                        }
                        catch (Exception)
                        {
                        }
                    }
                }

                // 1.161.47: a numeric value that is not a number becomes the default in the
                // config reader with no word. The file check found it; say it once.
                if (string.IsNullOrEmpty(SettingsLoadNote) && !string.IsNullOrEmpty(prepared.ValueNote))
                {
                    SettingsLoadNote = "Settings: " + prepared.ValueNote;
                }
            }
            catch (Exception exception)
            {
                SettingsLoadNote = "Settings: the file check failed (" + exception.Message +
                                   "). Defaults are used.";
            }

            try
            {
                Settings settings;
                if (newerConfig)
                {
                    // Keep the newer build's file untouched: bind defaults in a separate
                    // session file, so an automatic save never rewrites that config.
                    settings = LoadSessionDefaults();
                }
                else
                {
                    try
                    {
                        settings = new Settings(Config, PluginFolder);
                    }
                    catch (Exception exception)
                    {
                        var recovered = SettingsFileGuard.RecoverAfterFailure(configPath, exception.Message);
                        SettingsLoadNote = "Settings: " + recovered.Message;
                        try
                        {
                            Config.Clear();
                        }
                        catch (Exception)
                        {
                            // Clear is best effort; the second load still binds defaults on empty entries.
                        }

                        settings = new Settings(Config, PluginFolder);
                    }
                }

                string saveError;
                if (!SettingsStore.Save(settings, out saveError))
                {
                    // A read-only config folder must not stop the plugin.
                    SettingsLoadNote = "Settings: the file could not be saved (" + saveError +
                                       "); changes are kept for this session.";
                }

                return settings;
            }
            catch (Exception firstException)
            {
                try
                {
                    Config.Clear();
                }
                catch (Exception)
                {
                    // Fall through to a fresh file.
                }

                try
                {
                    var fallbackPath = Path.Combine(Path.GetTempPath(),
                        "LiftoffLyrics-defaults-" + Guid.NewGuid().ToString("N") + ".cfg");
                    var fallback = new BepInEx.Configuration.ConfigFile(fallbackPath, true);
                    SettingsStore.PrepareInMemory(fallback);
                    var settings = new Settings(fallback, PluginFolder);
                    SettingsLoadNote = "Settings: defaults are in use in a temporary file (" +
                                       firstException.Message + ").";
                    return settings;
                }
                catch (Exception secondException)
                {
                    // Last resort: a fresh file under the plugin folder, so startup still runs.
                    var safePath = Path.Combine(PluginFolder, "settings-defaults.cfg");
                    var safe = new BepInEx.Configuration.ConfigFile(safePath, true);
                    SettingsStore.PrepareInMemory(safe);
                    var settings = new Settings(safe, PluginFolder);
                    SettingsLoadNote = "Settings: defaults are in use (" + firstException.Message +
                                       "; " + secondException.Message + ").";
                    return settings;
                }
            }
        }

        /// <summary>Defaults for this session, kept in a separate file so a newer config stays untouched.</summary>
        private Settings LoadSessionDefaults()
        {
            try
            {
                var fallbackPath = Path.Combine(Path.GetTempPath(),
                    "LiftoffLyrics-session-" + Guid.NewGuid().ToString("N") + ".cfg");
                var fallback = new BepInEx.Configuration.ConfigFile(fallbackPath, true);
                SettingsStore.PrepareInMemory(fallback);
                return new Settings(fallback, PluginFolder);
            }
            catch (Exception)
            {
                var safePath = Path.Combine(PluginFolder, "settings-session-defaults.cfg");
                var safe = new BepInEx.Configuration.ConfigFile(safePath, true);
                SettingsStore.PrepareInMemory(safe);
                return new Settings(safe, PluginFolder);
            }
        }

        /// <summary>The game calls this too: a fault here must not stop the shutdown.</summary>
        private void OnDestroy()
        {
            try
            {
                if (_runtime != null)
                {
                    _runtime.Shutdown();
                    _runtime = null;
                }
            }
            catch (Exception exception)
            {
                // 1.156.33: a shutdown fault is logged only. No file is written here.
                try
                {
                    Logger.Warn("Liftoff Lyrics shutdown: " + exception.Message + "\n" + exception);
                }
                catch (Exception)
                {
                    // Same rule for the logger.
                }
            }

            try
            {
                if (_host != null)
                {
                    UnityEngine.Object.Destroy(_host);
                    _host = null;
                }
            }
            catch (Exception)
            {
                // Destroying the host must not stop shutdown.
            }

            try
            {
                if (Logger != null)
                {
                    Logger.LogEvent -= OnLog;
                }
            }
            catch (Exception)
            {
                // A logger that fails here must not stop shutdown.
            }

            Instance = null;
            try
            {
                Logger.Info("Liftoff Lyrics shutdown finished cleanly.");
            }
            catch (Exception)
            {
                // The last log line must never stop shutdown.
            }
        }

        private void OnLog(object sender, LogEventArgs args)
        {
            try
            {
                if (args == null || LogRing == null)
                {
                    return;
                }

                LogRing.Add(DateTime.Now, args.Level.ToString(),
                    Convert.ToString(args.Data, CultureInfo.InvariantCulture));
            }
            catch (Exception)
            {
                // One bad log line must never reach the game.
            }
        }

        /// <summary>Climb BepInEx/plugins/LiftoffLyrics to the game folder, as a fallback.</summary>
        private static string GameRootFrom(string pluginFolder)
        {
            try
            {
                var dir = new DirectoryInfo(pluginFolder);
                for (var i = 0; i < 3 && dir.Parent != null; i++)
                {
                    dir = dir.Parent;
                }

                return dir.FullName;
            }
            catch (Exception)
            {
                return pluginFolder ?? string.Empty;
            }
        }

        /// <summary>
        /// A report for a fault before the normal report writer exists. Best effort: it may
        /// itself fail on a locked folder, and that failure is swallowed because the game is
        /// more important than the file.
        /// </summary>
        private void WriteFault(string part, Exception exception)
        {
            try
            {
                var folder = PluginFolder;
                if (string.IsNullOrEmpty(folder))
                {
                    folder = Paths.PluginPath;
                }

                var path = Path.Combine(folder, "report.txt");
                var stack = exception != null ? exception.ToString() : "no exception was given";
                if (stack.Length > 6000)
                {
                    stack = stack.Substring(0, 6000);
                }

                string writeError;
                FileResilience.WriteAtomic(path,
                    PluginName + " " + PluginVersion + " - first run report (start fault)\n" +
                    "FAIL  Faults: " + part + " stopped: " +
                    (exception != null ? exception.Message : "unknown") + "\n" +
                    "FAIL  Fault stack: " + stack.Replace('\r', ' ').Replace('\n', ' ') + "\n" +
                    "The game and BepInEx carry on. Delete this folder and unzip the last " +
                    "LiftoffLyrics zip to roll back.\n", out writeError);

                // The file he is asked to send also exists when start-up itself failed.
                var facts = new RunReportFacts
                {
                    Reason = part + " fault",
                    When = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    PluginVersion = PluginVersion
                };
                facts.Missing.Add(part + " stopped: " +
                    (exception != null ? exception.Message : "no exception was given"));
                string ignored;
                new RunReportWriter(GameRoot).Write(facts, out ignored);
            }
            catch (Exception)
            {
                // A failed report must never throw out of a BepInEx hook.
            }
        }
    }
}
