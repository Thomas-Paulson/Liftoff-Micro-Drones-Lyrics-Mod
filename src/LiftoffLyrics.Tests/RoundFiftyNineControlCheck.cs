using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 59 probe: the control app and the plugin together while a song plays.
    /// It covers app restart, a command sent twice, missing or empty fields, a song
    /// change while the app is closed, two app copies and F6 during a command write.
    /// </summary>
    internal static class RoundFiftyNineControlCheck
    {
        public static void Run()
        {
            Program.Section("round 59 control app and plugin while a song plays");
            CheckAppRestartWhilePlaying();
            CheckSameCommandTwice();
            CheckDifferentAndLaterCommands();
            CheckMissingOrEmptyFields();
            CheckClosedMidSongThenSongChange();
            CheckTwoAppCopies();
            CheckF6WhileCommandWrite();
        }

        private static void CheckAppRestartWhilePlaying()
        {
            var root = TempRoot("restart");
            var bridge = new ControlBridge(root);
            var applied = 0;
            var unix = 11000.0;
            var song = "Restart Band - Playing Song";
            var line = "second line";
            Func<ControlStatus> build = delegate
            {
                return Status(unix, song, line, true);
            };
            Func<ControlCommand, bool> apply = delegate(ControlCommand command)
            {
                applied++;
                return true;
            };
            try
            {
                bridge.Tick(unix, build, apply, delegate { });
                var statusPath = Path.Combine(root, "control", ControlProtocol.StatusFileName);
                var openOne = WaitStatus(statusPath, unix, s => s.Song == song && s.LyricLine == line, 2500);
                var control = Path.Combine(root, "control");
                var presence = new ControlAppPresence(control);
                var firstGate = new ControlAppConnectionGate();
                presence.Start(unix);
                ControlStatusReadResult readOne = ControlStatusReader.Read(statusPath, unix);
                var appOneOk = openOne && readOne != null && readOne.State == ControlStatusReadState.Ok &&
                               readOne.Status != null && readOne.Status.Song == song &&
                               readOne.Status.LyricLine == line &&
                               !firstGate.IsOldSession(readOne.Status);

                // The app closes and opens again at once: same song and same word line.
                presence.Close();
                var secondPresence = new ControlAppPresence(control);
                var secondGate = new ControlAppConnectionGate();
                secondPresence.Start(unix);
                ControlStatusReadResult readSame = ControlStatusReader.Read(statusPath, unix);
                var sameOk = readSame != null && readSame.State == ControlStatusReadState.Ok &&
                             readSame.Status != null && readSame.Status.Song == song &&
                             readSame.Status.LyricLine == line &&
                             !secondGate.IsOldSession(readSame.Status);
                secondPresence.Close();

                // The song keeps playing and the word line moves on while the app is closed.
                unix = 11001.0;
                line = "third line";
                bridge.Tick(unix, build, apply, delegate { });
                var openTwo = WaitStatus(statusPath, unix, s => s.Song == song && s.LyricLine == line, 2500);

                // The app opens again: same song, current line, no command and no repeat.
                var thirdPresence = new ControlAppPresence(control);
                var thirdGate = new ControlAppConnectionGate();
                thirdPresence.Start(unix);
                ControlStatusReadResult readTwo = ControlStatusReader.Read(statusPath, unix);
                var statusText = File.Exists(statusPath) ? File.ReadAllText(statusPath) : string.Empty;
                var lineSeen = Occurrences(statusText, line);
                var appTwoOk = openTwo && readTwo != null && readTwo.State == ControlStatusReadState.Ok &&
                               readTwo.Status != null && readTwo.Status.Song == song &&
                               readTwo.Status.LyricLine == line &&
                               !thirdGate.IsOldSession(readTwo.Status) &&
                               lineSeen == 1;
                var commands = Path.Combine(control, ControlProtocol.CommandsFolderName);
                var commandFiles = Directory.Exists(commands)
                    ? Directory.GetFiles(commands, "*" + ControlProtocol.CommandExtension).Length
                    : 0;
                thirdPresence.Close();
                Program.Check(appOneOk && sameOk && appTwoOk && applied == 0 && commandFiles == 0,
                    "an app restart while a song plays reads the same song and word line once, sends no command and does not touch the words (same now " +
                    sameOk + ", applied " + applied + ", command files " + commandFiles +
                    ", line seen " + lineSeen + " time(s))");
            }
            finally
            {
                bridge.Dispose();
                Cleanup(root);
            }
        }

        private static void CheckSameCommandTwice()
        {
            // A toggle sent twice in a row must act once.
            var root = TempRoot("twice-toggle");
            var bridge = new ControlBridge(root);
            var applied = new List<string>();
            var pid = 4242;
            long counter = 0;
            try
            {
                bridge.Tick(8000.0, null, ApplyToList(applied), delegate { });
                var commands = Path.Combine(root, "control", ControlProtocol.CommandsFolderName);
                ControlCommandWriter.Write(commands, new ControlCommand { Action = ControlProtocol.PlayPause }, pid, ref counter);
                ControlCommandWriter.Write(commands, new ControlCommand { Action = ControlProtocol.PlayPause }, pid, ref counter);
                bridge.Tick(8000.6, null, ApplyToList(applied), delegate { });
                var left = Directory.GetFiles(commands, "*" + ControlProtocol.CommandExtension).Length;
                Program.Check(applied.Count == 1 && applied[0] == ControlProtocol.PlayPause + "||" && left == 0,
                    "the app sending play_pause twice in a row makes the plugin toggle once, not twice (applied " +
                    applied.Count + ", files left " + left + ")");
            }
            finally
            {
                bridge.Dispose();
                Cleanup(root);
            }

            // The same state command twice in a row also reaches the game once.
            root = TempRoot("twice-set");
            bridge = new ControlBridge(root);
            applied = new List<string>();
            counter = 0;
            try
            {
                bridge.Tick(8100.0, null, ApplyToList(applied), delegate { });
                var commands = Path.Combine(root, "control", ControlProtocol.CommandsFolderName);
                var command = new ControlCommand
                {
                    Action = ControlProtocol.Set,
                    Key = ControlSettings.GhostLineKey,
                    Value = "on"
                };
                ControlCommandWriter.Write(commands, command, pid, ref counter);
                ControlCommandWriter.Write(commands, command, pid, ref counter);
                bridge.Tick(8100.6, null, ApplyToList(applied), delegate { });
                var left = Directory.GetFiles(commands, "*" + ControlProtocol.CommandExtension).Length;
                Program.Check(applied.Count == 1 && applied[0] == "set|ghost_line|on" && left == 0,
                    "the app sending the same set command twice in a row applies it once (applied " +
                    applied.Count + ", files left " + left + ")");
            }
            finally
            {
                bridge.Dispose();
                Cleanup(root);
            }
        }

        private static void CheckDifferentAndLaterCommands()
        {
            var root = TempRoot("not-guarded");
            var bridge = new ControlBridge(root);
            var applied = new List<string>();
            var pid = 4243;
            long counter = 0;
            try
            {
                bridge.Tick(8200.0, null, ApplyToList(applied), delegate { });
                var commands = Path.Combine(root, "control", ControlProtocol.CommandsFolderName);
                ControlCommandWriter.Write(commands, new ControlCommand { Action = ControlProtocol.NextColour }, pid, ref counter);
                ControlCommandWriter.Write(commands, new ControlCommand { Action = ControlProtocol.NextSong }, pid, ref counter);
                bridge.Tick(8200.6, null, ApplyToList(applied), delegate { });
                var differentOk = applied.Count == 2 && applied[0] == ControlProtocol.NextColour + "||" &&
                                  applied[1] == ControlProtocol.NextSong + "||";

                // The same command after the short repeat window is a new press and runs again.
                var again = ControlCommandWriter.Write(commands,
                    new ControlCommand { Action = ControlProtocol.PlayPause }, pid, ref counter);
                File.SetLastWriteTimeUtc(again, DateTime.UtcNow.AddSeconds(2.0));
                bridge.Tick(8201.2, null, ApplyToList(applied), delegate { });
                var laterOk = applied.Count == 3 && applied[2] == ControlProtocol.PlayPause + "||";
                Program.Check(differentOk && laterOk,
                    "different commands in a row both run, and the same command after the short repeat window runs again (applied " +
                    applied.Count + ": " + string.Join(", ", applied.ToArray()) + ")");
            }
            finally
            {
                bridge.Dispose();
                Cleanup(root);
            }
        }

        private static void CheckMissingOrEmptyFields()
        {
            var bad = new[]
            {
                "protocol=2\naction=set\nkey=plate\n",
                "protocol=2\naction=set\nkey=plate\nvalue=\n",
                "protocol=2\naction=set\nvalue=on\n",
                "protocol=2\naction=set\nkey=\nvalue=on\n",
                "protocol=2\naction=nudge\n",
                "protocol=2\naction=preset\nvalue=\n",
                "protocol=2\naction=note\n",
                "protocol=2\naction=\n",
                "protocol=2\n"
            };
            var allRejected = true;
            for (var i = 0; i < bad.Length; i++)
            {
                ControlCommand command;
                string problem;
                if (ControlProtocol.TryParseCommand(bad[i], out command, out problem))
                {
                    allRejected = false;
                }
            }

            var root = TempRoot("missing");
            var bridge = new ControlBridge(root);
            var switches = new Dictionary<string, bool>(StringComparer.Ordinal);
            switches[ControlSettings.PlateKey] = true;
            switches[ControlSettings.GhostLineKey] = true;
            switches[ControlSettings.MidairGatesKey] = true;
            var applied = 0;
            var unix = 9000.0;
            Func<ControlCommand, bool> apply = delegate(ControlCommand command)
            {
                applied++;
                if (command.Action != ControlProtocol.Set)
                {
                    return false;
                }

                ControlSetting setting;
                string problem;
                if (!ControlSettings.TryParseSet(command.Key, command.Value, out setting, out problem) ||
                    !setting.IsBool)
                {
                    return false;
                }

                switches[setting.Key] = setting.BoolValue;
                return true;
            };
            Func<ControlStatus> build = delegate
            {
                return new ControlStatus
                {
                    Version = ControlProtocol.AppVersion,
                    UpdatedUnix = unix,
                    Song = "Switch Song",
                    HasPosition = true,
                    Position = 5.0,
                    Duration = 30.0,
                    Playing = true,
                    LyricLine = "switch line",
                    Plate = switches[ControlSettings.PlateKey],
                    GhostLine = switches[ControlSettings.GhostLineKey],
                    MidairGates = switches[ControlSettings.MidairGatesKey],
                    StatusMessage = "ready"
                };
            };
            var pid = 4244;
            long counter = 0;
            try
            {
                bridge.Tick(unix, build, apply, delegate { });
                var commands = Path.Combine(root, "control", ControlProtocol.CommandsFolderName);
                var statusPath = Path.Combine(root, "control", ControlProtocol.StatusFileName);

                // Good commands turn two switches off and one on.
                WriteSet(commands, ControlSettings.PlateKey, "off", pid, ref counter);
                WriteSet(commands, ControlSettings.GhostLineKey, "off", pid, ref counter);
                WriteSet(commands, ControlSettings.MidairGatesKey, "on", pid, ref counter);
                bridge.Tick(9000.6, build, apply, delegate { });
                var goodOk = applied == 3 && !switches[ControlSettings.PlateKey] &&
                             !switches[ControlSettings.GhostLineKey] &&
                             switches[ControlSettings.MidairGatesKey];

                // Bad commands with missing or empty fields must not change any switch.
                unix = 9001.2;
                WriteRaw(commands, "cmd-9001-set-plate-missing.cmd", bad[0]);
                WriteRaw(commands, "cmd-9001-set-plate-empty.cmd", bad[1]);
                WriteRaw(commands, "cmd-9001-set-key-missing.cmd", bad[2]);
                WriteRaw(commands, "cmd-9001-set-key-empty.cmd", bad[3]);
                bridge.Tick(unix, build, apply, delegate { });
                var statusOk = WaitStatus(statusPath, unix, s => s.Song == "Switch Song" &&
                    !s.Plate && !s.GhostLine && s.MidairGates, 2500);
                var keptOk = applied == 3 && !switches[ControlSettings.PlateKey] &&
                             !switches[ControlSettings.GhostLineKey] &&
                             switches[ControlSettings.MidairGatesKey];
                Program.Check(allRejected && goodOk && keptOk && statusOk,
                    "commands with a missing or empty field are rejected; the plugin keeps the last good value and does not reset a switch (parsed " +
                    allRejected + ", applied " + applied + ", plate " + switches[ControlSettings.PlateKey] +
                    ", ghost " + switches[ControlSettings.GhostLineKey] + ", gates " +
                    switches[ControlSettings.MidairGatesKey] + ", status " + statusOk + ")");
            }
            finally
            {
                bridge.Dispose();
                Cleanup(root);
            }
        }

        private static void CheckClosedMidSongThenSongChange()
        {
            var root = TempRoot("song-change");
            var bridge = new ControlBridge(root);
            var unix = 10000.0;
            var song = "First Band - Old Song";
            var line = "old line";
            Func<ControlStatus> build = delegate
            {
                return Status(unix, song, line, true);
            };
            try
            {
                bridge.Tick(unix, build, delegate { return true; }, delegate { });
                var statusPath = Path.Combine(root, "control", ControlProtocol.StatusFileName);
                var control = Path.Combine(root, "control");
                var presence = new ControlAppPresence(control);
                presence.Start(unix);
                WaitStatus(statusPath, unix, s => s.Song == song, 2500);
                presence.Close();

                // The app is closed. The song changes and the new status is written.
                unix = 10001.0;
                song = "Second Band - New Song";
                line = "new line";
                bridge.Tick(unix, build, delegate { return true; }, delegate { });
                var newStatusWritten = WaitStatus(statusPath, unix,
                    s => s.Song == song && s.LyricLine == line, 2500);

                // The app comes back: it shows the new song and line, not the old one.
                var gate = new ControlAppConnectionGate();
                var reopened = new ControlAppPresence(control);
                reopened.Start(unix);
                ControlStatusReadResult read = ControlStatusReader.Read(statusPath, unix);
                var shownOk = newStatusWritten && read != null && read.State == ControlStatusReadState.Ok &&
                              read.Status != null && read.Status.Song == song &&
                              read.Status.LyricLine == line &&
                              !read.Status.Song.Contains("Old Song") &&
                              !gate.IsOldSession(read.Status);
                reopened.Close();
                Program.Check(shownOk,
                    "with the app closed the song changes, and the reopened app shows the new song and line (shown '" +
                    (read != null && read.Status != null ? read.Status.Song : "-") + "' / '" +
                    (read != null && read.Status != null ? read.Status.LyricLine : "-") + "')");
            }
            finally
            {
                bridge.Dispose();
                Cleanup(root);
            }
        }

        private static void CheckTwoAppCopies()
        {
            var root = TempRoot("two-apps");
            var firstOwner = false;
            var secondOwner = true;
            var firstStillOwner = false;
            var reopenedOwner = false;
            try
            {
                using (var first = ControlAppInstanceLock.Acquire(root))
                {
                    firstOwner = first.IsOwner;
                    var thread = new Thread(delegate()
                    {
                        using (var second = ControlAppInstanceLock.Acquire(root))
                        {
                            secondOwner = second.IsOwner;
                        }
                    });
                    thread.Start();
                    thread.Join(3000);
                    firstStillOwner = first.IsOwner;
                }

                using (var again = ControlAppInstanceLock.Acquire(root))
                {
                    reopenedOwner = again.IsOwner;
                }

                var program = Norm(Read("app", "LiftoffLyricsControl", "Program.cs"));
                var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
                var headless = Norm(Read("app", "LiftoffLyricsControl", "HeadlessProgram.cs"));
                var lockSource = Norm(Read("src", "LiftoffLyrics.Core", "ControlAppSession.cs"));
                var lockAt = program.IndexOf("ControlAppInstanceLock.Acquire(", StringComparison.Ordinal);
                var formAt = program.IndexOf("form = new MainForm(location);", StringComparison.Ordinal);
                var sourceOk = lockAt >= 0 && formAt > lockAt &&
                               program.Contains("MessageBox.Show(ControlProtocol.AlreadyOpenMessage") &&
                               program.Contains("return 0;") &&
                               headless.Contains("ControlAppInstanceLock.Acquire(location.PluginFolder)") &&
                               headless.IndexOf("ControlAppInstanceLock.Acquire", StringComparison.Ordinal) <
                               headless.IndexOf("return Run(location.PluginFolder", StringComparison.Ordinal) &&
                               headless.Contains("Emit(ControlProtocol.AlreadyOpenMessage);") &&
                               headless.Contains("return 2;") &&
                               lockSource.Contains("WaitOne(0)") &&
                               form.Contains("_presence.Close();");
                Program.Check(firstOwner && !secondOwner && firstStillOwner && reopenedOwner && sourceOk,
                    "two app copies at once: the first copy wins, the second copy is refused, no command is written by it, and the lock is free after the first closes (first " +
                    firstOwner + ", second " + secondOwner + ", first kept " + firstStillOwner +
                    ", reopened " + reopenedOwner + ", source " + sourceOk + ")");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void CheckF6WhileCommandWrite()
        {
            // Model the runtime's two style paths with the same fields both set.
            var style = WorldStyles.Name(WorldStyle.Led);
            var normalStyle = style;
            var startStyle = style;
            var painterStyle = style;
            var midairStyle = style;
            var flatCaption = "Preset - " + style;
            var savedLooks = 0;
            var applied = 0;

            Action<string> applyF6 = delegate(string next)
            {
                style = next;
                normalStyle = next;
                startStyle = next;
                painterStyle = next;
                midairStyle = next;
                flatCaption = "Preset - " + next;
                savedLooks++;
            };
            Func<ControlCommand, bool> apply = delegate(ControlCommand command)
            {
                applied++;
                if (command.Action != ControlProtocol.Set || command.Key != ControlSettings.StyleKey)
                {
                    return false;
                }

                ControlSetting setting;
                string problem;
                if (!ControlSettings.TryParseSet(command.Key, command.Value, out setting, out problem))
                {
                    return false;
                }

                style = setting.TextValue;
                normalStyle = style;
                startStyle = style;
                painterStyle = style;
                midairStyle = style;
                flatCaption = "Preset - " + style;
                savedLooks++;
                return true;
            };

            var root = TempRoot("f6-command");
            var bridge = new ControlBridge(root);
            var unix = 12000.0;
            Func<ControlStatus> build = delegate
            {
                return new ControlStatus
                {
                    Version = ControlProtocol.AppVersion,
                    UpdatedUnix = unix,
                    Song = "F6 Song",
                    HasPosition = true,
                    Position = 12.0,
                    Duration = 60.0,
                    Playing = true,
                    LyricLine = "f6 line",
                    Style = style,
                    Preset = "Medium 0.35 m",
                    StatusMessage = "ready"
                };
            };
            var partialWritten = new ManualResetEvent(false);
            var release = new ManualResetEvent(false);
            var writerDone = new ManualResetEvent(false);
            var writtenPath = string.Empty;
            Exception writeError = null;
            var writer = new Thread(delegate()
            {
                try
                {
                    var commandsFolder = Path.Combine(root, "control", ControlProtocol.CommandsFolderName);
                    long counter = 0;
                    var command = new ControlCommand
                    {
                        Action = ControlProtocol.Set,
                        Key = ControlSettings.StyleKey,
                        Value = WorldStyles.Name(WorldStyle.Neon)
                    };
                    ControlCommandWriter.Write(commandsFolder, command, 5151, ref counter,
                        delegate(string tempPath)
                        {
                            writtenPath = tempPath;
                            partialWritten.Set();
                            release.WaitOne(4000);
                        });
                }
                catch (Exception exception)
                {
                    writeError = exception;
                }
                finally
                {
                    writerDone.Set();
                }
            });
            try
            {
                bridge.Tick(unix, build, apply, delegate { });
                var commands = Path.Combine(root, "control", ControlProtocol.CommandsFolderName);
                var statusPath = Path.Combine(root, "control", ControlProtocol.StatusFileName);
                writer.Start();
                var halfway = partialWritten.WaitOne(3000);

                // F6 is pressed while the app is halfway through writing the command.
                applyF6(WorldStyles.Name(WorldStyle.Block));
                var f6Ok = style == WorldStyles.Name(WorldStyle.Block) && normalStyle == style &&
                           startStyle == style && painterStyle == style && midairStyle == style;

                // The plugin polls while the command file is still a .tmp. It must ignore it.
                unix = 12000.6;
                bridge.Tick(unix, build, apply, delegate { });
                var ignoredPartial = halfway && applied == 0 && style == WorldStyles.Name(WorldStyle.Block) &&
                                     File.Exists(writtenPath) && writtenPath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);

                release.Set();
                var wrote = writerDone.WaitOne(3000);
                unix = 12001.2;
                bridge.Tick(unix, build, apply, delegate { });
                var finalStyle = WorldStyles.Name(WorldStyle.Neon);
                var bothFinishOk = wrote && writeError == null && applied == 1 && style == finalStyle &&
                                   normalStyle == finalStyle && startStyle == finalStyle &&
                                   painterStyle == finalStyle && midairStyle == finalStyle &&
                                   flatCaption.EndsWith(finalStyle, StringComparison.Ordinal) && savedLooks == 2;
                var statusOk = WaitStatus(statusPath, unix, s => s.Style == finalStyle, 2500);

                // Both the F6 path and the app style path keep the same runtime fields in step.
                var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
                var nextStyle = Between(runtime, "private void NextStyle(double now)", "private bool CanShow");
                var applyLook = Between(runtime, "private void ApplyLook(WorldStyle style", "private void ApplyColour()");
                var styleCase = Between(runtime, "case ControlSettings.StyleKey:", "case ControlSettings.ModeKey:");
                var sourceOk = nextStyle.Contains("_normalStyle = style;") &&
                               nextStyle.Contains("_settings.StartStyle.Value = WorldStyles.Name(style);") &&
                               nextStyle.Contains("_painter.Style = style;") &&
                               nextStyle.Contains("_midair.Style = style;") &&
                               nextStyle.Contains("SaveSongLook();") &&
                               styleCase.Contains("ApplyLook(style, _songColour);") &&
                               styleCase.Contains("_normalStyle = style;") &&
                               styleCase.Contains("_settings.StartStyle.Value = WorldStyles.Name(style);") &&
                               styleCase.Contains("SaveSongLook();") &&
                               applyLook.Contains("_painter.Style = style;") &&
                               applyLook.Contains("_midair.Style = style;");
                Program.Check(f6Ok && ignoredPartial && bothFinishOk && statusOk && sourceOk,
                    "F6 while the app is halfway through a style command: the partial file is ignored, F6 sticks, then the finished command applies once and both style paths leave the same state (halfway " +
                    halfway + ", f6 " + f6Ok + ", partial ignored " + ignoredPartial + ", applied " + applied +
                    ", final " + style + ", saved " + savedLooks + ", status " + statusOk + ", source " + sourceOk + ")");
            }
            finally
            {
                release.Set();
                if (writer.IsAlive)
                {
                    writer.Join(1000);
                }

                bridge.Dispose();
                Cleanup(root);
            }
        }

        private static ControlStatus Status(double updatedUnix, string song, string line, bool playing)
        {
            return new ControlStatus
            {
                Version = ControlProtocol.AppVersion,
                UpdatedUnix = updatedUnix,
                Song = song,
                Source = "Local file",
                SourceDetail = "All songs 1/1",
                HasPosition = true,
                Position = 42.5,
                Duration = 120.0,
                Playing = playing,
                LyricLine = line,
                WatcherRunning = true,
                Listening = false,
                OffsetLabel = "0.0 s",
                OffsetStatus = "Default.",
                Colour = "ff8a3d",
                Preset = "Medium 0.35 m",
                StatusMessage = "ready"
            };
        }

        private static Func<ControlCommand, bool> ApplyToList(List<string> applied)
        {
            return delegate(ControlCommand command)
            {
                applied.Add((command.Action ?? string.Empty) + "|" + (command.Key ?? string.Empty) + "|" +
                            (command.Value ?? string.Empty));
                return true;
            };
        }

        private static void WriteSet(string commands, string key, string value, int pid, ref long counter)
        {
            ControlCommandWriter.Write(commands, new ControlCommand
            {
                Action = ControlProtocol.Set,
                Key = key,
                Value = value
            }, pid, ref counter);
        }

        private static void WriteRaw(string commands, string name, string text)
        {
            Directory.CreateDirectory(commands);
            File.WriteAllText(Path.Combine(commands, name), text, new UTF8Encoding(false));
        }

        private static bool WaitStatus(string path, double unixNow, Func<ControlStatus, bool> predicate, int milliseconds)
        {
            var deadline = Environment.TickCount + milliseconds;
            while (true)
            {
                var read = ControlStatusReader.Read(path, unixNow);
                if (read != null && read.State == ControlStatusReadState.Ok && read.Status != null &&
                    predicate(read.Status))
                {
                    return true;
                }

                if (Environment.TickCount >= deadline)
                {
                    return false;
                }

                Thread.Sleep(15);
            }
        }

        private static int Occurrences(string text, string value)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(value))
            {
                return 0;
            }

            var count = 0;
            var at = 0;
            while (true)
            {
                var next = text.IndexOf(value, at, StringComparison.Ordinal);
                if (next < 0)
                {
                    return count;
                }

                count++;
                at = next + value.Length;
            }
        }

        private static string TempRoot(string name)
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round59-" + name + "-" +
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return root;
        }

        private static void Cleanup(string root)
        {
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
            catch (Exception)
            {
            }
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

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }
    }
}
