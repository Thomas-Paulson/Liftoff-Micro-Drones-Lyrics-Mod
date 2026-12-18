using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;
using Microsoft.Win32;

namespace LiftoffLyrics.Desktop
{
    /// <summary>
    /// Finds likely Liftoff: Micro Drones game folders from the Steam registry and
    /// libraryfolders.vdf, so the app can find the plugin folder when the exe is copied
    /// somewhere else. Every read is guarded; failures only leave the list short.
    /// </summary>
    internal static class SteamGameFinder
    {
        public static List<string> FindGameRoots()
        {
            var games = new List<string>();
            var steamRoots = new List<string>();
            try
            {
                AddSteamRoot(steamRoots, Environment.GetEnvironmentVariable("ProgramFiles(x86)"));
                AddSteamRoot(steamRoots, Environment.GetEnvironmentVariable("ProgramFiles"));
                ReadSteamRoot(steamRoots, Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath");
                ReadSteamRoot(steamRoots, Registry.CurrentUser, @"Software\Valve\Steam", "InstallPath");
                ReadSteamRoot(steamRoots, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
                ReadSteamRoot(steamRoots, Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");

                foreach (var root in steamRoots)
                {
                    AddLibraryGames(games, root);
                    try
                    {
                        var vdf = Path.Combine(Path.Combine(root, "steamapps"), "libraryfolders.vdf");
                        if (File.Exists(vdf))
                        {
                            var text = File.ReadAllText(vdf);
                            var libraries = ControlAppPaths.ParseLibraryFoldersVdf(text);
                            for (var i = 0; i < libraries.Count; i++)
                            {
                                AddLibraryGames(games, libraries[i]);
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            return games;
        }

        private static void ReadSteamRoot(List<string> roots, RegistryKey hive, string subKey, string valueName)
        {
            try
            {
                using (var key = hive.OpenSubKey(subKey))
                {
                    if (key != null)
                    {
                        AddSteamRoot(roots, key.GetValue(valueName) as string);
                    }
                }
            }
            catch
            {
            }
        }

        private static void AddSteamRoot(List<string> roots, string root)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(root))
                {
                    return;
                }

                var clean = root.Trim().Trim('"');
                if (clean.Length == 0)
                {
                    return;
                }

                var steam = Path.Combine(clean, "Steam");
                if (string.Equals(Path.GetFileName(clean.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                        "Steam", StringComparison.OrdinalIgnoreCase))
                {
                    steam = clean;
                }

                AddUnique(roots, steam);
            }
            catch
            {
            }
        }

        private static void AddLibraryGames(List<string> games, string library)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(library))
                {
                    return;
                }

                var root = library.Trim().Trim('"');
                if (root.Length == 0)
                {
                    return;
                }

                var common = Path.Combine(Path.Combine(root, "steamapps"), "common");
                AddUnique(games, Path.Combine(common, "Liftoff Micro Drones"));
                if (Directory.Exists(common))
                {
                    foreach (var dir in Directory.GetDirectories(common))
                    {
                        var name = Path.GetFileName(dir) ?? string.Empty;
                        if (name.IndexOf("Liftoff", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            name.IndexOf("Micro", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            name.IndexOf("Drones", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            AddUnique(games, dir);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static void AddUnique(List<string> list, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            var clean = value.Trim().Trim('"');
            for (var i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], clean, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            list.Add(clean);
        }
    }
}
