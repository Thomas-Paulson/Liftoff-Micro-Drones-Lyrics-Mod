using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.SourceCheck
{
    /// <summary>
    /// The proof he can run without the game. It reads the Windows media session, falls
    /// back to the browser or player window title, and prints one line per second: the
    /// player app, the title, the artist, the position, the route used, the matched lyric
    /// file and the fit. It stops by itself after 30 seconds and writes sourcecheck.txt.
    ///
    /// Usage: SourceCheck.exe [--seconds N] [--lyrics folder] [--songs folder] [--out file] [--offline]
    /// </summary>
    internal static class Program
    {
        private const string Version = "1.161.88";

        private static int Main(string[] args)
        {
            var seconds = 30;
            var online = true;
            var exeFolder = AppDomain.CurrentDomain.BaseDirectory;
            // Run from the game root: use the mod's own Lyrics and Songs folders.
            var pluginFolder = Path.Combine(exeFolder, "BepInEx", "plugins", "LiftoffLyrics");
            var dataFolder = Directory.Exists(pluginFolder) ? pluginFolder : exeFolder;
            var lyricsFolder = Path.Combine(dataFolder, "lyrics");
            var songsFolder = lyricsFolder;
            var outFile = Path.Combine(exeFolder, "sourcecheck.txt");

            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                if (arg == "--offline")
                {
                    online = false;
                }
                else if (arg == "--seconds" && i + 1 < args.Length)
                {
                    int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds);
                }
                else if (arg == "--lyrics" && i + 1 < args.Length)
                {
                    lyricsFolder = args[++i];
                }
                else if (arg == "--songs" && i + 1 < args.Length)
                {
                    songsFolder = args[++i];
                }
                else if (arg == "--out" && i + 1 < args.Length)
                {
                    outFile = args[++i];
                }
            }

            if (seconds < 1)
            {
                seconds = 30;
            }

            var log = new List<string>(seconds + 20);
            Action<string> say = delegate(string text)
            {
                Console.WriteLine(text);
                log.Add(text);
            };

            say("Liftoff Lyrics SourceCheck " + Version + " - what the mod sees, without the game");
            say("Routes in order: 1. local media player position   2. Windows media session (WinRT) and window title   3. local file in Music   4. Steam music setting   (manual keys work with all)");
            say("Audio tap: skipped. Windows loopback capture is heavy and mixes the game's own sound with the music.");
            say("Lyrics folder: " + lyricsFolder);
            say("Lookup cache:  " + songsFolder);
            say("Play a song now on YouTube, YouTube Music, Spotify or VLC. This runs for " + seconds + " s.");

            var media = new WinRtMedia();
            var opened = media.Open();
            say(opened
                ? "Media session: open."
                : "Media session: NOT AVAILABLE - " + media.Problem + ". Window titles will be tried.");
            say(string.Empty);

            var lookup = new LyricLookup(lyricsFolder, songsFolder, online);
            var unix0 = UnixTime.Now();
            var withSong = 0;
            var sessionSeconds = 0;
            var windowSeconds = 0;
            var noneSeconds = 0;
            var lastTitle = string.Empty;
            var lastKey = string.Empty;
            var lastFile = string.Empty;
            var lastFit = string.Empty;
            var lastDetail = string.Empty;

            for (var i = 0; i < seconds; i++)
            {
                var started = DateTime.UtcNow;
                var unix = UnixTime.Now();
                var reading = media.Read(unix);
                if (!reading.HasTitle)
                {
                    var window = WindowTitles.Read(unix);
                    if (window.HasTitle)
                    {
                        reading = window;
                    }
                }

                if (reading.HasTitle)
                {
                    withSong++;
                    if (reading.Route == SourceRoute.MediaSession)
                    {
                        sessionSeconds++;
                    }
                    else
                    {
                        windowSeconds++;
                    }

                    var key = TitleClean.Key(reading.Artist, reading.Title);
                    if (key != lastKey)
                    {
                        lastKey = key;
                        lastFile = string.Empty;
                        lastFit = string.Empty;
                        lastDetail = string.Empty;
                    }

                    lookup.Begin(reading.Artist, reading.Title, reading.Duration);
                    lastTitle = (reading.Artist.Length > 0 ? reading.Artist + " - " : string.Empty) + reading.Title;
                }
                else
                {
                    noneSeconds++;
                }

                var file = lookup.File;
                var fit = reading.HasTitle ? lookup.Fit : "no song playing";
                if (reading.HasTitle)
                {
                    lastFit = fit;
                    if (file.Length > 0)
                    {
                        lastFile = file;
                        lastDetail = lookup.Detail;
                    }
                }

                var line = "[" + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) +
                           " +" + (unix - unix0).ToString("0.0", CultureInfo.InvariantCulture) + " s] " +
                           SourceReport.Line(reading, file, fit);
                say(line);

                var spent = (int)(DateTime.UtcNow - started).TotalMilliseconds;
                if (spent < 1000)
                {
                    Thread.Sleep(1000 - spent);
                }
            }

            say(string.Empty);
            say("Summary");
            say("Seconds with a song: " + withSong + " of " + seconds +
                " (media session " + sessionSeconds + ", window title " + windowSeconds + ", none " + noneSeconds + ")");
            say("Last song: " + (lastTitle.Length > 0 ? lastTitle : "(none)"));
            say("Lyric file: " + (lastFile.Length > 0 ? lastFile : "(none)"));
            say("Fit: " + (lastFit.Length > 0 ? lastFit : "(none)"));
            if (lastDetail.Length > 0)
            {
                say("Where the words came from: " + lastDetail);
            }

            int exit;
            if (withSong == 0)
            {
                say("Result: FAIL - no player reported a song. Check that the song is playing in the browser or Spotify, not paused.");
                exit = 2;
            }
            else if (lastFile.Length == 0)
            {
                say("Result: FAIL - the player and the song were read, but no lyric set fit. The words would stay off.");
                exit = 1;
            }
            else
            {
                say("Result: PASS - the player, the song and a fitting lyric file were read.");
                exit = 0;
            }

            try
            {
                var folder = Path.GetDirectoryName(outFile);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                // 1.122.0: write a flushed temp file and swap it in, so a stopped run never
                // leaves a half-written sourcecheck.txt without a Result line.
                var temp = outFile + ".tmp";
                var bytes = new UTF8Encoding(false).GetBytes(string.Join("\r\n", log.ToArray()) + "\r\n");
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (!File.Exists(outFile))
                {
                    File.Move(temp, outFile);
                }
                else
                {
                    try
                    {
                        File.Replace(temp, outFile, null);
                    }
                    catch (Exception)
                    {
                        File.Copy(temp, outFile, true);
                        try { File.Delete(temp); } catch (Exception) { }
                    }
                }

                Console.WriteLine("Saved: " + outFile);
            }
            catch (Exception exception)
            {
                Console.WriteLine("Could not save " + outFile + ": " + exception.Message);
                exit = exit == 0 ? 4 : exit;
            }

            Console.WriteLine("Send sourcecheck.txt to show which route read the song.");
            return exit;
        }
    }
}
