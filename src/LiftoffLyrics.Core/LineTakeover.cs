using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace LiftoffLyrics.Core
{
    /// <summary>Numbers from the 1.62.0 line-takeover soak.</summary>
    public sealed class LineTakeoverSoakResult
    {
        public int Frames;
        public int Spawned;
        public int Placed;
        public int Dropped;
        public int SpotChanges;
        public int OverlapFrames;
        public int AcceleratedOldLines;
        public double WorstFrameMs;
        public double P99FrameMs;
        public double Seconds;

        public bool Clean
        {
            get
            {
                return Spawned == LineTakeoverSoak.Spawns && Placed == LineTakeoverSoak.Spawns &&
                       Dropped == 0 && SpotChanges == 0 && OverlapFrames == 0;
            }
        }
    }

    /// <summary>
    /// 1.62.0 line takeover rules and the 30 second soak. A new line never takes a spot
    /// that overlaps a line that is still fading out. When no clean spot is free, the old
    /// line fades faster over 0.35 s and the new line waits; it is never dropped or shrunk.
    /// </summary>
    public static class LineTakeoverSoak
    {
        public const int FramesPerSecond = 90;
        public const double Seconds = 30.0;
        public const int Spawns = 600;
        public const double NormalFadeSeconds = 1.2;

        private sealed class SoakLine
        {
            public int Spot;
            public ScreenBox Rect;
            public double SpawnAt;
            public double FadeStart;
            public double HideAt;
        }

        public static LineTakeoverSoakResult Run(int spotCount = 12)
        {
            // Warm up the shared overlap and list code before the measured soak.
            Warmup();
            var result = new LineTakeoverSoakResult();
            var spots = BuildSpots(spotCount);
            var active = new List<SoakLine>();
            var pending = new Queue<int>();
            var frames = (int)Math.Round(Seconds * FramesPerSecond);
            var nextSpawn = 0;
            var placed = 0;
            var spotChanges = 0;
            var overlapFrames = 0;
            var accelerated = 0;
            var worst = 0.0;
            var samples = new List<double>(frames);
            var spawnInterval = Seconds / Spawns;

            for (var frame = 0; frame < frames; frame++)
            {
                var start = Stopwatch.GetTimestamp();
                var t = frame / (double)FramesPerSecond;

                // Retire lines whose fade has ended.
                for (var i = active.Count - 1; i >= 0; i--)
                {
                    if (t >= active[i].HideAt - 1e-9)
                    {
                        active.RemoveAt(i);
                    }
                }

                // New lines due this frame join the pending queue. A line is never dropped.
                while (nextSpawn < Spawns && nextSpawn * spawnInterval <= t + 1e-9)
                {
                    pending.Enqueue(nextSpawn);
                    nextSpawn++;
                }

                // Place pending lines in order. If every spot is blocked by a fading line,
                // shorten the oldest fading line to 0.35 s and keep the new line waiting.
                while (pending.Count > 0)
                {
                    var spot = FreeSpot(spots, active, t);
                    if (spot < 0)
                    {
                        if (AccelerateOldLines(active, t))
                        {
                            accelerated++;
                            continue;
                        }

                        break;
                    }

                    var line = new SoakLine
                    {
                        Spot = spot,
                        Rect = spots[spot],
                        SpawnAt = t,
                        FadeStart = t + NormalFadeSeconds,
                        HideAt = t + NormalFadeSeconds
                    };
                    active.Add(line);
                    pending.Dequeue();
                    placed++;
                }

                // Count any frame where two active line rectangles overlap.
                var overlap = false;
                for (var i = 0; i < active.Count && !overlap; i++)
                {
                    for (var j = i + 1; j < active.Count; j++)
                    {
                        if (ScreenBox.Overlaps(active[i].Rect, active[j].Rect, 0.02))
                        {
                            overlap = true;
                            break;
                        }
                    }
                }

                if (overlap)
                {
                    overlapFrames++;
                }

                // Each line keeps the spot it was given; a change would be counted here.
                for (var i = 0; i < active.Count; i++)
                {
                    if (active[i].Spot < 0 || active[i].Spot >= spots.Count ||
                        !SameRect(active[i].Rect, spots[active[i].Spot]))
                    {
                        spotChanges++;
                    }
                }

                var elapsed = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                if (elapsed > worst)
                {
                    worst = elapsed;
                }

                samples.Add(elapsed);
            }

            result.Frames = frames;
            result.Spawned = nextSpawn;
            result.Placed = placed;
            result.Dropped = pending.Count + (Spawns - placed - pending.Count);
            result.SpotChanges = spotChanges;
            result.OverlapFrames = overlapFrames;
            result.AcceleratedOldLines = accelerated;
            result.WorstFrameMs = worst;
            if (samples.Count > 0)
            {
                samples.Sort();
                var index = (int)Math.Ceiling(samples.Count * 0.99) - 1;
                if (index < 0)
                {
                    index = 0;
                }

                if (index >= samples.Count)
                {
                    index = samples.Count - 1;
                }

                result.P99FrameMs = samples[index];
            }

            result.Seconds = Seconds;
            return result;
        }

        private static void Warmup()
        {
            var spots = BuildSpots(2);
            var active = new List<SoakLine>();
            for (var i = 0; i < spots.Count; i++)
            {
                ScreenBox.Overlaps(spots[0], spots[1], 0.02);
                active.Add(new SoakLine { Spot = i, Rect = spots[i], HideAt = 1.0 });
            }

            FreeSpot(spots, active, 0.0);
            AccelerateOldLines(active, 0.0);
            SameRect(spots[0], spots[0]);
        }

        private static List<ScreenBox> BuildSpots(int count)
        {
            var spots = new List<ScreenBox>();
            var columns = count <= 4 ? Math.Max(1, count) : 4;
            var rows = (count + columns - 1) / columns;
            var cellW = 0.92 / columns;
            var cellH = 0.82 / rows;
            for (var i = 0; i < count; i++)
            {
                var col = i % columns;
                var row = i / columns;
                var x0 = 0.04 + col * cellW + cellW * 0.08;
                var y0 = 0.10 + row * cellH + cellH * 0.08;
                var x1 = 0.04 + (col + 1) * cellW - cellW * 0.08;
                var y1 = 0.10 + (row + 1) * cellH - cellH * 0.08;
                spots.Add(ScreenBox.FromCorners(x0, y0, x1, y1));
            }

            return spots;
        }

        private static int FreeSpot(IList<ScreenBox> spots, IList<SoakLine> active, double t)
        {
            for (var s = 0; s < spots.Count; s++)
            {
                var free = true;
                for (var i = 0; i < active.Count; i++)
                {
                    if (t < active[i].HideAt - 1e-9 &&
                        ScreenBox.Overlaps(spots[s], active[i].Rect, 0.02))
                    {
                        free = false;
                        break;
                    }
                }

                if (free)
                {
                    return s;
                }
            }

            return -1;
        }

        private static bool AccelerateOldLines(IList<SoakLine> active, double t)
        {
            var any = false;
            var faster = t + LineSpotRules.OldLineFadeSeconds;
            for (var i = 0; i < active.Count; i++)
            {
                var line = active[i];
                if (t < line.HideAt - 1e-9 && faster < line.HideAt)
                {
                    line.FadeStart = t;
                    line.HideAt = faster;
                    any = true;
                }
            }

            return any;
        }

        private static bool SameRect(ScreenBox a, ScreenBox b)
        {
            return Math.Abs(a.X0 - b.X0) < 1e-9 && Math.Abs(a.Y0 - b.Y0) < 1e-9 &&
                   Math.Abs(a.X1 - b.X1) < 1e-9 && Math.Abs(a.Y1 - b.Y1) < 1e-9;
        }
    }
}
