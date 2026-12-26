using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Desktop
{
    /// <summary>
    /// 1.156.45: headless mode of the real control app project. It runs the same
    /// protocol, status reader, presence heartbeat, instance lock and command writer
    /// as the window, with no WinForms calls. The offline check starts one real app
    /// process per scenario and talks to it over simple one-line stdin/stdout commands.
    /// </summary>
    internal static class HeadlessProgram
    {
        private static readonly object OutputLock = new object();
        private static readonly ConcurrentQueue<string> InputLines = new ConcurrentQueue<string>();
        private static volatile bool _stop;

        private static int Main(string[] args)
        {
            try
            {
                var plugin = Argument(args, "--plugin");
                var marker = Argument(args, "--game-marker");
                var pollMs = ParseInt(Argument(args, "--poll-ms"), 250, 25, 2000);
                var slowMs = ParseInt(Argument(args, "--slow-write-ms"), 5000, 100, 30000);
                if (string.IsNullOrEmpty(plugin))
                {
                    Emit("ERROR --plugin is required");
                    return 2;
                }

                var location = ControlAppPaths.FromExplicitFolder(plugin,
                    AppDomain.CurrentDomain.BaseDirectory);
                if (location == null || !location.Found || string.IsNullOrEmpty(location.PluginFolder))
                {
                    Emit("ERROR " + ControlAppText.OneLine(location != null ? location.Message : "plugin folder not found"));
                    return 2;
                }

                using (var instance = ControlAppInstanceLock.Acquire(location.PluginFolder))
                {
                    if (!instance.IsOwner)
                    {
                        Emit(ControlProtocol.AlreadyOpenMessage);
                        return 2;
                    }

                    return Run(location.PluginFolder, marker, pollMs, slowMs);
                }
            }
            catch (Exception exception)
            {
                Emit("ERROR " + ControlAppText.OneLine(exception.Message));
                return 1;
            }
        }

        private static int Run(string pluginFolder, string gameMarker, int pollMs, int slowMs)
        {
            var controlFolder = ControlAppPaths.ControlFolder(pluginFolder);
            var commandsFolder = ControlAppPaths.CommandsFolder(pluginFolder);
            var statusPath = ControlAppPaths.StatusPath(pluginFolder);
            var presence = new ControlAppPresence(controlFolder);
            var gate = new ControlAppConnectionGate();
            var processId = Process.GetCurrentProcess().Id;
            long commandCounter = 0;

            var connected = false;
            var waiting = false;
            var lastStatus = (ControlStatus)null;
            var statusError = string.Empty;
            var footer = string.Empty;
            string lastState = null;
            string lastFooter = null;

            Action clearStatusError = delegate
            {
                if (statusError.Length > 0 && footer == statusError)
                {
                    footer = string.Empty;
                }

                statusError = string.Empty;
            };

            Action<string> showStatusError = delegate(string message)
            {
                footer = ControlAppText.OneLine(message);
                statusError = footer;
            };

            Action<bool> showNotConnected = delegate(bool gameRunning)
            {
                clearStatusError();
                connected = false;
                lastStatus = null;
                waiting = gameRunning;
            };

            Action emitState = delegate
            {
                var version = connected && lastStatus != null ? lastStatus.Version : "-";
                var mismatch = connected && lastStatus != null &&
                               !string.Equals(lastStatus.Version, ControlProtocol.AppVersion,
                                   StringComparison.Ordinal);
                var gameRunning = !string.IsNullOrEmpty(gameMarker) && File.Exists(gameMarker);
                var state = "STATE connected=" + (connected ? "1" : "0") +
                            " game=" + (gameRunning ? "1" : "0") +
                            " waiting=" + (waiting ? "1" : "0") +
                            " version=" + version +
                            " app=" + ControlProtocol.AppVersion +
                            " mismatch=" + (mismatch ? "1" : "0");
                if (state != lastState)
                {
                    lastState = state;
                    Emit(state);
                }

                if (footer != lastFooter)
                {
                    lastFooter = footer;
                    Emit("FOOTER " + footer);
                }
            };

            presence.Start(UnixNow());
            Emit("READY " + processId);

            var reader = new Thread(delegate()
            {
                try
                {
                    string line;
                    while ((line = Console.In.ReadLine()) != null)
                    {
                        if (line.Trim().Length > 0)
                        {
                            InputLines.Enqueue(line);
                        }
                    }
                }
                catch (Exception)
                {
                }

                InputLines.Enqueue("QUIT");
            });
            reader.IsBackground = true;
            reader.Name = "LiftoffLyricsControl headless input";
            reader.Start();

            try
            {
                while (!_stop)
                {
                    var now = UnixNow();
                    var gameRunning = !string.IsNullOrEmpty(gameMarker) && File.Exists(gameMarker);
                    if (!gameRunning)
                    {
                        gate.SawGameAbsent(now);
                    }

                    presence.Touch(now);
                    var result = ControlStatusReader.Read(statusPath, now);
                    switch (result.State)
                    {
                        case ControlStatusReadState.Ok:
                            clearStatusError();
                            if (!gameRunning)
                            {
                                showNotConnected(false);
                                footer = "Game is not running; the status file is left from the last session.";
                                statusError = footer;
                            }
                            else if (gate.IsOldSession(result.Status))
                            {
                                // The old game's status is never shown again. Wait for the new one.
                                showNotConnected(true);
                            }
                            else
                            {
                                connected = true;
                                waiting = false;
                                lastStatus = result.Status;
                                if (!result.Status.SettingsSaved)
                                {
                                    var saveError = string.IsNullOrEmpty(result.Status.SettingsError)
                                        ? "the settings file could not be written"
                                        : result.Status.SettingsError;
                                    showStatusError("Setting not saved: " +
                                                    ControlAppText.OneLine(saveError) +
                                                    ". It works now but will be lost when the game closes.");
                                }

                                if (!string.Equals(result.Status.Version, ControlProtocol.AppVersion,
                                        StringComparison.Ordinal))
                                {
                                    showStatusError("Version mismatch: plugin is " + result.Status.Version +
                                                    ", app is " + ControlProtocol.AppVersion +
                                                    ". Use one release for both.");
                                }
                            }

                            break;
                        case ControlStatusReadState.Missing:
                            if (gameRunning && connected && lastStatus != null &&
                                now - lastStatus.UpdatedUnix <= ControlProtocol.StatusStaleSeconds)
                            {
                                break;
                            }

                            showNotConnected(gameRunning);
                            break;
                        case ControlStatusReadState.Stale:
                            showNotConnected(gameRunning);
                            showStatusError("Status file is old; waiting for the mod.");
                            break;
                        case ControlStatusReadState.Busy:
                            if (!gameRunning)
                            {
                                showNotConnected(false);
                            }
                            else if (!(connected && lastStatus != null &&
                                       now - lastStatus.UpdatedUnix <= ControlProtocol.StatusStaleSeconds))
                            {
                                showNotConnected(true);
                            }

                            showStatusError(ControlAppText.OneLine(result.Message));
                            break;
                        case ControlStatusReadState.Invalid:
                            if (!gameRunning)
                            {
                                showNotConnected(false);
                            }
                            else if (!(connected && lastStatus != null &&
                                       now - lastStatus.UpdatedUnix <= ControlProtocol.StatusStaleSeconds))
                            {
                                showNotConnected(true);
                            }

                            if (result.Message.StartsWith("Protocol ", StringComparison.Ordinal))
                            {
                                showStatusError("Plugin and app do not match. " +
                                                ControlAppText.OneLine(result.Message));
                            }
                            else
                            {
                                showStatusError("Status file is corrupt: " +
                                                ControlAppText.CorruptDetail(result.Message));
                            }

                            break;
                        case ControlStatusReadState.Unreadable:
                            if (!gameRunning)
                            {
                                showNotConnected(false);
                            }
                            else if (!(connected && lastStatus != null &&
                                       now - lastStatus.UpdatedUnix <= ControlProtocol.StatusStaleSeconds))
                            {
                                showNotConnected(true);
                            }

                            showStatusError("Status read failed: " +
                                            ControlAppText.OneLine(result.Message));
                            break;
                        default:
                            if (!gameRunning)
                            {
                                showNotConnected(false);
                            }
                            else if (!(connected && lastStatus != null &&
                                       now - lastStatus.UpdatedUnix <= ControlProtocol.StatusStaleSeconds))
                            {
                                showNotConnected(true);
                            }

                            break;
                    }

                    emitState();

                    string input;
                    while (!_stop && InputLines.TryDequeue(out input))
                    {
                        var handled = HandleLine(input, commandsFolder, processId, ref commandCounter,
                            slowMs);
                        if (handled == 1)
                        {
                            _stop = true;
                        }
                    }

                    if (!_stop)
                    {
                        Thread.Sleep(pollMs);
                    }
                }
            }
            finally
            {
                presence.Close();
                Emit("QUIT");
            }

            return 0;
        }

        /// <summary>Returns 1 for QUIT, 0 otherwise.</summary>
        private static int HandleLine(string input, string commandsFolder, int processId,
            ref long commandCounter, int slowMs)
        {
            var text = (input ?? string.Empty).Trim();
            if (string.Equals(text, "QUIT", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            var slow = false;
            string rest;
            if (text.StartsWith("SEND_SLOW ", StringComparison.OrdinalIgnoreCase))
            {
                slow = true;
                rest = text.Substring("SEND_SLOW ".Length).Trim();
            }
            else if (text.StartsWith("SEND ", StringComparison.OrdinalIgnoreCase))
            {
                rest = text.Substring("SEND ".Length).Trim();
            }
            else
            {
                Emit("ERROR unknown input");
                return 0;
            }

            var parts = rest.Split(new[] { ' ' }, 4, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                Emit("COMMAND fail empty command");
                return 0;
            }

            var command = new ControlCommand { Action = parts[0] };
            if (string.Equals(command.Action, ControlProtocol.Set, StringComparison.Ordinal))
            {
                if (parts.Length > 1)
                {
                    command.Key = parts[1];
                }

                if (parts.Length > 2)
                {
                    command.Value = parts[2];
                }

                if (parts.Length > 3)
                {
                    command.Value = command.Value + " " + parts[3];
                }
            }
            else
            {
                if (parts.Length > 1)
                {
                    command.Value = parts[1];
                }

                if (parts.Length > 2)
                {
                    command.Value = command.Value + " " + parts[2];
                }

                if (parts.Length > 3)
                {
                    command.Value = command.Value + " " + parts[3];
                }
            }

            try
            {
                Action<string> partial = null;
                if (slow)
                {
                    partial = delegate(string tempPath)
                    {
                        Emit("PARTIAL " + tempPath);
                        Thread.Sleep(slowMs);
                    };
                }

                ControlCommandWriter.Write(commandsFolder, command, processId, ref commandCounter, partial);
                Emit("COMMAND ok " + command.Action);
            }
            catch (Exception exception)
            {
                Emit("COMMAND fail " + ControlAppText.OneLine(exception.Message));
            }

            return 0;
        }

        private static string Argument(string[] args, string name)
        {
            if (args == null)
            {
                return string.Empty;
            }

            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i] ?? string.Empty;
                if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    return (args[i + 1] ?? string.Empty).Trim('"');
                }

                if (arg.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
                {
                    return arg.Substring(name.Length + 1).Trim('"');
                }
            }

            return string.Empty;
        }

        private static int ParseInt(string raw, int fallback, int min, int max)
        {
            int value;
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return fallback;
            }

            return value < min ? min : (value > max ? max : value);
        }

        private static double UnixNow()
        {
            return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        private static void Emit(string line)
        {
            lock (OutputLock)
            {
                try
                {
                    Console.Out.WriteLine(line);
                    Console.Out.Flush();
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
