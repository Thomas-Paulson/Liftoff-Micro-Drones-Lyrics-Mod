using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Desktop
{
    internal static class Program
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int processId);

        [STAThread]
        private static int Main(string[] args)
        {
            var selfTest = false;
            var background = false;
            var pluginArgument = string.Empty;
            if (args != null)
            {
                for (var i = 0; i < args.Length; i++)
                {
                    var arg = args[i] ?? string.Empty;
                    if (string.Equals(arg, "--selftest", StringComparison.OrdinalIgnoreCase))
                    {
                        selfTest = true;
                    }
                    else if (string.Equals(arg, "--background", StringComparison.OrdinalIgnoreCase))
                    {
                        background = true;
                    }
                    else if (string.Equals(arg, "--plugin", StringComparison.OrdinalIgnoreCase) &&
                             i + 1 < args.Length)
                    {
                        pluginArgument = args[++i] ?? string.Empty;
                    }
                    else if (arg.StartsWith("--plugin=", StringComparison.OrdinalIgnoreCase))
                    {
                        pluginArgument = arg.Substring("--plugin=".Length).Trim('"');
                    }
                }
            }

            if (selfTest)
            {
                return RunSelfTest();
            }

            MainForm form = null;
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
                {
                    if (form != null && !form.IsDisposed)
                    {
                        form.ShowErrorLine("Unexpected error: " +
                            ControlAppText.OneLine(e.Exception != null ? e.Exception.Message : "unknown error"));
                    }
                    else
                    {
                        ShowFatal(e.Exception);
                    }
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    ShowFatal(e.ExceptionObject as Exception);
                };

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                PluginFolderLocation location;
                if (!string.IsNullOrEmpty(pluginArgument))
                {
                    location = ControlAppPaths.FromExplicitFolder(pluginArgument,
                        AppDomain.CurrentDomain.BaseDirectory);
                }
                else
                {
                    var gameRoots = SteamGameFinder.FindGameRoots();
                    location = ControlAppPaths.FindPluginFolder(AppDomain.CurrentDomain.BaseDirectory, gameRoots);
                }

                // 1.156.45: one copy per plugin folder. The second copy shows one
                // plain line and exits without touching commands or status.
                using (var instance = ControlAppInstanceLock.Acquire(
                    location != null && location.Found ? location.PluginFolder : AppDomain.CurrentDomain.BaseDirectory))
                {
                    if (!instance.IsOwner)
                    {
                        MessageBox.Show(ControlProtocol.AlreadyOpenMessage, "Liftoff Lyrics Control",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return 0;
                    }

                    form = new MainForm(location);
                    if (background)
                    {
                        form.StartHiddenMode();
                    }

                    Application.Run(form);
                    return 0;
                }
            }
            catch (Exception exception)
            {
                ShowFatal(exception);
                return 1;
            }
        }

        private static int RunSelfTest()
        {
            try
            {
                var result = ControlAppSelfCheck.Run();
                var text = result.ToText();
                try
                {
                    AttachConsole(-1);
                }
                catch
                {
                }

                try
                {
                    using (var stream = Console.OpenStandardOutput())
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                    {
                        writer.Write(text);
                        writer.Flush();
                    }
                }
                catch
                {
                }

                return result.Passed ? 0 : 1;
            }
            catch (Exception exception)
            {
                try
                {
                    using (var stream = Console.OpenStandardOutput())
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                    {
                        writer.WriteLine("FAIL  self-check: " + ControlAppText.OneLine(exception.Message));
                        writer.Flush();
                    }
                }
                catch
                {
                }

                return 1;
            }
        }

        private static void ShowFatal(Exception exception)
        {
            try
            {
                var message = ControlAppText.OneLine(
                    "Liftoff Lyrics Control: " + (exception != null ? exception.Message : "unexpected error"));
                if (message.Length == 0)
                {
                    message = "Liftoff Lyrics Control: unexpected error";
                }

                MessageBox.Show(message, "Liftoff Lyrics Control", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
            }
        }
    }
}
