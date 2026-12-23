using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round-3 edge checks: spots saved after a nudge or reset, very long lyric
    /// file names for emphasis sidecars, pause after a same-song reload while
    /// playing, and a half-written cache file.
    /// </summary>
    internal static class RoundThreeEdgeCheck
    {
        public static void Run()
        {
            Program.Section("round 3 edge checks: spot save, long emphasis names, reload-pause, half-written cache");
            SpotAfterSaveNowCheck();
            LongEmphasisNameCheck();
            PauseJumpWhileReloadingCheck();
            HalfWrittenCacheCheck();
        }

        private static void SpotAfterSaveNowCheck()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round3-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var shutdownFolder = Path.Combine(root, "shutdown");
                var shutdown = new SpotMemory(shutdownFolder, delegate(string s) { },
                    delegate(string p) { return SpotCache.Load(p); },
                    delegate(string p, SpotCache snapshot)
                    {
                        string error;
                        SpotCache.Save(p, snapshot, out error);
                    });
                shutdown.Update("Song", "Artist", "Map", true);
                shutdown.NoteLinePlaced(0, "line zero", SampleHit(0.2));
                var nudged = shutdown.SaveNow();
                shutdown.NoteLinePlaced(1, "line one", SampleHit(0.5));
                shutdown.Shutdown();
                var shutdownReload = new SpotMemory(shutdownFolder, delegate(string s) { });
                shutdownReload.Update("Song", "Artist", "Map", true);
                LineSpot zero;
                LineSpot one;
                var shutdownOk = nudged && shutdownReload.LoadedLines == 2 &&
                                 shutdownReload.TryGetSavedSpot(0, "line zero", out zero) &&
                                 shutdownReload.TryGetSavedSpot(1, "line one", out one) &&
                                 Math.Abs(one.SurfacePoint.X - 0.5) < 0.001;
                Program.Check(shutdownOk,
                    "a spot placed after SaveNow is kept when the plugin shuts down (loaded " +
                    shutdownReload.LoadedLines + ")");

                var changeFolder = Path.Combine(root, "change");
                var change = new SpotMemory(changeFolder, delegate(string s) { },
                    delegate(string p) { return SpotCache.Load(p); },
                    delegate(string p, SpotCache snapshot)
                    {
                        string error;
                        SpotCache.Save(p, snapshot, out error);
                    });
                change.Update("Song", "Artist", "Map", true);
                change.NoteLinePlaced(0, "line zero", SampleHit(0.2));
                var nudged2 = change.SaveNow();
                change.NoteLinePlaced(1, "line one", SampleHit(0.9));
                change.ResetForSongChange();
                var changeReload = new SpotMemory(changeFolder, delegate(string s) { });
                changeReload.Update("Song", "Artist", "Map", true);
                LineSpot late;
                var changeOk = nudged2 && changeReload.LoadedLines == 2 &&
                               changeReload.TryGetSavedSpot(1, "line one", out late) &&
                               Math.Abs(late.SurfacePoint.X - 0.9) < 0.001;
                Program.Check(changeOk,
                    "a spot placed after SaveNow is kept on song change (loaded " +
                    changeReload.LoadedLines + ")");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (Exception) { }
            }
        }

        private static void LongEmphasisNameCheck()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round3-emph-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var longA = Path.Combine(root, new string('a', 244) + ".lrc");
                var longB = Path.Combine(root, new string('a', 243) + "b.lrc");
                var track = LyricFormat.Parse("[00:01.00]bright word\n", longA, 3.0).Finish();
                var entries = new List<EmphasisEntry>
                {
                    new EmphasisEntry
                    {
                        Line = 0, Word = 0, Time = 1.0, Text = "bright",
                        Effect = "glow", Fx = EmphasisFx.Glow, Reason = "test", Hue = 0
                    }
                };
                string errorA;
                string errorB;
                var wroteA = EmphasisFile.WriteFiles(longA, "Long A", "Artist", "Title", "test", "", entries, out errorA);
                var wroteB = EmphasisFile.WriteFiles(longB, "Long B", "Artist", "Title", "test", "", entries, out errorB);
                var jsonA = EmphasisFile.JsonPathFor(longA);
                var jsonB = EmphasisFile.JsonPathFor(longB);
                var readA = EmphasisFile.LoadForTrack(track, longA);
                var shortPath = Path.Combine(root, "Example - Song.lrc");
                var shortName = Path.GetFileName(EmphasisFile.JsonPathFor(shortPath));
                var jsonAName = string.IsNullOrEmpty(jsonA) ? string.Empty : Path.GetFileName(jsonA);
                var jsonBName = string.IsNullOrEmpty(jsonB) ? string.Empty : Path.GetFileName(jsonB);
                var nameOk = jsonAName.Length > 0 && jsonAName.Length <= 200 &&
                             jsonAName.Length <= 218 && jsonBName.Length > 0 && jsonBName.Length <= 200 &&
                             jsonA != jsonB && shortName == "Example - Song.emph.json";
                Program.Check(wroteA && wroteB && nameOk && !string.IsNullOrEmpty(jsonA) &&
                              !string.IsNullOrEmpty(jsonB) && File.Exists(jsonA) && File.Exists(jsonB) &&
                              File.Exists(EmphasisFile.TxtPathFor(longA)) &&
                              readA != null && readA.Valid && readA.Entries != null && readA.Entries.Count == 1 &&
                              string.IsNullOrEmpty(errorA) && string.IsNullOrEmpty(errorB),
                    "very long lyric file names get short unique emphasis sidecar names that write and load (json " +
                    jsonAName.Length + " chars, wrote " + wroteA + "/" + wroteB + ", read " +
                    (readA != null && readA.Valid) + ", error '" + (errorA ?? string.Empty) + "')");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (Exception) { }
            }
        }

        private static void PauseJumpWhileReloadingCheck()
        {
            var sb = new StringBuilder();
            for (var i = 0; i < 20; i++)
            {
                sb.Append("[00:" + i.ToString("00") + ".00]line " + i + " alpha beta gamma\n");
            }

            var track = LyricFormat.Parse(sb.ToString(), "reload.lrc", 3.0).Finish();
            var c = new LyricConductor();
            c.FindLyrics = delegate(string a, string t) { return track; };
            double u = 1000.0;
            double g = 0.0;
            c.Poll(Snap("Song", 0.0, true, MediaPlaybackState.Playing, u), u, g, 0.5);
            for (var i = 0; i < 30; i++)
            {
                c.Tick(0.1);
                g += 0.1;
                u += 0.1;
            }

            u += 0.5;
            g += 0.5;
            c.Poll(Snap("Song", 18.0, true, MediaPlaybackState.Playing, u), u, g, 0.5);
            u += 0.5;
            g += 0.5;
            var pausedAtStart = c.Poll(Snap("Song", 0.2, false, MediaPlaybackState.Paused, u), u, g, 0.5);
            var noOld = c.Queue.Window.TrueForAll(w => w.Line < 18);
            var backwardOk = pausedAtStart == ConductorEvent.Pause && c.Paused && c.PauseMoved &&
                             !c.Clock.Running && c.LineIndex == 0 && c.Queue.CurrentLine == 0 &&
                             c.Queue.Remaining > 0 && noOld;
            Program.Check(backwardOk,
                "a same-song reload while playing that reports paused at the start marks the moved pause and rebuilds the queue (event " +
                pausedAtStart + ", line " + c.LineIndex + ", queue line " + c.Queue.CurrentLine + ")");

            u += 0.5;
            g += 0.5;
            var resumed = c.Poll(Snap("Song", 0.2, true, MediaPlaybackState.Playing, u), u, g, 0.5);
            Program.Check(resumed == ConductorEvent.Resume && c.LineIndex == 0 && c.Queue.CurrentLine == 0 &&
                          c.Queue.Window.TrueForAll(w => w.Line <= 1),
                "resuming after that reload starts at line 0 with no old line queued");

            var d = new LyricConductor();
            d.FindLyrics = delegate(string a, string t) { return track; };
            u = 2000.0;
            g = 0.0;
            d.Poll(Snap("Song", 0.0, true, MediaPlaybackState.Playing, u), u, g, 0.5);
            for (var i = 0; i < 10; i++)
            {
                d.Tick(0.1);
                g += 0.1;
                u += 0.1;
            }

            u += 0.5;
            g += 0.5;
            d.Poll(Snap("Song", 5.0, true, MediaPlaybackState.Playing, u), u, g, 0.5);
            u += 0.5;
            g += 0.5;
            var forwardPause = d.Poll(Snap("Song", 22.0, false, MediaPlaybackState.Paused, u), u, g, 0.5);
            Program.Check(forwardPause == ConductorEvent.Pause && d.Paused && d.PauseMoved && d.LineIndex == 19 &&
                          d.Queue.CurrentLine <= 19 && d.Queue.Window.TrueForAll(w => w.Line >= 19),
                "a pause after a forward jump marks the moved pause and drops every old line from the queue (event " +
                forwardPause + ", line " + d.LineIndex + ")");

            // A small backwards report on the first pause still stays Pause, but a
            // backwards line change must not keep the later line's word window.
            var e = new LyricConductor { LeadSeconds = 0.0 };
            e.FindLyrics = delegate(string a, string t) { return track; };
            u = 3000.0;
            g = 0.0;
            e.Poll(Snap("Song", 0.0, true, MediaPlaybackState.Playing, u), u, g, 0.016);
            for (var i = 0; i < 22; i++)
            {
                e.Tick(0.1);
                g += 0.1;
                u += 0.1;
            }

            var beforePause = e.Time;
            u += 0.5;
            g += 0.5;
            e.Poll(Snap("Song", beforePause, true, MediaPlaybackState.Playing, u), u, g, 0.016);
            u += 0.5;
            g += 0.5;
            var smallBack = e.Poll(Snap("Song", beforePause - 0.5, false, MediaPlaybackState.Paused, u), u, g, 0.016);
            Program.Check(smallBack == ConductorEvent.Pause && !e.PauseMoved && e.LineIndex == 1 &&
                          e.Queue.CurrentLine == 1 && e.Queue.Window.Exists(w => w.Line == 1),
                "a small backwards pause report keeps the held words and rebuilds the window for the due line (event " +
                smallBack + ", line " + e.LineIndex + ", queue line " + e.Queue.CurrentLine + ")");

            var runtime = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var at = runtime.IndexOf("else if (evt == ConductorEvent.Pause)", StringComparison.Ordinal);
            var to = at < 0 ? -1 : runtime.IndexOf("LogCueLine();", at, StringComparison.Ordinal);
            var block = at >= 0 && to > at ? runtime.Substring(at, to - at) : string.Empty;
            var clearAt = block.IndexOf("ClearWordsForChange();", StringComparison.Ordinal);
            var finishAt = block.IndexOf("_painter.FinishHalfPlaced();", StringComparison.Ordinal);
            Program.Check(block.Contains("_conductor.PauseMoved") && clearAt >= 0 &&
                          finishAt > clearAt,
                "the runtime clears held words on a pause that moved the song place before finishing any half-placed word");
        }

        private static void HalfWrittenCacheCheck()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round3-cache-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var candidate = new LyricCandidate
                {
                    Id = "round3",
                    Artist = "Band",
                    Title = "Song",
                    Duration = 30.0,
                    Timed = true,
                    Lines = 2,
                    Source = "test",
                    Text = "[00:01.00]first line\n[00:05.00]second line\n"
                };
                var wrote = LyricCache.WriteSet(root, "Band", "Song", candidate, 30.0);
                var path = LyricCache.PathFor(root, "Band", "Song");
                var full = File.ReadAllText(path);
                var cut = full.IndexOf("second line", StringComparison.Ordinal);
                var half = full.Substring(0, cut + 6);
                File.WriteAllText(path, half, new UTF8Encoding(false));
                var halfRead = LyricCache.Read(root, "Band", "Song");
                var halfAll = LyricCache.ReadAll(root, "Band", "Song").Count;
                var replaced = LyricCache.WriteSet(root, "Band", "Song", candidate, 30.0);
                var after = LyricCache.Read(root, "Band", "Song");
                var rawText = "[00:01.00]raw old cache line\n";
                var rawWrote = LyricCache.Write(root, "Band", "Raw", rawText);
                var rawRead = LyricCache.Read(root, "Band", "Raw");
                Program.Check(wrote && halfRead == null && halfAll == 0 && replaced &&
                              after != null && after.IndexOf("second line", StringComparison.Ordinal) >= 0 &&
                              LyricCache.ReadAll(root, "Band", "Song").Count == 1,
                    "a half-written cache file is not offered as lyrics and a fresh set replaces it");
                Program.Check(rawWrote && rawRead == rawText,
                    "an older cache file without the completion tag still loads");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (Exception) { }
            }
        }

        private static NowPlayingSnapshot Snap(string title, double position, bool playing,
            MediaPlaybackState state, double unix)
        {
            return new NowPlayingSnapshot
            {
                Artist = "Artist",
                Title = title,
                Position = position,
                Duration = 30.0,
                Playing = playing,
                PlaybackState = state,
                UpdatedUnix = unix,
                HasPosition = true
            };
        }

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
    }
}
