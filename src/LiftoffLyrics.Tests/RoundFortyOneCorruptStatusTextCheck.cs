using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.65 check for the corrupt status file footer text. ControlStatusReader gives
    /// an empty or corrupt status file the message "status file is corrupt: file is empty".
    /// The window and the headless app then added "Status file is corrupt: " again, so the
    /// footer showed the label twice: "Status file is corrupt: status file is corrupt: file
    /// is empty". The app now strips the reader's own label before it adds its label.
    /// </summary>
    internal static class RoundFortyOneCorruptStatusTextCheck
    {
        public static void Run()
        {
            Program.Section("round 41 corrupt status file footer text (1.161.65)");

            var root = Path.Combine("testout", "round41-corrupt-status");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            var plugin = Path.GetFullPath(Path.Combine(root, "plugin"));
            var control = Path.Combine(plugin, "control");
            var statusPath = Path.Combine(control, "status.txt");
            var marker = Path.GetFullPath(Path.Combine(root, "game.running"));
            Directory.CreateDirectory(control);
            File.WriteAllText(marker, "on");

            // 1. The reader message for an empty status file carries its own label.
            File.WriteAllBytes(statusPath, new byte[0]);
            var empty = ControlStatusReader.Read(statusPath, UnixNow());
            Program.Check(empty.State == ControlStatusReadState.Invalid && empty.Status == null &&
                          empty.Message == "status file is corrupt: file is empty",
                "an empty status file is reported invalid with the reader message '" + empty.Message + "'");

            // 2. Source proof: both app modes strip the reader label before their own label.
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var headless = Norm(Read("app", "LiftoffLyricsControl", "HeadlessProgram.cs"));
            var paths = Norm(Read("src", "LiftoffLyrics.Core", "ControlAppPaths.cs"));
            Program.Check(paths.Contains("public static string CorruptDetail(string value)") &&
                          form.Contains("ShowStatusError(\"Status file is corrupt: \" + ControlAppText.CorruptDetail(result.Message));") &&
                          headless.Contains("showStatusError(\"Status file is corrupt: \" +") &&
                          headless.Contains("ControlAppText.CorruptDetail(result.Message));"),
                "the window and the headless app strip the reader's 'status file is corrupt: ' label before they add 'Status file is corrupt: '");

            // 3. Real headless app: an empty status file and a corrupt status file each show
            // one "Status file is corrupt: " label.
            var appDll = Path.GetFullPath(Path.Combine("app", "LiftoffLyricsControl",
                "bin", "Release", "net8.0", "LiftoffLyricsControl.dll"));
            File.WriteAllBytes(statusPath, new byte[0]);
            Child app = null;
            var emptyShown = false;
            var garbageShown = false;
            var emptyState = string.Empty;
            var emptyFooter = string.Empty;
            var garbageState = string.Empty;
            var garbageFooter = string.Empty;
            try
            {
                if (File.Exists(appDll))
                {
                    app = new Child(FindDotnet(), appDll, new[]
                    {
                        "--headless", "--plugin", plugin, "--game-marker", marker, "--poll-ms", "100"
                    });
                    emptyShown = app.WaitFor(lines => LastFooter(lines) == "Status file is corrupt: file is empty", 8000);
                    emptyState = LastState(app.Lines);
                    emptyFooter = LastFooter(app.Lines);

                    File.WriteAllBytes(statusPath, new byte[] { 0xFF, 0xFE, 0x00, 0x41 });
                    garbageShown = app.WaitFor(delegate(List<string> lines)
                    {
                        var footer = LastFooter(lines);
                        return footer.StartsWith("Status file is corrupt: ", StringComparison.Ordinal) &&
                               footer != "Status file is corrupt: file is empty" &&
                               Occurrences(footer, "corrupt") == 1;
                    }, 4000);
                    garbageState = LastState(app.Lines);
                    garbageFooter = LastFooter(app.Lines);
                }
            }
            finally
            {
                if (app != null)
                {
                    app.Send("QUIT");
                    app.WaitExit(3000);
                    app.Dispose();
                }
            }

            Program.Check(emptyShown && emptyState.Contains("connected=0") && emptyState.Contains("game=1") &&
                          Occurrences(emptyFooter, "corrupt") == 1 &&
                          Occurrences(emptyFooter.ToLowerInvariant(), "status file is corrupt") == 1,
                "the headless app shows 'Status file is corrupt: file is empty' with the label once for an empty status file (state '" +
                emptyState + "', footer '" + emptyFooter + "')");
            Program.Check(garbageShown && garbageState.Contains("connected=0") && garbageState.Contains("game=1") &&
                          Occurrences(garbageFooter, "corrupt") == 1 &&
                          Occurrences(garbageFooter.ToLowerInvariant(), "status file is corrupt") == 1,
                "the headless app shows one 'Status file is corrupt: ' label for a corrupt status file (state '" +
                garbageState + "', footer '" + garbageFooter + "')");
        }

        private static int Occurrences(string text, string token)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(token))
            {
                return 0;
            }

            var count = 0;
            var at = 0;
            while (true)
            {
                var found = text.IndexOf(token, at, StringComparison.Ordinal);
                if (found < 0)
                {
                    return count;
                }

                count++;
                at = found + token.Length;
            }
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

            return "dotnet";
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

        private sealed class Child : IDisposable
        {
            private readonly Process _process;
            private readonly List<string> _lines = new List<string>();
            private readonly object _lock = new object();

            public Child(string dotnet, string dll, string[] args)
            {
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
                var thread = new Thread(delegate()
                {
                    try
                    {
                        string line;
                        while ((line = _process.StandardOutput.ReadLine()) != null)
                        {
                            lock (_lock)
                            {
                                _lines.Add(line);
                            }
                        }
                    }
                    catch (Exception)
                    {
                    }
                });
                thread.IsBackground = true;
                thread.Start();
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

            public bool WaitFor(Func<List<string>, bool> predicate, int milliseconds)
            {
                var deadline = Environment.TickCount + milliseconds;
                while (true)
                {
                    List<string> copy;
                    lock (_lock)
                    {
                        copy = new List<string>(_lines);
                    }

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

            public bool WaitExit(int milliseconds)
            {
                try
                {
                    if (_process.WaitForExit(milliseconds))
                    {
                        return true;
                    }

                    _process.Kill();
                    return false;
                }
                catch (Exception)
                {
                    return false;
                }
            }

            public void Dispose()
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

                try
                {
                    _process.Dispose();
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
