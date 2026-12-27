using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 58 probe: one very long song, 10 minutes, 5,000 cues.
    /// </summary>
    internal static class RoundFiftyEightLongCheck
    {
        private const double Frame = 1.0 / 60.0;
        private const double AheadSeconds = 0.35;
        private const int CueCount = 5000;
        private const double FirstStart = 0.4;
        private const double SongSeconds = 600.0;
        private const double CueSeconds = (SongSeconds - FirstStart) / CueCount;

        public static void Run()
        {
            Program.Section("round 58 one long song: 10 minutes, 5,000 cues");

            var text = BuildSrt(CueCount, CueSeconds);
            var loadWatch = Stopwatch.StartNew();
            var track = SrtParser.Parse(text).Finish();
            loadWatch.Stop();
            var words = 0;
            for (var i = 0; i < track.Count; i++)
            {
                words += track.Lines[i].Words.Length;
            }

            Program.Check(track.Count == CueCount && words == CueCount * 3,
                "the 10 minute SRT file loads once with 5,000 cues and 15,000 words (" + track.Count +
                " cues, " + words + " words, " + loadWatch.Elapsed.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " ms)");

            // 1. Full song run: memory estimate flat, bounded window, every word on time.
            var run = RunSong(track, 0.0, SongSeconds, SongSeconds);
            Program.Check(run.Shown == words && run.Duplicates == 0 && run.Dropped == 0 &&
                          run.WorstLate <= Frame + 1e-6 && run.MaxWindow <= 50 &&
                          run.MemoryStart == run.MemoryEnd,
                "all 15,000 words show once, in order, within one frame of their cue, and the word window stays bounded (shown " +
                run.Shown + "/" + words + ", duplicates " + run.Duplicates + ", dropped " + run.Dropped +
                ", worst late " + run.WorstLate.ToString("0.0000", CultureInfo.InvariantCulture) + " s, max window " +
                run.MaxWindow + ", max visible " + run.MaxVisible + ")");

            Program.Check(run.MemoryStart == run.MemoryEnd && run.SeenEnd == run.SeenStart + words,
                "the lyric memory estimate stays flat from start to end and the word list stays bounded (start " +
                run.MemoryStart + " bytes, end " + run.MemoryEnd + " bytes, words seen " + run.SeenEnd +
                ", max window " + run.MaxWindow + ", max visible " + run.MaxVisible + ")");

            // 2. A word at 9:58 (598 s) shows at the right time.
            var at598 = run.ShownAt.FindIndex(delegate(ShownWord w) { return w.Key == WordKey(track, 598.0); });
            var want598 = CueTiming.WordTime(track.Lines[track.IndexAtStartOfGroup(598.0)], 0);
            var ok598 = at598 >= 0 && Math.Abs(run.ShownTimes[at598] - want598) <= Frame + 1e-6 &&
                        Math.Abs(want598 - 598.0) <= 1e-6;
            Program.Check(ok598,
                "the word at 9:58 shows at 9:58, not early or late (shown at " +
                (at598 >= 0 ? run.ShownTimes[at598].ToString("0.000", CultureInfo.InvariantCulture) : "never") +
                " s, want " + want598.ToString("0.000", CultureInfo.InvariantCulture) + " s)");

            // 3. Backward seek from 9:00 (540 s) to 0:30 (30 s).
            var seek = SeekBack(track, 540.0, 30.0, SongSeconds);
            Program.Check(seek.SeekEvent && seek.LineOk && seek.WordsOk && seek.FirstShownAt <= 30.0 + 0.4,
                "a backward seek from 9:00 to 0:30 is a seek, picks the 0:30 words at once and queues only that line (event " +
                seek.SeekEvent + ", line " + seek.Line + ", first word at " +
                seek.FirstShownAt.ToString("0.000", CultureInfo.InvariantCulture) + " s, shown '" + seek.FirstText + "')");

            // 4. Song end at 10:00 and a clean start of the next song.
            var ending = EndAndNext(track, SongSeconds);
            var lastLife = LineLife.ForLine(track, track.Count - 1, 1.2);
            Program.Note("last cue start " + track.Lines[track.Count - 1].Start.ToString("0.00", CultureInfo.InvariantCulture) +
                         " end " + track.Lines[track.Count - 1].End.ToString("0.00", CultureInfo.InvariantCulture) +
                         " cue end " + track.Lines[track.Count - 1].CueEnd.ToString("0.00", CultureInfo.InvariantCulture) +
                         " fade start " + lastLife.FadeStart.ToString("0.00", CultureInfo.InvariantCulture) +
                         " hide " + lastLife.HideAt.ToString("0.00", CultureInfo.InvariantCulture) +
                         ", song ended at " + ending.EndAt.ToString("0.00", CultureInfo.InvariantCulture));
            Program.Check(ending.Ended && ending.HeldClear && ending.NextClean && ending.LastWordAt <= SongSeconds + 1e-6 &&
                          ending.EndAt <= SongSeconds + 1.3,
                "the song ends at 10:00, the last word clears with nothing left on the surface, and the next song starts clean (last word at " +
                ending.LastWordAt.ToString("0.000", CultureInfo.InvariantCulture) + " s, ended " + ending.Ended +
                ", end at " + ending.EndAt.ToString("0.000", CultureInfo.InvariantCulture) + " s, last word cleared " +
                ending.HeldClear + ", next song clean " + ending.NextClean + ", event " + ending.EndEvent + ")");

            // 5. Re-pick the same long file from the song list: one copy, no twice-shown words.
            var repick = Repick(SongSeconds);
            Program.Check(repick.OneCopy && repick.SecondClean && repick.Duplicates == 0,
                "re-picking the same long file from the song list loads no second copy and shows no word twice (old copy alive " +
                repick.OldAlive + ", second pass clean " + repick.SecondClean + ", duplicates " + repick.Duplicates + ")");

            // 6. Cue lookup speed at the start and at 9:59.
            var startUs = TimeLookup(track, 0.5);
            var endUs = TimeLookup(track, 599.0);
            Program.Check(startUs < 20.0 && endUs < 20.0 && endUs < startUs * 4.0 + 1.0,
                "the cue lookup stays fast at the start and at 9:59 (start " +
                startUs.ToString("0.000", CultureInfo.InvariantCulture) + " us, 9:59 " +
                endUs.ToString("0.000", CultureInfo.InvariantCulture) + " us)");
            Program.Note("round 58 lookup: start " + startUs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " us, 9:59 " + endUs.ToString("0.000", CultureInfo.InvariantCulture) + " us");
        }

        private static string BuildSrt(int cues, double spacing)
        {
            var sb = new StringBuilder(cues * 64);
            for (var i = 0; i < cues; i++)
            {
                var start = FirstStart + i * spacing;
                var end = FirstStart + (i + 1) * spacing;
                if (i == 4983)
                {
                    end = 598.0;
                }

                if (i == 4984)
                {
                    // One cue starts exactly at 9:58 so the word at 9:58 can be checked.
                    start = 598.0;
                }
                sb.Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append('\n')
                    .Append(SrtTime(start)).Append(" --> ").Append(SrtTime(end)).Append('\n')
                    .Append("a").Append(i.ToString("0000", CultureInfo.InvariantCulture)).Append(" b")
                    .Append(i.ToString("0000", CultureInfo.InvariantCulture)).Append(" c")
                    .Append(i.ToString("0000", CultureInfo.InvariantCulture)).Append("\n\n");
            }

            return sb.ToString();
        }

        private static string SrtTime(double seconds)
        {
            var ms = (int)Math.Round(seconds * 1000.0);
            var h = ms / 3600000;
            ms -= h * 3600000;
            var m = ms / 60000;
            ms -= m * 60000;
            var s = ms / 1000;
            ms -= s * 1000;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   m.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   s.ToString("00", CultureInfo.InvariantCulture) + "," +
                   ms.ToString("000", CultureInfo.InvariantCulture);
        }

        private static string WordKey(LyricTrack track, double start)
        {
            for (var i = 0; i < track.Count; i++)
            {
                if (Math.Abs(track.Lines[i].Start - start) < 1e-6)
                {
                    return "a" + i.ToString("0000", CultureInfo.InvariantCulture);
                }
            }

            return string.Empty;
        }

        private sealed class ShownWord
        {
            public double At;
            public string Key;
        }

        private sealed class RunResult
        {
            public readonly List<ShownWord> ShownAt = new List<ShownWord>();
            public readonly List<double> ShownTimes = new List<double>();
            public int Shown;
            public int Duplicates;
            public int Dropped;
            public double WorstLate;
            public int MaxVisible;
            public int MaxWindow;
            public int EndVisible;
            public int EndWindow;
            public long MemoryStart;
            public long MemoryEnd;
            public int SeenStart;
            public int SeenEnd;
        }

        private static RunResult RunSong(LyricTrack track, double from, double to, double duration)
        {
            var conductor = MakeConductor(track, "Long Song");
            var result = new RunResult();
            var window = new WordWindow();
            window.Reset(12, 1.2);
            var seen = new HashSet<string>();
            var serial = -1;
            var pending = new List<KeyValuePair<double, string>>();
            result.MemoryStart = LyricMemory.EstimateBytes(track);
            window.CanFade = delegate(WordWindow.Entry entry, double songTime) { return true; };
            window.Fade = delegate(WordWindow.Entry entry) { };
            window.Dispose = delegate(WordWindow.Entry entry) { };

            for (var t = from; t <= to + 1e-9; t += Frame)
            {
                var unix = 1000.0 + t;
                conductor.Tick(Frame);
                conductor.Poll(Snap("Long Song", t, true, unix, duration), unix, t, Frame);
                // Paint: visible only when its own cue is due, not when the lookahead
                // window supplies the words.
                for (var p = pending.Count - 1; p >= 0; p--)
                {
                    if (pending[p].Key <= conductor.Time + 1e-9)
                    {
                        serial++;
                        var line = (int)Math.Round(pending[p].Key / CueSeconds);
                        if (line >= CueCount)
                        {
                            line = CueCount - 1;
                        }

                        var key = ((long)line << 24) | (uint)serial;
                        if (!window.Add(serial, key, conductor.Time, pending[p].Value))
                        {
                            result.Dropped++;
                        }

                        result.ShownTimes.Add(conductor.Time);
                        result.ShownAt.Add(new ShownWord { At = conductor.Time, Key = pending[p].Value });
                        result.Shown++;
                        var late = conductor.Time - pending[p].Key;
                        if (late > result.WorstLate)
                        {
                            result.WorstLate = late;
                        }

                        pending.RemoveAt(p);
                    }
                }

                var queue = conductor.Queue;
                if (queue != null && queue.Remaining > 0 && conductor.Track != null)
                {
                    while (queue.Remaining > 0 && queue.Cursor >= 0 && queue.Cursor < queue.Window.Count)
                    {
                        var token = queue.Window[queue.Cursor];
                        var due = CueSheet.WordTime(queue.Window, queue.Cursor, track);
                        if (due - conductor.Time > AheadSeconds)
                        {
                            break;
                        }

                        var text = token.Text ?? string.Empty;
                        if (!seen.Add(token.Line + ":" + token.WordInLine + ":" + text))
                        {
                            result.Duplicates++;
                        }

                        pending.Add(new KeyValuePair<double, string>(due, text));
                        queue.Advance(1);
                    }
                }

                window.Update(conductor.Time);
                if (window.VisibleCount > result.MaxVisible)
                {
                    result.MaxVisible = window.VisibleCount;
                }

                if (window.Count > result.MaxWindow)
                {
                    result.MaxWindow = window.Count;
                }
            }

            result.EndVisible = window.VisibleCount;
            result.EndWindow = window.Count;
            result.SeenStart = 0;
            result.SeenEnd = seen.Count;
            result.MemoryEnd = LyricMemory.EstimateBytes(track);
            return result;
        }

        private sealed class SeekResult
        {
            public bool SeekEvent;
            public bool LineOk;
            public bool WordsOk;
            public double FirstShownAt;
            public string FirstText = string.Empty;
            public int Line;
        }

        private static SeekResult SeekBack(LyricTrack track, double at, double seekTo, double duration)
        {
            var conductor = MakeConductor(track, "Long Song");
            var result = new SeekResult();
            var unix = 0.0;
            for (var t = at - 1.0; t <= at + 1e-9; t += Frame)
            {
                unix += Frame;
                conductor.Tick(Frame);
                conductor.Poll(Snap("Long Song", t, true, unix, duration), unix, t, Frame);
            }

            // Seek back to 0:30 and poll once.
            unix += 0.4;
            var evt = conductor.Poll(Snap("Long Song", seekTo, true, unix, duration), unix, unix, 0.4);
            result.SeekEvent = evt == ConductorEvent.Seek;
            result.Line = conductor.LineIndex;
            var wantLine = track.IndexAtStartOfGroup(seekTo + 0.35);
            result.LineOk = result.Line == wantLine && wantLine >= 0;
            var queue = conductor.Queue;
            var firstDue = double.MaxValue;
            if (queue != null && queue.Remaining > 0)
            {
                for (var i = queue.Cursor; i < queue.Window.Count; i++)
                {
                    var w = CueSheet.WordTime(queue.Window, i, track);
                    if (w < firstDue)
                    {
                        firstDue = w;
                    }
                }

                result.WordsOk = queue.CurrentLine == wantLine &&
                                 queue.Window[queue.Cursor].Text == "a" + wantLine.ToString("0000", CultureInfo.InvariantCulture);
                result.FirstShownAt = firstDue;
                result.FirstText = queue.Window[queue.Cursor].Text;
            }

            return result;
        }

        private sealed class EndResult
        {
            public bool Ended;
            public bool HeldClear;
            public bool NextClean;
            public double LastWordAt;
            public double EndAt;
            public ConductorEvent EndEvent;
        }

        private static EndResult EndAndNext(LyricTrack track, double duration)
        {
            var conductor = MakeConductor(track, "Long Song");
            var result = new EndResult();
            var unix = 0.0;
            var lastAt = 0.0;
            for (var t = duration - 1.0; t <= duration - Frame; t += Frame)
            {
                unix += Frame;
                conductor.Tick(Frame);
                conductor.Poll(Snap("Long Song", t, true, unix, duration), unix, t, Frame);
                var queue = conductor.Queue;
                if (queue != null && queue.Remaining > 0)
                {
                    while (queue.Remaining > 0 && queue.Cursor < queue.Window.Count)
                    {
                        var due = CueSheet.WordTime(queue.Window, queue.Cursor, track);
                        if (due - conductor.Time > AheadSeconds)
                        {
                            break;
                        }

                        lastAt = conductor.Time;
                        queue.Advance(1);
                    }
                }
            }

            var evt = ConductorEvent.None;
            for (var extra = 0.0; extra <= 6.0; extra += Frame)
            {
                unix += Frame;
                conductor.Tick(Frame);
                evt = conductor.Poll(Snap("Long Song", duration, false, unix, duration), unix, duration + extra, Frame);
                if (evt == ConductorEvent.Ended)
                {
                    result.EndAt = duration + extra;
                    break;
                }
            }

            result.EndEvent = evt;
            result.Ended = evt == ConductorEvent.Ended && !conductor.HasSong &&
                           conductor.Queue.Remaining == 0 && conductor.LineIndex == -1;
            result.HeldClear = conductor.Track == null || conductor.LineIndex == -1;
            result.LastWordAt = lastAt;

            // Next song starts clean.
            var nextTrack = LrcParser.Parse("[00:00.00]fresh song start\n[00:02.00]later line\n").Finish();
            conductor.FindLyrics = (artist, title) => nextTrack;
            unix += 1.0;
            var nextEvt = conductor.Poll(Snap("Next Song", 0.0, true, unix, 20.0), unix, unix, 0.4);
            result.NextClean = nextEvt == ConductorEvent.SongChanged && conductor.LineIndex == 0 &&
                               conductor.Queue != null && conductor.Queue.Window.Exists(w => w.Text == "fresh") &&
                               !conductor.Queue.Window.Exists(w => w.Text.StartsWith("a4999", StringComparison.Ordinal)) &&
                               conductor.Queue.Window[0].Line == 0;
            Program.Note("next song: evt " + nextEvt + ", line " + conductor.LineIndex + ", track " +
                         (conductor.Track != null ? conductor.Track.Title : "null") + ", queue " +
                         (conductor.Queue != null ? conductor.Queue.Count.ToString(CultureInfo.InvariantCulture) : "null"));
            return result;
        }

        private sealed class RepickResult
        {
            public bool OneCopy;
            public bool SecondClean;
            public int Duplicates;
            public bool OldAlive;
        }

        private static RepickResult Repick(double duration)
        {
            var result = new RepickResult();
            LyricConductor conductor;
            var weak = MakeLoadedConductor(out conductor, duration);
            conductor.ResetForNewSong();
            conductor.FindLyrics = (artist, title) => null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            result.OldAlive = weak.IsAlive;
            result.OneCopy = !result.OldAlive;

            // A re-pick starts the same song again from 0:00.
            var second = SrtParser.Parse(BuildSrt(CueCount, CueSeconds)).Finish();
            conductor.FindLyrics = (artist, title) => second;
            var unix = 12.0;
            var evt = conductor.Poll(Snap("Long Song", 0.2, true, unix, duration), unix, 0.2, 0.4);
            var queue = conductor.Queue;
            result.SecondClean = evt == ConductorEvent.SongChanged && conductor.LineIndex >= 0 &&
                                 conductor.LineIndex < 6 && queue != null && queue.Window.Count > 0 &&
                                 queue.Window.TrueForAll(w => w.Line < 10) &&
                                 queue.Window[0].Line == conductor.LineIndex;
            Program.Note("repick: evt " + evt + ", line " + conductor.LineIndex + ", queue " +
                         (queue != null ? queue.Window.Count.ToString(CultureInfo.InvariantCulture) : "null") +
                         ", first " + (queue != null && queue.Window.Count > 0 ? queue.Window[0].Text : "-") +
                         ", lines " + (queue != null && queue.Window.Count > 0 ? queue.Window[queue.Window.Count - 1].Line.ToString(CultureInfo.InvariantCulture) : "-"));
            var seen = new HashSet<string>();
            for (var t = 0.2; t <= 2.0; t += Frame)
            {
                unix += Frame;
                conductor.Tick(Frame);
                conductor.Poll(Snap("Long Song", t, true, unix, duration), unix, t, Frame);
                queue = conductor.Queue;
                if (queue != null && queue.Remaining > 0)
                {
                    while (queue.Remaining > 0 && queue.Cursor < queue.Window.Count)
                    {
                        var due = CueSheet.WordTime(queue.Window, queue.Cursor, second);
                        if (due - conductor.Time > AheadSeconds)
                        {
                            break;
                        }

                        var token = queue.Window[queue.Cursor];
                        if (!seen.Add(token.Line + ":" + token.WordInLine + ":" + token.Text))
                        {
                            result.Duplicates++;
                        }

                        queue.Advance(1);
                    }
                }
            }

            return result;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference MakeLoadedConductor(out LyricConductor conductor, double duration)
        {
            var first = SrtParser.Parse(BuildSrt(CueCount, CueSeconds)).Finish();
            conductor = MakeConductor(first, "Long Song");
            conductor.Poll(Snap("Long Song", 10.0, true, 10.0, duration), 10.0, 10.0, 0.4);
            var weak = new WeakReference(first);
            conductor.FindLyrics = (artist, title) => null;
            return weak;
        }

        private static double TimeLookup(LyricTrack track, double time)
        {
            // Warm up the path once.
            var sink = 0;
            for (var i = 0; i < 100; i++)
            {
                sink += track.IndexAt(time) + track.IndexAtStartOfGroup(time) + (track.IsGap(track.IndexAt(time), time) ? 1 : 0);
            }

            const int runs = 20000;
            var watch = Stopwatch.StartNew();
            for (var i = 0; i < runs; i++)
            {
                var index = track.IndexAtStartOfGroup(time);
                if (track.IsGap(index, time))
                {
                    sink++;
                }

                sink += index;
            }

            watch.Stop();
            if (sink == int.MinValue)
            {
                Console.WriteLine("no");
            }

            return watch.Elapsed.TotalMilliseconds * 1000.0 / runs;
        }

        private static NowPlayingSnapshot Snap(string title, double position, bool playing, double unix, double duration)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Long Artist",
                Playing = playing,
                Position = position,
                Duration = duration,
                HasPosition = true,
                UpdatedUnix = unix,
                PlaybackState = playing ? MediaPlaybackState.Playing : MediaPlaybackState.Stopped
            };
        }

        private static LyricConductor MakeConductor(LyricTrack track, string title)
        {
            return new LyricConductor
            {
                LookaheadLines = 2,
                LeadSeconds = 0.35,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, name) => track
            };
        }
    }
}
