using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.72.0 timing edge checks: extra intros, starting or scrubbing partway through a
    /// song, and missing verses or a lyric file with fewer cues than the song length.
    /// Every case uses only the lyric file times and the reported playback position.
    /// </summary>
    public static class TimingEdgeCheck
    {
        public static void Run()
        {
            Program.Section("1.72.0 timing edge cases");
            ExtraIntro();
            StartPartway();
            MissingVerses();
            CatchUpStillApplies();
            SourceWiring();
        }

        private static NowPlayingSnapshot Snap(string artist, string title, double position,
            bool playing, double unix)
        {
            return new NowPlayingSnapshot
            {
                Artist = artist,
                Title = title,
                Position = position,
                Duration = 200.0,
                HasPosition = true,
                Playing = playing,
                UpdatedUnix = unix
            };
        }

        private static LyricConductor Make(Func<string, string, LyricTrack> find)
        {
            return new LyricConductor
            {
                LeadSeconds = 0.35,
                LookaheadLines = 2,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = find
            };
        }

        private static ConductorEvent PollAt(LyricConductor conductor, double songTime,
            string title, bool playing)
        {
            var unix = 1000.0 + songTime;
            return conductor.Poll(Snap("Test Artist", title, songTime, playing, unix),
                unix, songTime, 0.1);
        }

        private static bool NoOldCueHeads(LyricConductor conductor, double songTime)
        {
            var queue = conductor.Queue;
            var track = conductor.Track;
            if (queue == null || track == null || queue.Remaining <= 0)
            {
                return true;
            }

            var sheet = CueSheet.Build(queue.Window, queue.Cursor, queue.Remaining, track,
                conductor.CueRules);
            for (var i = 0; i < sheet.Times.Count; i++)
            {
                if (sheet.Times[i] + PieceRules.LateCueSeconds + 1e-6 < songTime)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HasOldLineTokens(LyricConductor conductor, int minLine)
        {
            var queue = conductor.Queue;
            if (queue == null)
            {
                return false;
            }

            for (var i = queue.Cursor; i < queue.Window.Count; i++)
            {
                if (queue.Window[i].Line < minLine)
                {
                    return true;
                }
            }

            return false;
        }

        private static void ExtraIntro()
        {
            var intro = LrcParser.Parse(
                "[00:30.00]first line of the intro song\n" +
                "[00:34.00]second line after the intro\n").Finish();
            var old = LrcParser.Parse(
                "[00:00.00]old line one\n" +
                "[00:02.00]old line two\n" +
                "[00:04.00]old line three\n").Finish();
            LyricTrack Find(string artist, string title)
            {
                return title == "Intro Song" ? intro : old;
            }

            var conductor = Make(Find);
            PollAt(conductor, 0.0, "Old Song", true);
            for (var t = 0.1; t < 5.0; t += 0.1)
            {
                PollAt(conductor, t, "Old Song", true);
            }

            Program.Check(conductor.LineIndex > 0, "the old song is on a later line before the switch");

            var changed = PollAt(conductor, 0.0, "Intro Song", true);
            Program.Check(changed == ConductorEvent.SongChanged, "the intro song is a new song");
            Program.Check(conductor.LineIndex == -1 && conductor.Queue.Remaining == 0,
                "the intro song starts with no line and no old words in the queue");

            var earlyLine = false;
            var earlyQueue = false;
            var earlyAlpha = false;
            var oldWords = false;
            var timing = LineLife.ForLine(intro, 0, 1.2);
            var seenFirstCue = false;
            var atFirstCue = false;
            var alphaAfterCue = 0.0;
            double firstCue = intro.Lines[0].Start;

            for (var t = 0.1; t <= 34.0 + 1e-9; t += 0.1)
            {
                PollAt(conductor, t, "Intro Song", true);
                if (t < firstCue - 0.36)
                {
                    if (conductor.LineIndex != -1)
                    {
                        earlyLine = true;
                    }

                    if (conductor.Queue.Remaining != 0)
                    {
                        earlyQueue = true;
                    }
                }

                if (HasOldLineTokens(conductor, 0) && conductor.Track != intro)
                {
                    oldWords = true;
                }

                if (conductor.Queue.Remaining > 0 && conductor.Track == intro)
                {
                    var queue = conductor.Queue;
                    var first = queue.Window[queue.Cursor];
                    if (first.Line == 0)
                    {
                        var wordTime = CueSheet.WordTime(queue.Window, queue.Cursor, intro);
                        if (wordTime + 1e-6 < firstCue)
                        {
                            earlyQueue = true;
                        }

                        var alpha = LineLife.Alpha(t, timing, 0.12, wordTime);
                        if (t < firstCue - 1e-6 && alpha > 1e-9)
                        {
                            earlyAlpha = true;
                        }

                        if (t >= firstCue + 0.12)
                        {
                            seenFirstCue = true;
                            alphaAfterCue = Math.Max(alphaAfterCue, alpha);
                        }

                        if (t >= firstCue - 1e-6 && t < firstCue + 0.26 &&
                            conductor.LineIndex == 0 && first.Line == 0)
                        {
                            atFirstCue = true;
                        }
                    }
                }

                if (t < firstCue - 0.01 && conductor.LineIndex >= 0 &&
                    conductor.Queue.Remaining == 0)
                {
                    earlyLine = true;
                }
            }

            Program.Check(!earlyLine, "no line turns current during the long intro before its lead time");
            Program.Check(!earlyQueue, "the first line's cues are not queued before the first cue time");
            Program.Check(!earlyAlpha, "the intro line has zero alpha until the first cue time");
            Program.Check(!oldWords, "no old song words are carried into the intro song");
            Program.Check(seenFirstCue && alphaAfterCue > 0.95,
                "the first line fades in normally from the first cue time");
            Program.Check(atFirstCue && conductor.Track == intro,
                "at the first cue the first line is current and queued");

            // Scrubbing back to the start of an intro song must not flush old lines either.
            var seekBack = PollAt(conductor, 0.0, "Intro Song", true);
            Program.Check(seekBack == ConductorEvent.Seek, "a jump back to the intro start is a seek");
            Program.Check(conductor.LineIndex == -1 && conductor.Queue.Remaining == 0,
                "after seeking to the intro start nothing is queued until the first cue");
        }

        private static void StartPartway()
        {
            var track = LrcParser.Parse(
                "[00:00.00]line zero words here now\n" +
                "[00:10.00]line one words here now\n" +
                "[00:20.00]line two words here now\n" +
                "[00:30.00]line three words here now\n" +
                "[00:40.00]line four words here now\n" +
                "[00:50.00]line five words here now\n").Finish();

            // New song first seen at 0:25: all of line two's cues are gone, so line three
            // (the next line) is first, with no line zero/one/two words in the queue.
            var startMid = Make((a, t) => track);
            var evt = PollAt(startMid, 25.0, "Partway Song", true);
            Program.Check(evt == ConductorEvent.SongChanged, "starting partway is a song change");
            Program.Check(startMid.LineIndex == 2, "partway start is on the due line 2, got " +
                startMid.LineIndex);
            Program.Check(NoOldCueHeads(startMid, 25.0),
                "no cue at 0:25 or later in the queue is already gone");
            Program.Check(!HasOldLineTokens(startMid, 2),
                "partway start drops every token from lines 0-2 that are already gone");
            Program.Check(startMid.Queue.CurrentLine == 3 &&
                          startMid.Queue.Window[startMid.Queue.Cursor].Line == 3,
                "partway start places the next line when the due line has no cues left");

            // Start partway inside the current line's cue span: gone cues go, future cues stay.
            var midLine = Make((a, t) => track);
            PollAt(midLine, 20.9, "Partway Song", true);
            Program.Check(midLine.LineIndex == 2, "starting at 0:20.9 is on line 2");
            Program.Check(NoOldCueHeads(midLine, 20.9),
                "line 2 keeps only cues inside the 1.2 s late limit or later");
            Program.Check(midLine.Queue.Remaining > 0 && midLine.Queue.CurrentLine == 2,
                "the due cues of the current line stay queued inside the late limit");

            // Play from the start, then scrub to the middle while playing.
            var scrub = Make((a, t) => track);
            for (var t = 0.0; t <= 6.0 + 1e-9; t += 0.2)
            {
                PollAt(scrub, t, "Scrub Song", true);
            }

            var seekEvt = PollAt(scrub, 42.0, "Scrub Song", true);
            Program.Check(seekEvt == ConductorEvent.Seek, "scrubbing to 0:42 raises Seek");
            Program.Check(scrub.LineIndex == 4, "scrubbing to 0:42 selects due line 4, got " +
                scrub.LineIndex);
            Program.Check(NoOldCueHeads(scrub, 42.0),
                "scrubbing silently skips every cue already gone at 0:42");
            Program.Check(!HasOldLineTokens(scrub, 4),
                "no cue from lines 0-3 is queued after the scrub");
            Program.Check(scrub.Queue.CurrentLine == 4 || scrub.Queue.CurrentLine == 5,
                "after a scrub the first queued line is due now or next, got " +
                scrub.Queue.CurrentLine);

            PollAt(scrub, 42.1, "Scrub Song", true);
            Program.Check(NoOldCueHeads(scrub, 42.0),
                "no old cue comes back on the frame after the scrub");

            // Scrub while paused, then resume.
            var paused = Make((a, t) => track);
            for (var t = 0.0; t <= 6.0 + 1e-9; t += 0.2)
            {
                PollAt(paused, t, "Paused Scrub Song", true);
            }

            var pauseEvt = PollAt(paused, 6.0, "Paused Scrub Song", false);
            Program.Check(pauseEvt == ConductorEvent.Pause, "pausing raises Pause");
            var pausedSeek = PollAt(paused, 45.0, "Paused Scrub Song", false);
            Program.Check(pausedSeek == ConductorEvent.Seek, "a scrub while paused raises Seek");
            Program.Check(paused.LineIndex == 4, "paused scrub selects due line 4, got " +
                paused.LineIndex);
            Program.Check(NoOldCueHeads(paused, 45.0),
                "paused scrub skips to the 0:45 place with no old cues queued");
            var resumeEvt = PollAt(paused, 45.0, "Paused Scrub Song", true);
            Program.Check(resumeEvt == ConductorEvent.Resume, "playing after a paused scrub raises Resume");
            Program.Check(NoOldCueHeads(paused, 45.0) &&
                          paused.Queue.CurrentLine >= 4,
                "resume after a paused scrub keeps the due-or-next line only");

            // A lyric file delivered after the song already started partway.
            var delivered = Make((a, t) => null);
            PollAt(delivered, 33.0, "Delivered Song", true);
            Program.Check(delivered.LineIndex == -1, "no line is current before the lyrics arrive");
            Program.Check(delivered.Deliver("Test Artist", "Delivered Song", track),
                "the late lyric file is delivered");
            Program.Check(delivered.LineIndex == 3, "late delivery uses the 0:33 due line 3, got " +
                delivered.LineIndex);
            Program.Check(NoOldCueHeads(delivered, 33.0) && !HasOldLineTokens(delivered, 3),
                "late delivery skips all cues already gone at 0:33");
            PollAt(delivered, 33.1, "Delivered Song", true);
            Program.Check(NoOldCueHeads(delivered, 33.0),
                "no old word arrives after late delivery");

            // Direct queue check: a cue exactly at the playback time is due, not gone.
            var qTrack = LrcParser.Parse("[00:10.00]alpha beta gamma delta\n").Finish();
            var queue = new WordQueue();
            queue.Reset(qTrack.BuildWindow(0, 1));
            var rawWords = qTrack.Lines[0].Words.Length;
            var atCue = queue.SkipBefore(qTrack.Lines[0].Start, qTrack, PieceRules.Cues());
            var cursorBefore = queue.Cursor;
            var insideLate = queue.SkipBefore(qTrack.Lines[0].Start + 0.5, qTrack, PieceRules.Cues());
            var afterCue = queue.SkipBefore(
                qTrack.Lines[0].Start + PieceRules.LateCueSeconds + 0.01, qTrack, PieceRules.Cues());
            Program.Check(atCue == 0 && cursorBefore == 0, "a cue exactly at the start time is kept");
            Program.Check(insideLate == 0, "a cue inside the 1.2 s late limit is kept as due");
            Program.Check(afterCue > cursorBefore && queue.Remaining < rawWords,
                "a cue older than the late limit is skipped on start or seek");
            var remaining = queue.Remaining;
            var sheet = CueSheet.Build(queue.Window, queue.Cursor, queue.Remaining, qTrack,
                PieceRules.Cues());
            var timesOk = true;
            for (var i = 0; i < sheet.Times.Count; i++)
            {
                if (sheet.Times[i] + PieceRules.LateCueSeconds + 1e-6 <
                    qTrack.Lines[0].Start + PieceRules.LateCueSeconds + 0.01)
                {
                    timesOk = false;
                }
            }

            Program.Check(remaining > 0 && timesOk,
                "after a skip every remaining cue is due now or in the future");
        }

        private static void MissingVerses()
        {
            // SRT has explicit end times: a real gap from 0:12 to 0:40.
            var srt = SrtParser.Parse(
                "1\n00:00:10,000 --> 00:00:12,000\nfirst line\n\n" +
                "2\n00:00:40,000 --> 00:00:42,000\nsecond line\n\n" +
                "3\n00:00:43,000 --> 00:00:45,000\nthird line\n").Finish();
            Program.Check(srt.IsGap(0, 20.0) && srt.IsGap(1, 42.5) &&
                          !srt.IsGap(0, 11.0) && !srt.IsGap(1, 41.0),
                "SRT gap times are read from the file, not from a song name");

            var gap = Make((a, t) => srt);
            var lineWentBack = false;
            var gapNotEmpty = false;
            var gapWrongLine = false;
            var oldAtResume = false;
            var goodResume = false;
            var goodNextLine = false;
            var seenLine0 = false;
            var seenLine1 = false;
            var seenLine2 = false;
            var maxLine = -1;

            for (var t = 0.0; t <= 45.0 + 1e-9; t += 0.2)
            {
                PollAt(gap, t, "Gap Song", true);
                if (gap.LineIndex < maxLine)
                {
                    lineWentBack = true;
                }

                maxLine = Math.Max(maxLine, gap.LineIndex);
                if (gap.LineIndex == 0)
                {
                    seenLine0 = true;
                }

                if (gap.LineIndex == 1)
                {
                    seenLine1 = true;
                    if (gap.Queue.Remaining > 0 &&
                        (gap.Queue.CurrentLine < 1 || HasOldLineTokens(gap, 1)))
                    {
                        oldAtResume = true;
                    }

                    if (NoOldCueHeads(gap, t) && gap.Queue.Remaining > 0 &&
                        gap.Queue.CurrentLine == 1)
                    {
                        goodResume = true;
                    }
                }

                if (gap.LineIndex == 2)
                {
                    seenLine2 = true;
                    if (gap.Queue.Remaining > 0 && gap.Queue.CurrentLine == 2 &&
                        NoOldCueHeads(gap, t))
                    {
                        goodNextLine = true;
                    }
                }

                if (t >= 12.2 && t < 39.6)
                {
                    if (gap.Queue.Remaining != 0)
                    {
                        gapNotEmpty = true;
                    }

                    if (gap.LineIndex != 0)
                    {
                        gapWrongLine = true;
                    }
                }
            }

            Program.Check(!lineWentBack, "the current line never goes backwards through a missing verse");
            Program.Check(seenLine0 && seenLine1 && seenLine2,
                "lines before, inside and after the gap all become current");
            Program.Check(gapNotEmpty == false,
                "during the SRT gap the old line's queue is empty; no old words stay queued");
            Program.Check(gapWrongLine == false,
                "during the SRT gap the last started line stays current sensibly");
            Program.Check(!oldAtResume && goodResume,
                "when the SRT cues resume, the next line starts with no old line tokens");
            Program.Check(goodNextLine,
                "after the SRT gap the following line still places normally");

            // LRC has no explicit end: the next timestamp marks the missing verse. No line
            // repeats and the next cue line places once when it becomes due.
            var lrcGap = LrcParser.Parse(
                "[00:10.00]verse one line\n" +
                "[00:40.00]verse two line\n" +
                "[00:43.00]verse three line\n").Finish();
            var lrc = Make((a, t) => lrcGap);
            var lrcBack = false;
            var lrcOldAtResume = false;
            var lrcResume = false;
            var lrcNext = false;
            var lrcMax = -1;
            for (var t = 0.0; t <= 45.0 + 1e-9; t += 0.2)
            {
                PollAt(lrc, t, "LRC Gap Song", true);
                if (lrc.LineIndex < lrcMax)
                {
                    lrcBack = true;
                }

                lrcMax = Math.Max(lrcMax, lrc.LineIndex);
                if (lrc.LineIndex == 1)
                {
                    if (lrc.Queue.Remaining > 0 && HasOldLineTokens(lrc, 1))
                    {
                        lrcOldAtResume = true;
                    }

                    if (lrc.Queue.Remaining > 0 && lrc.Queue.CurrentLine == 1 &&
                        NoOldCueHeads(lrc, t))
                    {
                        lrcResume = true;
                    }
                }

                if (lrc.LineIndex == 2 && lrc.Queue.Remaining > 0 &&
                    lrc.Queue.CurrentLine == 2 && NoOldCueHeads(lrc, t))
                {
                    lrcNext = true;
                }
            }

            Program.Check(!lrcBack && lrcResume && lrcNext,
                "an LRC missing-verse gap keeps one sensible line and resumes normally");
            Program.Check(!lrcOldAtResume,
                "an LRC gap does not repeat or carry old cues into the resumed line");

            // Fewer cues than the song length: one line ends at 0:12, song runs to 3:20.
            var shortSrt = SrtParser.Parse(
                "1\n00:00:10,000 --> 00:00:12,000\nlast available line\n").Finish();
            var shortLrc = LrcParser.Parse("[00:10.00]last available line\n").Finish();
            foreach (var pair in new[]
            {
                new KeyValuePair<string, LyricTrack>("short SRT", shortSrt),
                new KeyValuePair<string, LyricTrack>("short LRC", shortLrc)
            })
            {
                var c = Make((a, t) => pair.Value);
                var lineStarted = false;
                var stuckQueue = false;
                var lineRanAway = false;
                for (var t = 0.0; t <= 60.0 + 1e-9; t += 0.2)
                {
                    PollAt(c, t, pair.Key + " Song", true);
                    if (c.LineIndex == 0)
                    {
                        lineStarted = true;
                    }

                    if (c.LineIndex > 0 || (c.LineIndex < 0 && lineStarted))
                    {
                        lineRanAway = true;
                    }

                    var end = pair.Value.Lines[0].End;
                    if (t > end + 0.1 && c.Queue.Remaining != 0)
                    {
                        stuckQueue = true;
                    }
                }

                var timing = LineLife.ForLine(pair.Value, 0, 1.2);
                var hidden = LineLife.Alpha(55.0, timing, 0.12, pair.Value.Lines[0].Start) < 1e-6;
                Program.Check(lineStarted && !lineRanAway,
                    pair.Key + " keeps the last line sensible after its cues end");
                Program.Check(!stuckQueue,
                    pair.Key + " leaves nothing queued or repeating after the lyric file ends");
                Program.Check(hidden,
                    pair.Key + " last line is fully faded after its end; nothing stays stuck");
            }
        }

        private static void CatchUpStillApplies()
        {
            Program.Check(Math.Abs(SmoothArrivalRules.DefaultLineCatchUpSeconds - 1.5) < 1e-9,
                "the line catch-up limit default is still 1.5 s after the edge-case skips");

            // Mimic lines waiting after a jump: stale waiting lines drop, the current due line
            // never drops, and the next line starts within the catch-up limit.
            var gate = new LineGate();
            gate.ResetTo(1, 90.0, 100.0);
            gate.Clear();
            gate.Enqueue(1, 90.0, 100.0);
            gate.Enqueue(2, 91.0, 100.0);
            gate.Enqueue(3, 92.0, 100.0);
            gate.Enqueue(4, 99.5, 100.0);
            gate.Enqueue(5, 99.7, 100.0);
            int started;
            double wait;
            var ok = gate.TryStart(100.0, 1.5, 4, out started, out wait);
            Program.Check(ok && started == 4 && gate.Dropped == 3,
                "catch-up drops stale waiting lines until the due line 4 starts");
            Program.Check(gate.Count == 1 && wait >= 0.0,
                "catch-up leaves only the next waiting line queued");

            var dueGate = new LineGate();
            dueGate.Enqueue(4, 80.0, 100.0);
            dueGate.Enqueue(5, 99.8, 100.0);
            var dueOk = dueGate.TryStart(100.0, 1.5, 4, out started, out wait);
            Program.Check(dueOk && started == 4 && dueGate.Dropped == 0,
                "catch-up never drops the line that is currently due");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static void SourceWiring()
        {
            var conductor = Read("src/LiftoffLyrics.Core/LyricConductor.cs");
            var queue = Read("src/LiftoffLyrics.Core/WordQueue.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");

            Program.Check(queue.Contains("public int SkipBefore(double songTime, LyricTrack track, CueRules rules)") &&
                          conductor.Contains("_queue.SkipBefore(_clock.Time, _track, CueRules)"),
                "the conductor skips gone cues using the real clock time and the file's cue rules");
            Program.Check(conductor.Contains("private void RestartFromClock()") &&
                          conductor.Contains("private void StartSong(") &&
                          Between(conductor, "private void StartSong(", "private void UpdateCleanNames").Contains("RestartFromClock()") &&
                          Between(conductor, "public bool Deliver(", "public void MarkMissing").Contains("RestartFromClock()") &&
                          Between(conductor, "public void UseTrack(", "public void ResetForNewSong").Contains("RestartFromClock()") &&
                          Between(conductor, "public void ResetForSceneChange()", "public void Nudge").Contains("SkipGoneCues()") &&
                          Between(conductor, "public void StartNow()", "public bool ManualOwn").Contains("RestartFromClock()"),
                "new song, delivered or chosen lyrics, scene change and manual start all restart at the clock");
            Program.Check(CountOf(conductor, "RestartFromClock();") >= 7,
                "seek, resume, song change, delivery, manual choice and scene change all restart the queue");
            var sameIndexAt = conductor.IndexOf("if (index == _lineIndex)", StringComparison.Ordinal);
            var gapClearAt = conductor.IndexOf("if (gap && _queue.Remaining > 0)", StringComparison.Ordinal);
            Program.Check(sameIndexAt >= 0 && gapClearAt > sameIndexAt &&
                          gapClearAt < conductor.IndexOf("if (gap)", sameIndexAt, StringComparison.Ordinal),
                "a gap clears the queue even while the same line is current");
            Program.Check(painter.Contains("_settings.LineCatchUpSeconds.Value") &&
                          painter.Contains("_lineGate.TryStart(now, catchUp, lineIndex"),
                "the painter still passes the configured catch-up limit to the line gate");
            Program.Check(runtime.Contains("private void ClearWordsForChange()") &&
                          runtime.Contains("_painter.Clear()") && runtime.Contains("_midair.Clear()"),
                "song change and seek still clear placed words and the HUD queue");
            Program.Check(!conductor.Contains("Intro Song") && !queue.Contains("Intro Song") &&
                          !conductor.Contains("Gap Song"),
                "no song title is hardcoded in the timing edge code");
        }

        private static int CountOf(string text, string needle)
        {
            var count = 0;
            var at = 0;
            while (true)
            {
                var found = text.IndexOf(needle, at, StringComparison.Ordinal);
                if (found < 0)
                {
                    return count;
                }

                count++;
                at = found + needle.Length;
            }
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }
    }
}
