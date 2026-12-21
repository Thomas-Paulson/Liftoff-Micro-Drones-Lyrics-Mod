using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.45 companion app check. It starts the real control app headless (the
    /// net8.0 build of the app project) and the real plugin ControlBridge in separate
    /// processes, then proves connect, reconnect, app close, app crash mid-write,
    /// two copies, process/handle/temp cleanup. No Windows and no Unity are needed.
    /// </summary>
    internal static class RoundOneOneFiveSix44Check
    {
        private const double StartUnix = 1000000.0;

        private sealed class Child : IDisposable
        {
            private readonly Process _process;
            private readonly Thread _outThread;
            private readonly Thread _errThread;
            private readonly List<string> _lines = new List<string>();
            private readonly List<string> _errors = new List<string>();
            private readonly object _lock = new object();
            public readonly string Name;

            public Child(string dotnet, string dll, string[] args, string name)
            {
                Name = name;
                var info = new ProcessStartInfo
                {
                    FileName = dotnet,
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                info.ArgumentList.Add(dll);
                for (var i = 0; i < args.Length; i++)
                {
                    info.ArgumentList.Add(args[i]);
                }

                _process = new Process { StartInfo = info };
                _process.Start();
                _outThread = StartPump(_process.StandardOutput, _lines);
                _errThread = StartPump(_process.StandardError, _errors);
            }

            public bool HasExited
            {
                get
                {
                    try
                    {
                        return _process.HasExited;
                    }
                    catch (Exception)
                    {
                        return true;
                    }
                }
            }

            public int ExitCode
            {
                get
                {
                    try
                    {
                        return _process.ExitCode;
                    }
                    catch (Exception)
                    {
                        return -999;
                    }
                }
            }

            public int Id
            {
                get
                {
                    try
                    {
                        return _process.Id;
                    }
                    catch (Exception)
                    {
                        return -1;
                    }
                }
            }

            public void Send(string line)
            {
                try
                {
                    _process.StandardInput.WriteLine(line);
                    _process.StandardInput.Flush();
                }
                catch (Exception)
                {
                }
            }

            public void Kill()
            {
                try
                {
                    if (!_process.HasExited)
                    {
                        _process.Kill();
                    }
                }
                catch (Exception)
                {
                }
            }

            public bool WaitExit(int milliseconds)
            {
                try
                {
                    var ok = _process.WaitForExit(milliseconds);
                    if (ok)
                    {
                        _outThread.Join(1000);
                        _errThread.Join(1000);
                    }

                    return ok;
                }
                catch (Exception)
                {
                    return false;
                }
            }

            public List<string> Lines
            {
                get
                {
                    lock (_lock)
                    {
                        return new List<string>(_lines);
                    }
                }
            }

            public string ErrorText
            {
                get
                {
                    lock (_lock)
                    {
                        return string.Join(" | ", _errors.ToArray());
                    }
                }
            }

            public string Text
            {
                get
                {
                    lock (_lock)
                    {
                        return string.Join("\n", _lines.ToArray());
                    }
                }
            }

            public bool WaitFor(Func<List<string>, bool> predicate, int milliseconds)
            {
                var deadline = Environment.TickCount + milliseconds;
                while (true)
                {
                    var copy = Lines;
                    try
                    {
                        if (predicate(copy))
                        {
                            return true;
                        }
                    }
                    catch (Exception)
                    {
                    }

                    if (Environment.TickCount >= deadline)
                    {
                        return false;
                    }

                    Thread.Sleep(25);
                }
            }

            private Thread StartPump(StreamReader reader, List<string> target)
            {
                var thread = new Thread(delegate()
                {
                    try
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            lock (_lock)
                            {
                                target.Add(line);
                            }
                        }
                    }
                    catch (Exception)
                    {
                    }
                });
                thread.IsBackground = true;
                thread.Name = Name + " output";
                thread.Start();
                return thread;
            }

            public void Dispose()
            {
                try
                {
                    if (!HasExited)
                    {
                        Kill();
                        WaitExit(2000);
                    }
                }
                catch (Exception)
                {
                }

                try
                {
                    _process.Dispose();
                }
                catch (Exception)
                {
                }
            }
        }

        /// <summary>Child process for the game side: real ControlBridge with a real log file.</summary>
        public static int RunGameHost(string[] args)
        {
            try
            {
                var plugin = Arg(args, "--plugin");
                var marker = Arg(args, "--game-marker");
                var appliedLog = Arg(args, "--applied-log");
                var statusVersion = Arg(args, "--status-version");
                if (statusVersion.Length == 0)
                {
                    statusVersion = ControlProtocol.AppVersion;
                }

                var delayMs = IntArg(args, "--first-status-delay-ms", 0);
                var logs = Path.Combine(plugin, "logs");
                Directory.CreateDirectory(logs);
                var log = new RotatingLogFile(Path.Combine(logs, "LiftoffLyrics.log"),
                    RotatingLogFile.DefaultMaxBytes);
                var bridge = new ControlBridge(plugin);
                var outputLock = new object();
                var stop = false;
                var startUtc = DateTime.UtcNow;
                var stdin = new ConcurrentQueue<string>();
                var reader = new Thread(delegate()
                {
                    try
                    {
                        string line;
                        while ((line = Console.In.ReadLine()) != null)
                        {
                            stdin.Enqueue(line);
                        }
                    }
                    catch (Exception)
                    {
                    }

                    stdin.Enqueue("QUIT");
                });
                reader.IsBackground = true;
                reader.Name = "control44 game input";
                reader.Start();

                if (marker.Length > 0)
                {
                    File.WriteAllText(marker, "running\n", new UTF8Encoding(false));
                }

                Console.WriteLine("GAME_READY " + Process.GetCurrentProcess().Id);
                Console.Out.Flush();

                Action<string> emit = delegate(string line)
                {
                    lock (outputLock)
                    {
                        try
                        {
                            Console.WriteLine(line);
                            Console.Out.Flush();
                        }
                        catch (Exception)
                        {
                        }
                    }
                };

                Action<string> note = delegate(string text)
                {
                    emit("NOTE " + text);
                    try
                    {
                        log.QueueWrite(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) +
                                       " Warning: " + LogPrefix.Value + (text ?? string.Empty));
                    }
                    catch (Exception)
                    {
                    }
                };

                while (!stop)
                {
                    string incoming;
                    while (stdin.TryDequeue(out incoming))
                    {
                        if (string.Equals((incoming ?? string.Empty).Trim(), "QUIT",
                                StringComparison.OrdinalIgnoreCase))
                        {
                            stop = true;
                        }
                    }

                    var now = UnixNow();
                    Func<ControlStatus> build = null;
                    if (delayMs <= 0 ||
                        (DateTime.UtcNow - startUtc).TotalMilliseconds >= delayMs)
                    {
                        build = delegate
                        {
                            return new ControlStatus
                            {
                                Version = statusVersion,
                                UpdatedUnix = UnixNow(),
                                Song = "Test Artist - Test Song",
                                Source = "Local file",
                                SourceDetail = "All songs 1/1",
                                HasPosition = true,
                                Position = 1.0,
                                Duration = 10.0,
                                Playing = true,
                                LyricLine = "first line",
                                WatcherRunning = true,
                                Listening = false,
                                OffsetLabel = "0.0 s",
                                OffsetStatus = "Default.",
                                Colour = "ff8a3d",
                                Preset = "Medium 0.35 m",
                                FirstRunState = "Loaded: LED style; songs: 1; lyric files: 1; next: none; words are loaded.",
                                StatusMessage = "ready"
                            };
                        };
                    }

                    bridge.Tick(now, build, delegate(ControlCommand command)
                    {
                        var line = (command.Action ?? string.Empty) + "|" +
                                   (command.Key ?? string.Empty) + "|" +
                                   (command.Value ?? string.Empty);
                        try
                        {
                            if (!string.IsNullOrEmpty(appliedLog))
                            {
                                File.AppendAllText(appliedLog, line + "\n", new UTF8Encoding(false));
                            }
                        }
                        catch (Exception)
                        {
                        }

                        emit("APPLIED " + line);
                        return true;
                    }, note);
                    Thread.Sleep(20);
                }

                bridge.Dispose();
                try
                {
                    log.Flush(1500);
                    log.Shutdown(1500);
                }
                catch (Exception)
                {
                }

                if (marker.Length > 0)
                {
                    try
                    {
                        if (File.Exists(marker))
                        {
                            File.Delete(marker);
                        }
                    }
                    catch (Exception)
                    {
                    }
                }

                emit("GAME_STOPPED");
                return 0;
            }
            catch (Exception exception)
            {
                try
                {
                    Console.WriteLine("GAME_ERROR " + exception.Message);
                    Console.Out.Flush();
                }
                catch (Exception)
                {
                }

                return 1;
            }
        }

        public static void Run()
        {
            Program.Section("1.156.45 companion app and bridge headless check");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.156.45 companion app headless check");
            report.AppendLine("Real app: net8.0 headless build of app/LiftoffLyricsControl.");
            report.AppendLine("Real bridge: src/LiftoffLyrics/ControlBridge.cs in a separate game process.");
            report.AppendLine();

            var root = Path.Combine("testout", "control-app-1.156.45");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var plugin = Path.GetFullPath(Path.Combine(root, "plugin"));
            var control = Path.Combine(plugin, "control");
            var commands = Path.Combine(control, "commands");
            var logs = Path.Combine(plugin, "logs");
            var statusPath = Path.Combine(control, "status.txt");
            var presencePath = Path.Combine(control, "app.txt");
            var logPath = Path.Combine(logs, "LiftoffLyrics.log");
            var marker = Path.GetFullPath(Path.Combine(root, "game.running"));
            var appliedLog = Path.GetFullPath(Path.Combine(root, "applied.txt"));
            var reportPath = Path.Combine("testout", "control-app-1.156.45.txt");
            Directory.CreateDirectory(control);
            Directory.CreateDirectory(commands);
            Directory.CreateDirectory(logs);

            var appDll = Path.GetFullPath(Path.Combine("app", "LiftoffLyricsControl",
                "bin", "Release", "net8.0", "LiftoffLyricsControl.dll"));
            var testsDll = Assembly.GetExecutingAssembly().Location;
            var dotnet = FindDotnet();
            report.AppendLine("App build: " + appDll + " (exists=" + File.Exists(appDll) + ")");
            report.AppendLine("Dotnet: " + dotnet);
            report.AppendLine("Plugin folder: " + Path.GetFullPath(plugin));
            report.AppendLine();

            if (!File.Exists(appDll) || !File.Exists(testsDll))
            {
                File.WriteAllText(reportPath, report.ToString());
                Program.Check(false,
                    "1.156.45: the real headless app build and test host are present for the control app check");
                return;
            }

            var processes = new List<Child>();
            Child app1 = null;
            Child app2 = null;
            Child app3 = null;
            Child app4 = null;
            Child app5 = null;
            Child game1 = null;
            Child game2 = null;

            var appArgs = new[]
            {
                "--headless", "--plugin", plugin, "--game-marker", marker,
                "--poll-ms", "250", "--slow-write-ms", "4000"
            };

            var appIdleOk = false;
            var connectOk = false;
            var connectMs = -1L;
            var disconnectOk = false;
            var reconnectOk = false;
            var noStaleVersion = false;
            var reconnectSamePid = false;
            var reconnectMs = -1L;
            var appCloseLogOk = false;
            var appCloseLines = 0;
            var gameAliveAfterAppClose = false;
            var partialIgnoredOk = false;
            var partialCleanedOk = false;
            var crashOnceOk = false;
            var secondCopyOk = false;
            var oneCommandOnceOk = false;
            var cleanupOk = false;
            var cleanupDetail = "not checked";
            var appPid = -1;
            long connectStart = 0;
            long reconnectStart = 0;
            var beforeRestartCount = 0;
            var partialPath = string.Empty;
            var appliedBeforePartial = 0;
            var appliedAfterCrash = 0;
            var nextBefore = 0;
            var nextAfter = 0;
            var logBeforeClose = 0;
            var logAfterClose = 0;
            var statusBeforeClose = 0.0;
            var statusAfterClose = 0.0;

            try
            {
                // 1. Start the app with no game running. It must wait with no error box.
                app1 = StartChild(dotnet, appDll, appArgs, "app1");
                processes.Add(app1);
                var ready1 = app1.WaitFor(lines => ContainsLine(lines, "READY "), 5000);
                var idle = ready1 &&
                           app1.WaitFor(lines => LastState(lines).Contains("connected=0") &&
                                                 LastState(lines).Contains("game=0") &&
                                                 LastFooter(lines) == string.Empty, 2000);
                appIdleOk = idle && !app1.HasExited;
                report.AppendLine("1. App with no game: ready=" + ready1 +
                                  ", state='" + LastState(app1.Lines) + "', footer='" +
                                  LastFooter(app1.Lines) + "', alive=" + !app1.HasExited);

                // 2. Start the game. The app must connect within a few seconds and show the version.
                game1 = StartChild(dotnet, testsDll, GameArgs(plugin, marker, appliedLog,
                    ControlProtocol.AppVersion, 0), "game1");
                processes.Add(game1);
                var gameReady1 = game1.WaitFor(lines => ContainsLine(lines, "GAME_READY "), 5000);
                connectStart = Environment.TickCount;
                var connected = gameReady1 && app1.WaitFor(lines =>
                    LastState(lines).Contains("connected=1") &&
                    LastState(lines).Contains("version=" + ControlProtocol.AppVersion) &&
                    LastState(lines).Contains("mismatch=0"), 4000);
                connectMs = Environment.TickCount - connectStart;
                ControlStatus parsedStatus = null;
                string statusProblem = string.Empty;
                var statusOk = WaitUntil(delegate
                {
                    return File.Exists(statusPath) &&
                           ControlStatusReader.Read(statusPath, UnixNow()).State == ControlStatusReadState.Ok;
                }, 2500);
                var parsedOk = File.Exists(statusPath) &&
                               ControlProtocol.TryParseStatus(File.ReadAllText(statusPath),
                                   out parsedStatus, out statusProblem);
                connectOk = connected && connectMs <= 3000 && parsedOk &&
                            parsedStatus != null &&
                            parsedStatus.Version == ControlProtocol.AppVersion &&
                            LastFooter(app1.Lines) == string.Empty;
                report.AppendLine("2. Start game: gameReady=" + gameReady1 + ", connected=" + connected +
                                  ", connectMs=" + connectMs + ", state='" + LastState(app1.Lines) +
                                  "', footer='" + LastFooter(app1.Lines) + "', statusParsed=" + parsedOk);
                appPid = app1.Id;

                // 3. Close the game while the app is open. The app must drop the old
                // status and wait, not keep showing the old version.
                game1.Send("QUIT");
                var gameStopped1 = game1.WaitExit(5000);
                var dropped = app1.WaitFor(lines =>
                    LastState(lines).Contains("connected=0") &&
                    LastState(lines).Contains("version=-") &&
                    LastFooter(lines).Contains("Game is not running"), 4000);
                disconnectOk = gameStopped1 && dropped && !app1.HasExited;
                report.AppendLine("3. Close game: gameStopped=" + gameStopped1 +
                                  ", dropped=" + dropped + ", state='" + LastState(app1.Lines) +
                                  "', footer='" + LastFooter(app1.Lines) + "'");

                // Put an old-session marker version in the leftover status file, as if
                // an older plugin wrote it before the game closed. The restart will
                // delay the new status so a stale display would show here.
                if (File.Exists(statusPath))
                {
                    var oldText = File.ReadAllText(statusPath);
                    oldText = oldText.Replace("version=" + ControlProtocol.AppVersion,
                        "version=1.156.43");
                    File.WriteAllText(statusPath, oldText, new UTF8Encoding(false));
                }

                Thread.Sleep(250);
                beforeRestartCount = app1.Lines.Count;
                reconnectStart = Environment.TickCount;
                game2 = StartChild(dotnet, testsDll, GameArgs(plugin, marker, appliedLog,
                    ControlProtocol.AppVersion, 1500), "game2");
                processes.Add(game2);
                var gameReady2 = game2.WaitFor(lines => ContainsLine(lines, "GAME_READY "), 5000);
                var reconnected = gameReady2 && app1.WaitFor(lines =>
                    LastState(lines).Contains("connected=1") &&
                    LastState(lines).Contains("version=" + ControlProtocol.AppVersion) &&
                    LastState(lines).Contains("mismatch=0"), 4500);
                reconnectMs = Environment.TickCount - reconnectStart;
                var afterRestart = app1.Lines;
                var staleSeen = false;
                for (var i = beforeRestartCount; i < afterRestart.Count; i++)
                {
                    if (afterRestart[i].Contains(" version=1.156.43 ") ||
                        afterRestart[i].Contains("mismatch=1"))
                    {
                        staleSeen = true;
                    }
                }

                noStaleVersion = !staleSeen;
                reconnectSamePid = appPid == app1.Id && !app1.HasExited;
                reconnectOk = reconnected && reconnectMs <= 4000 && noStaleVersion &&
                              LastFooter(app1.Lines) == string.Empty;
                report.AppendLine("4. Start game again: gameReady=" + gameReady2 +
                                  ", reconnected=" + reconnected + ", reconnectMs=" + reconnectMs +
                                  ", staleSeen=" + staleSeen + ", sameAppPid=" + reconnectSamePid +
                                  ", state='" + LastState(app1.Lines) + "', footer='" +
                                  LastFooter(app1.Lines) + "'");

                // 4. Close the app cleanly while the game runs. The game must keep
                // going and the log gets one plain line.
                logBeforeClose = CountLogLines(logPath, "Control app closed.");
                statusBeforeClose = ReadStatusUpdated(statusPath);
                app1.Send("QUIT");
                var appClosed = app1.WaitExit(4000);
                var logGrew = WaitUntil(delegate
                {
                    return CountLogLines(logPath, "Control app closed.") > logBeforeClose;
                }, 3000);
                Thread.Sleep(800);
                statusAfterClose = ReadStatusUpdated(statusPath);
                logAfterClose = CountLogLines(logPath, "Control app closed.");
                appCloseLines = logAfterClose - logBeforeClose;
                gameAliveAfterAppClose = appClosed && !game2.HasExited &&
                                         statusAfterClose > statusBeforeClose;
                appCloseLogOk = appClosed && logGrew && appCloseLines == 1 &&
                                !game2.HasExited && statusAfterClose > statusBeforeClose &&
                                !File.Exists(presencePath);
                report.AppendLine("5. Close app while game runs: appClosed=" + appClosed +
                                  ", logAdded=" + appCloseLines + ", gameAlive=" + !game2.HasExited +
                                  ", statusAdvanced=" + (statusAfterClose > statusBeforeClose) +
                                  ", presenceExists=" + File.Exists(presencePath));

                // 5a. Kill the app mid-write to the control folder. The bridge must
                // ignore the partial temp, keep ticking, then remove the temp.
                app2 = StartChild(dotnet, appDll, appArgs, "app2");
                processes.Add(app2);
                var app2Ready = app2.WaitFor(lines => ContainsLine(lines, "READY ") &&
                    LastState(lines).Contains("connected=1"), 5000);
                appliedBeforePartial = CountApplied(appliedLog, "preset|Large");
                app2.Send("SEND_SLOW preset Large");
                var partialSeen = app2Ready && app2.WaitFor(lines =>
                    FirstLineStarting(lines, "PARTIAL ") != null, 4000);
                var partialLine = FirstLineStarting(app2.Lines, "PARTIAL ");
                partialPath = partialLine != null
                    ? partialLine.Substring("PARTIAL ".Length).Trim()
                    : string.Empty;
                var tempThere = partialPath.Length > 0 && File.Exists(partialPath) &&
                                partialPath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
                var completeThere = Directory.Exists(commands) &&
                                    Directory.GetFiles(commands, "*" + ControlProtocol.CommandExtension).Length > 0;
                statusBeforeClose = ReadStatusUpdated(statusPath);
                app2.Kill();
                var app2Exited = app2.WaitExit(3000);
                var partialNotComplete = false;
                if (tempThere && File.Exists(partialPath))
                {
                    try
                    {
                        var partialText = File.ReadAllText(partialPath);
                        ControlCommand dummy;
                        string dummyProblem;
                        partialNotComplete = !ControlProtocol.TryParseCommand(partialText, out dummy, out dummyProblem);
                    }
                    catch (Exception)
                    {
                        partialNotComplete = false;
                    }
                }

                Thread.Sleep(200);
                partialIgnoredOk = partialSeen && tempThere && !completeThere && partialNotComplete &&
                                   CountApplied(appliedLog, "preset|Large") == appliedBeforePartial;
                var stillTicking = WaitUntil(delegate
                {
                    return ReadStatusUpdated(statusPath) > statusBeforeClose;
                }, 2000);
                var tempCleaned = partialPath.Length > 0 &&
                                  WaitUntil(delegate { return !File.Exists(partialPath); }, 6000);
                partialCleanedOk = app2Exited && stillTicking && tempCleaned &&
                                   Directory.GetFiles(commands, "*.tmp").Length == 0;
                report.AppendLine("6. Kill app mid-write: partialSeen=" + partialSeen +
                                  ", tempThere=" + tempThere + ", completeCmdThere=" + completeThere +
                                  ", partialNotComplete=" + partialNotComplete +
                                  ", appExited=" + app2Exited + ", statusTicking=" + stillTicking +
                                  ", tempCleaned=" + tempCleaned +
                                  ", appliedPartial=" + (CountApplied(appliedLog, "preset|Large") - appliedBeforePartial));

                // 5b. Crash the app after a complete command was written. It must be
                // applied once, the bridge must keep ticking and never repeat it.
                app3 = StartChild(dotnet, appDll, appArgs, "app3");
                processes.Add(app3);
                var app3Ready = app3.WaitFor(lines => ContainsLine(lines, "READY ") &&
                    LastState(lines).Contains("connected=1"), 5000);
                appliedAfterCrash = CountApplied(appliedLog, "set|ghost_line|on");
                app3.Send("SEND set ghost_line on");
                var sent3 = app3Ready && app3.WaitFor(lines => ContainsLine(lines, "COMMAND ok set"), 3000);
                app3.Kill();
                var app3Exited = app3.WaitExit(3000);
                var appliedOnce = sent3 && WaitUntil(delegate
                {
                    return CountApplied(appliedLog, "set|ghost_line|on") > appliedAfterCrash;
                }, 2500);
                Thread.Sleep(1200);
                var appliedCount = CountApplied(appliedLog, "set|ghost_line|on") - appliedAfterCrash;
                gameAliveAfterAppClose = gameAliveAfterAppClose && !game2.HasExited;
                crashOnceOk = app3Exited && appliedOnce && appliedCount == 1 && !game2.HasExited;
                report.AppendLine("7. Crash app after complete command: sent=" + sent3 +
                                  ", appExited=" + app3Exited + ", applied=" + appliedCount +
                                  ", gameAlive=" + !game2.HasExited);

                // 5c. Two copies at once. One wins; the second says one plain line and
                // exits; one command is applied exactly once.
                app4 = StartChild(dotnet, appDll, appArgs, "app4");
                processes.Add(app4);
                var app4Ready = app4.WaitFor(lines => ContainsLine(lines, "READY ") &&
                    LastState(lines).Contains("connected=1"), 5000);
                app5 = StartChild(dotnet, appDll, appArgs, "app5");
                processes.Add(app5);
                var app5Exited = app5.WaitExit(4000);
                var app5Lines = app5.Lines;
                var app5OneLine = app5Exited && app5Lines.Count == 1 &&
                                  app5Lines[0] == ControlProtocol.AlreadyOpenMessage;
                var app4Alive = !app4.HasExited &&
                                app4.Lines.Exists(delegate(string line)
                                {
                                    return line.StartsWith("STATE ", StringComparison.Ordinal) &&
                                           line.Contains("connected=1");
                                });
                nextBefore = CountApplied(appliedLog, "next_song||");
                app4.Send("SEND next_song");
                var sent4 = app4Ready && app4.WaitFor(lines => ContainsLine(lines, "COMMAND ok next_song"), 3000);
                var nextApplied = sent4 && WaitUntil(delegate
                {
                    return CountApplied(appliedLog, "next_song||") > nextBefore;
                }, 2500);
                Thread.Sleep(1000);
                nextAfter = CountApplied(appliedLog, "next_song||") - nextBefore;
                secondCopyOk = app4Ready && app5Exited && app5OneLine && app4Alive;
                oneCommandOnceOk = nextApplied && nextAfter == 1;
                report.AppendLine("8. Two app copies: firstReady=" + app4Ready +
                                  ", secondExit=" + app5Exited +
                                  ", secondLines=" + app5Lines.Count +
                                  ", secondText='" + CountAppliedDetail(app5Lines) + "'" +
                                  ", firstAlive=" + app4Alive +
                                  ", commandApplied=" + nextAfter);

                // 6. Close everything and check for leftover processes, handles and temp files.
                app4.Send("QUIT");
                var app4Closed = app4.WaitExit(4000);
                game2.Send("QUIT");
                var game2Closed = game2.WaitExit(6000);
                Thread.Sleep(600);

                var leftProcesses = new List<string>();
                for (var i = 0; i < processes.Count; i++)
                {
                    if (!processes[i].HasExited)
                    {
                        leftProcesses.Add(processes[i].Name + ":" + processes[i].Id);
                    }
                }

                var openHandles = OpenHandlesUnder(Path.GetFullPath(plugin));
                var tempFiles = Directory.Exists(plugin)
                    ? Directory.GetFiles(plugin, "*.tmp", SearchOption.AllDirectories)
                    : new string[0];
                var commandFiles = Directory.Exists(commands)
                    ? Directory.GetFiles(commands, "*" + ControlProtocol.CommandExtension)
                    : new string[0];
                var presenceLeft = File.Exists(presencePath);
                var statusExclusive = CanOpenExclusive(statusPath);
                var logExclusive = CanOpenExclusive(logPath);
                ControlStatus finalStatus;
                string finalProblem;
                var finalStatusOk = File.Exists(statusPath) &&
                                    ControlProtocol.TryParseStatus(File.ReadAllText(statusPath),
                                        out finalStatus, out finalProblem);
                cleanupOk = app4Closed && game2Closed && leftProcesses.Count == 0 &&
                            openHandles.Count == 0 && tempFiles.Length == 0 &&
                            commandFiles.Length == 0 && !presenceLeft &&
                            statusExclusive && logExclusive && finalStatusOk;
                cleanupDetail = "closedApp=" + app4Closed + ", closedGame=" + game2Closed +
                                ", leftProcesses=" + (leftProcesses.Count == 0 ? "none" :
                                    string.Join(",", leftProcesses.ToArray())) +
                                ", openHandles=" + (openHandles.Count == 0 ? "none" :
                                    string.Join(",", openHandles.ToArray())) +
                                ", tempFiles=" + (tempFiles.Length == 0 ? "none" :
                                    string.Join(",", tempFiles)) +
                                ", commandFiles=" + commandFiles.Length +
                                ", appPresence=" + (presenceLeft ? "left" : "removed") +
                                ", statusExclusive=" + statusExclusive +
                                ", logExclusive=" + logExclusive +
                                ", statusParsed=" + finalStatusOk;
                report.AppendLine("9. Cleanup: " + cleanupDetail);
            }
            catch (Exception exception)
            {
                report.AppendLine("CHECK ERROR: " + exception.GetType().Name + ": " + exception.Message);
            }
            finally
            {
                for (var i = 0; i < processes.Count; i++)
                {
                    try
                    {
                        processes[i].Dispose();
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            // Source proof for the window path and the shared helpers.
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var program = Norm(Read("app", "LiftoffLyricsControl", "Program.cs"));
            var headless = Norm(Read("app", "LiftoffLyricsControl", "HeadlessProgram.cs"));
            var bridge = Norm(Read("src", "LiftoffLyrics", "ControlBridge.cs"));
            var session = Norm(Read("src", "LiftoffLyrics.Core", "ControlAppSession.cs"));
            var sourceOk = program.Contains("ControlAppInstanceLock.Acquire(") &&
                           program.Contains("ControlProtocol.AlreadyOpenMessage") &&
                           program.Contains("MessageBox.Show(ControlProtocol.AlreadyOpenMessage") &&
                           form.Contains("ControlAppPresence _presence") &&
                           form.Contains("_presence.Start(UnixNow());") &&
                           form.Contains("_presence.Touch(now);") &&
                           form.Contains("_presence.Close();") &&
                           form.Contains("ControlAppConnectionGate _connectionGate") &&
                           form.Contains("_connectionGate.SawGameAbsent(now);") &&
                           form.Contains("_connectionGate.IsOldSession(result.Status)") &&
                           !Slice(form, "private void PollStatus()", "private void ApplyStatusSafely")
                               .Contains("MessageBox.Show") &&
                           headless.Contains("ControlAppInstanceLock.Acquire(") &&
                           headless.Contains("ControlAppPresence") &&
                           headless.Contains("ControlAppConnectionGate") &&
                           headless.Contains("ControlCommandWriter.Write(") &&
                           bridge.Contains("CheckAppPresence(note);") &&
                           bridge.Contains("CleanupPartialCommands();") &&
                           bridge.Contains("Directory.GetFiles(_commandsFolder, \"*.tmp\")") &&
                           bridge.Contains("ControlProtocol.AbandonedTempSeconds") &&
                           bridge.Contains("ControlProtocol.AppPresenceStaleSeconds") &&
                           bridge.Contains("ControlProtocol.AppClosedNote") &&
                           session.Contains("public sealed class ControlAppInstanceLock") &&
                           session.Contains("public sealed class ControlAppPresence") &&
                           session.Contains("public static class ControlCommandWriter") &&
                           session.Contains("public sealed class ControlAppConnectionGate") &&
                           session.Contains("WaitOne(0)") &&
                           session.Contains("File.Move(temp, final)");
            report.AppendLine("10. Source proof window/helper wiring: " + (sourceOk ? "PASS" : "FAIL"));
            report.AppendLine();

            File.WriteAllText(reportPath, report.ToString());

            Program.Check(appIdleOk,
                "1.156.45: with no game running the real headless app starts, waits with no error line and stays open");
            Program.Check(connectOk,
                "1.156.45: starting the game connects the real app in " + connectMs +
                " ms (limit 3000 ms), shows plugin " + ControlProtocol.AppVersion +
                " with no mismatch and no error line, and the status parses");
            Program.Check(disconnectOk,
                "1.156.45: closing the game while the app stays open drops the old status, shows version - and one plain waiting line within 4 s");
            Program.Check(reconnectOk,
                "1.156.45: starting the game again reconnects the same app process in " +
                reconnectMs + " ms with plugin " + ControlProtocol.AppVersion +
                ", no restart, no stale 1.156.43 version and no error line");
            Program.Check(appCloseLogOk,
                "1.156.45: closing the app while the game runs removes its presence, the game keeps updating status, and the log gains exactly one plain 'Control app closed.' line (added " +
                appCloseLines + ")");
            Program.Check(partialIgnoredOk && partialCleanedOk,
                "1.156.45: killing the app mid-write leaves only a partial temp (not a .cmd), the bridge keeps ticking, never applies it, and cleans the temp file");
            Program.Check(crashOnceOk,
                "1.156.45: crashing the app after a complete command applies it exactly once and the game keeps running");
            Program.Check(secondCopyOk && oneCommandOnceOk,
                "1.156.45: two app copies do not fight: the second exits with one plain already-open line, the first stays connected, and one command is applied once");
            Program.Check(cleanupOk,
                "1.156.45: after all cases no child processes, no open handles on control/log files, no temp files, no command files and no app heartbeat remain (" +
                ControlAppText.OneLine(cleanupDetail, 180) + ")");
            Program.Check(sourceOk,
                "1.156.45: source proof shows the window, headless mode and real bridge share the instance lock, heartbeat, old-session gate, one-line close log and temp cleanup, and the window uses footer text only for connection errors");
        }

        private static string[] GameArgs(string plugin, string marker, string appliedLog,
            string statusVersion, int firstStatusDelayMs)
        {
            return new[]
            {
                "--control44-game", "--plugin", plugin, "--game-marker", marker,
                "--applied-log", appliedLog, "--status-version", statusVersion,
                "--first-status-delay-ms", firstStatusDelayMs.ToString(CultureInfo.InvariantCulture)
            };
        }

        private static Child StartChild(string dotnet, string dll, string[] args, string name)
        {
            var child = new Child(dotnet, dll, args, name);
            return child;
        }

        private static string FindDotnet()
        {
            var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            if (!string.IsNullOrEmpty(host) && File.Exists(host))
            {
                return host;
            }

            var current = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(current) &&
                Path.GetFileNameWithoutExtension(current).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            {
                return current;
            }

            var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            var name = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
            var parts = path.Split(Path.PathSeparator);
            for (var i = 0; i < parts.Length; i++)
            {
                try
                {
                    var candidate = Path.Combine(parts[i], name);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch (Exception)
                {
                }
            }

            return "dotnet";
        }

        private static bool ContainsLine(List<string> lines, string start)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].StartsWith(start, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string FirstLineStarting(List<string> lines, string start)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].StartsWith(start, StringComparison.Ordinal))
                {
                    return lines[i];
                }
            }

            return null;
        }

        private static string LastState(List<string> lines)
        {
            for (var i = lines.Count - 1; i >= 0; i--)
            {
                if (lines[i].StartsWith("STATE ", StringComparison.Ordinal))
                {
                    return lines[i];
                }
            }

            return string.Empty;
        }

        private static string LastFooter(List<string> lines)
        {
            for (var i = lines.Count - 1; i >= 0; i--)
            {
                if (lines[i].StartsWith("FOOTER ", StringComparison.Ordinal))
                {
                    return lines[i].Substring("FOOTER ".Length);
                }
            }

            return string.Empty;
        }

        private static string CountAppliedDetail(List<string> lines)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].Length > 0)
                {
                    return ControlAppText.OneLine(lines[i], 120);
                }
            }

            return string.Empty;
        }

        private static bool WaitUntil(Func<bool> predicate, int milliseconds)
        {
            var deadline = Environment.TickCount + milliseconds;
            while (true)
            {
                try
                {
                    if (predicate())
                    {
                        return true;
                    }
                }
                catch (Exception)
                {
                }

                if (Environment.TickCount >= deadline)
                {
                    return false;
                }

                Thread.Sleep(25);
            }
        }

        private static int CountApplied(string path, string prefix)
        {
            if (!File.Exists(path))
            {
                return 0;
            }

            var count = 0;
            var lines = File.ReadAllLines(path);
            for (var i = 0; i < lines.Length; i++)
            {
                if (string.Equals(lines[i].Trim(), prefix, StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        private static int CountLogLines(string path, string text)
        {
            if (!File.Exists(path))
            {
                return 0;
            }

            var count = 0;
            var lines = File.ReadAllLines(path);
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].IndexOf(text, StringComparison.Ordinal) >= 0)
                {
                    count++;
                }
            }

            return count;
        }

        private static double ReadStatusUpdated(string path)
        {
            try
            {
                ControlStatus status;
                string problem;
                if (File.Exists(path) &&
                    ControlProtocol.TryParseStatus(File.ReadAllText(path), out status, out problem))
                {
                    return status.UpdatedUnix;
                }
            }
            catch (Exception)
            {
            }

            return 0.0;
        }

        private static bool CanOpenExclusive(string path)
        {
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    return stream.Length >= 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static List<string> OpenHandlesUnder(string folder)
        {
            var found = new List<string>();
            var full = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) +
                       Path.DirectorySeparatorChar;
            if (!Directory.Exists("/proc"))
            {
                return found;
            }

            string[] pids;
            try
            {
                pids = Directory.GetDirectories("/proc");
            }
            catch (Exception)
            {
                return found;
            }

            for (var i = 0; i < pids.Length; i++)
            {
                var name = Path.GetFileName(pids[i]);
                int pid;
                if (!int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out pid))
                {
                    continue;
                }

                string[] fds;
                try
                {
                    fds = Directory.GetFiles(Path.Combine(pids[i], "fd"));
                }
                catch (Exception)
                {
                    continue;
                }

                for (var j = 0; j < fds.Length; j++)
                {
                    try
                    {
                        var target = new FileInfo(fds[j]).LinkTarget;
                        if (!string.IsNullOrEmpty(target))
                        {
                            var fullTarget = Path.GetFullPath(target);
                            if (fullTarget.StartsWith(full, StringComparison.Ordinal))
                            {
                                found.Add(pid + ":" + fullTarget.Substring(full.Length));
                            }
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            return found;
        }

        private static string Arg(string[] args, string name)
        {
            if (args != null)
            {
                for (var i = 0; i < args.Length - 1; i++)
                {
                    if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    {
                        return args[i + 1] ?? string.Empty;
                    }
                }
            }

            return string.Empty;
        }

        private static int IntArg(string[] args, string name, int fallback)
        {
            int value;
            return int.TryParse(Arg(args, name), NumberStyles.Integer, CultureInfo.InvariantCulture,
                out value)
                ? value
                : fallback;
        }

        private static double UnixNow()
        {
            return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Slice(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            at += start.Length;
            var to = text.IndexOf(end, at, StringComparison.Ordinal);
            return to < 0 ? text.Substring(at) : text.Substring(at, to - at);
        }
    }
}
