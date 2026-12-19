using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.154.0: compile the plugin and the companion app from the branch. The offline
    /// core checks use shared source, so they can pass while a plugin-only file has a
    /// compile error. This check builds both Release outputs and fails loudly with the
    /// first errors.
    /// </summary>
    internal static class BuildCheck
    {
        public static void Run()
        {
            Program.Section("build checks (1.154.0)");
            var root = Directory.GetCurrentDirectory();
            var dotnet = FindDotnet();
            if (string.IsNullOrEmpty(dotnet))
            {
                Program.Check(false, "plugin compiles in Release (dotnet was not found)");
                Program.Check(false, "companion app compiles in Release (dotnet was not found)");
                return;
            }

            var pluginArgs = new List<string>
            {
                "build", Path.Combine(root, "src", "LiftoffLyrics", "LiftoffLyrics.csproj"),
                "-c", "Release", "--nologo", "-v:minimal"
            };
            var refs = Path.Combine(root, "tools", "refs");
            var offline = File.Exists(Path.Combine(refs, "lib", "BepInEx.dll")) &&
                          File.Exists(Path.Combine(refs, "lib", "UnityEngine.CoreModule.dll")) &&
                          File.Exists(Path.Combine(refs, "tmpro-real", "Unity.TextMeshPro.dll")) &&
                          File.Exists(Path.Combine(refs, "tmpro-real", "UnityEngine.UI.dll"));
            if (offline)
            {
                pluginArgs.Add("-p:UseOfflineRefs=true");
            }
            else
            {
                var gameDir = Environment.GetEnvironmentVariable("LIFTOFF_GAME_DIR");
                if (string.IsNullOrEmpty(gameDir))
                {
                    gameDir = @"T:\SteamLibrary\steamapps\common\Liftoff Micro Drones";
                }

                if (!string.IsNullOrEmpty(gameDir) &&
                    File.Exists(Path.Combine(gameDir, "Liftoff Micro Drones_Data", "Managed", "UnityEngine.dll")) &&
                    File.Exists(Path.Combine(gameDir, "BepInEx", "core", "BepInEx.dll")))
                {
                    pluginArgs.Add("-p:GameDir=" + gameDir);
                }
                else
                {
                    Program.Check(false,
                        "plugin compiles in Release (no game DLLs and no offline references under tools/refs; " +
                        "run bash tools/refs/fetch-lib.sh or set LIFTOFF_GAME_DIR to the game folder)");
                    pluginArgs = null;
                }
            }

            if (pluginArgs != null)
            {
                var plugin = Build(dotnet, root, pluginArgs, "build-plugin.txt");
                Program.Check(plugin.Ok,
                    "plugin compiles in Release" + (plugin.Detail.Length > 0 ? " (" + plugin.Detail + ")" : string.Empty));
            }

            var appArgs = new List<string>
            {
                "build", Path.Combine(root, "app", "LiftoffLyricsControl", "LiftoffLyricsControl.csproj"),
                "-c", "Release", "--nologo", "-v:minimal"
            };
            var app = Build(dotnet, root, appArgs, "build-app.txt");
            Program.Check(app.Ok,
                "companion app compiles in Release" + (app.Detail.Length > 0 ? " (" + app.Detail + ")" : string.Empty));
        }

        private static string FindDotnet()
        {
            var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            if (!string.IsNullOrEmpty(host) && File.Exists(host))
            {
                return host;
            }

            var process = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(process) &&
                Path.GetFileNameWithoutExtension(process).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            {
                return process;
            }

            var root = Environment.GetEnvironmentVariable("DOTNET_ROOT");
            if (!string.IsNullOrEmpty(root))
            {
                var candidate = Path.Combine(root, "dotnet");
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                candidate = Path.Combine(root, "dotnet.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return "dotnet";
        }

        private sealed class BuildResult
        {
            public bool Ok;
            public string Detail = string.Empty;
        }

        private static BuildResult Build(string dotnet, string root, List<string> args, string logName)
        {
            var result = new BuildResult();
            var info = new ProcessStartInfo
            {
                FileName = dotnet,
                WorkingDirectory = root,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            for (var i = 0; i < args.Count; i++)
            {
                info.ArgumentList.Add(args[i]);
            }

            var output = new StringBuilder();
            try
            {
                using (var process = Process.Start(info))
                {
                    if (process == null)
                    {
                        result.Detail = "dotnet could not start";
                        return result;
                    }

                    var stdout = process.StandardOutput.ReadToEndAsync();
                    var stderr = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(180000))
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch
                        {
                        }

                        result.Detail = "timed out";
                        return result;
                    }

                    output.Append(stdout.Result);
                    output.Append(stderr.Result);
                    result.Ok = process.ExitCode == 0;
                    if (!result.Ok)
                    {
                        var errors = new List<string>();
                        var lines = output.ToString().Replace("\r\n", "\n").Split('\n');
                        for (var i = 0; i < lines.Length; i++)
                        {
                            if (lines[i].IndexOf(": error ", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                errors.Add(lines[i].Trim());
                                if (errors.Count == 3)
                                {
                                    break;
                                }
                            }
                        }

                        result.Detail = "exit " + process.ExitCode +
                            (errors.Count > 0
                                ? ": " + string.Join(" | ", errors.ToArray())
                                : " (see testout/" + logName + ")");
                    }
                }
            }
            catch (Exception exception)
            {
                result.Ok = false;
                result.Detail = "could not run dotnet: " + exception.Message;
            }

            try
            {
                Directory.CreateDirectory("testout");
                File.WriteAllText(Path.Combine("testout", logName), output.ToString());
            }
            catch
            {
            }

            return result;
        }
    }
}
