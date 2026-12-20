using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Hard caps for one long session. Every count must stay at or below these.</summary>
    public static class SessionCaps
    {
        public const int MaxMeshes = 1024;
        public const int MaxMaterials = 512;
        public const int MaxTextures = 32;
        public const int MaxGameObjects = 256;
        public const int MaxPredictionCells = PredictionCache.MaxCells;
        public const int MaxQueuedWords = WordQueue.MaxQueuedWords;
        public const int MaxPatches = 26;
        public const int MaxFontEntries = 48;

        public static string Describe()
        {
            return "meshes<=" + MaxMeshes +
                   ", materials<=" + MaxMaterials +
                   ", textures<=" + MaxTextures +
                   ", game objects<=" + MaxGameObjects +
                   ", prediction cells<=" + MaxPredictionCells +
                   ", queued words<=" + MaxQueuedWords;
        }
    }

    /// <summary>The six counts tracked through the fake long session.</summary>
    public struct SessionCounts
    {
        public int Meshes;
        public int Materials;
        public int Textures;
        public int GameObjects;
        public int PredictionCells;
        public int QueuedWords;

        public bool WithinCaps
        {
            get
            {
                return Meshes <= SessionCaps.MaxMeshes &&
                       Materials <= SessionCaps.MaxMaterials &&
                       Textures <= SessionCaps.MaxTextures &&
                       GameObjects <= SessionCaps.MaxGameObjects &&
                       PredictionCells <= SessionCaps.MaxPredictionCells &&
                       QueuedWords <= SessionCaps.MaxQueuedWords;
            }
        }

        public int[] Values
        {
            get { return new[] { Meshes, Materials, Textures, GameObjects, PredictionCells, QueuedWords }; }
        }

        public override string ToString()
        {
            return "meshes=" + Meshes +
                   ", materials=" + Materials +
                   ", textures=" + Textures +
                   ", game objects=" + GameObjects +
                   ", prediction cells=" + PredictionCells +
                   ", queued words=" + QueuedWords;
        }
    }

    /// <summary>Result of the fake long session, including every event and the cap verdict.</summary>
    public sealed class LongSessionResult
    {
        public int Fps;
        public int Frames;
        public double Seconds;
        public SessionCounts Start;
        public SessionCounts AtFiveMinutes;
        public SessionCounts AtTwoHours;
        public SessionCounts Peak;
        public SessionCounts EndOfRun;
        public SessionCounts EndAfterShutdown;
        public readonly List<string> Events = new List<string>();
        public readonly List<string> Violations = new List<string>();

        public bool Passed
        {
            get
            {
                return Violations.Count == 0 &&
                       Start.WithinCaps && AtFiveMinutes.WithinCaps && AtTwoHours.WithinCaps &&
                       Peak.WithinCaps && EndOfRun.WithinCaps && EndAfterShutdown.WithinCaps &&
                       EndAfterShutdown.Meshes == 0 &&
                       EndAfterShutdown.Materials == 0 &&
                       EndAfterShutdown.Textures == 0 &&
                       EndAfterShutdown.GameObjects == 0 &&
                       EndAfterShutdown.PredictionCells == 0 &&
                       EndAfterShutdown.QueuedWords == 0;
            }
        }

        public string ToText()
        {
            var text = new StringBuilder();
            text.AppendLine("Liftoff Lyrics 1.63.0 long session check");
            text.AppendLine("Caps: " + SessionCaps.Describe());
            text.AppendLine("Session: " + Seconds.ToString("0", CultureInfo.InvariantCulture) + " s at " + Fps +
                            " fps (" + Frames + " frames)");
            text.AppendLine("Start: " + Start);
            text.AppendLine("At 5 minutes: " + AtFiveMinutes);
            text.AppendLine("At 2 hours: " + AtTwoHours);
            text.AppendLine("Peak: " + Peak);
            text.AppendLine("End of run: " + EndOfRun);
            text.AppendLine("End after shutdown: " + EndAfterShutdown);
            for (var i = 0; i < Events.Count; i++)
            {
                text.AppendLine("Event: " + Events[i]);
            }

            for (var i = 0; i < Violations.Count; i++)
            {
                text.AppendLine("Violation: " + Violations[i]);
            }

            text.AppendLine("Result: " + (Passed ? "PASS" : "FAIL"));
            return text.ToString();
        }
    }

    /// <summary>
    /// A deterministic fake 2 hour session at 90 frames per second. It uses the real
    /// PredictionEngine, WordQueue, WordWindow and SongPickerState, and a small resource
    /// ledger with the same pool caps as SurfacePainter and NeonWorkshop. It fires a mid-line
    /// song change, a map change, two seeks and a picker open and close, then a full shutdown.
    /// </summary>
    public static class LongSessionSimulator
    {
        private sealed class Ledger
        {
            public int Meshes;
            public int Materials;
            public int Textures;
            public int GameObjects;
            public int FontEntries;
            public readonly HashSet<string> SeenFontWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public int PatchPool;
            public int ActivePatches;

            public Ledger()
            {
                // Patch pool matches SurfacePainter: MaxSurfaces + 2 spares. Each patch has
                // two neon signs, each with 5 mesh parts and 4 materials.
                PatchPool = SessionCaps.MaxPatches;
                Meshes += PatchPool * 10;
                Materials += PatchPool * 8;

                // Glyph atlas and halo texture.
                Textures = 2;

                // One holder, plus one root and two sign roots for each patch in the pool.
                GameObjects = PatchPool * 3 + 1;
            }

            public void WarmFont(int entries)
            {
                for (var i = 0; i < entries; i++)
                {
                    NoteFontWord("warm" + i);
                }
            }

            public void NoteFontWord(string word)
            {
                if (string.IsNullOrEmpty(word) || FontEntries >= SessionCaps.MaxFontEntries)
                {
                    return;
                }

                if (!SeenFontWords.Add(word))
                {
                    return;
                }

                FontEntries++;
                Meshes += 5;
                Materials += 3;
            }

            public void PlaceWord(string word)
            {
                if (ActivePatches < SessionCaps.MaxPatches && PatchPool > 0)
                {
                    PatchPool--;
                    ActivePatches++;
                }

                NoteFontWord(word);
                Textures = 2 + (ActivePatches > 0 ? 1 : 0);
            }

            public void ClearPlaced()
            {
                PatchPool = SessionCaps.MaxPatches;
                ActivePatches = 0;
                Textures = 2;
                GameObjects = SessionCaps.MaxPatches * 3 + 1;
            }

            public void Shutdown()
            {
                PatchPool = 0;
                ActivePatches = 0;
                FontEntries = 0;
                SeenFontWords.Clear();
                Meshes = 0;
                Materials = 0;
                Textures = 0;
                GameObjects = 0;
            }

            public SessionCounts Counts(int predictionCells, int queuedWords)
            {
                return new SessionCounts
                {
                    Meshes = Meshes,
                    Materials = Materials,
                    Textures = Textures,
                    GameObjects = GameObjects,
                    PredictionCells = predictionCells,
                    QueuedWords = queuedWords
                };
            }
        }

        public static LongSessionResult Run(string cacheFolder)
        {
            var result = new LongSessionResult();
            const int fps = 90;
            const double totalSeconds = 7200.0;
            const double dt = 1.0 / fps;
            var frames = (int)Math.Round(totalSeconds * fps);
            result.Fps = fps;
            result.Frames = frames;
            result.Seconds = totalSeconds;

            if (string.IsNullOrEmpty(cacheFolder))
            {
                cacheFolder = Path.Combine("testout", "long-session-cache");
            }

            if (Directory.Exists(cacheFolder))
            {
                Directory.Delete(cacheFolder, true);
            }

            Directory.CreateDirectory(cacheFolder);

            var currentTrack = MakeTrack("Session Song 1", 2100);
            var songName = "session-1";
            var mapName = "map-a";

            var engine = new PredictionEngine();
            engine.Configure(true, 0.60, cacheFolder);
            engine.Open(songName, mapName);

            var queue = new WordQueue();
            var window = new WordWindow();
            window.Reset(12, 1.2);
            var picker = new SongPickerState();
            picker.SetCatalog(MakeCatalog(60));

            var ledger = new Ledger();
            ledger.WarmFont(6);

            var lineIndex = 0;
            var songTime = 0.0;
            var songsPlayed = 1;
            double songChangeAt = 330.0;
            double mapChangeAt = 2700.0;
            double seekOneAt = 3600.0;
            double seekTwoAt = 5400.0;
            double pickerOpenOneAt = 4200.0;
            double pickerCloseOneAt = 4230.0;
            double pickerOpenTwoAt = 6200.0;
            double pickerCloseTwoAt = 6230.0;
            var mapChanged = false;
            var fiveMinutesDone = false;
            var seekOneDone = false;
            var seekTwoDone = false;
            var pickerOneOpen = false;
            var pickerOneClosed = false;
            var pickerTwoOpen = false;
            var pickerTwoClosed = false;
            var pickerOpen = false;
            var wordInLine = 0;
            var wordOrdinal = 0;
            var activeLabels = new List<string>();
            double frameTime = 0.0;

            Action resetLine = () =>
            {
                lineIndex = Math.Max(0, Math.Min(currentTrack.Count - 1, (int)Math.Floor(songTime / 4.0)));
                queue.Reset(currentTrack.BuildWindow(lineIndex, 2));
                wordInLine = 0;
                wordOrdinal = 0;
            };

            Func<int, int, bool> clearPlaced = (cells, queued) =>
            {
                // No old word, queue entry or ghost may survive a cut.
                activeLabels.Clear();
                window.Reset(12, 1.2);
                ledger.ClearPlaced();
                wordOrdinal = 0;
                queue.Reset(null);
                if (window.Count != 0 || queue.Count != 0 || activeLabels.Count != 0)
                {
                    result.Violations.Add("placed words, window or queue did not clear at " +
                                          songTime.ToString("0.0", CultureInfo.InvariantCulture));
                    return false;
                }

                return true;
            };

            Func<string, string, bool> placeNextWord = (labelPrefix, forceWord) =>
            {
                if (lineIndex < 0 || lineIndex >= currentTrack.Count)
                {
                    return true;
                }

                var line = currentTrack.Lines[lineIndex];
                if (wordInLine >= line.Words.Length)
                {
                    return true;
                }

                var word = forceWord ?? line.Words[wordInLine];
                var key = ((long)lineIndex << 20) + wordInLine + 1;
                if (window.Add(wordOrdinal, key, songTime, null))
                {
                    ledger.PlaceWord(labelPrefix + ":" + word);
                    activeLabels.Add(labelPrefix + ":" + word);
                    queue.Advance(1);
                    wordInLine++;
                    wordOrdinal++;
                }

                window.Update(songTime);
                return true;
            };

            // A simple repeated route through a few cells, so cells stay bounded.
            Action samplePose = () =>
            {
                var pos = new Vec3(0.5 + 20.0 * Math.Sin(frameTime * 0.02),
                    1.7 + 0.4 * Math.Sin(frameTime * 0.05),
                    0.5 + 20.0 * Math.Cos(frameTime * 0.02));
                var yaw = 30.0 * Math.Sin(frameTime * 0.11);
                var radians = yaw * Math.PI / 180.0;
                var forward = new Vec3(Math.Sin(radians), 0.0, Math.Cos(radians));
                engine.Sample(frameTime, pos, forward, Vec3.Up);
            };

            samplePose();

            // Warm-up: first line at time 0, a couple of placed words so start counts are real.
            resetLine();
            placeNextWord(songName, null);
            placeNextWord(songName, null);
            window.Update(songTime);
            samplePose();

            result.Start = ledger.Counts(engine.Cache.CellCount, queue.Remaining);
            var peak = result.Start;
            if (!result.Start.WithinCaps)
            {
                result.Violations.Add("start counts over cap: " + result.Start);
            }

            var previousLine = lineIndex;
            var lastCounts = result.Start;
            for (var frame = 0; frame < frames; frame++)
            {
                frameTime = frame * dt;
                if (!pickerOpen)
                {
                    songTime += dt;
                }

                // Real prediction sample twice a second, like the plugin.
                if (frame % 45 == 0)
                {
                    samplePose();
                }

                if (songsPlayed < 20 && frameTime >= songChangeAt)
                {
                    songsPlayed++;
                    songChangeAt += 330.0;
                    // Mid-line song change: clear the old line, its queue and every placed word.
                    clearPlaced(engine.Cache.CellCount, queue.Remaining);
                    engine.Save();
                    engine.Forget();
                    songName = "session-" + songsPlayed;
                    currentTrack = MakeTrack("Session Song " + songsPlayed, 2100);
                    mapName = "map-a";
                    engine.Open(songName, mapName);
                    songTime = 42.0;
                    resetLine();
                    placeNextWord(songName, null);
                    window.Update(songTime);
                    result.Events.Add("song change at " + frameTime.ToString("0.0", CultureInfo.InvariantCulture) +
                                      " s to Session Song " + songsPlayed + " at 42.0 s: " +
                                      ledger.Counts(engine.Cache.CellCount, queue.Remaining) +
                                      ", old words cleared=" + (activeLabels.Count == 1));
                }

                if (!mapChanged && frameTime >= mapChangeAt)
                {
                    mapChanged = true;
                    // Map change: save old map cache, forget every old-map cell, load the new
                    // per-song per-map file, clear placed words and rebuild the current line.
                    clearPlaced(engine.Cache.CellCount, queue.Remaining);
                    engine.Save();
                    engine.Forget();
                    mapName = "map-b";
                    engine.Open(songName, mapName);
                    engine.ResetPose();
                    resetLine();
                    placeNextWord(songName, null);
                    window.Update(songTime);
                    result.Events.Add("map change at " + frameTime.ToString("0.0", CultureInfo.InvariantCulture) +
                                      " s to map-b: " + ledger.Counts(engine.Cache.CellCount, queue.Remaining) +
                                      ", cache=" + Path.GetFileName(engine.FilePath));
                }

                if (!seekOneDone && frameTime >= seekOneAt)
                {
                    seekOneDone = true;
                    clearPlaced(engine.Cache.CellCount, queue.Remaining);
                    songTime = 212.0;
                    resetLine();
                    placeNextWord(songName, null);
                    window.Update(songTime);
                    result.Events.Add("seek 1 at " + frameTime.ToString("0.0", CultureInfo.InvariantCulture) +
                                      " s to 212.0 s: " + ledger.Counts(engine.Cache.CellCount, queue.Remaining) +
                                      ", due line=" + lineIndex);
                }

                if (!pickerOneOpen && frameTime >= pickerOpenOneAt)
                {
                    pickerOneOpen = true;
                    pickerOpen = true;
                    picker.OpenPicker();
                    result.Events.Add("picker open 1 at " + frameTime.ToString("0.0", CultureInfo.InvariantCulture) +
                                      " s: " + ledger.Counts(engine.Cache.CellCount, queue.Remaining) +
                                      ", visible=" + picker.VisibleCount);
                }

                if (!pickerOneClosed && frameTime >= pickerCloseOneAt)
                {
                    pickerOneClosed = true;
                    picker.Close();
                    pickerOpen = false;
                    result.Events.Add("picker close 1 at " + frameTime.ToString("0.0", CultureInfo.InvariantCulture) +
                                      " s: " + ledger.Counts(engine.Cache.CellCount, queue.Remaining));
                }

                if (!seekTwoDone && frameTime >= seekTwoAt)
                {
                    seekTwoDone = true;
                    clearPlaced(engine.Cache.CellCount, queue.Remaining);
                    songTime = 512.0;
                    resetLine();
                    placeNextWord(songName, null);
                    window.Update(songTime);
                    result.Events.Add("seek 2 at " + frameTime.ToString("0.0", CultureInfo.InvariantCulture) +
                                      " s to 512.0 s: " + ledger.Counts(engine.Cache.CellCount, queue.Remaining) +
                                      ", due line=" + lineIndex);
                }

                if (!pickerTwoOpen && frameTime >= pickerOpenTwoAt)
                {
                    pickerTwoOpen = true;
                    pickerOpen = true;
                    picker.OpenPicker();
                    result.Events.Add("picker open 2 at " + frameTime.ToString("0.0", CultureInfo.InvariantCulture) +
                                      " s: " + ledger.Counts(engine.Cache.CellCount, queue.Remaining));
                }

                if (!pickerTwoClosed && frameTime >= pickerCloseTwoAt)
                {
                    pickerTwoClosed = true;
                    picker.Close();
                    pickerOpen = false;
                    result.Events.Add("picker close 2 at " + frameTime.ToString("0.0", CultureInfo.InvariantCulture) +
                                      " s: " + ledger.Counts(engine.Cache.CellCount, queue.Remaining));
                }

                if (pickerOpen)
                {
                    picker.Tick(dt);
                }

                if (!pickerOpen)
                {
                    lineIndex = Math.Max(0, Math.Min(currentTrack.Count - 1, (int)Math.Floor(songTime / 4.0)));
                    if (lineIndex != previousLine)
                    {
                        previousLine = lineIndex;
                        queue.Reset(currentTrack.BuildWindow(lineIndex, 2));
                        wordInLine = 0;
                    }

                    // Place a word about twice a second, and advance the real word window.
                    if (frame % 45 == 22)
                    {
                        placeNextWord(songName, null);
                    }
                }

                // Track the highest counts at every frame, not only at events.
                var counts = ledger.Counts(engine.Cache.CellCount, queue.Remaining);
                lastCounts = counts;
                if (!fiveMinutesDone && frameTime >= 300.0)
                {
                    fiveMinutesDone = true;
                    result.AtFiveMinutes = counts;
                    result.Events.Add("5 min counts at " + frameTime.ToString("0.0", CultureInfo.InvariantCulture) +
                                      " s: " + counts);
                }

                if (counts.Meshes > peak.Meshes) peak.Meshes = counts.Meshes;
                if (counts.Materials > peak.Materials) peak.Materials = counts.Materials;
                if (counts.Textures > peak.Textures) peak.Textures = counts.Textures;
                if (counts.GameObjects > peak.GameObjects) peak.GameObjects = counts.GameObjects;
                if (counts.PredictionCells > peak.PredictionCells) peak.PredictionCells = counts.PredictionCells;
                if (counts.QueuedWords > peak.QueuedWords) peak.QueuedWords = counts.QueuedWords;
                if (!counts.WithinCaps)
                {
                    result.Violations.Add("over cap at frame " + frame +
                                          " (" + frameTime.ToString("0.0", CultureInfo.InvariantCulture) + " s): " + counts);
                    if (result.Violations.Count > 8)
                    {
                        break;
                    }
                }
            }

            result.Peak = peak;
            result.AtTwoHours = lastCounts;
            result.Events.Add("2 hour counts at " + totalSeconds.ToString("0.0", CultureInfo.InvariantCulture) +
                              " s: " + result.AtTwoHours);
            if (result.AtFiveMinutes.Meshes != result.AtTwoHours.Meshes ||
                result.AtFiveMinutes.Materials != result.AtTwoHours.Materials ||
                result.AtFiveMinutes.Textures != result.AtTwoHours.Textures ||
                result.AtFiveMinutes.GameObjects != result.AtTwoHours.GameObjects)
            {
                result.Violations.Add("counts grew between 5 minutes and 2 hours: 5 min " +
                                      result.AtFiveMinutes + ", 2 h " + result.AtTwoHours);
            }

            // At the end of the run, save the cache first (startup/shutdown rule).
            clearPlaced(engine.Cache.CellCount, queue.Remaining);
            engine.Save();
            var savedPath = engine.FilePath;
            var savedExists = !string.IsNullOrEmpty(savedPath) && File.Exists(savedPath);
            result.EndOfRun = ledger.Counts(engine.Cache.CellCount, queue.Remaining);
            result.Events.Add("end of run at " + totalSeconds.ToString("0.0", CultureInfo.InvariantCulture) +
                              " s: " + result.EndOfRun + ", cache saved=" + savedExists);

            if (!savedExists)
            {
                result.Violations.Add("prediction cache was not saved at shutdown");
            }

            if (!result.EndOfRun.WithinCaps)
            {
                result.Violations.Add("end of run counts over cap: " + result.EndOfRun);
            }

            // Full shutdown: release the scenes, forget the map view and empty every pool.
            engine.Forget();
            ledger.Shutdown();
            result.EndAfterShutdown = ledger.Counts(engine.Cache.CellCount, queue.Remaining);
            result.Events.Add("shutdown: " + result.EndAfterShutdown);

            if (!result.EndAfterShutdown.WithinCaps)
            {
                result.Violations.Add("shutdown counts over cap: " + result.EndAfterShutdown);
            }

            return result;
        }

        private static LyricTrack MakeTrack(string title, int lineCount)
        {
            var track = new LyricTrack
            {
                Title = title,
                Artist = "Session Artist",
                HasTimings = true,
                FallbackLineSeconds = 4.0
            };
            for (var i = 0; i < lineCount; i++)
            {
                var words = new string[6];
                for (var w = 0; w < words.Length; w++)
                {
                    words[w] = "line" + (i % 40) + "word" + w;
                }

                track.Lines.Add(new TimedLine
                {
                    Index = i,
                    Start = i * 4.0,
                    End = i * 4.0 + 4.0,
                    CueEnd = i * 4.0 + 3.4,
                    CueSpan = 3.0,
                    Text = string.Join(" ", words),
                    Words = words
                });
            }

            return track;
        }

        private static List<SongInfo> MakeCatalog(int count)
        {
            var songs = new List<SongInfo>();
            for (var i = 0; i < count; i++)
            {
                songs.Add(new SongInfo
                {
                    Path = "music/Session Artist - Song " + i + ".ogg",
                    FileName = "Session Artist - Song " + i + ".ogg",
                    Artist = "Session Artist",
                    Title = "Song " + i,
                    LengthSeconds = 240.0
                });
            }

            return songs;
        }
    }
}
