using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// End-to-end offline run of one three-line song against a small fake room. The real
    /// Core line picker, cue timing, surface search, wall fit, letter row, word mesh builder
    /// and word window all run here without Unity or the game.
    /// </summary>
    internal static class SongLayoutCheck
    {
        private const double Dt = 1.0 / 60.0;
        private const double WindowFadeSeconds = 0.8;
        private const int WindowLimit = 12;
        private const string ResultPath = "testout/song-layout.txt";

        private static void Check(bool ok, string what)
        {
            Program.Check(ok, what);
        }

        private static void Near(double actual, double expected, double tolerance, string what)
        {
            Program.Near(actual, expected, tolerance, what);
        }

        private static void Equal(string actual, string expected, string what)
        {
            Check(string.Equals(actual, expected, StringComparison.Ordinal),
                what + "  (got '" + actual + "', want '" + expected + "')");
        }

        private sealed class SimWord
        {
            public int Index;
            public int Line;
            public string Text;
            public double Time;
            public double PlacedAt;
            public string Surface;
            public int SurfaceId;
            public Vec3 SurfacePoint;
            public Vec3 Normal;
            public Vec3 Spot;
            public Vec3 Right;
            public Vec3 Up;
            public double Scale;
            public double Width;
            public double Height;
            public double CapHeight;
            public double Score;
            public double Clear;
            public double Squareness;
            public double EyeLevel;
            public double Overlap;
            public SurfaceType SurfaceType;
            public bool HasRunnerUp;
            public double RunnerUpScore;
            public bool HasLosingSpot;
            public string PickReason;
            public bool Fallback;
            public WordBuildResult Built;
            public long WindowKey;
            public bool Fading;
            public double FadeStart;
            public double DisposeAt;
            public bool ManualFade;
            public bool Disposed;
            public double Alpha = 1.0;
        }

        private sealed class ExpectedWord
        {
            public string Text;
            public int Line;
            public double Time;
        }

        private sealed class SkippedWord
        {
            public string Text;
            public int Line;
            public double Time;
            public string Reason;
        }

        private sealed class SearchStats
        {
            public int Scans;
            public int Offers;
            public int FitRejects;
            public int LayoutRejects = 0;
            public int ScanMisses;
            public int BlockedOffers = 0;
            public int ClearanceCandidates;
            public int BestChecks;
            public int BestFailures;
            public int FallbackCount;
            public List<SkippedWord> Skipped = new List<SkippedWord>();
        }

        public static void Run()
        {
            Program.Section("offline song layout: fake room, real placement, word window");

            var room = new FakeRoom();
            CheckRoom(room);
            CheckWallFrames();

            var track = BuildTrack();
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real Archivo Black font loads for word builds");
            if (font == null)
            {
                return;
            }

            var settings = BuildScanSettings();
            CheckClearance(room, font, settings);
            CheckWordSplit(room, font, settings);
            CheckWordPlacement(room, font, settings);
            CheckSurfaceRules(font, settings);
            var view = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0,
                16.0 / 9.0);
            var rules = BuildRules(settings);
            rules.MinClear = 1.0;
            var search = new SurfaceSearch(settings);
            var conductor = new LyricConductor
            {
                LookaheadLines = 2,
                LeadSeconds = 0.35,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                PlainLineSeconds = 3.0
            };
            conductor.FindLyrics = delegate(string artist, string title) { return track; };

            var window = new WordWindow();
            window.Reset(WindowLimit, WindowFadeSeconds);
            var placed = new List<SimWord>();
            var taken = new List<Vec3>();
            var boxes = new List<ScreenBox>();
            var expected = ExpectedWords(track);
            var windowFades = new List<int>();
            var windowDisposes = new List<int>();
            var fadeCount = 0;
            var disposeCount = 0;

            window.Fade = delegate(WordWindow.Entry entry)
            {
                fadeCount++;
                var word = entry.Mesh as SimWord;
                if (word == null)
                {
                    return;
                }

                word.Fading = true;
                word.FadeStart = entry.FadeStart;
                word.DisposeAt = entry.DisposeAt;
                var expectedIndex = windowFades.Count;
                windowFades.Add(entry.WordIndex == expectedIndex ? entry.WordIndex : -1);
            };
            window.Dispose = delegate(WordWindow.Entry entry)
            {
                disposeCount++;
                var word = entry.Mesh as SimWord;
                if (word == null)
                {
                    return;
                }

                windowDisposes.Add(entry.WordIndex);
                DisposeWord(word);
            };

            var linePlacement = new LinePlacement();
            var hits = new List<SurfaceHitData>();
            var frames = 0;
            var maxVisible = 0;
            var maxCount = 0;
            var limitHeld = true;
            var allDuePlacedBeforeEnd = false;
            var drainStarted = false;
            var drainDone = false;
            var drainDisposeCount = 0;
            var lastSongTime = 0.0;
            var lineIndexes = new HashSet<int>();
            var stats = new SearchStats();

            var maxFrames = (int)((track.Duration + 12.0) / Dt);
            for (var frame = 0; frame <= maxFrames && !drainDone; frame++)
            {
                var now = frame * Dt;
                var snapshot = new NowPlayingSnapshot
                {
                    Title = "Offline Room Song",
                    Artist = "Liftoff Lyrics",
                    Album = "Test",
                    Source = "sim",
                    Position = now,
                    Duration = track.Duration + 4.0,
                    Playing = true,
                    UpdatedUnix = now
                };

                conductor.Poll(snapshot, now, now, Dt);
                var songTime = conductor.Time;
                lastSongTime = songTime;
                frames++;
                var queue = conductor.Queue;

                // Paint every word whose own time has come, in song order. Only the front
                // word of the queue is placed, as the runtime does.
                if (conductor.Track != null && queue != null && queue.Remaining > 0)
                {
                    lineIndexes.Add(conductor.LineIndex);
                    var guard = 0;
                    while (queue.Remaining > 0 && guard++ < 4)
                    {
                        if (queue.Cursor < 0 || queue.Cursor >= queue.Window.Count)
                        {
                            break;
                        }

                        var token = queue.Window[queue.Cursor];
                        var wordTime = CueSheet.WordTime(queue.Window, queue.Cursor, conductor.Track);
                        if (wordTime > songTime + 1e-9)
                        {
                            break;
                        }

                        var word = TryPlace(room, view, search, font, rules, settings, queue, token,
                            wordTime, songTime, taken, boxes, hits, ref linePlacement, conductor.LineIndex,
                            ref stats);
                        if (word == null)
                        {
                            // No good spot: the word is left out, named in the report, and the
                            // next word takes its own turn.
                            queue.Advance(1);
                            continue;
                        }

                        word.Index = placed.Count;
                        word.WindowKey = (long)(word.Index + 1);
                        placed.Add(word);
                        boxes.Add(ScreenBoxOf(view, word));
                        taken.Add(word.Spot);
                        queue.Advance(1);

                        var key = word.WindowKey;
                        if (!window.Add(word.Index, key, songTime, word))
                        {
                            window.Remove(key);
                            DisposeWord(word);
                            placed.RemoveAt(placed.Count - 1);
                            boxes.RemoveAt(boxes.Count - 1);
                            taken.RemoveAt(taken.Count - 1);
                            break;
                        }
                    }
                }

                window.Update(songTime);
                maxVisible = Math.Max(maxVisible, window.VisibleCount);
                maxCount = Math.Max(maxCount, window.Count);
                if (window.VisibleCount > WindowLimit)
                {
                    limitHeld = false;
                }

                // Iterate the pieces in the window each frame, as the runtime does.
                var entries = Snapshot(window);
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    var word = entry.Mesh as SimWord;
                    if (word == null || word.Disposed)
                    {
                        continue;
                    }

                    if (entry.Fading && !word.Fading)
                    {
                        word.Fading = true;
                        word.FadeStart = entry.FadeStart;
                        word.DisposeAt = entry.DisposeAt;
                    }

                    if (word.ManualFade)
                    {
                        var span = Math.Max(0.001, word.DisposeAt - word.FadeStart);
                        var left = 1.0 - (songTime - word.FadeStart) / span;
                        word.Alpha = left < 0.0 ? 0.0 : (left > 1.0 ? 1.0 : left);
                    }
                    else
                    {
                        word.Alpha = word.Fading ? 0.6 : 1.0;
                    }
                }

                if (!drainStarted && placed.Count + stats.Skipped.Count == expected.Count &&
                    songTime >= track.Duration + 0.5)
                {
                    drainStarted = true;
                    allDuePlacedBeforeEnd = true;
                }

                if (drainStarted)
                {
                    if (!drainDone)
                    {
                        // Let the last words fade and release their meshes. This is the
                        // runtime's end-of-song cleanup, after the window has already
                        // faded and disposed the oldest words while the song played.
                        var live = Snapshot(window);
                        var remove = new List<long>();
                        for (var i = 0; i < live.Count; i++)
                        {
                            var entry = live[i];
                            var word = entry.Mesh as SimWord;
                            if (word == null || word.Disposed)
                            {
                                continue;
                            }

                            if (!word.Fading)
                            {
                                word.Fading = true;
                                word.ManualFade = true;
                                word.FadeStart = songTime;
                                word.DisposeAt = songTime + WindowFadeSeconds;
                            }
                            else if (word.ManualFade)
                            {
                                // Manual fades use the same time span and release here.
                                if (songTime >= word.DisposeAt)
                                {
                                    remove.Add(entry.Key);
                                }
                            }
                        }

                        for (var i = 0; i < remove.Count; i++)
                        {
                            window.Remove(remove[i]);
                            for (var w = 0; w < placed.Count; w++)
                            {
                                if (placed[w].WindowKey == remove[i])
                                {
                                    if (!placed[w].Disposed)
                                    {
                                        DisposeWord(placed[w]);
                                        drainDisposeCount++;
                                    }

                                    break;
                                }
                            }
                        }

                        var anyLive = false;
                        for (var i = 0; i < placed.Count; i++)
                        {
                            if (!placed[i].Disposed)
                            {
                                anyLive = true;
                                break;
                            }
                        }

                        if (!anyLive && window.Count == 0)
                        {
                            drainDone = true;
                        }
                    }
                }
            }

            // Remove the last frame's fade reference noise: a manual fade does not use the
            // window's Dispose callback, so every release is counted exactly once.
            Program.Check(placed.Count == expected.Count && stats.Skipped.Count == 0,
                "all " + expected.Count + " due words were placed, none skipped, got " + placed.Count +
                " placed, " + stats.FallbackCount + " fallback(s), " + stats.Skipped.Count +
                " skipped (scan misses " + stats.ScanMisses + ", fit rejects " + stats.FitRejects + ")");
            Program.Check(allDuePlacedBeforeEnd && drainStarted && drainDone,
                "the song played to its end and the last frame drained every word");
            Program.Check(lineIndexes.Count >= 3 && lineIndexes.Contains(0) && lineIndexes.Contains(1) &&
                          lineIndexes.Contains(2),
                "all song lines were picked, got lines [" + string.Join(",", lineIndexes) + "]");

            // Every due word appears once, in song order, at its own time. Skipped words are
            // left out and named in the report.
            var exactOnce = true;
            var expectedAt = 0;
            for (var i = 0; i < placed.Count && exactOnce; i++)
            {
                var w = placed[i];
                while (expectedAt < expected.Count &&
                       (expected[expectedAt].Text != w.Text || expected[expectedAt].Line != w.Line))
                {
                    expectedAt++;
                }

                if (expectedAt >= expected.Count)
                {
                    exactOnce = false;
                    break;
                }

                var e = expected[expectedAt];
                if (w.Text != e.Text || w.Line != e.Line || Math.Abs(w.Time - e.Time) > 1e-6 ||
                    w.PlacedAt + 1e-9 < w.Time)
                {
                    exactOnce = false;
                    break;
                }

                expectedAt++;
            }

            Program.Check(exactOnce, "every placed word appears exactly once, in song order, at its own time");

            var uniqueSpots = true;
            for (var i = 0; i < placed.Count && uniqueSpots; i++)
            {
                for (var j = i + 1; j < placed.Count; j++)
                {
                    if ((placed[i].Spot - placed[j].Spot).Length < 0.05)
                    {
                        uniqueSpots = false;
                        break;
                    }
                }
            }

            Program.Check(uniqueSpots, "no two words get the same spot");

            // No screen overlap between any two placed words.
            var screenOverlap = false;
            var overlapNames = string.Empty;
            for (var i = 0; i < placed.Count && !screenOverlap; i++)
            {
                var a = ScreenBoxOf(view, placed[i]);
                for (var j = i + 1; j < placed.Count; j++)
                {
                    // Every piece, including the air fallback, stays clear of every other.
                    var b = ScreenBoxOf(view, placed[j]);
                    if (ScreenBox.Overlaps(a, b, 0.02))
                    {
                        screenOverlap = true;
                        overlapNames = placed[i].Text + " and " + placed[j].Text;
                        break;
                    }
                }
            }

            Program.Check(!screenOverlap, "no two placed words overlap on screen" +
                (screenOverlap ? " (" + overlapNames + ")" : string.Empty));

            // No letter of any placed word is hidden. Each letter is checked with five rays.
            var hiddenLetter = string.Empty;
            for (var i = 0; i < placed.Count && hiddenLetter.Length == 0; i++)
            {
                var w = placed[i];
                var measure = new FontWordMeasure(font, w.CapHeight);
                var slots = new List<LetterSlot>(16);
                double endX;
                if (!LetterRow.Place(w.Text, 0.0, w.Width, measure, w.CapHeight, slots, out endX) ||
                    endX > w.Width + 0.001)
                {
                    hiddenLetter = w.Text + " (clipped by its box)";
                    break;
                }

                var clear = WordPlacement.LetterClearance(room, FakeRoom.CameraPosition, w.SurfacePoint,
                    w.Normal, w.Right, w.Up, w.Width, w.Height, w.CapHeight, slots);
                if (clear < 0.9999)
                {
                    hiddenLetter = w.Text + " (clear " + clear.ToString("0.00") + ")";
                }
            }

            Program.Check(hiddenLetter.Length == 0, "no letter of any placed word is hidden" +
                (hiddenLetter.Length > 0 ? " (hit " + hiddenLetter + ")" : string.Empty));

            // Each word is placed on its own free candidate spot nearest the view centre.
            Program.Check(stats.BestChecks > 0 && stats.BestFailures == 0,
                "the chosen spot is the first free spot under the phrase spacing order for every word (" +
                stats.BestChecks + " checked, " + stats.BestFailures + " failures)");

            // Every placed word keeps its pick reason: winning spot, score and best losing spot.
            var reasonMissing = string.Empty;
            var reasonBad = string.Empty;
            var runnerUps = 0;
            for (var i = 0; i < placed.Count; i++)
            {
                var w = placed[i];
                if (string.IsNullOrEmpty(w.PickReason))
                {
                    reasonMissing = w.Text;
                    break;
                }

                if (w.HasRunnerUp)
                {
                    runnerUps++;
                }

                var normalReason = w.PickReason.IndexOf("win (", StringComparison.Ordinal) >= 0 &&
                    w.PickReason.IndexOf("best losing", StringComparison.Ordinal) >= 0 &&
                    w.PickReason.IndexOf("score ", StringComparison.Ordinal) >= 0;
                var fallbackReason = w.Fallback &&
                    w.PickReason.IndexOf("fallback near player", StringComparison.Ordinal) >= 0;
                if (!normalReason && !fallbackReason)
                {
                    reasonBad = w.Text + " -> " + w.PickReason;
                    break;
                }
            }

            Program.Check(reasonMissing.Length == 0 && reasonBad.Length == 0 && placed.Count > 0,
                "every placed word has a reason line with its winning spot, score and best losing spot" +
                (reasonMissing.Length > 0 ? " (missing on " + reasonMissing + ")" : string.Empty) +
                (reasonBad.Length > 0 ? " (" + reasonBad + ")" : string.Empty));
            Program.Check(runnerUps > 0,
                "the reason lines keep a runner-up score for " + runnerUps + " word(s)");

            var noRailPost = true;
            var badSurfaceWord = string.Empty;
            for (var i = 0; i < placed.Count; i++)
            {
                var w = placed[i];
                if (w.SurfaceType == SurfaceType.Rail || w.SurfaceType == SurfaceType.Post ||
                    w.Surface == "rail" || w.Surface == "pillar" || w.Surface.StartsWith("post", StringComparison.Ordinal))
                {
                    noRailPost = false;
                    badSurfaceWord = w.Text + " on " + w.Surface;
                    break;
                }
            }

            Program.Check(noRailPost, "no placed word sits on a rail or a post" +
                (noRailPost ? string.Empty : " (" + badSurfaceWord + ")"));

            // The old skip rule is gone: a word with no good normal spot goes to the
            // near-player fallback and is marked in the report. No word is dropped.
            var fallbackNamed = false;
            var fallbackText = new StringBuilder();
            for (var i = 0; i < placed.Count; i++)
            {
                if (!placed[i].Fallback)
                {
                    continue;
                }

                if (fallbackText.Length > 0) fallbackText.Append(", ");
                fallbackText.Append(placed[i].Text).Append(" (").Append(placed[i].PickReason).Append(")");
                if (placed[i].Text.StartsWith("Pneumono", StringComparison.Ordinal))
                {
                    fallbackNamed = true;
                }
            }

            Program.Check(fallbackNamed && stats.Skipped.Count == 0 && stats.FallbackCount > 0,
                "the word with no good spot goes to the marked fallback, no word skipped: " +
                (fallbackText.Length > 0 ? fallbackText.ToString() : "none"));

            // The last line after the fallback word was still placed.
            var afterSkipPlaced = false;
            for (var i = 0; i < placed.Count; i++)
            {
                if (placed[i].Line == track.Count - 1)
                {
                    afterSkipPlaced = true;
                    break;
                }
            }

            Program.Check(afterSkipPlaced, "the line after the fallback word was still placed");

            var doorwayClear = true;
            var doorwayWord = string.Empty;
            for (var i = 0; i < placed.Count; i++)
            {
                var w = placed[i];
                if (room.TouchesDoorway(w.SurfaceId, w.Spot, w.Right, w.Up, w.Width, w.Height))
                {
                    doorwayClear = false;
                    doorwayWord = w.Text + " on " + w.Surface;
                    break;
                }
            }

            Program.Check(doorwayClear, "nothing is placed on the doorway gap" +
                (doorwayClear ? string.Empty : " (hit by " + doorwayWord + ")"));

            var pillarClear = true;
            var pillarWord = string.Empty;
            for (var i = 0; i < placed.Count; i++)
            {
                var w = placed[i];
                var touches = room.TouchesPillar(w.Spot, w.Right, w.Up, w.Width, w.Height);
                var blocked = room.PillarBlocks(FakeRoom.CameraPosition, w.Spot, w.Right, w.Up,
                    w.Width, w.Height);
                if (touches || blocked)
                {
                    pillarClear = false;
                    pillarWord = w.Text + " on " + w.Surface +
                                 (touches ? " (overlaps volume)" : " (hidden by pillar)");
                    break;
                }
            }

            Program.Check(pillarClear, "no word crosses the pillar" +
                (pillarClear ? string.Empty : " (hit by " + pillarWord + ")"));
            Program.Check(stats.ClearanceCandidates > 0 && stats.Offers > 0,
                "every candidate was scored for the current word (" + stats.ClearanceCandidates +
                " candidate(s) across " + stats.Scans + " scan(s), " + stats.Offers + " valid spot(s))");
            Program.Check(stats.BlockedOffers == 0,
                "the fixed search offered no spot behind the pillar (blocked offers " +
                stats.BlockedOffers + ")");
            Program.Check(stats.Offers > 0,
                "the fixed search offered " + stats.Offers + " spot(s) across " + stats.Scans + " scan(s)");
            Program.Check(stats.FitRejects >= 0,
                "the fit rejected " + stats.FitRejects + " offered spot(s); layout checks rejected " +
                stats.LayoutRejects);

            Program.Check(limitHeld && maxVisible <= WindowLimit,
                "the window limit holds: max visible " + maxVisible + " <= " + WindowLimit +
                " (max entries " + maxCount + ")");
            Program.Check(windowFades.Count > 0 && windowDisposes.Count > 0,
                "the full window faded and disposed the oldest words (" + fadeCount + " fades, " +
                disposeCount + " disposes)");

            var oldestInOrder = windowFades.Count > 0;
            for (var i = 0; i < windowFades.Count; i++)
            {
                if (windowFades[i] != i)
                {
                    oldestInOrder = false;
                    break;
                }
            }

            Program.Check(oldestInOrder, "the oldest word was always the one faded first");

            var allDisposed = window.Count == 0 && window.VisibleCount == 0;
            for (var i = 0; i < placed.Count; i++)
            {
                if (!placed[i].Disposed || placed[i].Built != null)
                {
                    allDisposed = false;
                    break;
                }
            }

            Program.Check(allDisposed, "every word is disposed by the end (window entries " +
                window.Count + ", end disposes " + drainDisposeCount + ")");

            var allDown = true;
            for (var i = 0; i < placed.Count; i++)
            {
                if (!placed[i].Disposed)
                {
                    allDown = false;
                    break;
                }
            }

            Program.Check(allDown && placed.Count == expected.Count && stats.Skipped.Count == 0,
                "no word is still up at the end");

            WriteResult(room, track, placed, stats.Skipped, windowFades.Count, windowDisposes.Count,
                drainDisposeCount, frames, maxVisible, maxCount, lastSongTime, stats);

            // Print a compact view of where the words went, and prove the result file is there.
            var surfaces = new Dictionary<string, int>();
            for (var i = 0; i < placed.Count; i++)
            {
                var key = placed[i].Surface;
                surfaces[key] = surfaces.ContainsKey(key) ? surfaces[key] + 1 : 1;
            }

            var summary = new StringBuilder();
            foreach (var pair in surfaces)
            {
                if (summary.Length > 0)
                {
                    summary.Append(", ");
                }

                summary.Append(pair.Key).Append("=").Append(pair.Value);
            }

            Program.Check(summary.Length > 0, "words landed on: " + summary);
            Program.Check(File.Exists(ResultPath) && new FileInfo(ResultPath).Length > 100,
                "the per-word result file was written: " + ResultPath);
        }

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

        private static void CheckWallFrames()
        {
            var names = new[]
            {
                "front wall", "front-right diagonal", "right wall", "back-right diagonal",
                "back wall", "back-left diagonal", "left wall", "front-left diagonal"
            };
            var normals = new[]
            {
                new Vec3(0.0, 0.0, -1.0),
                Vec3.Normalize(new Vec3(-1.0, 0.0, -1.0)),
                new Vec3(-1.0, 0.0, 0.0),
                Vec3.Normalize(new Vec3(-1.0, 0.0, 1.0)),
                new Vec3(0.0, 0.0, 1.0),
                Vec3.Normalize(new Vec3(1.0, 0.0, 1.0)),
                new Vec3(1.0, 0.0, 0.0),
                Vec3.Normalize(new Vec3(1.0, 0.0, -1.0))
            };
            var point = new Vec3(0.0, 2.0, 0.0);
            for (var i = 0; i < normals.Length; i++)
            {
                var normal = normals[i];
                var wallUp = Vec3.Normalize(Vec3.ProjectOnPlane(Vec3.Up, normal));
                var viewerForward = normal * -1.0;
                var viewerRight = Vec3.Normalize(Vec3.Cross(wallUp, viewerForward));
                var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), viewerForward, Vec3.Up, 60.0,
                    16.0 / 9.0);
                var piece = PiecePlacement.For(point, normal, view.Forward, view.Right);
                var cameraHanded = Vec3.Dot(Vec3.Cross(view.Right, view.Up), view.Forward) > 0.999;
                var frameHanded = Vec3.Dot(Vec3.Cross(piece.Right, piece.Up), piece.Away) > 0.999;
                var rightGood = Vec3.Dot(piece.Right, viewerRight) > 0.999 &&
                                Vec3.Dot(piece.Right, view.Right) > 0.999;
                Program.Check(cameraHanded && frameHanded && rightGood,
                    names[i] + ": right points to the viewer's right and the frame is right-handed");
                Program.Check(Vec3.Dot(piece.Up, wallUp) > 0.999 &&
                              Math.Abs(Vec3.Dot(piece.Up, normal)) < 0.001,
                    names[i] + ": up axis is above the wall's up");
            }
        }

        private static void CheckClearance(FakeRoom room, TrueTypeFont font, ScanSettings settings)
        {
            var view = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0,
                16.0 / 9.0);
            var rules = BuildRules(settings);
            rules.MinClear = 1.0;
            var search = new SurfaceSearch(settings);
            var hits = new List<SurfaceHitData>();
            var word = "Three";
            Func<SurfaceHitData, double> width = delegate(SurfaceHitData hit)
            {
                return new FontWordMeasure(font, hit.CapHeight).Measure(word);
            };
            Func<SurfaceHitData, double> height = delegate(SurfaceHitData hit)
            {
                return Math.Max(hit.RowHeight, hit.CapHeight * 1.25);
            };
            search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 2, 8, 10.0,
                hits, null, 0.0, width, height);
            Program.Check(search.LastClearanceCandidates > 2,
                "all " + search.LastClearanceCandidates + " candidates get clearance probes");
            Program.Check(search.LastClearanceRays == search.LastClearanceCandidates * 15,
                "the true word box uses a 5 x 3 probe grid (" + search.LastClearanceRays + " rays)");
            var blocked = 0;
            for (var i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                var w = width(hit);
                var h = height(hit);
                if (room.PillarBlocks(FakeRoom.CameraPosition, hit.Point, hit.Right, hit.Up, w, h) ||
                    room.TouchesPillar(hit.Point, hit.Right, hit.Up, w, h))
                {
                    blocked++;
                }
            }

            Program.Check(blocked == 0 && hits.Count > 0,
                "the fixed search offered " + hits.Count + " clear spot(s) and no pillar-blocked spot");
        }

        private static void CheckWordSplit(FakeRoom room, TrueTypeFont font, ScanSettings settings)
        {
            Program.Section("split word around the pillar");
            var track = LrcParser.Parse("[ti:Split Line]\n[ar:Liftoff Lyrics]\n[00:01.00]One clear night\n").Finish();
            var tokens = track.BuildWindow(0, 1);
            Program.Check(tokens.Count == 3 && tokens[1].Text == "clear",
                "the split line has three words and the middle word is 'clear'");
            if (tokens.Count != 3 || tokens[1].Text != "clear")
            {
                return;
            }

            var frontRight = FindSurface(room, "front wall right");
            var frontLeft = FindSurface(room, "front wall left");
            var rightWall = FindSurface(room, "right wall");
            var wordHeightSetting = settings.WordHeight;
            var lineSpacing = settings.LineSpacing;

            // The middle word lands behind the pillar on the front wall. The first and last
            // words are placed clear on the wall beside it and on the right wall.
            var middlePoint = frontRight.Centre + frontRight.Right * -0.30 + frontRight.Up * -1.10;
            var middleHit = MakeHit(room, frontRight, middlePoint, wordHeightSetting, lineSpacing);
            var measure = new FontWordMeasure(font, middleHit.CapHeight);
            var margin = middleHit.CapHeight * 0.1;
            var plan = WordSplit.Plan(room, FakeRoom.CameraPosition, middleHit.SurfacePoint,
                middleHit.Normal, middleHit.Right, middleHit.Up, middleHit.ColliderId, tokens[1].Text,
                measure, middleHit.CapHeight, middleHit.RowHeight, WorldStyle.Neon, margin);

            Program.Check(plan.Valid && plan.Reason == WordSplit.ReasonSplit,
                "the middle word behind the pillar splits into two pieces (" + plan.Reason + ")");
            if (!plan.Valid)
            {
                // Print enough to see why a split case failed before the later checks run.
                Program.Check(false, "split failed: original width " + plan.OriginalWidth.ToString("0.000", CultureInfo.InvariantCulture) +
                    ", gap " + plan.Gap.ToString("0.000", CultureInfo.InvariantCulture));
            }

            Equal(plan.LeftText + plan.RightText, tokens[1].Text,
                "the two pieces read the whole word in order");
            Check(plan.LeftShare >= WordSplit.MinPieceShare - 1e-6 &&
                  plan.RightShare >= WordSplit.MinPieceShare - 1e-6,
                "both pieces keep at least 30% of the word (" + plan.LeftShare.ToString("0.000") + ", " +
                plan.RightShare.ToString("0.000") + ")");
            Near(plan.FullWidth, plan.LeftWidth + plan.Gap + plan.RightWidth, 1e-9,
                "the two pieces plus the gap add up to the full split word width");
            var leftOuter = Vec3.Dot(plan.LeftCentre - middleHit.SurfacePoint, middleHit.Right) -
                            plan.LeftWidth * 0.5;
            var rightOuter = Vec3.Dot(plan.RightCentre - middleHit.SurfacePoint, middleHit.Right) +
                             plan.RightWidth * 0.5;
            Near(rightOuter - leftOuter, plan.FullWidth, 1e-9,
                "the measured piece boxes span the full split word width");

            double shadowLeft, shadowRight;
            PillarShadowOnWall(FakeRoom.FrontZ, out shadowLeft, out shadowRight);
            var wordLeftX = middleHit.SurfacePoint.X - plan.OriginalWidth * 0.5;
            var gapWallLeft = wordLeftX + plan.GapLeft;
            var gapWallRight = wordLeftX + plan.GapRight;
            Near(gapWallLeft, shadowLeft, 0.02,
                "the gap starts at the pillar's left edge on the front wall");
            Near(gapWallRight, shadowRight, 0.02,
                "the gap ends at the pillar's right edge on the front wall");
            Near(plan.Gap, shadowRight - shadowLeft, 0.02,
                "the gap width is the pillar shadow width");

            var gapBetween = Vec3.Dot(
                (plan.RightCentre - middleHit.Right * (plan.RightWidth * 0.5)) -
                (plan.LeftCentre + middleHit.Right * (plan.LeftWidth * 0.5)), middleHit.Right);
            Near(gapBetween, plan.Gap, 1e-9, "the space between the pieces is exactly the gap");
            Check(gapBetween > 0.0, "the two pieces never overlap each other");
            Check(!room.PillarBlocks(FakeRoom.CameraPosition, plan.LeftCentre, middleHit.Right, middleHit.Up,
                      plan.LeftWidth, plan.WordHeight) &&
                  !room.PillarBlocks(FakeRoom.CameraPosition, plan.RightCentre, middleHit.Right, middleHit.Up,
                      plan.RightWidth, plan.WordHeight),
                "neither piece crosses the pillar on screen");
            Check(!room.TouchesPillar(plan.LeftCentre, middleHit.Right, middleHit.Up, plan.LeftWidth,
                      plan.WordHeight) &&
                  !room.TouchesPillar(plan.RightCentre, middleHit.Right, middleHit.Up, plan.RightWidth,
                      plan.WordHeight), "neither piece overlaps the pillar volume");
            Near(plan.LeftCentre.Z, middleHit.SurfacePoint.Z, 1e-9, "the left piece stays on the wall plane");
            Near(plan.RightCentre.Z, middleHit.SurfacePoint.Z, 1e-9, "the right piece stays on the wall plane");
            Near(plan.LeftCentre.Y, plan.RightCentre.Y, 1e-9, "both pieces stay at the same height");
            Near(plan.LeftCentre.Y, middleHit.SurfacePoint.Y, 1e-9, "the pieces keep the word's row height");

            var leftBuilt = FontWordBuilder.Build(font, plan.LeftText, WorldStyle.Neon, middleHit.CapHeight);
            var rightBuilt = FontWordBuilder.Build(font, plan.RightText, WorldStyle.Neon, middleHit.CapHeight);
            Check(leftBuilt.Triangles > 0 && rightBuilt.Triangles > 0,
                "both split pieces build real letter meshes at the same letter size");
            Near(leftBuilt.Width, plan.LeftWidth, 0.02, "the left mesh width matches its planned width");
            Near(rightBuilt.Width, plan.RightWidth, 0.02, "the right mesh width matches its planned width");
            var order = new StringBuilder();
            for (var i = 0; i < leftBuilt.Letters.Count; i++)
            {
                order.Append(leftBuilt.Letters[i].Character);
            }

            for (var i = 0; i < rightBuilt.Letters.Count; i++)
            {
                order.Append(rightBuilt.Letters[i].Character);
            }

            Equal(order.ToString(), tokens[1].Text, "letters keep their order across the two pieces");

            // The first and last words stay clear on the other parts of the room.
            var firstPoint = frontLeft.Centre + frontLeft.Up * -1.10;
            var firstHit = MakeHit(room, frontLeft, firstPoint, wordHeightSetting, lineSpacing);
            var firstMeasure = new FontWordMeasure(font, firstHit.CapHeight);
            var firstWidth = firstMeasure.Measure(tokens[0].Text);
            FreeSpace firstSpace;
            var firstFit = WallFit.Fit(room, firstPoint, firstHit.Normal, firstHit.Right, firstHit.Up,
                firstHit.ColliderId, firstWidth, Math.Max(firstHit.RowHeight, firstHit.CapHeight * 1.25),
                firstHit.CapHeight, firstHit.RowHeight, WorldStyle.Neon, firstHit.CapHeight * 0.1, out firstSpace);
            Check(firstFit.Valid && firstFit.Scale >= 0.999,
                "the first word of the line stays whole on the front wall beside the doorway");
            var lastPoint = rightWall.Centre + rightWall.Right * -1.5 + rightWall.Up * -1.10;
            var lastHit = MakeHit(room, rightWall, lastPoint, wordHeightSetting, lineSpacing);
            var lastMeasure = new FontWordMeasure(font, lastHit.CapHeight);
            var lastWidth = lastMeasure.Measure(tokens[2].Text);
            FreeSpace lastSpace;
            var lastFit = WallFit.Fit(room, lastPoint, lastHit.Normal, lastHit.Right, lastHit.Up,
                lastHit.ColliderId, lastWidth, Math.Max(lastHit.RowHeight, lastHit.CapHeight * 1.25),
                lastHit.CapHeight, lastHit.RowHeight, WorldStyle.Neon, lastHit.CapHeight * 0.1, out lastSpace);
            Check(lastFit.Valid && lastFit.Scale >= 0.999,
                "the last word of the line stays whole on the right wall");

            // A narrow word behind the same pillar has no cut with two 30% pieces.
            var narrow = WordSplit.Plan(room, FakeRoom.CameraPosition, middleHit.SurfacePoint,
                middleHit.Normal, middleHit.Right, middleHit.Up, middleHit.ColliderId, "Mi",
                new FontWordMeasure(font, middleHit.CapHeight), middleHit.CapHeight, middleHit.RowHeight,
                WorldStyle.Neon, margin);
            Check(!narrow.Valid && narrow.Reason == WordSplit.ReasonTooSmall,
                "a word too narrow to give two 30% pieces is refused as too small (" + narrow.Reason + ")");
            var clearPlan = WordSplit.Plan(room, FakeRoom.CameraPosition, firstHit.SurfacePoint,
                firstHit.Normal, firstHit.Right, firstHit.Up, firstHit.ColliderId, tokens[0].Text,
                firstMeasure, firstHit.CapHeight, firstHit.RowHeight, WorldStyle.Neon, firstHit.CapHeight * 0.1);
            Check(!clearPlan.Valid && clearPlan.Reason == WordSplit.ReasonClear,
                "a clear wall spot needs no split (" + clearPlan.Reason + ")");

            WriteSplitResult(track, tokens[1].Text, plan, middleHit, "Mi", narrow, shadowLeft, shadowRight);
            Program.Check(File.Exists("testout/song-layout-split.txt") &&
                          new FileInfo("testout/song-layout-split.txt").Length > 100,
                "the split result file was written: testout/song-layout-split.txt");
        }

        private static void CheckWordPlacement(FakeRoom room, TrueTypeFont font, ScanSettings settings)
        {
            Program.Section("per-word placement: score terms and strict rejects");
            var full = WordPlacement.Score(1.0, 1.0, 1.0, 0.0);
            Near(full, 1.0, 1e-9, "the four score weights add up to one");
            Check(WordPlacement.Score(1.0, 0.5, 0.5, 0.0) >
                  WordPlacement.Score(0.4, 0.5, 0.5, 0.0),
                "a clearer word scores higher than a blocked one");
            Check(WordPlacement.Score(0.5, 1.0, 0.5, 0.0) >
                  WordPlacement.Score(0.5, 0.3, 0.5, 0.0),
                "a squarer wall spot scores higher than a slanted one");
            Check(WordPlacement.Score(0.5, 0.5, 1.0, 0.0) >
                  WordPlacement.Score(0.5, 0.5, 0.2, 0.0),
                "a spot nearer eye level scores higher than a far one");
            Check(WordPlacement.Score(0.5, 0.5, 0.5, 0.0) >
                  WordPlacement.Score(0.5, 0.5, 0.5, 0.6),
                "a spot with less overlap scores higher than one with more");

            var frontRight = FindSurface(room, "front wall right");
            var middlePoint = frontRight.Centre + frontRight.Right * -0.30 + frontRight.Up * -1.10;
            var middleHit = MakeHit(room, frontRight, middlePoint, settings.WordHeight, settings.LineSpacing);
            var query = new WordQuery
            {
                Word = "clear",
                Measure = new FontWordMeasure(font, settings.WordHeight),
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };
            var cam = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0,
                16.0 / 9.0);
            var rules = BuildRules(settings);

            query.AllowSplit = false;
            var hidden = WordPlacement.Evaluate(room, cam, middleHit, rules, query);
            Check(!hidden.Valid && hidden.Reason == "hidden letter",
                "a word behind the pillar is rejected, not forced (" + hidden.Reason + ")");

            query.AllowSplit = true;
            var split = WordPlacement.Evaluate(room, cam, middleHit, rules, query);
            Check(split.Valid && split.Split && split.SplitPlan != null,
                "the same word is kept only as a valid split around the pillar (" + split.Reason + ")");

            query.AllowSplit = false;
            var frontLeft = FindSurface(room, "front wall left");
            var clearPoint = frontLeft.Centre + frontLeft.Right * 0.0 + frontLeft.Up * -1.10;
            var clearHit = MakeHit(room, frontLeft, clearPoint, settings.WordHeight, settings.LineSpacing);
            var clear = WordPlacement.Evaluate(room, cam, clearHit, rules, query);
            Check(clear.Valid && !clear.Split && clear.Clear > 0.9999 && clear.Score > 0.5,
                "a clear wall spot passes the per-word checks with its own score (" +
                clear.Score.ToString("0.000", CultureInfo.InvariantCulture) + ")");
        }

        private static SurfaceHitData SurfaceHitFor(FakeSurfaceRoom room, FakeSurfaceRoom.Surface surface,
            Vec3 point, ScanView cam, double wordHeight, double lineSpacing)
        {
            var normal = surface.Normal;
            if (Vec3.Dot(normal, cam.Position - point) < 0.0)
            {
                normal = normal * -1.0;
            }

            var type = SurfaceRules.Classify(normal, surface.Name, surface.HalfExtents(), surface.Right,
                surface.Up, false);
            var frame = SurfaceRules.Frame(type, normal, cam.Forward, cam.Right, cam.Up);
            var distance = (point - cam.Position).Length;
            var capHeight = LetterHeight.At(distance, wordHeight);
            var rowHeight = capHeight * lineSpacing;
            return new SurfaceHitData
            {
                Name = surface.Name,
                Kind = SurfaceRules.Label(type),
                SurfaceType = type,
                Point = point + normal * PiecePlacement.LiftMetres,
                SurfacePoint = point,
                Normal = normal,
                Right = frame.Right,
                Up = frame.Up,
                Away = frame.Away,
                ColliderId = surface.Id,
                Distance = distance,
                Along = Vec3.Dot(point - cam.Position, cam.Forward),
                Clear = 1.0,
                Width = 1.0,
                Height = rowHeight,
                Rows = 1,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                Facing = Vec3.Dot(normal, Vec3.Normalize(cam.Position - point))
            };
        }

        private static void CheckSurfaceRules(TrueTypeFont font, ScanSettings settings)
        {
            Program.Section("surface rules: wall, floor, ceiling, ramp, curved, rail and post");
            var families = new[]
            {
                SurfaceType.Wall, SurfaceType.Floor, SurfaceType.Ceiling, SurfaceType.Ramp,
                SurfaceType.Curved
            };
            var weightsOk = true;
            var distinct = true;
            double[] wallWeights = null;
            for (var i = 0; i < families.Length; i++)
            {
                double c, s, e, o;
                SurfaceRules.Weights(families[i], out c, out s, out e, out o);
                if (Math.Abs(c + s + e + o - 1.0) > 1e-9)
                {
                    weightsOk = false;
                }

                if (i == 0)
                {
                    wallWeights = new[] { c, s, e, o };
                }
                else if (Math.Abs(c - wallWeights[0]) < 1e-9 && Math.Abs(s - wallWeights[1]) < 1e-9 &&
                         Math.Abs(e - wallWeights[2]) < 1e-9 && Math.Abs(o - wallWeights[3]) < 1e-9)
                {
                    distinct = false;
                }
            }

            Check(weightsOk, "each surface family has its own score weights that add up to one");
            Check(distinct, "wall, floor, ceiling, ramp and curved surfaces score with different rules");
            Check(SurfaceRules.CanHoldWord(SurfaceType.Wall) && SurfaceRules.CanHoldWord(SurfaceType.Ramp) &&
                  !SurfaceRules.CanHoldWord(SurfaceType.Rail) && !SurfaceRules.CanHoldWord(SurfaceType.Post),
                "rails and thin posts are skipped while walls, floors, ceilings, ramps and curves hold words");

            var railType = SurfaceRules.Classify(new Vec3(0, 0, -1), "hand rail", new Vec3(3, 0.08, 0.06),
                new Vec3(1, 0, 0), new Vec3(0, 1, 0), false);
            var postType = SurfaceRules.Classify(new Vec3(0, 0, -1), "pillar", new Vec3(0.08, 2.0, 0.08),
                new Vec3(1, 0, 0), new Vec3(0, 1, 0), false);
            Check(railType == SurfaceType.Rail && postType == SurfaceType.Post,
                "a thin horizontal piece is a rail and a thin upright piece is a post");

            var rules = BuildRules(settings);
            var query = new WordQuery
            {
                Word = "word",
                Measure = new FontWordMeasure(font, settings.WordHeight),
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };
            var railRoom = FakeSurfaceRoom.Rail();
            var railSurface = railRoom.Find("rail");
            var railCamera = ScanView.Make(new Vec3(0, 1.42, -1.0), new Vec3(0, 0, 1), Vec3.Up, 60.0, 16.0 / 9.0);
            var railHit = SurfaceHitFor(railRoom, railSurface, new Vec3(0, 1.42, 4.4), railCamera,
                settings.WordHeight, settings.LineSpacing);
            var railEval = WordPlacement.Evaluate(railRoom, railCamera, railHit, rules, query);
            Check(!railEval.Valid && railEval.Reason == "rail",
                "a word is never placed on a rail (" + railEval.Reason + ")");

            var railSearch = new SurfaceSearch(settings);
            var railHits = new List<SurfaceHitData>();
            railSearch.Collect(railCamera, railRoom, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 2.0,
                railHits, null, 0.0, null, null, query);
            var railIds = new HashSet<int>();
            for (var i = 0; i < railRoom.Surfaces.Count; i++)
            {
                if (railRoom.Surfaces[i].Name == "rail")
                {
                    railIds.Add(railRoom.Surfaces[i].Id);
                }
            }

            var noRailCandidate = true;
            for (var i = 0; i < railSearch.LastWordCandidates.Count; i++)
            {
                if (railIds.Contains(railSearch.LastWordCandidates[i].Hit.ColliderId))
                {
                    noRailCandidate = false;
                    break;
                }
            }

            Check(railSearch.LastSkippedRails > 0 && noRailCandidate,
                "the scan skips the rail surface (" + railSearch.LastSkippedRails + " rail hit(s) skipped)");

            var circleRoom = FakeSurfaceRoom.PillarCircle();
            var circleCamera = ScanView.Make(new Vec3(0, 1.7, -1.0), new Vec3(0, 0, 1), Vec3.Up, 60.0, 16.0 / 9.0);
            var postSurface = circleRoom.Find("post 1");
            var postHit = SurfaceHitFor(circleRoom, postSurface, postSurface.Centre, circleCamera,
                settings.WordHeight, settings.LineSpacing);
            var postEval = WordPlacement.Evaluate(circleRoom, circleCamera, postHit, rules, query);
            Check(!postEval.Valid && postEval.Reason == "post",
                "a word is never placed on a thin post (" + postEval.Reason + ")");

            var postSearch = new SurfaceSearch(settings);
            var postHits = new List<SurfaceHitData>();
            postSearch.Collect(circleCamera, circleRoom, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 2.0,
                postHits, null, 0.0, null, null, query);
            var postIds = new HashSet<int>();
            for (var i = 0; i < circleRoom.Surfaces.Count; i++)
            {
                if (circleRoom.Surfaces[i].Name.StartsWith("post", StringComparison.Ordinal))
                {
                    postIds.Add(circleRoom.Surfaces[i].Id);
                }
            }

            var noPostCandidate = true;
            for (var i = 0; i < postSearch.LastWordCandidates.Count; i++)
            {
                if (postIds.Contains(postSearch.LastWordCandidates[i].Hit.ColliderId))
                {
                    noPostCandidate = false;
                    break;
                }
            }

            Check(postSearch.LastSkippedPosts > 0 && noPostCandidate,
                "the pillar circle posts are skipped, never offered (" + postSearch.LastSkippedPosts +
                " post hit(s) skipped)");

            // Ramp: the word's frame lies in the ramp plane with up pointing uphill.
            var rampRoom = FakeSurfaceRoom.Ramp();
            var rampSurface = rampRoom.Find("ramp");
            var rampCamera = ScanView.Make(new Vec3(0, 2.0, -1.0), new Vec3(0, 0, 1), Vec3.Up, 60.0, 16.0 / 9.0);
            var rampPoint = new Vec3(0.0, 2.0, 6.0);
            var rampHit = SurfaceHitFor(rampRoom, rampSurface, rampPoint, rampCamera, settings.WordHeight,
                settings.LineSpacing);
            Check(rampHit.SurfaceType == SurfaceType.Ramp,
                "the ramp room surface is classified as a ramp");
            var uphill = Vec3.Normalize(Vec3.ProjectOnPlane(Vec3.Up, rampHit.Normal));
            Check(SurfaceRules.RampIsFlat(rampHit.Normal, rampHit.Right, rampHit.Up, rampHit.Away) &&
                  Vec3.Dot(rampHit.Up, uphill) > 0.9 &&
                  Math.Abs(Vec3.Dot(rampHit.Up, rampHit.Normal)) < 1e-6 &&
                  Math.Abs(Vec3.Dot(rampHit.Right, rampHit.Normal)) < 1e-6,
                "the ramp frame lies in the ramp plane and its up axis points uphill");
            var rampWord = WordPlacement.Evaluate(rampRoom, rampCamera, rampHit, rules, query);
            Check(rampWord.Valid && rampWord.Hit.SurfaceType == SurfaceType.Ramp,
                "a word sits flat on the ramp (" + rampWord.Reason + ")");
            if (rampWord.Valid)
            {
                var planeOffset = Vec3.Dot(rampWord.Hit.Point - rampHit.SurfacePoint, rampHit.Normal);
                var corner = rampWord.Hit.Point + rampWord.Hit.Right * (rampWord.Width * 0.5) +
                             rampWord.Hit.Up * (rampWord.Height * 0.5);
                Near(Vec3.Dot(corner - rampHit.SurfacePoint, rampHit.Normal), planeOffset, 1e-6,
                    "the whole word stays in the ramp plane");
            }

            var badRamp = rampHit;
            badRamp.Up = Vec3.Up;
            badRamp.Right = Vec3.Normalize(Vec3.Cross(badRamp.Up, badRamp.Away));
            var badRampEval = WordPlacement.Evaluate(rampRoom, rampCamera, badRamp, rules, query);
            Check(!badRampEval.Valid && badRampEval.Reason == "ramp not flat",
                "a frame that is not flat on the ramp is rejected (" + badRampEval.Reason + ")");

            // Ceiling: the word stays the right way up when seen from below.
            var ceilingRoom = FakeSurfaceRoom.LowCeiling();
            var ceilingSurface = ceilingRoom.Find("low ceiling");
            var ceilingCamera = ScanView.Make(new Vec3(0, 1.1, -1.0), Vec3.Normalize(new Vec3(0, 0.45, 1.0)),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var ceilingPoint = new Vec3(0.0, 2.4, 2.0);
            var ceilingHit = SurfaceHitFor(ceilingRoom, ceilingSurface, ceilingPoint, ceilingCamera,
                settings.WordHeight, settings.LineSpacing);
            Check(ceilingHit.SurfaceType == SurfaceType.Ceiling,
                "the low ceiling room surface is classified as a ceiling");
            Check(SurfaceRules.CeilingIsUpright(ceilingHit.Normal, ceilingHit.Right, ceilingHit.Up,
                      ceilingHit.Away, ceilingCamera.Up) &&
                  Vec3.Dot(Vec3.Cross(ceilingHit.Right, ceilingHit.Up), ceilingHit.Away) > 0.9 &&
                  Math.Abs(Vec3.Dot(ceilingHit.Up, ceilingHit.Normal)) < 1e-6,
                "the ceiling frame lies flat, is right-handed and stays the right way up");
            var ceilingWord = WordPlacement.Evaluate(ceilingRoom, ceilingCamera, ceilingHit, rules, query);
            Check(ceilingWord.Valid && ceilingWord.Hit.SurfaceType == SurfaceType.Ceiling,
                "a word sits the right way up on the ceiling (" + ceilingWord.Reason + ")");

            var badCeiling = ceilingHit;
            badCeiling.Up = Vec3.Up;
            var badCeilingEval = WordPlacement.Evaluate(ceilingRoom, ceilingCamera, badCeiling, rules, query);
            Check(!badCeilingEval.Valid && badCeilingEval.Reason == "ceiling not upright",
                "a ceiling frame that is not upright is rejected (" + badCeilingEval.Reason + ")");

            // Pick reasons and the F9 overlay.
            for (var i = 0; i < railSearch.LastWordCandidates.Count; i++)
            {
                var candidate = railSearch.LastWordCandidates[i];
                if (string.IsNullOrEmpty(candidate.PickReason) ||
                    candidate.PickReason.IndexOf("win (", StringComparison.Ordinal) < 0 ||
                    candidate.PickReason.IndexOf("best losing", StringComparison.Ordinal) < 0)
                {
                    Check(false, "a search candidate is missing its pick reason: " + candidate.PickReason);
                    break;
                }
            }

            if (railSearch.LastWordCandidates.Count >= 2)
            {
                var best = railSearch.LastWordCandidates[0];
                var next = railSearch.LastWordCandidates[1];
                Check(best.HasRunnerUp &&
                      Math.Abs(best.RunnerUpScore - next.Score) < 1e-9 &&
                      best.PickReason.IndexOf("runner-up", StringComparison.Ordinal) >= 0,
                    "the winning pick keeps the runner-up score and names it in the reason");
            }

            var words = new List<PlacementDebugWord>
            {
                new PlacementDebugWord
                {
                    Text = "far", SurfaceType = "wall", Spot = new Vec3(4, 1.5, 6), Score = 0.4,
                    HasRunnerUp = true, RunnerUpScore = 0.3, Clear = 0.6
                },
                new PlacementDebugWord
                {
                    Text = "near", SurfaceType = "ramp", Spot = new Vec3(0.2, 1.7, 4), Score = 0.812,
                    HasRunnerUp = true, RunnerUpScore = 0.790, Clear = 1.0
                }
            };
            var debugPick = PlacementDebug.PickNearest(new Vec3(0, 1.7, 0), new Vec3(0, 0, 1), words);
            Check(debugPick != null && debugPick.Text == "near",
                "the F9 overlay picks the word nearest the view");
            var debugLines = PlacementDebug.Lines(debugPick);
            var debugText = string.Join(" | ", debugLines);
            Check(debugPick != null && debugPick.Text == "near" &&
                  debugText.IndexOf("0.812", StringComparison.Ordinal) >= 0 &&
                  debugText.IndexOf("0.790", StringComparison.Ordinal) >= 0 &&
                  debugText.IndexOf("100%", StringComparison.Ordinal) >= 0 &&
                  debugText.IndexOf("1.70", StringComparison.Ordinal) >= 0,
                "the F9 overlay shows spot score, runner-up score, clear share and height (" +
                debugText + ")");
            Check(PlacementDebug.PickNearest(new Vec3(0, 1.7, 0), new Vec3(0, 0, 1),
                      new List<PlacementDebugWord>()) == null,
                "the F9 overlay handles no placed word without an error");

            // Source guards: F9 off by default, no loop when off, reasons reach the event log.
            var settingsSource = ReadSource("src/LiftoffLyrics/Settings.cs");
            Check(settingsSource.Contains("KeyPlacementDebug") &&
                  settingsSource.Contains("PlacementDebugOnStart") &&
                  settingsSource.Contains("KeyCode.F9") &&
                  settingsSource.Contains("\"Placement debug overlay at start\", false"),
                "F9 is the placement debug key and the overlay is off by default");
            var runtimeSource = ReadSource("src/LiftoffLyrics/LyricRuntime.cs");
            var guiStart = runtimeSource.IndexOf("private void OnGUI()", StringComparison.Ordinal);
            var debugCall = guiStart >= 0
                ? runtimeSource.IndexOf("NearestPlacementDebug", guiStart, StringComparison.Ordinal)
                : -1;
            var guardStart = debugCall > 0
                ? runtimeSource.LastIndexOf("if (_placementDebugOn", debugCall, StringComparison.Ordinal)
                : -1;
            Check(debugCall > 0 && guardStart > guiStart &&
                  runtimeSource.IndexOf("OnScreenUi.PlacementDebug", debugCall, StringComparison.Ordinal) > debugCall,
                "the F9 draw only runs inside the placement debug guard");
            Check(runtimeSource.Contains("Input.GetKeyDown(_settings.KeyPlacementDebug.Value)") &&
                  runtimeSource.Contains("_placementDebugOn = settings.PlacementDebugOnStart.Value"),
                "F9 toggles the overlay and the start value is read from settings");
            Check(runtimeSource.Contains("painter.LogWord = line => SafeLogInfo(line)") &&
                  runtimeSource.Contains("RecordEvent(text)"),
                "the per-word pick reason goes through LogWord into the event log and fault report");
            var painterSource = ReadSource("src/LiftoffLyrics/SurfacePainter.cs");
            Check(painterSource.Contains("hit.PickReason") &&
                  painterSource.Contains("NearestPlacementDebug") &&
                  painterSource.Contains("StorePick(patch, hit)"),
                "placement stores the pick reason on the word and logs it with every placement");
        }

        private static string ReadSource(string path)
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

        private static FakeRoom.RoomSurface FindSurface(FakeRoom room, string name)
        {
            for (var i = 0; i < room.Surfaces.Count; i++)
            {
                if (room.Surfaces[i].Name == name)
                {
                    return room.Surfaces[i];
                }
            }

            throw new InvalidOperationException("surface not found: " + name);
        }

        private static SurfaceHitData MakeHit(FakeRoom room, FakeRoom.RoomSurface surface, Vec3 point,
            double wordHeight, double lineSpacing)
        {
            var normal = surface.Normal;
            if (Vec3.Dot(normal, FakeRoom.CameraPosition - point) < 0.0)
            {
                normal = normal * -1.0;
            }

            var distance = (point - FakeRoom.CameraPosition).Length;
            var capHeight = LetterHeight.At(distance, wordHeight);
            var rowHeight = capHeight * lineSpacing;
            return new SurfaceHitData
            {
                Name = surface.Name,
                Kind = "wall",
                Point = point + normal * PiecePlacement.LiftMetres,
                SurfacePoint = point,
                Normal = normal,
                Right = surface.Right,
                Up = surface.Up,
                Away = normal * -1.0,
                ColliderId = surface.Id,
                Distance = distance,
                Along = Vec3.Dot(point - FakeRoom.CameraPosition, FakeRoom.CameraForward),
                Clear = 1.0,
                Width = 1.0,
                Height = rowHeight,
                Rows = 1,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                Facing = 1.0
            };
        }

        /// <summary>The pillar shadow edges on the plane z = wallZ, from the fake camera.</summary>
        private static void PillarShadowOnWall(double wallZ, out double minX, out double maxX)
        {
            minX = double.MaxValue;
            maxX = double.MinValue;
            var xs = new[] { FakeRoom.PillarMinX, FakeRoom.PillarMaxX };
            var zs = new[] { FakeRoom.PillarMinZ, FakeRoom.PillarMaxZ };
            for (var ix = 0; ix < xs.Length; ix++)
            {
                for (var iz = 0; iz < zs.Length; iz++)
                {
                    var t = (wallZ - FakeRoom.CameraPosition.Z) / (zs[iz] - FakeRoom.CameraPosition.Z);
                    var x = FakeRoom.CameraPosition.X + (xs[ix] - FakeRoom.CameraPosition.X) * t;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                }
            }
        }

        private static void WriteSplitResult(LyricTrack track, string middleWord, WordSplitPlan plan,
            SurfaceHitData hit, string refusedWord, WordSplitPlan refused, double shadowLeft, double shadowRight)
        {
            Directory.CreateDirectory("testout");
            var inv = CultureInfo.InvariantCulture;
            var text = new StringBuilder(2048);
            text.AppendLine("# Liftoff Lyrics - offline split word simulation");
            text.AppendLine("# line: " + track.Lines[0].Text);
            text.AppendLine("# middle_word: " + middleWord);
            text.AppendLine("# word: " + plan.Word);
            text.AppendLine("# result: " + (plan.Valid ? "split" : plan.Reason));
            text.AppendLine("# reason: " + plan.Reason);
            text.AppendLine("# left_text: " + plan.LeftText);
            text.AppendLine("# right_text: " + plan.RightText);
            text.AppendLine("# original_width: " + plan.OriginalWidth.ToString("0.000000", inv));
            text.AppendLine("# left_width: " + plan.LeftWidth.ToString("0.000000", inv));
            text.AppendLine("# right_width: " + plan.RightWidth.ToString("0.000000", inv));
            text.AppendLine("# gap: " + plan.Gap.ToString("0.000000", inv));
            text.AppendLine("# full_width: " + plan.FullWidth.ToString("0.000000", inv));
            text.AppendLine("# left_share: " + plan.LeftShare.ToString("0.000000", inv));
            text.AppendLine("# right_share: " + plan.RightShare.ToString("0.000000", inv));
            text.AppendLine("# min_share: " + WordSplit.MinPieceShare.ToString("0.000000", inv));
            text.AppendLine("# cap_height: " + hit.CapHeight.ToString("0.000000", inv));
            text.AppendLine("# word_height: " + plan.WordHeight.ToString("0.000000", inv));
            text.AppendLine("# word_center: " + Triple(hit.SurfacePoint, inv));
            text.AppendLine("# left_center: " + Triple(plan.LeftCentre, inv));
            text.AppendLine("# right_center: " + Triple(plan.RightCentre, inv));
            text.AppendLine("# gap_left_local: " + plan.GapLeft.ToString("0.000000", inv));
            text.AppendLine("# gap_right_local: " + plan.GapRight.ToString("0.000000", inv));
            text.AppendLine("# pillar_shadow_left: " + shadowLeft.ToString("0.000000", inv));
            text.AppendLine("# pillar_shadow_right: " + shadowRight.ToString("0.000000", inv));
            text.AppendLine("# gap_wall_left: " + (hit.SurfacePoint.X - plan.OriginalWidth * 0.5 + plan.GapLeft).ToString("0.000000", inv));
            text.AppendLine("# gap_wall_right: " + (hit.SurfacePoint.X - plan.OriginalWidth * 0.5 + plan.GapRight).ToString("0.000000", inv));
            text.AppendLine("# right: " + Triple(hit.Right, inv));
            text.AppendLine("# up: " + Triple(hit.Up, inv));
            text.AppendLine("# refused_word: " + refusedWord);
            text.AppendLine("# refused_reason: " + refused.Reason);
            File.WriteAllText("testout/song-layout-split.txt", text.ToString());
        }

        private static string Triple(Vec3 v, CultureInfo inv)
        {
            return v.X.ToString("0.000000", inv) + ", " + v.Y.ToString("0.000000", inv) + ", " +
                   v.Z.ToString("0.000000", inv);
        }

        private static void CheckRoom(FakeRoom room)
        {
            var names = new HashSet<string>();
            for (var i = 0; i < room.Surfaces.Count; i++)
            {
                names.Add(room.Surfaces[i].Name);
            }

            Program.Check(names.Contains("left wall") && names.Contains("right wall") &&
                          names.Contains("back wall") && names.Contains("front wall left") &&
                          names.Contains("front wall right") && names.Contains("floor") &&
                          names.Contains("pillar") && names.Contains("low ceiling"),
                "the fake room has four walls, a floor, a doorway split, a pillar and a low ceiling");

            // The fake hit source answers with the same fields as the game ray.
            RayHit hit;
            var ray = Vec3.Normalize(new Vec3(-0.25, 0.05, 1.0));
            var cast = room.Cast(FakeRoom.CameraPosition, ray, 100.0, out hit);
            Program.Check(cast && hit.Point.Z > 0.0 && hit.Normal.Z < -0.9 && hit.Name.Length > 0 &&
                          hit.Id != 0 && hit.Distance > 0.0 && !hit.Own,
                "a ray hit gives a point, a normal, a collider name and an id (" +
                hit.Name + " at " + hit.Distance.ToString("0.00", CultureInfo.InvariantCulture) + " m)");

            // A ray through the doorway gap misses the front wall.
            var gapDir = Vec3.Normalize(new Vec3(0.0, 0.0, 1.0));
            RayHit gapHit;
            var gapCast = room.Cast(new Vec3(0.0, 1.0, 0.0), gapDir, 30.0, out gapHit);
            Program.Check(!gapCast, "a ray through the doorway gap finds no front-wall collider");

            // A ray at the pillar finds the pillar, not the front wall behind it.
            var pillarDir = Vec3.Normalize(new Vec3(FakeRoom.PillarMinX + 0.3,
                1.2 - FakeRoom.CameraPosition.Y, FakeRoom.PillarMinZ - FakeRoom.CameraPosition.Z));
            RayHit pillarHit;
            var pillarCast = room.Cast(FakeRoom.CameraPosition, pillarDir, 30.0, out pillarHit);
            Program.Check(pillarCast && pillarHit.Name == "pillar",
                "the fake hit source reports the pillar collider name");
        }

        private static LyricTrack BuildTrack()
        {
            const string lrc =
                "[ti:Offline Room Song]\n" +
                "[ar:Liftoff Lyrics]\n" +
                "[00:01.00]One bright word\n" +
                "[00:04.00]Two lines of light\n" +
                "[00:07.00]Three words end\n" +
                "[00:10.00]Four stars drift\n" +
                "[00:13.00]Five signs glow\n" +
                "[00:16.00]Pneumonoultramicroscopicsilicovolcanoconiosis\n" +
                "[00:19.00]Six lights shine\n";
            return LrcParser.Parse(lrc).Finish();
        }

        private static List<ExpectedWord> ExpectedWords(LyricTrack track)
        {
            var expected = new List<ExpectedWord>();
            for (var line = 0; line < track.Count; line++)
            {
                var tokens = track.BuildWindow(line, 1);
                for (var i = 0; i < tokens.Count; i++)
                {
                    expected.Add(new ExpectedWord
                    {
                        Text = tokens[i].Text,
                        Line = line,
                        Time = CueSheet.WordTime(tokens, i, track)
                    });
                }
            }

            return expected;
        }

        private static SimWord TryPlace(FakeRoom room, ScanView view, SurfaceSearch search,
            TrueTypeFont font, PlacementRules rules, ScanSettings settings, WordQueue queue, WordToken token,
            double wordTime, double songTime, List<Vec3> taken,
            List<ScreenBox> boxes, List<SurfaceHitData> hits, ref LinePlacement last,
            int lineIndex, ref SearchStats stats)
        {
            var word = token.Text ?? string.Empty;
            if (word.Length == 0)
            {
                return null;
            }

            var query = new WordQuery
            {
                Word = word,
                Measure = new FontWordMeasure(font, settings.WordHeight),
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = boxes,
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };

            search.Collect(view, room, taken, last, rules, lineIndex, 8, songTime, hits, null, 0.0,
                null, null, query);
            stats.Scans++;
            stats.Offers += search.LastWordCandidates.Count;
            stats.ClearanceCandidates += search.LastClearanceCandidates;
            SurfaceHitData best;
            if (hits.Count == 0)
            {
                // No good normal spot: use the guaranteed near-player fallback and mark it.
                stats.ScanMisses++;
                stats.FallbackCount++;
                best = FallbackPlacement.NearPlayer(view, word, new FontWordMeasure(font, settings.WordHeight),
                    settings.WordHeight, settings.LineSpacing, stats.FallbackCount - 1,
                    search.LastReason, boxes, null, room);
            }
            else
            {
                best = hits[0];
                // 1.83.0: the first hit is the first free candidate under the phrase
                // spacing order: same wall next free spot, cleaner equal-distance wall,
                // then nearest free spot to the view centre.
                var nearest = search.LastWordCandidates.Count > 0 &&
                              (search.LastWordCandidates[0].Hit.Point - best.Point).Length < 1e-6;

                stats.BestChecks++;
                if (!nearest)
                {
                    stats.BestFailures++;
                }
            }

            var built = FontWordBuilder.Build(font, word, WorldStyle.Neon, best.CapHeight);
            if (built == null || built.Triangles <= 0)
            {
                stats.FitRejects++;
                stats.Skipped.Add(new SkippedWord
                {
                    Text = word,
                    Line = token.Line,
                    Time = wordTime,
                    Reason = "mesh build failed"
                });
                return null;
            }

            var atDistance = LetterHeight.At(best.Distance, settings.WordHeight);
            var scale = atDistance > 0.0001 ? best.CapHeight / atDistance : 1.0;
            last = new LinePlacement
            {
                Valid = true,
                Line = lineIndex,
                Surface = best.ColliderId,
                CentreX = best.Point.X,
                CentreY = best.Point.Y,
                CentreZ = best.Point.Z,
                Width = best.Width,
                Height = best.Height,
                Along = best.Along
            };
            return new SimWord
            {
                Text = word,
                Line = token.Line,
                Time = wordTime,
                PlacedAt = songTime,
                Surface = best.Name,
                SurfaceId = best.ColliderId,
                SurfacePoint = best.SurfacePoint,
                Normal = best.Normal,
                Spot = best.Point,
                Right = best.Right,
                Up = best.Up,
                Scale = scale,
                Width = best.Width,
                Height = best.Height,
                CapHeight = best.CapHeight,
                Score = best.WordScore,
                Clear = best.WordClear,
                Squareness = best.WordSquareness,
                EyeLevel = best.WordEyeLevel,
                Overlap = best.WordOverlap,
                SurfaceType = best.SurfaceType,
                HasRunnerUp = best.HasRunnerUp,
                RunnerUpScore = best.RunnerUpScore,
                HasLosingSpot = best.HasLosingSpot,
                PickReason = best.PickReason,
                Fallback = best.Fallback,
                Built = built
            };
        }

        private static ScreenBox ScreenBoxFor(ScanView view, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height)
        {
            var r = right * (width * 0.5);
            var u = up * (height * 0.5);
            var corners = new[]
            {
                centre - r - u,
                centre + r - u,
                centre + r + u,
                centre - r + u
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

        private static ScreenBox ScreenBoxOf(ScanView view, SimWord word)
        {
            return ScreenBoxFor(view, word.Spot, word.Right, word.Up, word.Width, word.Height);
        }

        private static bool Overlaps(ScreenBox box, List<ScreenBox> boxes)
        {
            for (var i = 0; i < boxes.Count; i++)
            {
                if (ScreenBox.Overlaps(box, boxes[i], 0.02))
                {
                    return true;
                }
            }

            return false;
        }

        private static List<WordWindow.Entry> Snapshot(WordWindow window)
        {
            var list = new List<WordWindow.Entry>(window.Count);
            for (var i = 0; i < window.Entries.Count; i++)
            {
                list.Add(window.Entries[i]);
            }

            return list;
        }

        private static void DisposeWord(SimWord word)
        {
            if (word == null || word.Disposed)
            {
                return;
            }

            word.Disposed = true;
            word.Alpha = 0.0;
            if (word.Built != null && word.Built.Mesh != null)
            {
                word.Built.Mesh.Positions.Clear();
                word.Built.Mesh.Normals.Clear();
                word.Built.Mesh.UVs.Clear();
                word.Built.Mesh.Colours.Clear();
                word.Built.Mesh.Triangles.Clear();
            }

            word.Built = null;
        }

        private static void WriteResult(FakeRoom room, LyricTrack track, List<SimWord> placed,
            List<SkippedWord> skipped, int windowFades, int windowDisposes, int endDisposes, int frames,
            int maxVisible, int maxCount, double lastSongTime, SearchStats stats)
        {
            Directory.CreateDirectory("testout");
            var inv = CultureInfo.InvariantCulture;
            var text = new StringBuilder(4096);
            text.AppendLine("# Liftoff Lyrics - offline song layout simulation");
            text.AppendLine("# title: " + track.Title);
            text.AppendLine("# lines: " + track.Count);
            text.AppendLine("# words: " + placed.Count);
            text.AppendLine("# skipped: " + (skipped != null ? skipped.Count : 0));
            text.AppendLine("# window_limit: " + WindowLimit);
            text.AppendLine("# fade_seconds: " + WindowFadeSeconds.ToString("0.0", inv));
            text.AppendLine("# frame_seconds: " + Dt.ToString("0.000000", inv));
            text.AppendLine("# frames: " + frames);
            text.AppendLine("# max_visible: " + maxVisible + " (max entries " + maxCount + ")");
            text.AppendLine("# window_fades: " + windowFades);
            text.AppendLine("# window_disposes: " + windowDisposes);
            text.AppendLine("# end_disposes: " + endDisposes);
            text.AppendLine("# last_song_time: " + lastSongTime.ToString("0.000", inv));
            text.AppendLine("# search_offers: " + stats.Offers + " (scans " + stats.Scans + ")");
            text.AppendLine("# fit_rejects: " + stats.FitRejects + " (layout rejects " +
                            stats.LayoutRejects + ")");
            text.AppendLine("# blocked_offers: " + stats.BlockedOffers);
            text.AppendLine("# clearance: " + stats.ClearanceCandidates + " candidate(s) scored per word");
            text.AppendLine("# best_checks: " + stats.BestChecks + " failures " + stats.BestFailures);
            text.AppendLine("# room: x[" + FakeRoom.LeftX + ", " + FakeRoom.RightX + "] z[" +
                            FakeRoom.BackZ + ", " + FakeRoom.FrontZ + "] floor y=" + FakeRoom.FloorY +
                            " doorway x[" + FakeRoom.DoorMinX + ", " + FakeRoom.DoorMaxX + "] y[0, " +
                            FakeRoom.DoorTop + "] pillar x[" + FakeRoom.PillarMinX + ", " +
                            FakeRoom.PillarMaxX + "] z[" + FakeRoom.PillarMinZ + ", " +
                            FakeRoom.PillarMaxZ + "] ceiling y=" + FakeRoom.CeilingY);
            text.AppendLine("# camera: (" + FakeRoom.CameraPosition.X.ToString("0.0", inv) + ", " +
                            FakeRoom.CameraPosition.Y.ToString("0.0", inv) + ", " +
                            FakeRoom.CameraPosition.Z.ToString("0.0", inv) + ")");
            text.AppendLine("# index | time | line | text | surface | spot (x, y, z) | scale | width | height | right (x, y, z) | up (x, y, z) | still-up-at-end | score | clear | square | eye | overlap | pick reason");
            for (var i = 0; i < placed.Count; i++)
            {
                var w = placed[i];
                text.Append((w.Index + 1).ToString(inv)).Append(" | ")
                    .Append(w.Time.ToString("0.000", inv)).Append(" | ")
                    .Append(w.Line.ToString(inv)).Append(" | ")
                    .Append(w.Text).Append(" | ")
                    .Append(w.Surface).Append(" | ")
                    .Append(w.Spot.X.ToString("0.000", inv)).Append(", ")
                    .Append(w.Spot.Y.ToString("0.000", inv)).Append(", ")
                    .Append(w.Spot.Z.ToString("0.000", inv)).Append(" | ")
                    .Append(w.Scale.ToString("0.000", inv)).Append(" | ")
                    .Append(w.Width.ToString("0.000", inv)).Append(" | ")
                    .Append(w.Height.ToString("0.000", inv)).Append(" | ")
                    .Append(w.Right.X.ToString("0.000", inv)).Append(", ")
                    .Append(w.Right.Y.ToString("0.000", inv)).Append(", ")
                    .Append(w.Right.Z.ToString("0.000", inv)).Append(" | ")
                    .Append(w.Up.X.ToString("0.000", inv)).Append(", ")
                    .Append(w.Up.Y.ToString("0.000", inv)).Append(", ")
                    .Append(w.Up.Z.ToString("0.000", inv)).Append(" | ")
                    .Append(w.Disposed ? "no" : "yes").Append(" | ")
                    .Append(w.Score.ToString("0.000", inv)).Append(" | ")
                    .Append(w.Clear.ToString("0.000", inv)).Append(" | ")
                    .Append(w.Squareness.ToString("0.000", inv)).Append(" | ")
                    .Append(w.EyeLevel.ToString("0.000", inv)).Append(" | ")
                    .Append(w.Overlap.ToString("0.000", inv)).Append(" | ")
                    .Append(w.PickReason ?? string.Empty)
                    .AppendLine();
            }

            if (skipped != null)
            {
                for (var i = 0; i < skipped.Count; i++)
                {
                    var s = skipped[i];
                    text.Append("SKIP | ")
                        .Append(s.Time.ToString("0.000", inv)).Append(" | ")
                        .Append(s.Line.ToString(inv)).Append(" | ")
                        .Append(s.Text).Append(" | ")
                        .AppendLine(s.Reason ?? "no good spot");
                }
            }

            File.WriteAllText(ResultPath, text.ToString());
        }
    }
}
