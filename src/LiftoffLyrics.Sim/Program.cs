using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Sim
{
    /// <summary>
    /// A full flight through five stand-in levels, with a moving camera and a real song clock.
    /// The plugin's own surface search, fitting, cue split and one-cue-once ledger run here with
    /// no game and no Unity. Every block is measured on the surface, in the view, on time, and in
    /// words he can read. A failed check prints FAIL and the run exits non-zero.
    /// </summary>
    internal static class Program
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly List<string> Failures = new List<string>();
        private static readonly StringBuilder ReportText = new StringBuilder();
        private static int _checks;

        private const double Dt = 1.0 / 60.0;

        private static int Main(string[] args)
        {
            var track = BuildTrack();
            var levels = BuildLevels();
            var only = args.Length > 0 ? args[0] : null;
            if (only != null)
            {
                levels.RemoveAll(l => !l.Name.StartsWith(only, StringComparison.Ordinal));
            }
            var started = DateTime.Now;

            Console.WriteLine("Liftoff Lyrics - full flight test, no game, no Unity.");
            Console.WriteLine("The plugin's own core code runs against stand-in levels.");
            Console.WriteLine();

            var totals = new Stats();
            foreach (var level in levels)
            {
                var stats = Run(level, track);
                Accumulate(totals, stats);
                Write(level, stats);
            }

            Console.WriteLine();
            WriteTotals(totals, DateTime.Now - started);

            var dir = Path.Combine("testout");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "flight-sim.txt"), ReportText.ToString());

            Console.WriteLine();
            if (Failures.Count == 0)
            {
                Console.WriteLine("All " + _checks + " flight checks passed.");
                return 0;
            }

            Console.WriteLine(_checks + " flight checks, " + Failures.Count + " failed: " +
                              string.Join(", ", Failures.ToArray()));
            return 1;
        }

        private static Stats Run(Level level, LyricTrack track)
        {
            var stats = new Stats { Level = level.Name };
            var conductor = new LyricConductor
            {
                LookaheadLines = 2,
                // The simulator's fixed three-second lines and narrow stand-in walls are
                // calibrated without the production 0.35 s lead; the E2E run covers it.
                LeadSeconds = 0.0,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                PlainLineSeconds = 3.0
            };
            conductor.FindLyrics = delegate(string artist, string title) { return track; };

            var painter = new SimPainter(Scan());
            painter.Use(level.World);
            painter.Trace = Environment.GetEnvironmentVariable("SIM_TRACE") == "1";

            var frames = (int)(level.Path.Duration / Dt);
            for (var i = 0; i <= frames; i++)
            {
                var now = i * Dt;
                var snapshot = new NowPlayingSnapshot
                {
                    Title = "Flight Test",
                    Artist = "Liftoff Lyrics",
                    Album = "Sim",
                    Source = "sim",
                    Position = now,
                    Duration = level.Path.Duration + 10.0,
                    Playing = true,
                    UpdatedUnix = now
                };

                conductor.Poll(snapshot, now, now, Dt);
                var pose = level.Path.At(now);
                painter.Update(now, conductor.Time, conductor.Queue, conductor.Track, conductor.LineIndex, pose,
                    level.World, stats);
                painter.Sample(now, conductor.Time, pose, stats);
            }

            stats.CuesTotal = CountCues(track, level.Path.Duration);
            stats.VetoCalls = painter.VetoCalls;
            stats.VetoEdge = painter.VetoEdge;
            stats.VetoEmpty = painter.VetoEmpty;
            stats.VetoOverlap = painter.VetoOverlap;
            return stats;
        }

        private static int CountCues(LyricTrack track, double seconds)
        {
            var cues = 0;
            for (var i = 0; i < track.Count; i++)
            {
                var line = track.Lines[i];
                if (line.Start >= seconds)
                {
                    break;
                }

                var tokens = track.BuildWindow(i, 1);
                var sheet = CueSheet.Build(tokens, 0, tokens.Count, track, PieceRules.Cues());
                for (var c = 0; c < sheet.Count; c++)
                {
                    if (sheet.Times[c] < seconds)
                    {
                        cues++;
                    }
                }
            }

            return cues;
        }

        private static ScanSettings Scan()
        {
            var preset = Presets.Default;
            var settings = ScanSettings.Defaults();
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = preset.MaxDistance;
            settings.MaxBlockWidth = preset.MaxBlockWidth;
            settings.RowHeight = preset.RowHeight;
            settings.WordHeight = preset.WordHeight;
            settings.LineSpacing = preset.RowHeight / preset.WordHeight;
            settings.MinBlockWidth = 0.55;
            settings.SurfaceMargin = 0.25;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 10;
            return settings;
        }

        // ------------------------------------------------------------------ levels

        private static List<Level> BuildLevels()
        {
            var levels = new List<Level>();
            levels.Add(Shop());
            levels.Add(Warehouse());
            levels.Add(CurveRoom());
            levels.Add(Corner());
            levels.Add(Pillars());
            return levels;
        }

        /// <summary>A shop: close walls, a counter, a doorway, and a bare collider in front of a wall.</summary>
        private static Level Shop()
        {
            var world = new World();
            world.Floor(8.0, -2.0, 20.0, "floor");
            world.SideWall(-4.0, -2.0, 20.0, 5.0, "left wall");
            world.SideWall(4.0, -2.0, 20.0, 5.0, "right wall");
            world.Wall(-2.25, 0.0, 20.0, 3.5, 5.0, "end wall left");
            world.Wall(2.25, 0.0, 20.0, 3.5, 5.0, "end wall right");
            world.Wall(0.0, 0.0, -2.0, 8.0, 5.0, "back wall");
            world.Ceiling(8.0, -2.0, 20.0, "ceiling", 5.0);
            world.Box(new Vec3(-2.6, 0.0, 9.0), new Vec3(-0.4, 1.1, 12.0), "counter");
            world.Wall(0.0, 0.0, 19.4, 8.0, 5.0, "bare blocker", false);

            var path = new FlightPath(
                new Waypoint(0.0, new Vec3(0.0, 1.7, -1.0), 0.0, 0.0, 0.0),
                new Waypoint(8.0, new Vec3(0.0, 1.7, 10.0), 0.0, 0.0, 0.0),
                new Waypoint(13.0, new Vec3(0.0, 1.75, 15.0), -10.0, 0.0, 3.0),
                new Waypoint(18.0, new Vec3(2.8, 1.9, 16.0), 60.0, 0.0, 8.0),
                new Waypoint(20.0, new Vec3(3.2, 2.0, 16.5), 90.0, 0.0, 12.0));

            return new Level
            {
                Name = "shop",
                Note = "close walls, a counter, a doorway, a bare collider",
                World = world,
                Path = path
            };
        }

        /// <summary>A warehouse: pillars, crates, a high roof, a long straight run.</summary>
        private static Level Warehouse()
        {
            var world = new World();
            world.Floor(32.0, -2.0, 42.0, "floor");
            world.SideWall(-16.0, -2.0, 42.0, 8.0, "left wall");
            world.SideWall(16.0, -2.0, 42.0, 8.0, "right wall");
            world.Wall(0.0, 0.0, 42.0, 32.0, 8.0, "end wall");
            world.Ceiling(32.0, -2.0, 42.0, "roof", 8.0);

            for (var i = 0; i < 4; i++)
            {
                var z = 8.0 + i * 8.0;
                world.Box(new Vec3(-7.6, 0.0, z - 0.6), new Vec3(-6.4, 6.0, z + 0.6), "pillar left");
                world.Box(new Vec3(6.4, 0.0, z - 0.6), new Vec3(7.6, 6.0, z + 0.6), "pillar right");
            }

            world.Box(new Vec3(-11.0, 0.0, 10.0), new Vec3(-9.0, 1.4, 13.0), "crate");
            world.Box(new Vec3(9.0, 0.0, 20.0), new Vec3(11.0, 1.8, 23.0), "crate");
            world.Box(new Vec3(-2.0, 0.0, 30.0), new Vec3(2.0, 3.0, 33.0), "stack");

            var path = new FlightPath(
                new Waypoint(0.0, new Vec3(0.0, 1.6, 0.0), 0.0, 0.0, 0.0),
                new Waypoint(6.0, new Vec3(2.0, 1.8, 16.0), 10.0, 0.0, 5.0),
                new Waypoint(12.0, new Vec3(-2.0, 2.0, 30.0), -10.0, 0.0, -5.0),
                new Waypoint(16.0, new Vec3(0.0, 1.8, 36.0), 0.0, 0.0, 0.0));

            return new Level
            {
                Name = "warehouse",
                Note = "pillars, crates, a high roof",
                World = world,
                Path = path
            };
        }

        /// <summary>A round room: the wall curves, so each piece must be narrow enough to touch it.</summary>
        private static Level CurveRoom()
        {
            var world = new World();
            world.Floor(30.0, 6.0, 32.0, "floor");
            world.Curve(new Vec3(0.0, 0.0, 18.0), 8.0, 0.0, 5.0, 300.0, 300.0, "curved wall");
            world.Wall(0.0, 0.0, 26.0, 14.0, 6.0, "far wall");
            world.Wall(0.0, 0.0, 9.0, 14.0, 6.0, "near wall");

            var path = new FlightPath(
                new Waypoint(0.0, new Vec3(0.0, 1.6, 10.6), 0.0, 0.0, 0.0),
                new Waypoint(8.0, new Vec3(0.0, 1.7, 14.0), 25.0, 0.0, 6.0),
                new Waypoint(15.0, new Vec3(0.0, 1.75, 18.5), -25.0, 0.0, -6.0),
                new Waypoint(20.0, new Vec3(1.5, 1.8, 21.5), 10.0, 0.0, 0.0));

            return new Level
            {
                Name = "curve",
                Note = "a wall that curves, seen from inside",
                World = world,
                Path = path
            };
        }

        /// <summary>A corner: a block forces a turn, so the old wall goes out of view.</summary>
        private static Level Corner()
        {
            var world = new World();
            world.Floor(24.0, -2.0, 30.0, "floor");
            world.SideWall(-12.0, -2.0, 30.0, 6.0, "west wall");
            world.Wall(0.0, 0.0, 30.0, 24.0, 6.0, "north wall");
            world.Wall(0.0, 0.0, -2.0, 24.0, 6.0, "south wall");
            world.SideWall(12.0, -2.0, 10.0, 6.0, "east wall near");
            world.SideWall(12.0, 16.0, 30.0, 6.0, "east wall far");
            world.Box(new Vec3(2.0, 0.0, 10.0), new Vec3(10.0, 8.0, 16.0), "kiosk");

            var path = new FlightPath(
                new Waypoint(0.0, new Vec3(0.0, 1.7, 0.0), 0.0, 0.0, 0.0),
                new Waypoint(8.0, new Vec3(0.0, 1.7, 8.0), 0.0, 0.0, 0.0),
                new Waypoint(14.0, new Vec3(-3.5, 1.8, 12.0), -35.0, 0.0, 10.0),
                new Waypoint(18.0, new Vec3(-4.0, 1.9, 18.0), -20.0, 0.0, 4.0));

            return new Level
            {
                Name = "corner",
                Note = "a turn around a block, with the old wall behind",
                World = world,
                Path = path
            };
        }

        /// <summary>Many thin targets: poles and beams, so the dense scan has to work.</summary>
        private static Level Pillars()
        {
            var world = new World();
            world.Floor(18.0, -2.0, 28.0, "floor");
            world.SideWall(-9.0, -2.0, 28.0, 7.0, "left wall");
            world.SideWall(9.0, -2.0, 28.0, 7.0, "right wall");
            world.Wall(0.0, 0.0, 28.0, 18.0, 7.0, "end wall");
            world.Ceiling(18.0, -2.0, 28.0, "roof", 7.0);

            for (var i = 0; i < 8; i++)
            {
                var z = 6.0 + i * 4.0;
                world.Box(new Vec3(-4.4, 0.0, z - 0.3), new Vec3(-3.6, 6.0, z + 0.3), "pole left");
                world.Box(new Vec3(3.6, 0.0, z - 0.3), new Vec3(4.4, 6.0, z + 0.3), "pole right");
            }

            world.Box(new Vec3(-9.0, 6.2, 8.0), new Vec3(9.0, 7.0, 8.8), "beam");
            world.Box(new Vec3(-9.0, 6.2, 21.0), new Vec3(9.0, 7.0, 21.8), "beam");

            var path = new FlightPath(
                new Waypoint(0.0, new Vec3(0.0, 1.5, 0.0), 0.0, 0.0, 0.0),
                new Waypoint(8.0, new Vec3(2.0, 2.0, 13.0), 15.0, 0.0, 5.0),
                new Waypoint(16.0, new Vec3(-2.0, 2.2, 22.0), -15.0, 0.0, -5.0),
                new Waypoint(20.0, new Vec3(0.0, 2.0, 25.0), 0.0, 0.0, 0.0));

            return new Level
            {
                Name = "pillars",
                Note = "eight pairs of poles and two beams",
                World = world,
                Path = path
            };
        }

        // ------------------------------------------------------------------ song

        private static readonly string[] Lines =
        {
            "say it ain't so i will not go",
            "carry me home and leave the light on",
            "all the other kids with the pumped up kicks",
            "you'd better run better run outrun my gun",
            "tonight we are young so let us set the world on fire",
            "we can burn brighter than the sun",
            "i took a walk around the world to ease my troubled mind",
            "and i left my body lying somewhere in the sands of time",
            "hold the line love is not always on time",
            "coming out of my cage and i have been doing just fine",
            "it started out with a kiss how did it end up like this",
            "turn it up we own the night and we are never going home"
        };

        /// <summary>A timed song, thirty-six lines, three seconds each.</summary>
        private static LyricTrack BuildTrack()
        {
            var builder = new StringBuilder(4096);
            for (var i = 0; i < 36; i++)
            {
                var seconds = 2.0 + i * 3.0;
                var minutes = (int)(seconds / 60.0);
                var rest = seconds - minutes * 60.0;
                builder.Append('[').Append(minutes.ToString("00", Inv)).Append(':')
                    .Append(rest.ToString("00.00", Inv)).Append(']')
                    .Append(Lines[i % Lines.Length]).Append('\n');
            }

            return LyricFormat.Parse(builder.ToString(), "flight.lrc", 3.0);
        }

        // ------------------------------------------------------------------ report

        private static void Write(Level level, Stats stats)
        {
            var painterEdge = stats.VetoEdge;
            var painterEmpty = stats.VetoEmpty;
            var painterOverlap = stats.VetoOverlap;
            var tag = "sim-" + level.Name;
            Console.WriteLine("Level " + level.Name + " - " + level.Note + " (" +
                              level.Path.Duration.ToString("0", Inv) + " s flight)");

            Check(tag + "-place", "the words find places (6 or more)", stats.Pieces >= 6,
                stats.Pieces + " block(s), most " + stats.MaxLive + " up at once");
            Check(tag + "-surface", "every block stands on its surface", stats.OnSurfaceFail == 0,
                stats.OnSurfaceFail + " of " + stats.Pieces + " off the surface");
            Check(tag + "-view", "no block is cut by the edge of the view (3% or less)", stats.CutFail == 0,
                stats.CutFail + " cut");
            Check(tag + "-facing", "no block is seen edge-on", stats.FacingFail == 0,
                stats.FacingFail + " edge-on");
            Check(tag + "-read", "every letter is big enough to read", stats.SmallFail == 0,
                stats.MinPixels == double.MaxValue
                    ? "no block"
                    : "smallest " + stats.MinPixels.ToString("0", Inv) + " px high (" + stats.MinPixelsWhere + ")");
            Check(tag + "-overlap", "no two blocks share part of the screen", stats.OverlapPairs == 0,
                stats.OverlapPairs + " overlapping frame(s)");
            Check(tag + "-once", "no word is up twice, no cue painted twice",
                stats.DuplicateWords == 0 && stats.DuplicateCue == 0,
                stats.DuplicateWords + " word(s), " + stats.DuplicateCue + " cue(s)");
            Check(tag + "-time", "every cue lands near its line",
                stats.EarlyCues == 0 && stats.LateCues == 0 && stats.Delays > 0,
                stats.Delays == 0
                    ? "no cue"
                    : "first " + stats.WorstDelay.ToString("+0.00;-0.00", Inv) + " s, latest " +
                      stats.LatestDelay.ToString("+0.00;-0.00", Inv) + " s, mean " +
                      stats.MeanDelay.ToString("0.00", Inv) + " s, over " + stats.Delays + " cue(s)");
            var cover = stats.CuesTotal == 0 ? 0.0 : (double)stats.CuesShown / stats.CuesTotal;
            Check(tag + "-cover", "the song's cues get shown (80% or more)", cover >= 0.80,
                stats.CuesShown + " of about " + stats.CuesTotal + " cue(s) (" +
                (cover * 100.0).ToString("0", Inv) + "%)");
            var found = stats.Scans == 0 ? 0.0 : (double)stats.ScansWithSurface / stats.Scans;
            Check(tag + "-scan", "a scan finds a wall in front of the drone (70% or more)", found >= 0.70,
                stats.ScansWithSurface + " of " + stats.Scans + " scan(s) (" +
                (found * 100.0).ToString("0", Inv) + "%), " + stats.Rays + " ray(s)");

            Console.WriteLine("      held: " + stats.ReasonLine());
            Console.WriteLine("      veto: " + stats.VetoCalls + " call(s), edge " + painterEdge +
                              ", empty " + painterEmpty + ", overlap " + painterOverlap);
            foreach (var note in stats.Notes)
            {
                Console.WriteLine("      " + note);
            }

            Console.WriteLine();
            ReportText.AppendLine("Level " + level.Name + " - " + level.Note);
            ReportText.AppendLine("  blocks " + stats.Pieces + ", most live " + stats.MaxLive +
                                  ", scans " + stats.Scans + " (" + (found * 100.0).ToString("0", Inv) +
                                  "% found a surface), rays " + stats.Rays);
            ReportText.AppendLine("  smallest letter " +
                                  (stats.MinPixels == double.MaxValue ? 0.0 : stats.MinPixels)
                                  .ToString("0", Inv) + " px high, worst cue " +
                                  stats.LatestDelay.ToString("+0.00;-0.00", Inv) + " s latest, mean " +
                                  stats.MeanDelay.ToString("0.00", Inv) + " s");
            ReportText.AppendLine("  cues shown " + stats.CuesShown + " of " + stats.CuesTotal +
                                  ", off-surface " + stats.OnSurfaceFail + ", cut " + stats.CutFail +
                                  ", edge-on " + stats.FacingFail + ", overlaps " + stats.OverlapPairs +
                                  ", duplicate words " + stats.DuplicateWords);
            ReportText.AppendLine();
        }

        private static void WriteTotals(Stats totals, TimeSpan elapsed)
        {
            Console.WriteLine("Whole flight test: " + totals.Pieces + " block(s), " + totals.Frames +
                              " frame(s), " + totals.Scans + " scan(s), " + totals.Rays + " ray(s), " +
                              totals.CuesShown + " cue(s) shown in " + elapsed.TotalSeconds.ToString("0.0", Inv) +
                              " s of test time.");
            Console.WriteLine("  mean cue delay " + totals.MeanDelay.ToString("0.00", Inv) + " s, latest " +
                              (totals.Delays == 0 ? "none" : totals.LatestDelay.ToString("+0.00;-0.00", Inv)) +
                              " s; smallest letter " +
                              (totals.MinPixels == double.MaxValue ? 0.0 : totals.MinPixels).ToString("0", Inv) +
                              " px; off-surface " + totals.OnSurfaceFail + ", cut " + totals.CutFail +
                              ", edge-on " + totals.FacingFail + ", overlap " + totals.OverlapPairs +
                              ", duplicate words " + totals.DuplicateWords + ", duplicate cues " +
                              totals.DuplicateCue + ".");

            ReportText.AppendLine("Whole flight test: " + totals.Pieces + " block(s), " + totals.Scans +
                                  " scan(s), " + totals.Rays + " ray(s), " + totals.CuesShown +
                                  " cue(s) shown.");
        }

        private static void Accumulate(Stats totals, Stats stats)
        {
            totals.Pieces += stats.Pieces;
            totals.Frames += stats.Frames;
            totals.Scans += stats.Scans;
            totals.ScansWithSurface += stats.ScansWithSurface;
            totals.Rays += stats.Rays;
            totals.OnSurfaceFail += stats.OnSurfaceFail;
            totals.FacingFail += stats.FacingFail;
            totals.CutFail += stats.CutFail;
            totals.SmallFail += stats.SmallFail;
            totals.OverlapPairs += stats.OverlapPairs;
            totals.DuplicateWords += stats.DuplicateWords;
            totals.DuplicateCue += stats.DuplicateCue;
            totals.CuesShown += stats.CuesShown;
            totals.CuesTotal += stats.CuesTotal;
            totals.Delays += stats.Delays;
            totals.SumDelay += stats.SumDelay;
            if (stats.Delays > 0)
            {
                if (totals.LatestDelay < stats.LatestDelay)
                {
                    totals.LatestDelay = stats.LatestDelay;
                }

                if (totals.WorstDelay > stats.WorstDelay)
                {
                    totals.WorstDelay = stats.WorstDelay;
                }
            }
            if (stats.WorstDelay > totals.WorstDelay)
            {
                totals.WorstDelay = stats.WorstDelay;
            }

            if (stats.MinPixels < totals.MinPixels)
            {
                totals.MinPixels = stats.MinPixels;
            }
        }

        private static void Check(string id, string what, bool ok, string detail)
        {
            _checks++;
            var line = (ok ? "PASS  " : "FAIL  ") + id + "  " + what +
                       (string.IsNullOrEmpty(detail) ? string.Empty : "   [" + detail + "]");
            Console.WriteLine(line);
            ReportText.AppendLine(line);
            if (!ok)
            {
                Failures.Add(id);
            }
        }
    }
}
