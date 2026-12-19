using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace LiftoffLyrics.Core
{
    /// <summary>1.64.0 calm-arrival limits: word fade, line spacing, catch up and the queue cap.</summary>
    public static class SmoothArrivalRules
    {
        public const double WordFadeInSeconds = 0.25;
        public const double MinLineIntervalSeconds = 0.6;
        public const double DefaultLineCatchUpSeconds = 1.5;
        public const int QueueLimit = 256;
    }

    /// <summary>The five smoothness numbers written to the F10 self-test file. 1.64.0 adds the catch-up limit beside them.</summary>
    public sealed class SmoothnessFacts
    {
        public int SpotChanges;
        public int OverlapFrames;
        public int DroppedLines;
        public double WorstFrameMs;
        public double LongestQueueWaitSeconds;
    }

    /// <summary>
    /// 1.63.0 line arrival queue: no more than one new line every 0.6 s. Lines wait in
    /// order. 1.64.0 adds the catch-up rule: an old line more than the catch-up limit
    /// behind its cue is dropped so the queue stays usable. The line currently due is
    /// never dropped.
    /// </summary>
    public sealed class LineGate
    {
        private struct Pending
        {
            public int Line;
            public double EnqueuedAt;
            public double CueAt;
        }

        /// <summary>1.95.0: hard cap on waiting lines, so a long seek cannot grow this list.</summary>
        public const int MaxPending = 256;

        private readonly Queue<Pending> _pending = new Queue<Pending>(16);
        public double LastStart = double.NegativeInfinity;
        public double LongestWait;
        public int Dropped;

        public int Count
        {
            get { return _pending.Count; }
        }

        public int DroppedStale
        {
            get { return Dropped; }
        }

        public void Clear()
        {
            _pending.Clear();
            LastStart = double.NegativeInfinity;
            LongestWait = 0.0;
            Dropped = 0;
        }

        public void ResetTo(int line, double now)
        {
            ResetTo(line, now, now);
        }

        public void ResetTo(int line, double cueAt, double now)
        {
            Clear();
            Enqueue(line, cueAt, now);
        }

        public void Enqueue(int line, double now)
        {
            Enqueue(line, now, now);
        }

        public void Enqueue(int line, double cueAt, double now)
        {
            if (line < 0)
            {
                return;
            }

            // Drop the oldest waiting line if a very long jump stuffed the queue.
            while (_pending.Count >= MaxPending)
            {
                _pending.Dequeue();
                Dropped++;
            }

            _pending.Enqueue(new Pending { Line = line, EnqueuedAt = now, CueAt = cueAt });
        }

        /// <summary>
        /// The game-clock time that matches a lyric line's own cue time now. A line whose
        /// lyric start is 2 s before the song time was due 2 s ago, so the catch-up rule
        /// can drop it instead of replaying it late after a jump.
        /// </summary>
        public static double CueAt(double now, double songTime, double lineStart)
        {
            var late = songTime - lineStart;
            if (late < 0.0)
            {
                late = 0.0;
            }

            return now - late;
        }

        /// <summary>Enqueue a skipped line with its real late time from the song clock.</summary>
        public void EnqueueLine(int line, double lineStart, double songTime, double now)
        {
            Enqueue(line, CueAt(now, songTime, lineStart), now);
        }

        public bool TryStart(double now, out int line, out double wait)
        {
            return TryStart(now, SmoothArrivalRules.DefaultLineCatchUpSeconds, -1, out line, out wait);
        }

        /// <summary>
        /// Start the oldest waiting line when at least 0.6 s has passed. Before that,
        /// drop any waiting line more than <paramref name="catchUpSeconds"/> behind its
        /// cue. The line that is currently due is never dropped.
        /// </summary>
        public bool TryStart(double now, double catchUpSeconds, int currentDueLine,
            out int line, out double wait)
        {
            line = -1;
            wait = 0.0;
            var limit = Math.Max(0.0, catchUpSeconds);
            while (_pending.Count > 0)
            {
                var head = _pending.Peek();
                if (head.Line == currentDueLine)
                {
                    break;
                }

                if (now - head.CueAt > limit + 1e-9)
                {
                    _pending.Dequeue();
                    Dropped++;
                    continue;
                }

                break;
            }

            if (_pending.Count == 0)
            {
                return false;
            }

            if (now - LastStart < SmoothArrivalRules.MinLineIntervalSeconds - 1e-9)
            {
                return false;
            }

            var next = _pending.Dequeue();
            line = next.Line;
            wait = Math.Max(0.0, now - next.CueAt);
            if (wait > LongestWait)
            {
                LongestWait = wait;
            }

            LastStart = now;
            return true;
        }
    }

    public sealed class LongSongSoakResult
    {
        public int Frames;
        public int Lines;
        public int Started;
        public int Dropped;
        public int SpotChanges;
        public int OverlapFrames;
        public int MultiFadeFrames;
        public double LongestQueueWaitSeconds;
        public double WorstFrameMs;
        public double P999FrameMs;

        public int DroppedStale
        {
            get { return Dropped; }
        }

        public bool Clean
        {
            get
            {
                return Started + Dropped == Lines && SpotChanges == 0 &&
                       OverlapFrames == 0 && MultiFadeFrames == 0;
            }
        }
    }

    /// <summary>
    /// 1.64.0 long soak: a full 4 minute song at 90 fps with a dense lyric sheet. Lines
    /// arrive faster than one every 0.6 s, so they wait in order and stale lines drop
    /// under the catch-up rule. It counts stale drops, spot changes, overlap frames,
    /// frames where more than one line is fading in, the longest queue wait and the
    /// worst frame time.
    /// </summary>
    public static class LongSongSoak
    {
        public const int FramesPerSecond = 90;
        public const double DurationSeconds = 240.0;
        public const int LineCount = 350;
        public const double LineCueSpacing = 0.5;
        public const int WordsPerLine = 6;
        public const double WordCueSpacing = 0.2;

        private sealed class SoakPass
        {
            public int Frames;
            public int Lines;
            public int Started;
            public int Dropped;
            public int SpotChanges;
            public int OverlapFrames;
            public int MultiFadeFrames;
            public double LongestQueueWaitSeconds;
            public double WorstFrameMs;
            public double P999FrameMs;
        }

        private sealed class ActiveLine
        {
            public int Spot;
            public ScreenBox Rect;
            public double HideAt;
        }

        public static LongSongSoakResult Run()
        {
            // Warm run removes JIT time from the measured worst frame.
            RunPass(false);
            var pass = RunPass(true);
            return new LongSongSoakResult
            {
                Frames = pass.Frames,
                Lines = pass.Lines,
                Started = pass.Started,
                Dropped = pass.Dropped,
                SpotChanges = pass.SpotChanges,
                OverlapFrames = pass.OverlapFrames,
                MultiFadeFrames = pass.MultiFadeFrames,
                LongestQueueWaitSeconds = pass.LongestQueueWaitSeconds,
                WorstFrameMs = pass.WorstFrameMs,
                P999FrameMs = pass.P999FrameMs
            };
        }

        private static SoakPass RunPass(bool measure)
        {
            var frames = (int)Math.Round(DurationSeconds * FramesPerSecond);
            var gate = new LineGate();
            var fadeEnds = new List<double>(4);
            var active = new List<ActiveLine>(4);
            var spots = BuildSpots();
            var startedLine = new bool[LineCount];
            var nextLine = 0;
            var started = 0;
            var spotChanges = 0;
            var overlapFrames = 0;
            var multiFade = 0;
            var longest = 0.0;
            var worst = 0.0;
            var samples = measure ? new List<double>(frames) : null;
            var result = new SoakPass { Frames = frames, Lines = LineCount };

            for (var frame = 0; frame < frames; frame++)
            {
                var start = measure ? Stopwatch.GetTimestamp() : 0L;
                var t = frame / (double)FramesPerSecond;

                for (var i = active.Count - 1; i >= 0; i--)
                {
                    if (t >= active[i].HideAt - 1e-9)
                    {
                        active.RemoveAt(i);
                    }
                }

                for (var i = fadeEnds.Count - 1; i >= 0; i--)
                {
                    if (t >= fadeEnds[i] - 1e-9)
                    {
                        fadeEnds.RemoveAt(i);
                    }
                }

                // The dense sheet cues a new line every 0.5 s, faster than the 0.6 s gate.
                while (nextLine < LineCount && nextLine * LineCueSpacing <= t + 1e-9)
                {
                    gate.Enqueue(nextLine, nextLine * LineCueSpacing, t);
                    nextLine++;
                }

                var currentDue = nextLine > 0 ? nextLine - 1 : -1;
                int line;
                double wait;
                while (gate.TryStart(t, SmoothArrivalRules.DefaultLineCatchUpSeconds,
                           currentDue, out line, out wait))
                {
                    if (startedLine[line])
                    {
                        spotChanges++;
                    }
                    else
                    {
                        startedLine[line] = true;
                    }

                    started++;
                    if (wait > longest)
                    {
                        longest = wait;
                    }

                    fadeEnds.Add(t + SmoothArrivalRules.WordFadeInSeconds);
                    var spot = FreeSpot(spots, active, t);
                    if (spot < 0)
                    {
                        spot = 0;
                    }

                    active.Add(new ActiveLine
                    {
                        Spot = spot,
                        Rect = spots[spot],
                        HideAt = t + 1.2
                    });
                }

                // A line is fading in while its first word fade is running. Count any
                // frame where two lines fade in at the same time.
                if (fadeEnds.Count > 1)
                {
                    multiFade++;
                }

                // Count any frame where two active line rectangles share screen space.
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

                if (measure)
                {
                    var elapsed = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                    if (elapsed > worst)
                    {
                        worst = elapsed;
                    }

                    samples.Add(elapsed);
                }
            }

            result.Started = started;
            result.Dropped = gate.Dropped;
            result.SpotChanges = spotChanges;
            result.OverlapFrames = overlapFrames;
            result.MultiFadeFrames = multiFade;
            result.LongestQueueWaitSeconds = longest;
            result.WorstFrameMs = worst;
            if (samples != null && samples.Count > 0)
            {
                samples.Sort();
                var index = (int)Math.Ceiling(samples.Count * 0.999) - 1;
                if (index < 0)
                {
                    index = 0;
                }

                if (index >= samples.Count)
                {
                    index = samples.Count - 1;
                }

                result.P999FrameMs = samples[index];
            }

            return result;
        }

        private static List<ScreenBox> BuildSpots()
        {
            return new List<ScreenBox>
            {
                ScreenBox.FromCorners(0.08, 0.20, 0.28, 0.55),
                ScreenBox.FromCorners(0.40, 0.20, 0.60, 0.55),
                ScreenBox.FromCorners(0.72, 0.20, 0.92, 0.55)
            };
        }

        private static int FreeSpot(IList<ScreenBox> spots, IList<ActiveLine> active, double t)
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
    }
}
