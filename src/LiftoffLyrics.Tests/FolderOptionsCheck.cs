using System;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.66.0 folder checks: a custom song folder, a custom lyric folder, both folders set
    /// to the same place, lyrics beside the songs, and an installer that keeps existing songs.
    /// </summary>
    internal static class FolderOptionsCheck
    {
        public static void Run()
        {
            Program.Section("folders 1.66: custom song and lyric folders, one folder, safe install");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.66.0 folder numbers");
            var root = Path.Combine(Path.GetTempPath(), "liftoff-folders-" + Guid.NewGuid().ToString("N"));
            var plugin = Path.Combine(root, "plugins", "LiftoffLyrics");
            Directory.CreateDirectory(plugin);
            try
            {
                Program.Check(FolderRules.DefaultSongFolder == "Music" &&
                              FolderRules.DefaultLyricsFolder == "lyrics",
                    "the shipped folders stay Music for songs and lyrics for words");

                Program.Check(string.Equals(FolderRules.Clean("", "Music"), "Music", StringComparison.Ordinal),
                    "an empty song folder falls back to Music");
                Program.Check(string.Equals(FolderRules.Clean("   ", "lyrics"), "lyrics", StringComparison.Ordinal),
                    "a blank lyric folder falls back to lyrics");
                Program.Check(string.Equals(FolderRules.Clean("  my songs  ", "Music"), "my songs", StringComparison.Ordinal),
                    "a folder value is trimmed");
                var quoted = FolderRules.Clean("\"D:\\My Songs\"", "Music");
                Program.Check(string.Equals(quoted, "D:\\My Songs", StringComparison.Ordinal),
                    "quotes around a pasted folder path are removed, got '" + quoted + "'");

                var defaultSong = FolderRules.Resolve(plugin, "", "Music");
                var defaultLyrics = FolderRules.Resolve(plugin, "lyrics", "lyrics");
                Program.Check(FolderRules.Same(defaultSong, Path.Combine(plugin, "Music")),
                    "the default song folder is Music under the plugin folder");
                Program.Check(FolderRules.Same(defaultLyrics, Path.Combine(plugin, "lyrics")),
                    "the default lyric folder is lyrics under the plugin folder");

                var customSong = FolderRules.Resolve(plugin, "my songs", "Music");
                var customLyrics = FolderRules.Resolve(plugin, Path.Combine(root, "words"), "lyrics");
                Program.Check(FolderRules.Same(customSong, Path.Combine(plugin, "my songs")),
                    "a relative custom song folder sits under the plugin folder");
                Program.Check(FolderRules.Same(customLyrics, Path.Combine(root, "words")),
                    "a full custom lyric folder path is used as given");
                Program.Check(!FolderRules.Same(customSong, customLyrics),
                    "two different folder paths stay separate");

                var shared = FolderRules.Resolve(plugin, "music-and-words", "Music");
                var sharedAgain = FolderRules.Resolve(plugin, "music-and-words", "lyrics");
                Program.Check(FolderRules.Same(shared, sharedAgain),
                    "setting both folders to the same value gives one folder for songs and lyrics");
                Program.Check(FolderRules.Same(FolderRules.ResolveCache(plugin, "lyrics", customLyrics), customLyrics) &&
                              FolderRules.Same(FolderRules.ResolveCache(plugin, "Cache", shared), shared) &&
                              FolderRules.Same(FolderRules.ResolveCache(plugin, "my-cache", customLyrics),
                                  Path.Combine(plugin, "my-cache")),
                    "the lookup cache follows the lyrics folder by default and still accepts its own folder");

                var sharedFolder = Path.Combine(root, "shared");
                var separateLyrics = Path.Combine(root, "lyrics");
                var separateSongs = Path.Combine(root, "songs");
                Directory.CreateDirectory(sharedFolder);
                Directory.CreateDirectory(separateLyrics);
                Directory.CreateDirectory(separateSongs);
                File.WriteAllText(Path.Combine(sharedFolder, "Artist - One.mp3"), "song");
                File.WriteAllText(Path.Combine(sharedFolder, "Artist - One.lrc"), "[00:01.00]one line\n");
                File.WriteAllText(Path.Combine(separateLyrics, "Artist - Two.lrc"), "[00:01.00]two line\n");
                File.WriteAllText(Path.Combine(separateSongs, "Artist - Three.mp3"), "song");
                File.WriteAllText(Path.Combine(separateSongs, "Artist - Three.lrc"), "[00:01.00]three line\n");

                var one = new LyricLibrary(sharedFolder, sharedFolder);
                var oneFiles = one.Refresh();
                Program.Check(oneFiles.Count == 1, "one shared folder is scanned once, got " + oneFiles.Count);
                Program.Check(one.Match("Artist", "One") != null,
                    "a lyric file beside its song in the shared folder is found");

                var two = new LyricLibrary(separateLyrics, separateSongs);
                var twoFiles = two.Refresh();
                Program.Check(twoFiles.Count == 2,
                    "the lyric folder and the song folder are both scanned, got " + twoFiles.Count);
                Program.Check(two.Match("Artist", "Two") != null && two.Match("Artist", "Three") != null,
                    "lyrics in the lyric folder and lyrics beside the song are both found");

                var settings = Read("src/LiftoffLyrics/Settings.cs");
                var check = Read("src/LiftoffLyrics/SettingsCheck.cs");
                var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
                var finder = Read("src/LiftoffLyrics/SongFinder.cs");
                var music = Read("src/LiftoffLyrics/LocalMusic.cs");
                var library = Read("src/LiftoffLyrics.Core/LyricLibrary.cs");
                Program.Check(settings.Contains("SongFolder = config.Bind(files, \"Song folder\"") &&
                              settings.Contains("SongFolderPath") &&
                              settings.Contains("ResolveFolders()") &&
                              settings.Contains("FolderRules.ResolveCache"),
                    "the settings file has a Song folder and resolves song, lyric and cache paths");
                Program.Check(check.Contains("FolderRules.Clean(settings.SongFolder") &&
                              check.Contains("FolderRules.Clean(settings.LyricsFolder") &&
                              check.Contains("settings.ResolveFolders()"),
                    "the start-up check puts a bad folder back to its default and resolves the paths again");
                Program.Check(runtime.Contains("new LyricLibrary(_settings.LyricsFolderPath, _settings.SongFolderPath)") &&
                              runtime.Contains("new LocalMusic(this, _settings.SongFolderPath, _log)") &&
                              runtime.Contains("new SongFinder(this, _settings.SongFolderPath, _log)"),
                    "the runtime passes the song and lyric folders to music, the picker and the lyric library");
                Program.Check(!finder.Contains("Path.Combine(folder, LocalMusic.FolderName)") &&
                              finder.Contains("_folder = songFolder") &&
                              music.Contains("_folder = folder ?? string.Empty") &&
                              library.Contains("public LyricLibrary(string folder, string extraFolder)"),
                    "Song Finder and LocalMusic use the custom song folder and the library scans both folders");

                var install = Read("Install.ps1");
                Program.Check(install.Contains("\"START-HERE.txt\", \"README.md\", \"SETTINGS.md\", \"QUICKSTART.md\"") && !install.Contains("READY_TO_TEST.md") && !install.Contains("TEST-SHEET.md") && !install.Contains("REPORT.md") && !install.Contains("USAGE.md") &&
                              install.Contains("$musicRel") && install.Contains("$existingMusic") &&
                              install.Contains("$existingLyrics.Count -eq 0 -and $existingMusic.Count -eq 0") &&
                              install.Contains("Write-Pass \"User files\""),
                    "the installer keeps existing songs and lyrics and adds the sample only to an empty setup");
                Program.Check(!install.Contains("Remove-Item -LiteralPath $musicDir") &&
                              !install.Contains("Remove-Item -LiteralPath $lyricsDir"),
                    "the installer never removes the song or lyric folder");
                report.AppendLine("defaults: " + FolderRules.DefaultSongFolder + " / " +
                                  FolderRules.DefaultLyricsFolder + "; shared folder lyrics found: " +
                                  (one.Match("Artist", "One") != null ? "yes" : "no") +
                                  "; separate folders lyrics found: " +
                                  (twoFiles.Count == 2 ? "yes" : "no") +
                                  "; install keeps songs and lyrics: yes");
                File.WriteAllText(Path.Combine("testout", "folder-options.txt"), report.ToString());
            }
            finally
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
        }

        private static string Read(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
