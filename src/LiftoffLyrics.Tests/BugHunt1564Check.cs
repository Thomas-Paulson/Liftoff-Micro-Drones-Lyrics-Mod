using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.4 bug-hunt checks: word replacement boundary, floor classification under a
    /// curved probe, stale most-recent colour, manual-clock song end, equal-time line
    /// order, duplicate-line tap targets and manual state reset.
    /// </summary>
    internal static class BugHunt1564Check
    {
        public static void Run()
        {
            Program.Section("1.156.4 bug hunt: replacement, floor, recent colour, manual end, sort, tap, reset");
            ReplacementBoundary();
            FloorStaysFloorNearStep();
            StaleMostRecentCleared();
            ManualClockEndAndReset();
            SameTimestampOrder();
            DuplicateLineTapTargets();
        }

        private static void ReplacementBoundary()
        {
            var ok = WordReplacementRules.IsOldEnoughAcrossLines(1, 0, 0, 0, 1, 4) &&
                     WordReplacementRules.IsOldEnoughAcrossLines(1, 1, 0, 1, 1, 4) &&
                     !WordReplacementRules.IsOldEnoughAcrossLines(1, 0, 0, 0, 1, 3) &&
                     !WordReplacementRules.IsOldEnoughAcrossLines(1, 0, 0, 1, 1, 4) &&
                     !WordReplacementRules.IsOldEnoughAcrossLines(2, 1, 0, 3, 1, 5);
            Program.Check(ok,
                "a word four places old across lines may be replaced, while a word three places old stays protected");
        }

        private sealed class FloorStepWorld : IRayWorld
        {
            private readonly FakeSurfaceRoom _room = new FakeSurfaceRoom();

            public FloorStepWorld()
            {
                // A large floor and a low step that starts a little to the right of the hit.
                _room.Quad(new Vec3(0.0, 0.0, 1.5), new Vec3(1, 0, 0), new Vec3(0, 0, 1),
                    6.0, 5.5, "floor", "floor");
                _room.Quad(new Vec3(1.8, 0.1, 1.5), new Vec3(1, 0, 0), new Vec3(0, 0, 1),
                    1.3, 5.5, "step", "step");
            }

            public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
            {
                return _room.Cast(origin, direction, maxDistance, out hit);
            }
        }

        private static void FloorStaysFloorNearStep()
        {
            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = preset.MaxDistance;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = 2.4;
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

            var world = new FloorStepWorld();
            var radians = 45.0 * Math.PI / 180.0;
            var forward = Vec3.Normalize(new Vec3(0.0, -Math.Sin(radians), Math.Cos(radians)));
            var view = ScanView.Make(new Vec3(0.0, 1.75, -0.5), forward, Vec3.Up, 60.0, 16.0 / 9.0);
            var hits = new List<SurfaceHitData>();
            var search = new SurfaceSearch(settings);
            search.Collect(view, world, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 2.0,
                hits);

            var floorFound = false;
            var floorKind = string.Empty;
            for (var i = 0; i < hits.Count; i++)
            {
                if (hits[i].SurfaceType == SurfaceType.Floor || hits[i].Floor)
                {
                    floorFound = true;
                    floorKind = hits[i].Kind;
                }
            }

            for (var i = 0; i < search.LastWordCandidates.Count; i++)
            {
                var hit = search.LastWordCandidates[i].Hit;
                if (hit.SurfaceType == SurfaceType.Floor || hit.Floor)
                {
                    floorFound = true;
                    floorKind = hit.Kind;
                }
            }

            var level = Vec3.Normalize(new Vec3(0.0, 0.0, 1.0));
            var blockedAtLevel = !SurfaceRules.HitAllowedForView(floorKind, level);
            Program.Check(floorFound && floorKind == "floor" && blockedAtLevel,
                "a floor hit whose edge fell away next to a step keeps the floor kind, not curved, so the level-view floor gate still blocks it (found=" +
                floorFound + ", kind=" + floorKind + ")");
        }

        private static void StaleMostRecentCleared()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs").Replace("\r\n", "\n");
            var start = painter.IndexOf("if (!recentOn)\n            {\n                _mostRecentPatch = null;", StringComparison.Ordinal);
            var block = start >= 0 ? painter.Substring(start, Math.Min(1400, painter.Length - start)) : string.Empty;
            var liveAt = block.IndexOf("if (!live)", StringComparison.Ordinal);
            var sub = liveAt >= 0 ? block.Substring(liveAt) : string.Empty;
            var clearAt = sub.IndexOf("_mostRecentPatch.SetMostRecent(false, Color.white);", StringComparison.Ordinal);
            var nullAt = sub.IndexOf("_mostRecentPatch = null;", StringComparison.Ordinal);
            Program.Check(clearAt >= 0 && nullAt > clearAt && start >= 0,
                "when the newest word starts fading or docking, the old patch drops the most-recent colour before the pointer is cleared");
        }

        private static void ManualClockEndAndReset()
        {
            var lrc = LyricFormat.Parse(
                "[00:00.00]line one starts here\n[00:05.00]line two follows\n", "mix.lrc", 3.0);
            var conductor = new LyricConductor
            {
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            conductor.Poll(new NowPlayingSnapshot
            {
                Title = "Manual End", Artist = "Band", Playing = true, Position = 0.0,
                Duration = 9.0, HasPosition = true, UpdatedUnix = 1000.0
            }, 1000.0, 0.0, 0.016);
            conductor.StartNow();
            var manualBefore = conductor.ManualOwn;
            var ended = false;
            var pauseSeen = false;
            for (var i = 1; i <= 120 && !ended; i++)
            {
                var ev = conductor.Poll(new NowPlayingSnapshot
                {
                    Title = "Manual End", Artist = "Band", Playing = false, Position = 9.0,
                    Duration = 9.0, HasPosition = true, UpdatedUnix = 1000.0 + i * 0.05
                }, 1000.0 + i * 0.05, 0.0, 0.05);
                if (ev == ConductorEvent.Pause)
                {
                    pauseSeen = true;
                }

                if (!conductor.HasSong)
                {
                    ended = true;
                }
            }

            var reset = new LyricConductor
            {
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            reset.Poll(new NowPlayingSnapshot
            {
                Title = "Reset Song", Artist = "Band", Playing = true, Position = 1.0,
                Duration = 20.0, HasPosition = true, UpdatedUnix = 2000.0
            }, 2000.0, 0.0, 0.016);
            var wasUsing = reset.UsingMediaPosition;
            reset.ResetForNewSong();
            var cleared = wasUsing && !reset.UsingMediaPosition && !reset.HasSong;

            Program.Check(manualBefore && ended && !pauseSeen && cleared,
                "with the manual clock, a media stop at the track end finishes the last line and ends the song instead of freezing paused, and ResetForNewSong clears the media-position flag (ended=" +
                ended + ", pause=" + pauseSeen + ", cleared=" + cleared + ")");
        }

        private static void SameTimestampOrder()
        {
            var content = string.Empty;
            for (var i = 0; i < 9; i++)
            {
                var time = "[00:" + (10 + i).ToString("00") + ".00]";
                content += time + "English line " + i.ToString("00") + "\n";
                content += time + "Deutsch Zeile " + i.ToString("00") + "\n";
            }

            var track = LyricFormat.Parse(content, "bilingual.lrc", 3.0);
            var ordered = track.Count == 18;
            for (var i = 0; i < 9 && ordered; i++)
            {
                ordered = track.Lines[i * 2].Text == "English line " + i.ToString("00") &&
                          track.Lines[i * 2 + 1].Text == "Deutsch Zeile " + i.ToString("00");
            }

            var same = string.Empty;
            for (var i = 0; i < 17; i++)
            {
                same += "[00:20.00]same time line " + i.ToString("00") + "\n";
            }

            var sameTrack = LyricFormat.Parse(same, "same.lrc", 3.0);
            var sameOrdered = sameTrack.Count == 17;
            for (var i = 0; i < 17 && sameOrdered; i++)
            {
                sameOrdered = sameTrack.Lines[i].Text == "same time line " + i.ToString("00");
            }

            Program.Check(ordered && sameOrdered,
                "lines with the same timestamp keep the lyric file order for bilingual pairs and 17 equal-time lines");
        }

        private static void DuplicateLineTapTargets()
        {
            var track = LyricFormat.Parse(
                "[00:10.00]<00:10.50>hello world\n[00:10.00]second line here\n[00:10.00]third line here\n",
                "dup.lrc", 3.0);
            var targets = new List<double>();
            var count = TapTargets.Collect(track, 10.0, CueRules.Defaults(), targets);
            var hasFirstCue = false;
            for (var i = 0; i < targets.Count; i++)
            {
                if (Math.Abs(targets[i] - 10.50) < 0.02)
                {
                    hasFirstCue = true;
                }
            }

            Program.Check(count >= 3 && hasFirstCue,
                "tap targets include the first line's own word cue at 10.50 when three lines share the 10.00 timestamp (count=" +
                count + ")");
        }

        private static string Read(params string[] parts)
        {
            var path = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                path = Path.Combine(path, parts[i]);
            }

            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
