using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.12 checks for remembering good lyric spots per song: cache file round trip,
    /// same song, other song, changed map, corrupt and missing files, the song cap, no
    /// file access while the feature is off, safe validation, full placement parity with
    /// the feature off, the companion app setting and a before/after preview of one song.
    /// </summary>
    internal static class RoundOneOneSixOneSevenCheck
    {
        private const string Title = "Spot Preview Song";
        private const string Artist = "Liftoff Lyrics";
        private const string MapA = "Preview Map A";
        private const string MapB = "Preview Map B";
        private const string PreviewFolder = "testout/spot-memory-preview/cache";
        private const string PreviewData = "testout/spot-memory-preview.txt";

        private sealed class WordView
        {
            public int Index;
            public int Line;
            public string Text;
            public bool UsedSaved;
            public SurfaceHitData Hit;
        }

        private sealed class SimResult
        {
            public readonly List<WordView> Words = new List<WordView>();
            public readonly Dictionary<int, SurfaceHitData> FirstHits = new Dictionary<int, SurfaceHitData>();
        }

        public static void Run()
        {
            Program.Section("1.161.12 lyric spots: cache, safety, parity, control and preview");
            CacheRoundTripAndCap();
            MemoryRules();
            SafetyChecks();
            PlacementParity();
            ControlChecks();
            Preview();

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.12.txt"),
                "1.161.12 lyric spots checks passed.\n");
        }

        // ------------------------------------------------------------------ cache file

        private static LineSpot SampleSpot(double x, double y, double z)
        {
            return new LineSpot
            {
                Kind = "wall",
                Name = "front wall right",
                SurfaceType = SurfaceType.Wall,
                ColliderId = 6,
                SurfacePoint = new Vec3(x, y, z),
                Point = new Vec3(x, y, z + 0.02),
                Normal = new Vec3(0, 0, -1),
                Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0),
                CapHeight = 0.35,
                RowHeight = 0.40,
                LinePitch = 1.15,
                FreeWidth = 2.0,
                FreeHeight = 1.0,
                Width = 1.10,
                Height = 0.55
            };
        }

        private static SongSpots MakeSong(string key, string map, int lines, double x)
        {
            var song = new SongSpots { Key = key, Map = map };
            for (var i = 0; i < lines; i++)
            {
                song.Lines.Add(new SavedLineSpot
                {
                    Line = i,
                    Text = "line " + i + " words",
                    Spot = SampleSpot(x + i * 0.3, 2.0, 9.0)
                });
            }

            return song;
        }

        private static void CacheRoundTripAndCap()
        {
            var root = "testout/spot-memory-cache";
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var path = SpotCache.FilePath(root);
            var cache = new SpotCache();
            cache.Put(MakeSong(TitleClean.StoredKey(TitleClean.Key(Artist, Title)), MapA, 3, 0.2));
            cache.Put(MakeSong(TitleClean.StoredKey(TitleClean.Key("Other Artist", "Other Song")), MapB, 2, -1.0));
            string error;
            var saved = SpotCache.Save(path, cache, out error);
            var loaded = SpotCache.Load(path);
            var key = TitleClean.StoredKey(TitleClean.Key(Artist, Title));
            var song = loaded.Get(key);
            var spot = song != null && song.Lines.Count == 3 ? song.Lines[1].Spot : null;
            var roundTrip = saved && string.IsNullOrEmpty(error) && song != null &&
                            song.Map == MapA && song.Lines.Count == 3 &&
                            song.Lines[1].Text == "line 1 words" && spot != null &&
                            Math.Abs(spot.SurfacePoint.X - 0.5) < 0.001 &&
                            Math.Abs(spot.SurfacePoint.Y - 2.0) < 0.001 &&
                            Math.Abs(spot.SurfacePoint.Z - 9.0) < 0.001 &&
                            Math.Abs(spot.Right.X - 1.0) < 0.001 &&
                            Math.Abs(spot.Up.Y - 1.0) < 0.001 &&
                            Math.Abs(spot.Normal.Z + 1.0) < 0.001 &&
                            Math.Abs(spot.Width - 1.10) < 0.001 &&
                            string.Equals(spot.Kind, "wall", StringComparison.Ordinal);
            Program.Check(roundTrip,
                "cache write and read: LineSpots.txt round-trips the song key, map, line text, position, rotation, surface height, kind and size");

            Program.Check(loaded.Count == 2 && loaded.Get("other artist|other song") != null &&
                          File.Exists(path) && SpotCache.BuildText(cache).StartsWith(SpotCache.Header),
                "the cache file holds both songs, keeps the header and sits at LineSpots.txt next to Songs.txt");

            // Too many songs: the cap drops the oldest song and keeps the newest.
            var big = new SpotCache();
            for (var i = 0; i < SpotCache.MaxSongs + 5; i++)
            {
                big.Put(MakeSong("artist|song-" + i, "Map " + i, 1, i));
            }

            var hasOldest = false;
            var hasNewest = big.Get("artist|song-" + (SpotCache.MaxSongs + 4)) != null;
            for (var i = 0; i < 5; i++)
            {
                if (big.Get("artist|song-" + i) != null)
                {
                    hasOldest = true;
                }
            }

            Program.Check(big.Count == SpotCache.MaxSongs && !hasOldest && hasNewest,
                "too many songs: the cache keeps at most " + SpotCache.MaxSongs +
                " songs and drops the oldest (kept " + big.Count + ")");

            var cappedPath = Path.Combine(root, "capped.txt");
            string capError;
            SpotCache.Save(cappedPath, big, out capError);
            var cappedLoaded = SpotCache.Load(cappedPath);
            var songLines = 0;
            var text = SpotCache.BuildText(big);
            foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (raw.StartsWith("song\t", StringComparison.Ordinal))
                {
                    songLines++;
                }
            }

            Program.Check(cappedLoaded.Count == SpotCache.MaxSongs && songLines == SpotCache.MaxSongs,
                "the song cap also holds after save and load (" + cappedLoaded.Count + " songs)");

            // Lines per song are capped too, so one very long song stays small.
            var longSong = new SpotCache();
            longSong.Put(MakeSong("artist|long", "Map", SpotCache.MaxSpotsPerSong + 9, 0));
            Program.Check(longSong.Get("artist|long").Lines.Count == SpotCache.MaxSpotsPerSong,
                "one song keeps at most " + SpotCache.MaxSpotsPerSong + " line spots");

            // Missing and corrupt files.
            var missing = SpotCache.Load(Path.Combine(root, "no-such-file.txt"));
            var wrongHeader = Path.Combine(root, "wrong-header.txt");
            File.WriteAllText(wrongHeader, "not a cache file\nspot\t0\n");
            var wrong = SpotCache.Load(wrongHeader);
            var corrupt = Path.Combine(root, "corrupt.txt");
            File.WriteAllText(corrupt,
                SpotCache.Header + "\n" +
                "song\t" + key + "\t" + MapA + "\t2\n" +
                "spot\tbad\tbad\n" +
                "spot\t0\tok line\twall\tname\t0\t1\t1,2,3\t1,2,3\t0,0,-1\t1,0,0\t0,1,0\t0.35\t0.4\t1.15\t2\t1\t1\t0.5\n" +
                "garbage line\n");
            var corruptLoaded = SpotCache.Load(corrupt);
            var corruptSong = corruptLoaded.Get(key);
            Program.Check(missing.Count == 0 && wrong.Count == 0 && corruptSong != null &&
                          corruptSong.Lines.Count == 1,
                "a missing file starts empty; a wrong header is ignored; bad spot lines are skipped and the good spot still loads");
        }

        // ------------------------------------------------------------------ memory rules

        private static SurfaceHitData SampleHit(double x)
        {
            return new SurfaceHitData
            {
                Name = "front wall right",
                Kind = "wall",
                SurfaceType = SurfaceType.Wall,
                ColliderId = 6,
                SurfacePoint = new Vec3(x, 2.0, 9.0),
                Point = new Vec3(x, 2.0, 8.98),
                Normal = new Vec3(0, 0, -1),
                Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0),
                Away = new Vec3(0, 0, 1),
                Distance = 10.5,
                Along = 10.5,
                Facing = 1.0,
                Width = 1.0,
                Height = 0.5,
                Rows = 1,
                CapHeight = 0.35,
                RowHeight = 0.4,
                Clear = 1.0,
                WordValid = true,
                WordClear = 1.0,
                WordScore = 0.8
            };
        }

        private static void MemoryRules()
        {
            var root = "testout/spot-memory-rules";
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);

            // Off from the start: no read, no write, no folder made, no log line.
            var offFolder = Path.Combine(root, "off-folder");
            var offReads = 0;
            var offWrites = 0;
            var offLogs = new List<string>();
            var off = new SpotMemory(offFolder, offLogs.Add,
                delegate(string p) { offReads++; return new SpotCache(); },
                delegate(string p, SpotCache c) { offWrites++; });
            off.Update(Title, Artist, MapA, false);
            off.Update("Another Song", "Another Artist", MapB, false);
            off.NoteLinePlaced(0, "line zero", SampleHit(0.2));
            off.Save();
            off.ResetForSongChange();
            off.Shutdown();
            Program.Check(offReads == 0 && offWrites == 0 && offLogs.Count == 0 &&
                          !Directory.Exists(offFolder) && !File.Exists(off.FilePath),
                "feature off makes no file access: no cache read, no write, no folder made and no log line");

            // Write once per song through the background writer.
            var onceFolder = Path.Combine(root, "once");
            var loads = 0;
            var writes = 0;
            var logs = new List<string>();
            var once = new SpotMemory(onceFolder, logs.Add,
                delegate(string p) { loads++; return SpotCache.Load(p); },
                delegate(string p, SpotCache snapshot)
                {
                    writes++;
                    string error;
                    SpotCache.Save(p, snapshot, out error);
                });
            once.Update(Title, Artist, MapA, true);
            Program.Check(loads == 1 && logs.Count == 1 &&
                          logs[0].Contains("fresh placement ran") &&
                          logs[0].IndexOf("error", StringComparison.OrdinalIgnoreCase) < 0,
                "first run with spots on reads the cache once and logs one fresh-placement line (" + logs[0] + ")");
            once.NoteLinePlaced(0, "line zero", SampleHit(0.2));
            once.NoteLinePlaced(1, "line one", SampleHit(0.5));
            once.Update(Title, Artist, MapA, true);
            once.Update(Title, Artist, MapA, true);
            var firstSave = once.Save();
            var secondSave = once.Save();
            once.ResetForSongChange();
            once.Save();
            Program.Check(loads == 1 && writes == 1 && logs.Count == 1 && firstSave && !secondSave,
                "same song: repeated updates add no log line and the song is written at most once (writes " +
                writes + ")");

            var path = SpotCache.FilePath(onceFolder);
            Program.Check(File.Exists(path) && new FileInfo(path).Length > 40,
                "the background save wrote LineSpots.txt (" + new FileInfo(path).Length + " bytes)");

            // Same song on the next run: recorded spots are loaded and preferred.
            var useLogs = new List<string>();
            var use = new SpotMemory(onceFolder, useLogs.Add);
            use.Update(Title, Artist, MapA, true);
            LineSpot got;
            var hasSpot = use.TryGetSavedSpot(0, "line zero", out got);
            LineSpot wrongLine;
            var otherLine = use.TryGetSavedSpot(2, "line zero", out wrongLine);
            Program.Check(useLogs.Count == 1 &&
                          useLogs[0].Contains("recorded spots used") &&
                          use.HasSavedSpots && use.LoadedLines == 2 && hasSpot &&
                          Math.Abs(got.SurfacePoint.X - 0.2) < 0.001 && !otherLine,
                "same song: the next run loads both recorded spots, logs one recorded-spots line and returns the saved spot for the line");

            // Different song: its own key, no spill-over from the first song.
            var otherLogs = new List<string>();
            var other = new SpotMemory(onceFolder, otherLogs.Add);
            other.Update("A Different Song", Artist, MapA, true);
            LineSpot otherSpot;
            Program.Check(otherLogs.Count == 1 && otherLogs[0].Contains("fresh placement ran") &&
                          !other.HasSavedSpots && !other.TryGetSavedSpot(0, "line zero", out otherSpot),
                "different song: it starts fresh and never uses another song's spots");

            // Changed map: saved spots do not apply and fresh placement runs; new map is recorded.
            var mapFolder = Path.Combine(root, "map");
            var mapLogs = new List<string>();
            var mapMemory = new SpotMemory(mapFolder, mapLogs.Add);
            mapMemory.Update(Title, Artist, MapA, true);
            mapMemory.NoteLinePlaced(0, "line zero", SampleHit(0.2));
            mapMemory.ResetForSongChange();
            BackgroundFileWriter.Flush(2000);
            var mapUseLogs = new List<string>();
            var mapUse = new SpotMemory(mapFolder, mapUseLogs.Add);
            mapUse.Update(Title, Artist, MapB, true);
            LineSpot changedSpot;
            var changed = !mapUse.HasSavedSpots &&
                          !mapUse.TryGetSavedSpot(0, "line zero", out changedSpot) &&
                          mapUseLogs.Count == 1 && mapUseLogs[0].Contains("fresh placement ran");
            var mapBLogs = new List<string>();
            var mapB = new SpotMemory(mapFolder, mapBLogs.Add);
            mapB.Update(Title, Artist, MapB, true);
            mapB.NoteLinePlaced(0, "line zero", SampleHit(1.7));
            mapB.ResetForSongChange();
            BackgroundFileWriter.Flush(2000);
            var mapBReloadLogs = new List<string>();
            var mapBReload = new SpotMemory(mapFolder, mapBReloadLogs.Add);
            mapBReload.Update(Title, Artist, MapB, true);
            LineSpot mapBSpot;
            var mapBReloaded = mapBReload.HasSavedSpots &&
                               mapBReload.TryGetSavedSpot(0, "line zero", out mapBSpot) &&
                               Math.Abs(mapBSpot.SurfacePoint.X - 1.7) < 0.001 &&
                               mapBReloadLogs.Count == 1 && mapBReloadLogs[0].Contains("recorded spots used");
            var mapAReloadLogs = new List<string>();
            var mapAReload = new SpotMemory(mapFolder, mapAReloadLogs.Add);
            mapAReload.Update(Title, Artist, MapA, true);
            var mapAReplaced = mapAReloadLogs.Count == 1 &&
                               mapAReloadLogs[0].Contains("fresh placement ran") &&
                               !mapAReload.HasSavedSpots;
            Program.Check(changed && mapBReloaded && mapAReplaced,
                "changed map: a different map name ignores the recorded spots and runs fresh; the new map's spots are saved and read back, replacing the old map");

            // Corrupt and missing files fall back to normal placement with no error shown.
            var corruptFolder = Path.Combine(root, "corrupt");
            Directory.CreateDirectory(corruptFolder);
            File.WriteAllText(SpotCache.FilePath(corruptFolder), "this is not a spot cache\r\nspot\tbad\r\n");
            var corruptLogs = new List<string>();
            var corruptMemory = new SpotMemory(corruptFolder, corruptLogs.Add);
            corruptMemory.Update(Title, Artist, MapA, true);
            LineSpot corruptSpot;
            var corruptOk = corruptLogs.Count == 1 &&
                            corruptLogs[0].Contains("fresh placement ran") &&
                            corruptLogs[0].IndexOf("error", StringComparison.OrdinalIgnoreCase) < 0 &&
                            !corruptMemory.HasSavedSpots &&
                            !corruptMemory.TryGetSavedSpot(0, "line zero", out corruptSpot);
            corruptMemory.NoteLinePlaced(0, "line zero", SampleHit(0.9));
            corruptMemory.ResetForSongChange();
            BackgroundFileWriter.Flush(2000);
            var repaired = SpotCache.Load(SpotCache.FilePath(corruptFolder)).Count == 1;
            Program.Check(corruptOk && repaired,
                "corrupt file: normal placement runs with one plain fresh-placement line, no error text, and the next save repairs the file");

            var missingLogs = new List<string>();
            var missingMemory = new SpotMemory(Path.Combine(root, "no-file-folder"), missingLogs.Add);
            missingMemory.Update(Title, Artist, MapA, true);
            Program.Check(missingLogs.Count == 1 && missingLogs[0].Contains("fresh placement ran") &&
                          !missingMemory.HasSavedSpots,
                "missing file: normal placement runs with one plain fresh-placement line");
        }

        // ------------------------------------------------------------------ safety

        private static void SafetyChecks()
        {
            var settings = BuildScanSettings();
            var rules = BuildRules(settings);
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for spot safety checks");
                return;
            }

            var room = new FakeRoom();
            var view = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0, 16.0 / 9.0);
            var query = new WordQuery
            {
                Word = "Hold",
                Measure = new FontWordMeasure(font, settings.WordHeight),
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
            rules.MinClear = 1.0;
            var search = new SurfaceSearch(settings);
            var hits = new List<SurfaceHitData>();
            search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 10.0,
                hits, null, 0.0, null, null, query);
            var wallSpot = hits.Count > 0 ? SpotCache.ToLineSpot("Hold the line", hits[0]) : null;
            var valid = wallSpot != null &&
                        PredictionPlacement.Evaluate(room, view, wallSpot, query, rules).Valid;

            // Empty room: the recorded surface is gone.
            var emptyRoom = new FakeSurfaceRoom();
            var gone = wallSpot == null ||
                       !PredictionPlacement.Evaluate(emptyRoom, view, wallSpot, query, rules).Valid;

            // A blocker box in front of the recorded wall: the ray no longer reaches the same surface.
            var blockedRoom = new FakeSurfaceRoom();
            blockedRoom.Quad(new Vec3(0.0, 2.0, 9.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                5.0, 3.0, "back wall", "wall");
            blockedRoom.Box(new Vec3(-1.2, 0.0, 3.0), new Vec3(1.2, 3.0, 3.4), "blocker", "wall");
            var blocked = wallSpot == null ||
                          !PredictionPlacement.Evaluate(blockedRoom, view, wallSpot, query, rules).Valid;

            // A floor spot needs a downward look; a level view refuses it.
            var floorSpot = new LineSpot
            {
                Kind = "floor",
                Name = "floor",
                SurfaceType = SurfaceType.Floor,
                ColliderId = 1,
                SurfacePoint = new Vec3(0.0, FakeRoom.FloorY, 1.0),
                Point = new Vec3(0.0, FakeRoom.FloorY + 0.02, 1.0),
                Normal = new Vec3(0, 1, 0),
                Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 0, 1),
                CapHeight = 0.35,
                RowHeight = 0.4,
                LinePitch = 1.15,
                FreeWidth = 2.0,
                FreeHeight = 1.0,
                Width = 1.0,
                Height = 0.5
            };
            var level = ScanView.Make(FakeRoom.CameraPosition, new Vec3(0, 0, 1), Vec3.Up, 60.0, 16.0 / 9.0);
            var floorQuery = new WordQuery
            {
                Word = "floor",
                Measure = new FontWordMeasure(font, settings.WordHeight),
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
            var floorLevel = PredictionPlacement.Evaluate(room, level, floorSpot, floorQuery, rules);
            var floorDown = PredictionPlacement.Evaluate(room,
                ScanView.Make(FakeRoom.CameraPosition, Vec3.Normalize(new Vec3(0, -0.8, 0.6)), Vec3.Up,
                    60.0, 16.0 / 9.0), floorSpot, floorQuery, rules);

            Program.Check(valid,
                "safety: a recorded wall spot from the real scan validates in the same room");
            Program.Check(gone && blocked,
                "safety: a recorded spot is refused when the surface is gone or a blocker is in front of it (never inside geometry)");
            Program.Check(!floorLevel.Valid && floorLevel.Reason == "floor needs look down" && floorDown.Valid,
                "safety: a recorded floor spot is refused while looking level and accepted only when looking down at the floor (" +
                floorLevel.Reason + ")");

            var painter = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs"));
            Program.Check(painter.Contains("Spots != null &&") &&
                          painter.Contains("Spots.HasSavedSpots") &&
                          painter.Contains("!RooftopOnly && Spots != null") &&
                          painter.Contains("EvaluateSaved(cam, savedSpot, wordQuery") &&
                          painter.Contains("SurfaceRules.HitAllowedForView(hit.Kind, ToCore(cam.transform.forward))"),
                "safety: the painter tries saved spots only for normal wall and floor lines, validates with the per-letter rules and keeps the floor look-down gate");
        }

        // ------------------------------------------------------------------ parity and preview

        private static ScanSettings BuildScanSettings()
        {
            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = preset.MaxDistance;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = preset.MaxBlockWidth;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = preset.RowHeight;
            settings.WordHeight = preset.WordHeight;
            settings.LineSpacing = preset.RowHeight / preset.WordHeight;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 12;
            return settings;
        }

        private static PlacementRules BuildRules(ScanSettings settings)
        {
            return PlacementRules.ForPreset(Presets.Default, settings.MinDistance, settings.MaxDistance,
                settings.RowHeight);
        }

        private static LyricTrack BuildPreviewTrack()
        {
            const string lrc =
                "[ti:Spot Preview Song]\n" +
                "[ar:Liftoff Lyrics]\n" +
                "[00:01.00]Hold the line\n" +
                "[00:04.00]We go high\n" +
                "[00:07.00]Come back home\n";
            return LrcParser.Parse(lrc).Finish();
        }

        private static ScreenBox BoxFor(ScanView view, SurfaceHitData hit)
        {
            var r = hit.Right * (hit.Width * 0.5);
            var u = hit.Up * (hit.Height * 0.5);
            var corners = new[]
            {
                hit.Point - r - u, hit.Point + r - u, hit.Point + r + u, hit.Point - r + u
            };
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var i = 0; i < corners.Length; i++)
            {
                double x, y, z;
                if (!view.Project(corners[i], out x, out y, out z) || z <= 0.01)
                {
                    return new ScreenBox();
                }

                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }

            return ScreenBox.FromCorners(minX, minY, maxX, maxY);
        }

        private static SimResult Simulate(FakeRoom room, ScanView view, TrueTypeFont font,
            ScanSettings settings, PlacementRules rules, LyricTrack track, ISavedSpotSource saved)
        {
            var result = new SimResult();
            var taken = new List<Vec3>();
            var boxes = new List<ScreenBox>();
            var last = new LinePlacement();
            var search = new SurfaceSearch(settings);
            var hits = new List<SurfaceHitData>();
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var index = 0;
            for (var line = 0; line < track.Count; line++)
            {
                var lineText = track.Lines[line].Text ?? string.Empty;
                var tokens = track.BuildWindow(line, 1);
                var hasLineOrigin = false;
                var lineOrigin = Vec3.Zero;
                for (var w = 0; w < tokens.Count; w++)
                {
                    var word = tokens[w].Text ?? string.Empty;
                    if (word.Length == 0)
                    {
                        continue;
                    }

                    var query = new WordQuery
                    {
                        Word = word,
                        Measure = measure,
                        BaseWordHeight = settings.WordHeight,
                        Style = WorldStyle.Neon,
                        PlacedBoxes = boxes,
                        AllowSplit = false,
                        MinReadableCapShare = 0.018,
                        EyeLevelRange = 2.0,
                        NoShrink = true,
                        HasLineOrigin = hasLineOrigin && w > 0,
                        LineOrigin = lineOrigin,
                        LineAreaRadius = CalmPlacement.DefaultLineAreaRadius
                    };
                    SurfaceHitData chosen = default(SurfaceHitData);
                    var usedSaved = false;
                    if (w == 0 && saved != null && saved.HasSavedSpots)
                    {
                        LineSpot recorded;
                        if (saved.TryGetSavedSpot(line, lineText, out recorded))
                        {
                            var candidate = PredictionPlacement.Evaluate(room, view, recorded, query, rules);
                            if (candidate.Valid && candidate.Hit.WordValid &&
                                SurfaceRules.HitAllowedForView(candidate.Hit.Kind, view.Forward))
                            {
                                chosen = candidate.Hit;
                                usedSaved = true;
                            }
                        }
                    }

                    if (!usedSaved)
                    {
                        hits.Clear();
                        search.Collect(view, room, taken, last, rules, line, 8, 10.0 + index, hits,
                            null, 0.0, null, null, query);
                        if (hits.Count == 0)
                        {
                            index++;
                            continue;
                        }

                        chosen = hits[0];
                    }

                    last = new LinePlacement
                    {
                        Valid = true,
                        Line = line,
                        Surface = chosen.ColliderId,
                        CentreX = chosen.Point.X,
                        CentreY = chosen.Point.Y,
                        CentreZ = chosen.Point.Z,
                        Width = chosen.Width,
                        Height = chosen.Height,
                        Along = chosen.Along
                    };
                    taken.Add(chosen.Point);
                    boxes.Add(BoxFor(view, chosen));
                    var wordView = new WordView
                    {
                        Index = index,
                        Line = line,
                        Text = word,
                        UsedSaved = usedSaved,
                        Hit = chosen
                    };
                    result.Words.Add(wordView);
                    if (w == 0 && !result.FirstHits.ContainsKey(line))
                    {
                        result.FirstHits[line] = chosen;
                    }

                    if (!hasLineOrigin)
                    {
                        hasLineOrigin = true;
                        lineOrigin = chosen.SurfacePoint;
                    }

                    index++;
                }
            }

            return result;
        }

        private static string P(Vec3 v)
        {
            var inv = CultureInfo.InvariantCulture;
            return v.X.ToString("0.000", inv) + "," + v.Y.ToString("0.000", inv) + "," +
                   v.Z.ToString("0.000", inv);
        }

        private static string WordLine(string tag, WordView w)
        {
            var inv = CultureInfo.InvariantCulture;
            var h = w.Hit;
            return tag + "|" + w.Index.ToString(inv) + "|" + w.Line.ToString(inv) + "|" + w.Text + "|" +
                   h.Name + "|" + P(h.SurfacePoint) + "|" + P(h.Point) + "|" + P(h.Right) + "|" +
                   P(h.Up) + "|" + h.Width.ToString("0.000", inv) + "|" +
                   h.Height.ToString("0.000", inv) + "|" + (w.UsedSaved ? "1" : "0");
        }

        private static void PlacementParity()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for placement parity");
                return;
            }

            var room = new FakeRoom();
            var view = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildScanSettings();
            var rules = BuildRules(settings);
            rules.MinClear = 1.0;
            var track = BuildPreviewTrack();
            var baseline = Simulate(room, view, font, settings, rules, track, null);
            var offFolder = "testout/spot-memory-rules/parity-off";
            if (Directory.Exists(offFolder))
            {
                Directory.Delete(offFolder, true);
            }

            var reads = 0;
            var writes = 0;
            var logs = new List<string>();
            var off = new SpotMemory(offFolder, logs.Add,
                delegate(string p) { reads++; return new SpotCache(); },
                delegate(string p, SpotCache c) { writes++; });
            off.Update(Title, Artist, MapA, false);
            var withOff = Simulate(room, view, font, settings, rules, track, off);
            var same = baseline.Words.Count == withOff.Words.Count && baseline.Words.Count > 0;
            for (var i = 0; i < baseline.Words.Count && same; i++)
            {
                var a = baseline.Words[i].Hit;
                var b = withOff.Words[i].Hit;
                same = baseline.Words[i].Text == withOff.Words[i].Text &&
                       baseline.Words[i].Line == withOff.Words[i].Line &&
                       (a.Point - b.Point).SqrLength < 1e-12 &&
                       (a.SurfacePoint - b.SurfacePoint).SqrLength < 1e-12 &&
                       Vec3.Dot(a.Right, b.Right) > 0.999999 &&
                       Vec3.Dot(a.Up, b.Up) > 0.999999 &&
                       Math.Abs(a.Width - b.Width) < 1e-9 &&
                       Math.Abs(a.Height - b.Height) < 1e-9 &&
                       Math.Abs(a.WordScore - b.WordScore) < 1e-9;
            }

            Program.Check(same && reads == 0 && writes == 0 && logs.Count == 0,
                "full placement parity with the feature off: every word has the same spot, frame, width, height and score as the baseline, with zero cache reads or writes (" +
                baseline.Words.Count + " words)");
        }

        private static void Preview()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the spot preview");
                return;
            }

            if (Directory.Exists(Path.Combine("testout", "spot-memory-preview")))
            {
                Directory.Delete(Path.Combine("testout", "spot-memory-preview"), true);
            }

            Directory.CreateDirectory(PreviewFolder);
            var room = new FakeRoom();
            var settings = BuildScanSettings();
            var rules = BuildRules(settings);
            rules.MinClear = 1.0;
            var track = BuildPreviewTrack();
            var viewA = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0, 16.0 / 9.0);
            var viewB = ScanView.Make(new Vec3(-0.75, 1.7, -1.8),
                Vec3.Normalize(new Vec3(0.14, 0.0, 1.0)), Vec3.Up, 60.0, 16.0 / 9.0);

            // Run A: fresh placement records the good line spots.
            var good = Simulate(room, viewA, font, settings, rules, track, null);
            var recordLogs = new List<string>();
            var record = new SpotMemory(PreviewFolder, recordLogs.Add);
            record.Update(Title, Artist, MapA, true);
            var recorded = new List<LineSpot>();
            for (var line = 0; line < track.Count; line++)
            {
                SurfaceHitData first;
                if (good.FirstHits.TryGetValue(line, out first))
                {
                    record.NoteLinePlaced(line, track.Lines[line].Text ?? string.Empty, first);
                    recorded.Add(SpotCache.ToLineSpot(track.Lines[line].Text ?? string.Empty, first));
                }
            }

            record.ResetForSongChange();
            BackgroundFileWriter.Flush(2000);

            // Before: feature off, the cache file exists but is never read or written.
            var beforeBytes = File.Exists(record.FilePath) ? File.ReadAllBytes(record.FilePath) : new byte[0];
            var offLogs = new List<string>();
            var off = new SpotMemory(PreviewFolder, offLogs.Add);
            off.Update(Title, Artist, MapA, false);
            var before = Simulate(room, viewB, font, settings, rules, track, off);
            var afterBytes = File.Exists(record.FilePath) ? File.ReadAllBytes(record.FilePath) : new byte[0];
            var offNoAccess = offLogs.Count == 0 && beforeBytes.Length == afterBytes.Length;
            for (var i = 0; i < beforeBytes.Length && offNoAccess; i++)
            {
                offNoAccess = beforeBytes[i] == afterBytes[i];
            }

            // After: feature on, recorded spots loaded from LineSpots.txt and preferred.
            var onLogs = new List<string>();
            var on = new SpotMemory(PreviewFolder, onLogs.Add);
            on.Update(Title, Artist, MapA, true);
            var after = Simulate(room, viewB, font, settings, rules, track, on);
            var used = 0;
            for (var i = 0; i < after.Words.Count; i++)
            {
                if (after.Words[i].UsedSaved)
                {
                    used++;
                }
            }

            var matches = 0;
            var offMoved = 0;
            for (var line = 0; line < track.Count && line < recorded.Count; line++)
            {
                SurfaceHitData onFirst;
                SurfaceHitData offFirst;
                SurfaceHitData goodFirst;
                if (!after.FirstHits.TryGetValue(line, out onFirst) ||
                    !before.FirstHits.TryGetValue(line, out offFirst) ||
                    !good.FirstHits.TryGetValue(line, out goodFirst))
                {
                    continue;
                }

                if ((onFirst.SurfacePoint - goodFirst.SurfacePoint).Length < 0.0005)
                {
                    matches++;
                }

                if ((offFirst.SurfacePoint - goodFirst.SurfacePoint).Length > 0.05)
                {
                    offMoved++;
                }
            }

            Program.Check(offNoAccess && offLogs.Count == 0,
                "preview feature off: the existing cache file is byte-for-byte unchanged and no cache log line is made");
            Program.Check(onLogs.Count == 1 && onLogs[0].Contains("recorded spots used") && used == track.Count,
                "preview feature on: one load line, all " + track.Count + " first words used the recorded spots (" +
                used + " of " + track.Count + ")");
            Program.Check(matches == track.Count && offMoved >= 1,
                "before and after: every line's first word lands on its recorded spot with the feature on, while fresh placement with it off moved " +
                offMoved + " of " + track.Count + " line spots (" + matches + " matched)");

            // Preview data for the PNG renderer.
            var text = new StringBuilder();
            text.AppendLine("# spot-memory before/after preview");
            text.AppendLine("# title: " + Title);
            text.AppendLine("# map: " + MapA);
            text.AppendLine("# cameraA: (" + P(FakeRoom.CameraPosition) + ") forward (0,0,1)");
            text.AppendLine("# cameraB: (-0.750, 1.700, -1.800) forward (0.138,0,0.990)");
            text.AppendLine("# room: x[-5, 5] z[-4, 9] floor y=0 doorway x[-1, 1] y[0, 2.3] pillar x[1.4, 2.1] z[5.0, 5.7] ceiling y=3");
            for (var line = 0; line < recorded.Count && line < track.Count; line++)
            {
                var spot = recorded[line];
                text.AppendLine("REC|" + line + "|" + track.Lines[line].Text + "|" + spot.Name + "|" +
                                P(spot.SurfacePoint) + "|" + P(spot.Point) + "|" + P(spot.Right) + "|" +
                                P(spot.Up) + "|" + spot.Width.ToString("0.000", CultureInfo.InvariantCulture) +
                                "|" + spot.Height.ToString("0.000", CultureInfo.InvariantCulture));
            }

            for (var i = 0; i < before.Words.Count; i++)
            {
                text.AppendLine(WordLine("OFF", before.Words[i]));
            }

            for (var i = 0; i < after.Words.Count; i++)
            {
                text.AppendLine(WordLine("ON", after.Words[i]));
            }

            File.WriteAllText(PreviewData, text.ToString());
            Program.Note("wrote " + PreviewData + " for tools/render-spot-memory.py (" +
                         before.Words.Count + " off words, " + after.Words.Count + " on words, " +
                         matches + "/" + track.Count + " line spots matched)");
        }

        // ------------------------------------------------------------------ control and docs glue

        private static void ControlChecks()
        {
            var defaults = new ControlStatus();
            var offOk = ControlSettings.RememberSpotsDefault == false &&
                        ControlSettings.RememberSpotsKey == "remember_spots" &&
                        defaults.RememberSpots == false;
            var defaultText = ControlProtocol.FormatStatus(defaults);
            var on = new ControlStatus { RememberSpots = true };
            var onText = ControlProtocol.FormatStatus(on);
            ControlStatus parsed;
            string problem;
            var parsedOk = ControlProtocol.TryParseStatus(onText, out parsed, out problem) && parsed != null &&
                           parsed.RememberSpots;
            ControlSetting setting;
            var setOn = ControlSettings.TryParseSet(ControlSettings.RememberSpotsKey, "on", out setting,
                            out problem) && setting != null && setting.BoolValue;
            ControlSetting settingOff;
            var setOff = ControlSettings.TryParseSet(ControlSettings.RememberSpotsKey, "off", out settingOff,
                            out problem) && settingOff != null && !settingOff.BoolValue;
            ControlSetting badSetting;
            Program.Check(offOk && defaultText.IndexOf("remember_spots", StringComparison.Ordinal) < 0 &&
                          onText.Contains("remember_spots=on") && parsedOk && setOn && setOff &&
                          !ControlSettings.TryParseSet(ControlSettings.RememberSpotsKey, "loud", out badSetting,
                              out problem),
                "control: remember lyric spots defaults off, is absent from the default status text, reports on, parses back and accepts on/off only");

            var settings = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "Settings.cs"));
            var form = File.ReadAllText(Path.Combine("app", "LiftoffLyricsControl", "MainForm.cs"));
            var runtime = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var painter = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var core = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "SpotMemory.cs"));
            var label = "Remember lyric spots (default off)";
            Program.Check(settings.Contains("config.Bind(style, \"Remember lyric spots\", false") &&
                          form.Contains(label) &&
                          form.Contains("ControlSettings.RememberSpotsKey") &&
                          form.Contains("_chkRememberSpots.Checked = ControlSettings.RememberSpotsDefault") &&
                          form.Contains("_chkRememberSpots.Checked = status.RememberSpots") &&
                          runtime.Contains("case ControlSettings.RememberSpotsKey:") &&
                          runtime.Contains("painter.Spots = _spots;") &&
                          runtime.Contains("_spots.Update(_conductor.Title, _conductor.Artist, CurrentSceneName(),") &&
                          painter.Contains("public ISavedSpotSource Spots { get; set; }") &&
                          core.Contains("SpotCache.SaveBackground") &&
                          core.Contains("BackgroundFileWriter.Queue"),
                "control and wiring: config default off, Look-tab check label \"" + label +
                "\", status sync, runtime switch, painter hook and background-only cache write");

            // The feature must sit next to the AI emphasis toggle in the same Look row.
            var aiAt = form.IndexOf("AI emphasis (uses Groq) (default off)", StringComparison.Ordinal);
            var spotsAt = form.IndexOf(label, StringComparison.Ordinal);
            Program.Check(aiAt >= 0 && spotsAt > aiAt && spotsAt - aiAt < 420,
                "the remember lyric spots check sits next to the AI emphasis toggle in the Look tab");
        }
    }
}
