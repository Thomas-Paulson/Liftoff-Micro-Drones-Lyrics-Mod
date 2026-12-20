using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.22 word timing pass: exact word times, line-only syllable spread with the
    /// first word on the line time, F1/F3 shifts kept with word spacing and saved per
    /// song, playback rates and a mid-song rate change, monotonic clock and jitter, pause
    /// and resume, very short and long lines, mixed line timing and split long-line pages.
    /// The measured worst word firing error per playback rate is printed as a note.
    /// </summary>
    internal static class WordTimingPassCheck
    {
        private const double Frame = 1.0 / 90.0;

        private sealed class MemorySongs : ISongStore
        {
            private readonly Dictionary<string, SongEntry> _values =
                new Dictionary<string, SongEntry>(StringComparer.Ordinal);

            public bool LastSaveOk
            {
                get { return true; }
            }

            public SongEntry Get(string artist, string title)
            {
                SongEntry entry;
                return _values.TryGetValue(TitleClean.Key(artist, title), out entry) ? entry : new SongEntry();
            }

            public void SetTap(string artist, string title, double seconds, int taps)
            {
                var entry = Get(artist, title);
                entry.TapShift = Math.Round(seconds, 2);
                entry.Taps = Math.Max(0, taps);
                _values[TitleClean.Key(artist, title)] = entry;
            }

            public void ClearTap(string artist, string title)
            {
                var entry = Get(artist, title);
                entry.TapShift = 0.0;
                entry.Taps = 0;
                _values[TitleClean.Key(artist, title)] = entry;
            }

            public void SetLook(string artist, string title, string style, string colour)
            {
                var entry = Get(artist, title);
                entry.Style = style;
                entry.Colour = colour;
                _values[TitleClean.Key(artist, title)] = entry;
            }

            public bool HasPendingTapClear(string artist, string title)
            {
                return false;
            }

            public bool IsTapSaved(string artist, string title)
            {
                return Get(artist, title).HasTap;
            }
        }

        private sealed class MemoryNudges : IRecordingNudgeStore
        {
            private readonly Dictionary<string, double> _values =
                new Dictionary<string, double>(StringComparer.Ordinal);

            private static string Key(string artist, string title)
            {
                return "S|" + TitleClean.Key(artist, title);
            }

            private static string Key(string artist, string title, double audioLength)
            {
                return "R|" + TitleClean.Key(artist, title) + "|" +
                       audioLength.ToString("0.###", CultureInfo.InvariantCulture);
            }

            public double Get(string artist, string title)
            {
                double value;
                return _values.TryGetValue(Key(artist, title), out value) ? value : 0.0;
            }

            public void Set(string artist, string title, double seconds)
            {
                _values[Key(artist, title)] = seconds;
            }

            public void Clear(string artist, string title)
            {
                _values.Remove(Key(artist, title));
            }

            public double Get(string artist, string title, double audioLength)
            {
                double value;
                return _values.TryGetValue(Key(artist, title, audioLength), out value)
                    ? value
                    : Get(artist, title);
            }

            public void Set(string artist, string title, double audioLength, double seconds)
            {
                _values[Key(artist, title, audioLength)] = seconds;
            }

            public void Clear(string artist, string title, double audioLength)
            {
                _values.Remove(Key(artist, title, audioLength));
                Clear(artist, title);
            }

            public bool HasRecording(string artist, string title, double audioLength)
            {
                return _values.ContainsKey(Key(artist, title, audioLength));
            }
        }

        private sealed class Office
        {
            private readonly Dictionary<string, LyricTrack> _library =
                new Dictionary<string, LyricTrack>(StringComparer.Ordinal);

            public readonly LyricConductor Conductor;
            public double Game;
            public double Unix = 1000.0;

            public Office(ISongStore songs, INudgeStore nudges, double lead = 0.05)
            {
                Conductor = new LyricConductor
                {
                    LeadSeconds = lead,
                    LookaheadLines = 2,
                    CueRules = CueRules.Defaults(),
                    SeekThreshold = 2.0,
                    Songs = songs,
                    Nudges = nudges,
                    FindLyrics = Find
                };
            }

            public void Add(string artist, string title, string lrc)
            {
                _library[TitleClean.Key(artist, title)] = LyricFormat.Parse(lrc, artist + " - " + title + ".lrc", 120.0).Finish();
            }

            public LyricTrack Track(string artist, string title)
            {
                LyricTrack track;
                return _library.TryGetValue(TitleClean.Key(artist, title), out track) ? track : null;
            }

            private LyricTrack Find(string artist, string title)
            {
                return Track(artist, title);
            }

            public ConductorEvent Feed(string artist, string title, double position, bool playing,
                double rate = 1.0, double duration = 120.0)
            {
                var snapshot = new NowPlayingSnapshot
                {
                    Artist = artist,
                    Title = title,
                    Position = position,
                    Duration = duration,
                    PlaybackRate = rate,
                    Playing = playing,
                    HasPosition = true,
                    UpdatedUnix = Unix
                };
                return Conductor.Poll(snapshot, Unix, Game, Frame);
            }

            public void Frames(double seconds)
            {
                var frames = (int)Math.Floor(seconds / Frame + 1e-9);
                for (var i = 0; i < frames; i++)
                {
                    Conductor.Tick(Frame);
                    Game += Frame;
                    Unix += Frame;
                }

                var rest = seconds - frames * Frame;
                if (rest > 1e-12)
                {
                    Conductor.Tick(rest);
                    Game += rest;
                    Unix += rest;
                }
            }
        }

        private sealed class RateResult
        {
            public double WorstError;
            public int Duplicates;
            public int Skipped;
            public int Backward;
            public int Fired;
            public int Total;
        }

        public static void Run()
        {
            Program.Section("1.156.22 word timing pass");
            CheckExactAndLineOnly();
            CheckTapAndAlignShifts();
            CheckPauseAndJitter();
            CheckShortAndLongLines();
            CheckMixedTiming();
            CheckSplitPages();
            CheckPlaybackRates();
        }

        private static void CheckExactAndLineOnly()
        {
            var track = LyricFormat.Parse(
                "[00:01.00]<00:01.10>al<00:01.35>pha <00:01.60>beta <00:01.95>gamma\n" +
                "[00:02.00]incredible day\n" +
                "[00:09.00]hello world\n", "word-timing.lrc", 30.0).Finish();
            var exact = track.Lines[0];
            var exactOk = exact.WordTimes != null && exact.WordTimes.Length == 3 &&
                          Math.Abs(CueTiming.WordTime(exact, 0) - 1.10) < 1e-9 &&
                          Math.Abs(CueTiming.WordTime(exact, 1) - 1.60) < 1e-9 &&
                          Math.Abs(CueTiming.WordTime(exact, 2) - 1.95) < 1e-9;
            Program.Check(exactOk && CueSheet.HasExactWordTimes(track, 0),
                "a line with word times uses them exactly");

            var plain = track.Lines[1];
            var syllablesOk = CueTiming.Syllables("incredible") == 4 &&
                              CueTiming.Syllables("day") == 1 &&
                              CueTiming.Syllables("strength") == 1 &&
                              CueTiming.Syllables("every") == 2;
            var firstAtLine = Math.Abs(CueTiming.WordTime(plain, 0) - plain.Start) < 1e-9;
            var wantSecond = plain.Start + plain.CueSpan * (4.0 / 5.0);
            var secondOk = Math.Abs(CueTiming.WordTime(plain, 1) - wantSecond) < 1e-9;
            Program.Check(syllablesOk && firstAtLine && secondOk && plain.WordTimes == null,
                "a line-only line spreads by syllable weight and its first word lands on the line time (first " +
                CueTiming.WordTime(plain, 0).ToString("0.000", CultureInfo.InvariantCulture) + ", second " +
                CueTiming.WordTime(plain, 1).ToString("0.000", CultureInfo.InvariantCulture) + ")");
        }

        private static void CheckTapAndAlignShifts()
        {
            var songs = new MemorySongs();
            var lyrics =
                "[00:01.00]one two three\n" +
                "[00:06.00]four five six\n" +
                "[00:11.00]seven eight nine\n";
            var office = new Office(songs, null);
            office.Add("Tap Band", "Tap Song", lyrics);
            var track = office.Track("Tap Band", "Tap Song");
            var before = new double[3];
            for (var w = 0; w < 3; w++)
            {
                before[w] = CueTiming.WordTime(track.Lines[0], w);
            }

            office.Feed("Tap Band", "Tap Song", 1.25, true);
            office.Conductor.Taps.Enabled = true;
            var tapped = office.Conductor.Tap();
            var shift = office.Conductor.Clock.TapShift;
            var shiftedTime = office.Conductor.Time;
            var spacingOk = true;
            for (var w = 1; w < 3; w++)
            {
                spacingOk &= Math.Abs((CueTiming.WordTime(track.Lines[0], w) -
                                       CueTiming.WordTime(track.Lines[0], w - 1)) -
                                      (before[w] - before[w - 1])) < 1e-9;
            }

            var saved = songs.Get("Tap Band", "Tap Song");
            var reloaded = new Office(songs, null);
            reloaded.Add("Tap Band", "Tap Song", lyrics);
            reloaded.Feed("Tap Band", "Tap Song", 1.25, true);
            var tapReloadOk = Math.Abs(shift - 0.25) < 0.011 &&
                              Math.Abs(shiftedTime - 1.0) < 0.011 &&
                              saved.HasTap && Math.Abs(saved.TapShift - 0.25) < 0.011 &&
                              Math.Abs(reloaded.Conductor.Clock.TapShift - 0.25) < 0.011 &&
                              Math.Abs(reloaded.Conductor.Time - 1.0) < 0.011;
            Program.Check(tapped && spacingOk && tapReloadOk,
                "F1 tap shifts the whole song with word spacing kept and saves and reloads per song (shift " +
                shift.ToString("0.000", CultureInfo.InvariantCulture) + ", time " +
                shiftedTime.ToString("0.000", CultureInfo.InvariantCulture) + ")");

            var nudges = new MemoryNudges();
            var align = new Office(null, nudges);
            align.Add("Align Band", "Align Song", lyrics);
            align.Feed("Align Band", "Align Song", 12.5, true);
            double offset;
            string reason;
            var aligned = align.Conductor.AlignFirstLineToNow(out offset, out reason);
            var alignedTime = align.Conductor.Time;
            var alignReload = new Office(null, nudges);
            alignReload.Add("Align Band", "Align Song", lyrics);
            alignReload.Feed("Align Band", "Align Song", 12.5, true);
            var alignSaved = RecordingOffsets.Get(nudges, "Align Band", "Align Song", 120.0);
            var alignOk = aligned && Math.Abs(offset - 11.5) < 0.011 &&
                          Math.Abs(alignedTime - 1.0) < 0.011 &&
                          Math.Abs(alignSaved - offset) < 0.011 &&
                          Math.Abs(alignReload.Conductor.Time - 1.0) < 0.011 &&
                          Math.Abs(alignReload.Conductor.Clock.Offset - offset) < 0.011;
            Program.Check(alignOk,
                "F3 align first line to now shifts the whole song with word spacing kept and saves and reloads per song (offset " +
                offset.ToString("0.000", CultureInfo.InvariantCulture) + ", time " +
                alignedTime.ToString("0.000", CultureInfo.InvariantCulture) + ", reason '" + reason + "')");
        }

        private static void CheckPauseAndJitter()
        {
            var office = new Office(null, null);
            office.Add("Pause Band", "Pause Song",
                "[00:02.00]<00:02.00>one <00:02.50>two <00:03.00>three <00:03.50>four\n" +
                "[00:08.00]next line words\n");
            office.Feed("Pause Band", "Pause Song", 2.6, true);
            var window = office.Conductor.Track.BuildWindow(0, 1);
            var sheet = CueSheet.Build(window, 0, window.Count, office.Conductor.Track, CueRules.Defaults());
            var before = office.Conductor.Time;
            var wordBefore = CurrentWord(sheet, before);
            var monotonic = true;
            var holdOk = true;
            var replay = false;
            var last = before;
            for (var i = 0; i < 9; i++)
            {
                office.Frames(Frame);
                var now = office.Conductor.Time;
                monotonic &= now >= last - 1e-9;
                last = now;
            }

            // A pause report a little behind the frame clock must hold the showing word.
            var frozen = office.Conductor.Time;
            var pause = office.Feed("Pause Band", "Pause Song", frozen - 0.08, false);
            var held = office.Conductor.Time;
            var heldWord = CurrentWord(sheet, held);
            office.Frames(0.8);
            var stayed = office.Conductor.Time;
            var stayedWord = CurrentWord(sheet, stayed);
            // A resume report still a little behind continues from the held place.
            var resume = office.Feed("Pause Band", "Pause Song", held - 0.08, true);
            var resumed = office.Conductor.Time;
            var resumeWord = CurrentWord(sheet, resumed);
            var lastWord = resumed;
            for (var i = 0; i < 12; i++)
            {
                office.Frames(Frame);
                var now = office.Conductor.Time;
                monotonic &= now >= lastWord - 1e-9;
                lastWord = now;
                var word = CurrentWord(sheet, now);
                if (word < resumeWord)
                {
                    replay = true;
                }
            }

            holdOk = pause == ConductorEvent.Pause && Math.Abs(held - frozen) < 1e-9 &&
                     Math.Abs(stayed - held) < 1e-9 && resume == ConductorEvent.Resume &&
                     Math.Abs(resumed - held) < 1e-9;
            Program.Check(monotonic && holdOk && !replay && wordBefore == heldWord && heldWord == stayedWord &&
                          resumeWord == heldWord,
                "a pause/resume with a report behind holds the showing word, never steps back and never replays an earlier word (word " +
                wordBefore + "/" + heldWord + "/" + stayedWord + "/" + resumeWord + ", clock " +
                before.ToString("0.000", CultureInfo.InvariantCulture) + " -> " +
                held.ToString("0.000", CultureInfo.InvariantCulture) + ")");

            // Small position jitter on every report must not move the clock back or re-fire a word.
            var jitter = new Office(null, null);
            jitter.Add("Jitter Band", "Jitter Song",
                "[00:01.00]<00:01.00>one <00:01.50>two <00:02.00>three <00:02.50>four <00:03.00>five\n" +
                "[00:07.00]next line words\n");
            jitter.Feed("Jitter Band", "Jitter Song", 1.0, true);
            var jitterTrack = jitter.Track("Jitter Band", "Jitter Song");
            var jitterWords = jitterTrack.BuildWindow(0, 1);
            var jitterSheet = CueSheet.Build(jitterWords, 0, jitterWords.Count, jitterTrack, CueRules.Defaults());
            var jitterMonotonic = true;
            var jitterBackSteps = 0;
            var jitterDuplicate = 0;
            var revealed = 0;
            var lastJitter = jitter.Conductor.Time;
            for (var i = 0; i < 200; i++)
            {
                jitter.Frames(Frame);
                var now = jitter.Conductor.Time;
                if (now < lastJitter - 1e-9)
                {
                    jitterMonotonic = false;
                    jitterBackSteps++;
                }

                lastJitter = now;
                if (i % 22 == 21)
                {
                    var position = 1.0 + (i + 1) * Frame - 0.07;
                    jitter.Feed("Jitter Band", "Jitter Song", position, true);
                    now = jitter.Conductor.Time;
                    if (now < lastJitter - 1e-9)
                    {
                        jitterMonotonic = false;
                        jitterBackSteps++;
                    }

                    lastJitter = now;
                }

                var got = jitterSheet.RevealedAt(jitter.Conductor.Time);
                if (got < revealed)
                {
                    jitterDuplicate++;
                }

                revealed = Math.Max(revealed, got);
            }

            Program.Check(jitterMonotonic && jitterDuplicate == 0 && revealed >= 3,
                "small reported-position jitter never moves the song clock back or re-fires a word (revealed " +
                revealed + ", back " + jitterDuplicate + ", clock steps back " + jitterBackSteps + ")");
        }

        private static int CurrentWord(CueSheet sheet, double time)
        {
            var word = -1;
            for (var i = 0; i < sheet.Times.Count && i < sheet.Bounds.Count; i++)
            {
                var lastWord = sheet.Bounds[i] - 1;
                var start = sheet.Times[i];
                var end = i + 1 < sheet.Times.Count ? sheet.Times[i + 1] : double.MaxValue;
                if (time >= start && time < end)
                {
                    word = lastWord;
                }
            }

            return word;
        }

        private static void CheckShortAndLongLines()
        {
            var sb = new StringBuilder();
            sb.Append("[00:10.00]hello world\n");
            sb.Append("[00:20.00]");
            for (var i = 1; i <= 20; i++)
            {
                if (i > 1)
                {
                    sb.Append(' ');
                }

                sb.Append(Words(i));
            }

            sb.Append("\n[00:35.00]last line words\n");
            var track = LyricFormat.Parse(sb.ToString(), "long-short.lrc", 60.0).Finish();
            var shortLine = track.Lines[0];
            var longLine = track.Lines[1];
            var shortFirst = CueTiming.WordTime(shortLine, 0);
            var shortSecond = CueTiming.WordTime(shortLine, 1);
            var shortShare = (shortSecond - shortLine.Start) / Math.Max(1e-9, shortLine.CueSpan);
            var wantShort = CueTiming.SyllableWeight("hello") /
                            (CueTiming.SyllableWeight("hello") + CueTiming.SyllableWeight("world"));
            var shortOk = Math.Abs(shortFirst - shortLine.Start) < 1e-9 &&
                          Math.Abs(shortShare - wantShort) < 1e-6 && shortShare > 0.4 && shortShare < 0.75;
            var longOk = Math.Abs(CueTiming.WordTime(longLine, 0) - longLine.Start) < 1e-9;
            var previous = longLine.Start;
            var minStep = double.MaxValue;
            var lastShare = 0.0;
            for (var w = 1; w < 20; w++)
            {
                var time = CueTiming.WordTime(longLine, w);
                var step = time - previous;
                minStep = Math.Min(minStep, step);
                longOk &= step > 1e-6;
                previous = time;
                lastShare = (time - longLine.Start) / Math.Max(1e-9, longLine.CueSpan);
            }

            longOk &= previous < longLine.Start + longLine.CueSpan + 1e-9 &&
                      lastShare > 0.80 && lastShare < 0.99 &&
                      minStep >= 0.05 && longLine.CueSpan > 5.0;
            Program.Check(shortOk && longOk,
                "a 2-word line lands its words on their syllable share without lagging and a 20-word line keeps the full span without rushing (short share " +
                shortShare.ToString("0.000", CultureInfo.InvariantCulture) + ", long last share " +
                lastShare.ToString("0.000", CultureInfo.InvariantCulture) + ", min step " +
                minStep.ToString("0.000", CultureInfo.InvariantCulture) + " s over span " +
                longLine.CueSpan.ToString("0.000", CultureInfo.InvariantCulture) + " s)");
        }

        private static string Words(int index)
        {
            var names = new[]
            {
                "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
                "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen",
                "eighteen", "nineteen", "twenty"
            };
            return index >= 1 && index <= names.Length ? names[index - 1] : "word";
        }

        private static void CheckMixedTiming()
        {
            var track = LyricFormat.Parse(
                "[00:01.00]<00:01.00>one <00:01.25>two <00:01.75>three\n" +
                "[00:03.00]incredible day\n" +
                "[00:05.00]<00:05.10>four <00:05.40>five six\n" +
                "[00:08.00]plain line here\n", "mixed-timing.lrc", 30.0).Finish();
            var first = track.Lines[0];
            var plain = track.Lines[1];
            var shared = track.Lines[2];
            var lastPlain = track.Lines[3];
            var exactOk = CueSheet.HasExactWordTimes(track, 0) &&
                          Math.Abs(CueTiming.WordTime(first, 0) - 1.00) < 1e-9 &&
                          Math.Abs(CueTiming.WordTime(first, 1) - 1.25) < 1e-9 &&
                          Math.Abs(CueTiming.WordTime(first, 2) - 1.75) < 1e-9;
            var plainOk = !CueSheet.HasExactWordTimes(track, 1) && plain.WordTimes == null &&
                          Math.Abs(CueTiming.WordTime(plain, 0) - plain.Start) < 1e-9 &&
                          Math.Abs(CueTiming.WordTime(plain, 1) -
                                   (plain.Start + plain.CueSpan * 0.8)) < 1e-9;
            var sharedOk = shared.WordTimes != null &&
                           Math.Abs(CueTiming.WordTime(shared, 0) - 5.10) < 1e-9 &&
                           Math.Abs(CueTiming.WordTime(shared, 1) - 5.40) < 1e-9 &&
                           CueTiming.WordTime(shared, 2) > 5.40 + 1e-6 &&
                           CueTiming.WordTime(shared, 2) < track.Lines[3].Start - 1e-6;
            var lastOk = lastPlain.WordTimes == null &&
                         Math.Abs(CueTiming.WordTime(lastPlain, 0) - lastPlain.Start) < 1e-9;
            Program.Check(exactOk && plainOk && sharedOk && lastOk,
                "a mixed timing file keeps exact word times and spreads each line without them in one song");
        }

        private static void CheckSplitPages()
        {
            var line = new StringBuilder();
            for (var i = 1; i <= 20; i++)
            {
                if (i > 1)
                {
                    line.Append(' ');
                }

                line.Append(Words(i));
            }

            var track = LyricFormat.Parse(
                "[00:01.00]" + line + "\n" +
                "[00:12.00]<00:12.00>next <00:12.50>line <00:13.00>words\n",
                "split-page.lrc", 40.0).Finish();
            var tokens = new List<WordToken>();
            for (var l = 0; l < track.Count; l++)
            {
                var window = track.BuildWindow(l, 1);
                for (var i = 0; i < window.Count; i++)
                {
                    tokens.Add(window[i]);
                }
            }

            var measure = new FixedMeasure(1.0, 0.4);
            var capacity = new SurfaceCapacity(10.0, 0.5, 0.4, 1);
            var first = SurfaceFitter.Fit(tokens, 0, capacity, measure);
            var second = SurfaceFitter.Fit(tokens, first.WordCount, capacity, measure);
            var pagesOk = first.WordCount == 2 && second.WordCount == 2 &&
                          first.FirstWord == 0 && second.FirstWord == first.WordCount &&
                          first.LastLine == 0 && second.LastLine == 0 &&
                          string.Join(" ", first.Rows.ToArray()) == "one two" &&
                          string.Join(" ", second.Rows.ToArray()) == "three four";
            var queue = new WordQueue();
            queue.Reset(tokens);
            var take1 = queue.Take(capacity, measure);
            var cursorAfter1 = queue.Cursor;
            var peek2 = queue.Peek(capacity, measure);
            var take2 = queue.Take(capacity, measure);
            var queueOk = take1.WordCount == 2 && cursorAfter1 == 2 && peek2.FirstWord == 2 &&
                          take2.FirstWord == 2 && take2.WordCount == 2 &&
                          string.Join(" ", take2.Rows.ToArray()) == "three four";

            var planTokens = track.BuildWindow(0, 2);
            var plan = LongLine.Plan(planTokens, 0, measure, 0.4, 70.0, 0.2);
            var planOk = plan.NeedsBreak && plan.WordCount == 20 &&
                         plan.BreakIndex > 0 && plan.BreakIndex < 20 &&
                         plan.BreakWord == Words(plan.BreakIndex + 1) &&
                         plan.FirstWidth <= 70.0 + 1e-6 && plan.SecondWidth <= 70.0 + 1e-6;
            var splitWindow = track.BuildWindow(0, 2);
            var sheetAll = CueSheet.Build(splitWindow, 0, 20, track, CueRules.For(1, 1000));
            var timesOk = sheetAll.Count == 20;
            for (var i = 1; i < sheetAll.Count; i++)
            {
                timesOk &= sheetAll.Times[i] >= sheetAll.Times[i - 1] - 1e-9;
            }

            Program.Check(pagesOk && queueOk && planOk && timesOk,
                "split long-line pages keep word order, page two starts only after page one is placed and never crosses lines (break at word " +
                plan.BreakIndex + ", pages " + first.WordCount + "+" + second.WordCount + ")");
        }

        private sealed class FixedMeasure : IWordMeasure
        {
            private readonly double _perChar;
            private readonly double _space;

            public FixedMeasure(double perChar, double space)
            {
                _perChar = perChar;
                _space = space;
            }

            public double Measure(string text)
            {
                return string.IsNullOrEmpty(text) ? 0.0 : text.Length * _perChar;
            }

            public double SpaceWidth
            {
                get { return _space; }
            }
        }

        private static void CheckPlaybackRates()
        {
            var rates = new[] { 0.5, 1.25, 2.0 };
            foreach (var rate in rates)
            {
                var steady = RunRate(rate, false);
                var changed = RunRate(rate, true);
                var worst = Math.Max(steady.WorstError, changed.WorstError);
                var ok = steady.Duplicates == 0 && changed.Duplicates == 0 &&
                         steady.Skipped == 0 && changed.Skipped == 0 &&
                         steady.Backward == 0 && changed.Backward == 0 &&
                         steady.Fired == steady.Total && changed.Fired == changed.Total &&
                         worst <= 0.18;
                Program.Check(ok,
                    "at " + FormatRate(rate) + "x and after a mid-song rate change every word fires once in order on the music (worst " +
                    worst.ToString("0.000", CultureInfo.InvariantCulture) + " s, steady " +
                    steady.WorstError.ToString("0.000", CultureInfo.InvariantCulture) +
                    ", changed " + changed.WorstError.ToString("0.000", CultureInfo.InvariantCulture) +
                    ", fired " + changed.Fired + "/" + changed.Total + ", duplicate " +
                    changed.Duplicates + ", skip " + changed.Skipped + ", backward " + changed.Backward + ")");
                Program.Note("worst word firing error at " + FormatRate(rate) + "x: " +
                             worst.ToString("0.000", CultureInfo.InvariantCulture) + " s (steady " +
                             steady.WorstError.ToString("0.000", CultureInfo.InvariantCulture) +
                             " s, mid-song change " +
                             changed.WorstError.ToString("0.000", CultureInfo.InvariantCulture) + " s)");
            }
        }

        private static string FormatRate(double rate)
        {
            return rate.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static RateResult RunRate(double rate, bool midChange)
        {
            var result = new RateResult();
            var office = new Office(null, null, 0.05);
            var lrc = new StringBuilder();
            for (var line = 0; line < 8; line++)
            {
                var start = 0.5 + line * 3.0;
                lrc.Append('[').Append(Clock(start)).Append(']');
                for (var w = 0; w < 4; w++)
                {
                    lrc.Append('<').Append(Clock(start + w * 0.55)).Append('>');
                    lrc.Append(Words(line * 4 + w + 1));
                    if (w < 3)
                    {
                        lrc.Append(' ');
                    }
                }

                lrc.Append('\n');
            }

            office.Add("Rate Band", "Rate Song", lrc.ToString());
            var track = office.Track("Rate Band", "Rate Song");
            var tokens = track.BuildWindow(0, track.Count);
            var rules = CueRules.Defaults();
            var sheet = CueSheet.Build(tokens, 0, tokens.Count, track, rules);
            result.Total = sheet.Count;
            var fired = new bool[result.Total];
            var reported = 0;
            var clock = office.Conductor.Time;
            var truePosition = 0.5;
            var wall = 0.0;
            var currentRate = midChange ? 1.0 : rate;
            const double reportEvery = 0.2;
            var nextReport = reportEvery;
            var changeAt = 5.03;
            var endAt = midChange ? 9.5 : 3.0;
            var changedOnce = false;
            var changedSecond = false;
            office.Feed("Rate Band", "Rate Song", truePosition, true, currentRate, 60.0);
            clock = office.Conductor.Time;
            while (wall < 80.0)
            {
                office.Conductor.Tick(Frame);
                office.Game += Frame;
                office.Unix += Frame;
                wall += Frame;
                truePosition += Frame * currentRate;
                if (midChange && !changedOnce && wall >= changeAt)
                {
                    currentRate = rate;
                    changedOnce = true;
                    changeAt = 9.07;
                }
                else if (midChange && changedOnce && !changedSecond && wall >= changeAt)
                {
                    currentRate = 1.0;
                    changedSecond = true;
                }

                var nowClock = office.Conductor.Time;
                if (nowClock < clock - 1e-9)
                {
                    result.Backward++;
                }

                clock = nowClock;
                var needReport = wall + 1e-9 >= nextReport;
                if (midChange && !changedSecond && wall >= 9.07 && currentRate != 1.0)
                {
                    // The change back to 1x happens between two player reports.
                    currentRate = 1.0;
                    changedSecond = true;
                }

                if (needReport)
                {
                    office.Feed("Rate Band", "Rate Song", truePosition, true, currentRate, 60.0);
                    nextReport += reportEvery;
                    nowClock = office.Conductor.Time;
                    if (nowClock < clock - 1e-9)
                    {
                        result.Backward++;
                    }

                    clock = nowClock;
                }

                var revealed = sheet.RevealedAt(office.Conductor.Time);
                if (revealed < reported)
                {
                    result.Duplicates++;
                }

                if (revealed > reported)
                {
                    if (revealed - reported > 1)
                    {
                        // Several words can only land together if the clock jumped. Count the
                        // extra words as skipped unless they are due within one frame.
                        for (var w = reported + 1; w < revealed; w++)
                        {
                            if (Math.Abs(sheet.Times[w] - sheet.Times[w - 1]) > Frame + 1e-6)
                            {
                                result.Skipped++;
                            }
                        }
                    }

                    for (var w = reported; w < revealed; w++)
                    {
                        if (fired[w])
                        {
                            result.Duplicates++;
                        }
                        else
                        {
                            fired[w] = true;
                            result.Fired++;
                            var error = Math.Abs(truePosition - sheet.Times[w]);
                            if (error > result.WorstError)
                            {
                                result.WorstError = error;
                            }
                        }
                    }

                    reported = revealed;
                }

                if (result.Fired >= result.Total && wall > endAt && reported >= result.Total)
                {
                    break;
                }
            }

            if (result.Fired < result.Total)
            {
                result.Skipped += result.Total - result.Fired;
            }

            return result;
        }

        private static string Clock(double seconds)
        {
            var minutes = (int)Math.Floor(seconds / 60.0);
            var rest = seconds - minutes * 60.0;
            return minutes.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   rest.ToString("00.000", CultureInfo.InvariantCulture);
        }
    }
}
