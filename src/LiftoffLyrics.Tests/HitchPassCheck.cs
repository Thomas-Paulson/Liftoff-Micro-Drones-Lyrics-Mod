using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.39 hitch pass: the ray cache must give exactly the same placement, and the
    /// background writers, log sink, folder cache and scene cache changes must stay wired.
    /// </summary>
    internal static class HitchPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.39 hitch pass: placements unchanged and slow work moved off frame");
            PlacementParity();
            BackgroundWriters();
            SourceGuards();
        }

        private static void PlacementParity()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the 1.156.39 placement parity check");
            if (font == null)
            {
                return;
            }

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
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            rules.MinClear = 1.0;
            var room = new FakeFlightRoom();
            var path = ScriptedFlightPath.RoomPass();
            var views = new ScanView[path.Count];
            for (var i = 0; i < views.Length; i++)
            {
                views[i] = ScriptedFlightPath.ViewAt(path[i]);
            }

            var same = true;
            var checkedSpots = 0;
            var hits = 0;
            for (var v = 0; v < views.Length; v++)
            {
                var query = new WordQuery
                {
                    Word = "Wrapping",
                    Measure = new FontWordMeasure(font, settings.WordHeight),
                    BaseWordHeight = settings.WordHeight,
                    Style = WorldStyle.Neon,
                    PlacedBoxes = new List<ScreenBox>(),
                    AllowSplit = false,
                    MinReadableCapShare = 0.018,
                    EyeLevelRange = 2.0
                };
                var plain = new List<SurfaceHitData>();
                var cached = new List<SurfaceHitData>();
                var plainSearch = new SurfaceSearch(settings);
                plainSearch.Collect(views[v], room, new List<Vec3>(), new LinePlacement(), rules,
                    0, 8, 2.0 + v * 0.1, plain, null, 0.0, null, null, query);
                var cachedWorld = new CachedRayWorld(room);
                var cachedSearch = new SurfaceSearch(settings);
                cachedSearch.Collect(views[v], cachedWorld, new List<Vec3>(), new LinePlacement(), rules,
                    0, 8, 2.0 + v * 0.1, cached, null, 0.0, null, null, query);
                hits += cachedWorld.Hits;
                if (plain.Count != cached.Count)
                {
                    same = false;
                    continue;
                }

                for (var i = 0; i < plain.Count; i++)
                {
                    checkedSpots++;
                    var a = plain[i];
                    var b = cached[i];
                    if (a.SurfacePoint.X != b.SurfacePoint.X || a.SurfacePoint.Y != b.SurfacePoint.Y ||
                        a.SurfacePoint.Z != b.SurfacePoint.Z ||
                        a.Point.X != b.Point.X || a.Point.Y != b.Point.Y || a.Point.Z != b.Point.Z ||
                        a.Normal.X != b.Normal.X || a.Normal.Y != b.Normal.Y || a.Normal.Z != b.Normal.Z ||
                        a.ColliderId != b.ColliderId || a.Distance != b.Distance ||
                        a.CapHeight != b.CapHeight || a.WordValid != b.WordValid ||
                        a.WordScore != b.WordScore ||
                        !string.Equals(a.PickReason ?? string.Empty, b.PickReason ?? string.Empty,
                            StringComparison.Ordinal))
                    {
                        same = false;
                    }
                }
            }

            Program.Check(same && checkedSpots > 0 && hits > 0,
                "1.156.39: the cached ray world gives exactly the same placement result as 1.156.39 input on every scripted view (" +
                checkedSpots + " result(s), " + hits + " cached ray answer(s))");

            // The same ray asked twice must give the same answer and count as a cache hit.
            var probe = new CachedRayWorld(room);
            RayHit first;
            RayHit second;
            var found1 = probe.Cast(new Vec3(0, 1.7, -0.5), new Vec3(0, 0, 1), 20.0, out first);
            var found2 = probe.Cast(new Vec3(0, 1.7, -0.5), new Vec3(0, 0, 1), 20.0, out second);
            Program.Check(found1 && found2 && probe.Hits == 1 && first.Id == second.Id &&
                          first.Point.X == second.Point.X && first.Point.Y == second.Point.Y &&
                          first.Point.Z == second.Point.Z,
                "1.156.39: the ray cache returns the exact stored hit and counts the repeated ray");
        }

        private static void BackgroundWriters()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-hitch-15634-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var engine = new PredictionEngine();
                engine.Configure(true, 0.60, root);
                engine.Open("Artist - Song", "map");
                engine.Cache.AddVisit(CellKey.At(new Vec3(1, 2, 3), new Vec3(0, 0, 1), 2.0),
                    (MoveKind)0);
                var syncPath = Path.Combine(root, "sync.pred");
                var backgroundPath = Path.Combine(root, "background.pred");
                string error;
                var syncOk = PredictionStore.Save(syncPath, "Artist - Song", "map", engine.Cache, out error);
                PredictionStore.SaveBackground(backgroundPath, "Artist - Song", "map", engine.Cache.Clone());
                var flushed = BackgroundFileWriter.Flush(3000);
                var syncText = syncOk && File.Exists(syncPath) ? File.ReadAllText(syncPath) : string.Empty;
                var bgText = File.Exists(backgroundPath) ? File.ReadAllText(backgroundPath) : string.Empty;
                Program.Check(syncOk && flushed && syncText.Length > 0 && syncText == bgText &&
                              bgText.Contains(PredictionStore.Header),
                    "1.156.39: the background prediction writer writes the exact same cache text and format as the old save");

                var logPath = Path.Combine(root, "logs", "test.log");
                var log = new RotatingLogFile(logPath, 8192);
                log.QueueWrite("one");
                log.QueueWrite("two");
                var logFlushed = log.Flush(3000);
                var logText = File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty;
                Program.Check(logFlushed && logText.Contains("one") && logText.Contains("two"),
                    "1.156.39: the log file sink queues lines and writes them in order on its background thread");
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                }
            }
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(parts)).Replace("\r\n", "\n");
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            a += start.Length;
            var b = text.IndexOf(end, a, StringComparison.Ordinal);
            return b < 0 ? text.Substring(a) : text.Substring(a, b - a);
        }

        private static void SourceGuards()
        {
            var scanner = Read("src", "LiftoffLyrics", "SurfaceScanner.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var workshop = Read("src", "LiftoffLyrics", "NeonWorkshop.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var predictor = Read("src", "LiftoffLyrics", "PredictionRuntime.cs");
            var library = Read("src", "LiftoffLyrics.Core", "LyricLibrary.cs");
            var report = Read("src", "LiftoffLyrics", "ReportWriter.cs");
            var modlog = Read("src", "LiftoffLyrics", "ModLog.cs");
            var bridge = Read("src", "LiftoffLyrics", "ControlBridge.cs");
            var media = Read("src", "LiftoffLyrics", "MediaSource.cs");

            Program.Check(scanner.Contains("Dictionary<int, bool> _visibleCache") &&
                          scanner.Contains("CachedRayWorld(new UnityRayWorld") &&
                          scanner.Contains("_visibleCache.Clear()"),
                "1.156.39: scan renderer lookups are cached per collider and every scan uses the exact ray cache");
            var reset = Between(workshop, "public void ResetForSceneChange()", "public void Dispose()");
            Program.Check(reset.Length > 0 && !reset.Contains("ReleaseAll()") &&
                          !reset.Contains("Glyphs.Clear()") && !reset.Contains("ReleaseFontMeshes()") &&
                          !reset.Contains("FontWordBuilder.ClearCache()") && reset.Contains("StartWarm()") &&
                          workshop.Contains("MakeSlotsCallback =") &&
                          workshop.Contains("Slots.GetValue(material, MakeSlotsCallback)") &&
                          workshop.Contains("if (force || _sceneLightDirty)"),
                "1.156.39: level reset destroys only scene signs, keeps glyph and word caches, warms glyphs again, and scene lights refresh only on level change; shader colour slots are cached");
            Program.Check(painter.Contains("Word faded: \" + (trim.Text") == false &&
                          painter.Contains("Word faded: \" + (patch.Text") == false &&
                          painter.Contains("Word docked to HUD:") == false &&
                          painter.Contains("PrefetchAhead(track, startLine)") == false &&
                          painter.Contains("DropLateCues(queue, track, songTime)") == false &&
                          painter.Contains("_patches[i].RefreshLight(now)") == false,
                "1.156.39: no per-word dock or fade log line, no dead prefetch call, no dead DropLateCues call and no timed sign light refresh");
            Program.Check(runtime.Contains("LyricCache.WriteLocalBackground(") &&
                          predictor.Contains("_engine.SaveBackground()") &&
                          library.Contains("_folderStamps") && library.Contains("_missStamps") &&
                          report.Contains("BackgroundFileWriter.Queue") &&
                          report.Contains("FileResilience.WriteAtomic") &&
                          modlog.Contains("sink.QueueWrite(") &&
                          bridge.Contains("PollSeconds = 0.5") &&
                          media.Contains("_nextFilePoll = now + 1.0") &&
                          media.Contains("_nextWindowPoll = now + 2.0"),
                "1.156.39: lyric copy and prediction saves use background writers, the folder scan and miss reads are cached, the report and log file write off frame, and media/control polls are slower");
        }
    }
}
