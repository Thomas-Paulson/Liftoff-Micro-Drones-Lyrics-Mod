using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.96.0 end-of-song checks: last line hold and fade, stop during the last line,
    /// instrumental outro (lyrics shorter than the track), immediate repeat of the same
    /// song, and a closed player while words are still on screen. Every active count must
    /// return to zero and no old queue or word may survive into the next play.
    /// </summary>
    internal static class SongEndCheck
    {
        private const double Tolerance = 1e-6;

        public static void Run()
        {
            Program.Section("song end 1.96: last line hold/fade, stop, instrumental outro, repeat");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.106.0 end-of-song checks");
            var inv = CultureInfo.InvariantCulture;

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the end-of-song checks");
            if (font == null)
            {
                return;
            }

            CheckSourceWiring();

            var last = SongSoak.RunEndLastLine(font);
            Program.Check(last.LastLineFadeStart >= last.LastCueEnd - Tolerance &&
                          last.LastLineFadeStart >= last.LastPhraseCue - Tolerance,
                "1.96.0: the last line holds through its cue span (" +
                last.LastLineFadeStart.ToString("0.000", inv) + " s >= cue end " +
                last.LastCueEnd.ToString("0.000", inv) + " s, last phrase cue " +
                last.LastPhraseCue.ToString("0.000", inv) + " s)");
            Program.Check(last.LastPhrasePlacedAt >= last.LastPhraseCue - 0.02 &&
                          last.LastLineLiveBeforeFade > 0,
                "1.96.0: the last phrase is placed on time and stays live until the fade (" +
                last.LastPhrasePlacedAt.ToString("0.000", inv) + " s, live " +
                last.LastLineLiveBeforeFade + ")");
            Program.Check(last.LastLineFadingMid > 0,
                "1.96.0: the last line fades out normally (fading at mid fade " +
                last.LastLineFadingMid + ")");
            Program.Check(last.ClearAt >= last.LastLineHideAt - 0.02 &&
                          last.ActiveZero && last.PacketOk && last.StayedClear,
                "1.96.0: the last line clears at its hide time and all counts return to zero (" +
                last.After.Describe() + ", clear " + last.ClearAt.ToString("0.000", inv) + " s)");
            report.Append(last.ToText());

            var stop = SongSoak.RunEndStopDuringLastLine(font);
            Program.Check(stop.HeldDuringStop && stop.DuringStop.Live + stop.DuringStop.Fading > 0 &&
                          stop.StopFrames >= 90,
                "1.96.0: stop during the last line holds the words without change for the stop (" +
                stop.StopFrames + " frames, " + stop.DuringStop.Describe() + ")");
            Program.Check(stop.LastLineFadingMid > 0 && stop.ClearAt >= stop.StopAt + SongSoak.FadeSeconds - 0.05 &&
                          stop.ActiveZero && stop.PacketOk && stop.StayedClear,
                "1.96.0: after the stop the last line fades out and all counts return to zero (" +
                stop.After.Describe() + ", clear " + stop.ClearAt.ToString("0.000", inv) + " s)");
            report.Append(stop.ToText());

            var shortLyrics = SongSoak.RunEndShortLyrics(font);
            Program.Check(shortLyrics.LastLineHideAt < shortLyrics.Seconds - 5.0 &&
                          shortLyrics.ClearAt >= shortLyrics.LastLineHideAt - 0.02 &&
                          shortLyrics.After.Live == 0 && shortLyrics.After.Fading == 0 &&
                          shortLyrics.After.Patches == 0 && shortLyrics.After.HudBoxes == 0 &&
                          shortLyrics.After.HudItems == 0 && shortLyrics.After.Taken == 0 &&
                          shortLyrics.After.Docked == 0 && shortLyrics.After.Timers == 0 &&
                          shortLyrics.StayedClear && shortLyrics.PacketOk,
                "1.96.0: lyrics shorter than the track clear at the last line and stay zero through the outro (" +
                shortLyrics.After.Describe() + ", clear " + shortLyrics.ClearAt.ToString("0.000", inv) +
                " s of " + shortLyrics.Seconds.ToString("0.0", inv) + " s)");
            Program.Check(shortLyrics.After.Cached <= SongSoak.MaxCachedLimit,
                "1.96.0: the reusable cached patch pool stays bounded after the instrumental outro (" +
                shortLyrics.After.Cached + " / " + SongSoak.MaxCachedLimit + ")");
            report.Append(shortLyrics.ToText());

            SongEndResult first;
            SongEndResult second;
            SongSoak.RunEndRepeatSameSong(font, out first, out second);
            var repeatClean = first.PacketOk && second.PacketOk &&
                              ActiveZero(first.After) && ActiveZero(second.Before) &&
                              ActiveZero(second.After) &&
                              second.LastPhrasePlacedAt >= second.LastPhraseCue - 0.02 &&
                              second.ClearAt >= second.LastLineHideAt - 0.02;
            Program.Check(repeatClean,
                "1.96.0: the same song repeated straight away starts clean from 0:00 with every count zero before and after (" +
                "first after: " + first.After.Describe() + "; second before: " +
                second.Before.Describe() + "; second after: " + second.After.Describe() + ")");
            report.Append(first.ToText());
            report.Append(second.ToText());

            CheckConductorEnds(report, inv);
            CheckPausedRestartAndLoop(report, inv);
            CheckClosedPlayer(report, inv);

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "song-end.txt"), report.ToString());
            Program.Note("wrote testout/song-end.txt");
        }

        private static void CheckSourceWiring()
        {
            var conductor = Read("src", "LiftoffLyrics.Core", "LyricConductor.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            Program.Check(conductor.Contains("Ended") && conductor.Contains("HeldEndSeconds") &&
                          conductor.Contains("private ConductorEvent EndSong()") &&
                          conductor.Contains("TrackReachedEnd(") && conductor.Contains("LastOwnEnd()") &&
                          conductor.Contains("> SeekThreshold") &&
                          runtime.Contains("evt == ConductorEvent.Ended") &&
                          runtime.Contains("FadeOldWords(now, Math.Max(0.05f, fade));") &&
                          runtime.Contains("_prediction.ClearGhost();") &&
                          painter.Contains("_seenLine = -1;") &&
                          painter.Contains("_placedLine = -1;") &&
                          painter.Contains("_currentLine = -1;") &&
                          painter.Contains("_lineGate.Clear();"),
                "1.96.0: conductor, runtime and painter wire the end-of-song fade, restart seek and pending-line clear");
        }

        private static void CheckConductorEnds(StringBuilder report, CultureInfo inv)
        {
            var track = LyricFormat.Parse(
                "[00:00.00]first line here\n[00:05.00]second line here\n[00:10.00]third line here\n",
                "song-end.lrc", 3.4).Finish();
            var flow = NewConductor(track);
            var evt = flow.Poll(Snapshot("End Song", 0.0, 1.0, true, 14.0), 1.0, 1.0, 0.4);
            Program.Check(evt == ConductorEvent.SongChanged && flow.LineIndex == 0,
                "1.96.0: the end-of-song test song starts on line 1");
            flow.Poll(Snapshot("End Song", 11.0, 11.0, true, 14.0), 11.0, 11.0, 0.4);
            var queueOnLast = flow.Queue.Remaining;

            // A real pause during the last line holds the words where they are.
            evt = flow.Poll(Snapshot("End Song", 11.0, 11.0, false, 14.0), 11.0, 11.0, 0.4);
            var pausedTime = flow.Time;
            for (var i = 0; i < 20; i++)
            {
                flow.Tick(0.05);
            }

            Program.Check(evt == ConductorEvent.Pause && flow.Paused &&
                          Math.Abs(flow.Time - pausedTime) < 0.001 && flow.Queue.Remaining == queueOnLast,
                "1.96.0: a pause during the last line freezes the words and the queue (" +
                pausedTime.ToString("0.00", inv) + " s, queued " + queueOnLast + ")");

            // A track that stops early at the end finishes the last line hold, then ends.
            evt = flow.Poll(Snapshot("End Song", 13.35, 14.0, false, 13.35), 14.0, 14.0, 0.4);
            Program.Check(evt == ConductorEvent.None && flow.Finishing,
                "1.96.0: the track stops just before the last line hold ends; the song keeps finishing the hold");
            for (var i = 0; i < 12; i++)
            {
                flow.Tick(0.05);
            }

            evt = flow.Poll(Snapshot("End Song", 13.35, 15.1, false, 13.35), 15.1, 15.1, 0.4);
            Program.Check(evt == ConductorEvent.Ended && !flow.HasSong &&
                          flow.Title.Length == 0 && flow.SongKey.Length == 0 &&
                          flow.LineIndex == -1 && flow.Queue.Remaining == 0 &&
                          !flow.Finishing && !flow.Paused && !flow.Holding,
                "1.96.0: after the last line hold a stopped track raises Ended and clears the song, queue and line");
            report.AppendLine("conductor end: pause held at " + pausedTime.ToString("0.00", inv) +
                              " s, queue on last line " + queueOnLast + ", ended clean=" +
                              (!flow.HasSong && flow.Queue.Remaining == 0));
        }

        private static void CheckPausedRestartAndLoop(StringBuilder report, CultureInfo inv)
        {
            var track = LyricFormat.Parse(
                "[00:00.00]first line here\n[00:05.00]second line here\n[00:10.00]third line here\n",
                "repeat.lrc", 3.4).Finish();
            var flow = NewConductor(track);
            flow.Poll(Snapshot("Repeat Song", 0.0, 1.0, true, 14.0), 1.0, 1.0, 0.4);
            flow.Poll(Snapshot("Repeat Song", 11.0, 11.0, true, 14.0), 11.0, 11.0, 0.4);
            flow.Poll(Snapshot("Repeat Song", 11.0, 11.0, false, 14.0), 11.0, 11.0, 0.4);
            var evt = flow.Poll(Snapshot("Repeat Song", 0.05, 14.0, true, 14.0), 14.0, 14.0, 0.4);
            Program.Check(evt == ConductorEvent.Seek && flow.LineIndex == 0 &&
                          flow.Time < 0.5 && OnlyLine(flow.Queue, 0),
                "1.96.0: resuming the same song from 0:00 after a pause is a seek, line 1, new queue only");

            // Seamless repeat while playing: the clock jumps from the end back to 0.
            flow.Poll(Snapshot("Repeat Song", 12.5, 20.0, true, 14.0), 20.0, 20.0, 0.4);
            evt = flow.Poll(Snapshot("Repeat Song", 0.10, 21.0, true, 14.0), 21.0, 21.0, 0.4);
            Program.Check(evt == ConductorEvent.Seek && flow.LineIndex == 0 &&
                          flow.Time < 0.5 && OnlyLine(flow.Queue, 0),
                "1.96.0: a track that loops straight into the same song is a seek from 0:00 with no old queue");

            // After Ended, the same song again is a new song from 0:00, never a resume.
            flow.Poll(Snapshot("Repeat Song", 12.5, 30.0, true, 14.0), 30.0, 30.0, 0.4);
            flow.Poll(Snapshot("Repeat Song", 14.0, 31.0, false, 14.0), 31.0, 31.0, 0.4);
            evt = flow.Poll(Snapshot("Repeat Song", 0.0, 32.0, true, 14.0), 32.0, 32.0, 0.4);
            Program.Check(evt == ConductorEvent.SongChanged && flow.LineIndex == 0 &&
                          flow.Title == "Repeat Song" && flow.Queue.Window.TrueForAll(t => t.Line == 0) &&
                          flow.Queue.Window.Exists(t => t.Text == "first"),
                "1.96.0: the same song after Ended starts clean at 0:00 with only line 1 words queued (" +
                flow.Queue.Count + " queued, event " + evt + ")");
            report.AppendLine("repeat: paused restart seek=True, seamless loop seek=True, after end event=" +
                              evt + ", queue=" + flow.Queue.Count);
        }

        private static void CheckClosedPlayer(StringBuilder report, CultureInfo inv)
        {
            var track = LyricFormat.Parse(
                "[00:00.00]first line here\n[00:05.00]second line here\n[00:10.00]third line here\n",
                "closed.lrc", 3.4).Finish();
            var flow = NewConductor(track);
            flow.Poll(Snapshot("Closed Song", 0.0, 1.0, true, 40.0), 1.0, 1.0, 0.4);
            flow.Poll(Snapshot("Closed Song", 11.0, 11.0, true, 40.0), 11.0, 11.0, 0.4);
            var evt = flow.Poll(new NowPlayingSnapshot
            {
                Title = string.Empty,
                Playing = false,
                HasPosition = false,
                UpdatedUnix = 11.0
            }, 11.0, 11.0, 0.4);
            var timeAtSilence = flow.Time;
            var heldShort = evt == ConductorEvent.None && !flow.Holding && flow.HasSong &&
                            flow.Queue.Remaining > 0;
            evt = flow.Poll(new NowPlayingSnapshot
            {
                Title = string.Empty,
                Playing = false,
                HasPosition = false,
                UpdatedUnix = 12.0
            }, 12.0, 12.0, 0.4);
            heldShort = heldShort && evt == ConductorEvent.None && !flow.Holding &&
                        flow.Time >= timeAtSilence;
            evt = flow.Poll(new NowPlayingSnapshot
            {
                Title = string.Empty,
                Playing = false,
                HasPosition = false,
                UpdatedUnix = 13.0
            }, 13.0, 13.0, 0.4);
            heldShort = heldShort && evt == ConductorEvent.None && flow.HasSong &&
                        flow.Queue.Remaining > 0;
            evt = flow.Poll(new NowPlayingSnapshot
            {
                Title = string.Empty,
                Playing = false,
                HasPosition = false,
                UpdatedUnix = 17.0
            }, 17.0, 17.0, 0.4);
            Program.Check(heldShort && evt == ConductorEvent.Ended && !flow.HasSong &&
                          flow.Queue.Remaining == 0 && flow.LineIndex == -1 &&
                          flow.Title.Length == 0 && !flow.Holding,
                "1.156.31: a silent player keeps the words moving for 3 s, then ends the song and clears the words and queue");
            Program.Note("closed player: moving for 3 s=" + heldShort + ", event=" + evt);
            report.AppendLine("closed: moving for 3 s=" + heldShort + ", event=" + evt + ", queue=0");
        }

        private static LyricConductor NewConductor(LyricTrack track)
        {
            return new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, title) => track
            };
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix,
            bool playing, double duration)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Test Artist",
                Playing = playing,
                HasPosition = true,
                Position = position,
                Duration = duration,
                UpdatedUnix = unix
            };
        }

        private static bool OnlyLine(WordQueue queue, int line)
        {
            return queue.Window.Count > 0 && queue.Window.TrueForAll(t => t.Line == line);
        }

        private static bool ActiveZero(SongSoakCounts counts)
        {
            return counts != null && counts.Live == 0 && counts.Fading == 0 &&
                   counts.Taken == 0 && counts.Patches == 0 && counts.HudBoxes == 0 &&
                   counts.HudItems == 0 && counts.Docked == 0 && counts.Timers == 0;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
