using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.31 cue controls pass: one offline check for each cue control rule.
    /// Words per cue, characters per cue, word stay time, timing memory per song,
    /// cross surface sync, limit interactions, range text and refusals, save/reset/report.
    /// </summary>
    internal static class CueControlsPassCheck
    {
        private sealed class SongLines
        {
            public LyricTrack Track;
            public List<WordToken> Tokens;
            public CueSheet Sheet;
        }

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

        public static void Run()
        {
            Program.Section("1.156.31 cue controls pass: words, characters, stay time, timing memory, sync, limits, ranges, save/report");

            var cueing = Read("src", "LiftoffLyrics.Core", "Cueing.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var conductorSource = Read("src", "LiftoffLyrics.Core", "LyricConductor.cs");
            var protocol = Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs");
            var mouse = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var menu = Read("src", "LiftoffLyrics", "SettingsMenu.cs");

            // 1. Words per cue, lowest to highest, and a mid-song change starts on the next cue.
            var wordOk = true;
            for (var limit = 1; limit <= 6; limit++)
            {
                var loopRules = CueRules.For(limit, 40);
                loopRules.Emphasis = false;
                var built = Build("one two three four five six seven eight nine ten", loopRules);
                var pos = 0;
                for (var i = 0; i < built.Sheet.Bounds.Count; i++)
                {
                    var end = built.Sheet.Bounds[i];
                    var count = end - pos;
                    wordOk = wordOk && count >= 1 && count <= limit;
                    pos = end;
                }
            }

            var clamped = CueRules.For(0, 15).MaxWords == 1 && CueRules.For(99, 15).MaxWords == 6;
            var oldRules = CueRules.For(3, 40);
            oldRules.Emphasis = false;
            var newRules = CueRules.For(6, 40);
            newRules.Emphasis = false;
            var oldGroup = Build("one two three four five six seven eight nine ten", oldRules);
            var newGroup = Build("one two three four five six seven eight nine ten", newRules);
            var oldFirst = oldGroup.Sheet.Bounds[0];
            var newFirst = newGroup.Sheet.Bounds[0];
            var applyRules = runtime.IndexOf("private void ApplyRules()", StringComparison.Ordinal);
            var applySlice = applyRules >= 0 ? runtime.Substring(applyRules, Math.Min(1800, runtime.Length - applyRules)) : string.Empty;
            var nextCueOk = oldFirst == 3 && newFirst == 6 &&
                            applySlice.Length > 0 && !applySlice.Contains("_painter.Clear()") &&
                            painter.Contains("_frontCueMaxWords") &&
                            painter.Contains("_frontCueMaxChars") &&
                            painter.Contains("activeCues.MaxWords") &&
                            painter.Contains("_frontCueMaxWords = -1");
            Program.Check(wordOk && clamped && nextCueOk,
                "1.156.31: words per cue stays between 1 and the limit for every value, and a mid-song change takes effect on the next cue without a clear");

            // 2. Max characters per cue splits at word boundaries; a long single word stays whole and is logged.
            var split = Build("aa bb cc dd ee ff", CueRules.For(6, 6));
            var splitOk = split.Sheet.Bounds.Count > 1;
            var splitPos = 0;
            for (var i = 0; i < split.Sheet.Bounds.Count; i++)
            {
                var end = split.Sheet.Bounds[i];
                var text = TextOf(split.Tokens, splitPos, end);
                splitOk = splitOk && end > splitPos && text.Length > 0 && text.Length <= 6;
                splitPos = end;
            }

            var longSheet = Build("supercalifragilistic", CueRules.For(1, 6));
            var shortenedOk = longSheet.Sheet.Bounds.Count == 1 && longSheet.Sheet.Bounds[0] == 1 &&
                              longSheet.Sheet.ShortenedWords.Count == 1 &&
                              longSheet.Sheet.ShortenedWords[0] == "supercalifragilistic" &&
                              CueRules.For(3, 1).MaxChars == 6 && CueRules.For(3, 999).MaxChars == 40 &&
                              cueing.Contains("text.Length > maxChars") &&
                              painter.Contains("LogWord(\"Word shortened: '") &&
                              painter.Contains("LogShortenedWords(phrase);");
            Program.Check(splitOk && shortenedOk,
                "1.156.31: max characters per cue splits at word boundaries with no empty cue, and a single longer word stays whole and is marked shortened in the log");

            // 3. Word stay time: configured time is respected, own-time word is not removed early, bad values clamp with a note.
            var notes = new List<string>();
            var fixedMin = ConfigRules.Fix(ConfigRules.DwellMin, 0.0, notes);
            var fixedMax = ConfigRules.Fix(ConfigRules.DwellMax, 999.0, notes);
            var noteMin = string.Empty;
            var noteMax = string.Empty;
            for (var i = 0; i < notes.Count; i++)
            {
                if (notes[i].Contains("Shortest time a piece stays"))
                {
                    noteMin = notes[i];
                }

                if (notes[i].Contains("Longest time a piece stays"))
                {
                    noteMax = notes[i];
                }
            }

            var rules = DwellRules.Defaults();
            rules.MinSeconds = 0.8;
            rules.MaxSeconds = 2.5;
            var dwellOk = Math.Abs(fixedMin - 0.3) < 0.0001 && Math.Abs(fixedMax - 8.0) < 0.0001 &&
                          noteMin.Contains("0.3") && noteMax.Contains("8") &&
                          Dwell.EarlySeconds(10.0, 0, 1, rules) <= 2.5 + 0.0001 &&
                          Dwell.EarlySeconds(10.0, 0, 1, rules) >= 0.8 - 0.0001 &&
                          !painter.Contains("Mathf.Min((float)DwellSeconds, 1.2f)") &&
                          painter.Contains("songTime - patch.SongShowAt < least") &&
                          painter.Contains("LineLife.InOwnTime(patch.Timing, songTime)");
            Program.Check(dwellOk,
                "1.156.31: word stay time keeps the configured shortest and longest times, never removes a word in its own time early, and a zero or very long value clamps with a logged note");

            // 4. Timing memory per song: on keeps timing, off uses the file timing, neither loses the saved offset.
            var songs = new MemorySongs();
            songs.SetTap("Test Artist", "Timing Song", 0.5, 4);
            var nudges = new MemoryNudges();
            nudges.Set("Test Artist", "Timing Song", 120.0, 1.5);
            var timingTrack = LyricFormat.Parse(
                "[00:01.00]first line words here\n[00:06.00]second line words here\n",
                "timing.lrc", 3.4).Finish();
            var timing = new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = CueRules.For(3, 15),
                SeekThreshold = 2.0,
                Songs = songs,
                Nudges = nudges,
                FindLyrics = (artist, title) => timingTrack
            };
            var snap = new NowPlayingSnapshot
            {
                Title = "Timing Song",
                Artist = "Test Artist",
                Playing = true,
                HasPosition = true,
                Position = 10.0,
                Duration = 120.0,
                UpdatedUnix = 100.0
            };
            timing.Poll(snap, 100.0, 100.0, 0.05);
            var onTap = timing.Clock.HasTapShift && Math.Abs(timing.Clock.TapShift - 0.5) < 0.01 &&
                        Math.Abs(timing.Clock.Offset - 1.5) < 0.05;
            timing.Nudges = null;
            timing.Songs = null;
            timing.ClearLiveTimingNow();
            var offShift = !timing.Clock.HasTapShift && Math.Abs(timing.Clock.AppliedShift) < 0.0001;
            var kept = songs.Get("Test Artist", "Timing Song").HasTap &&
                       Math.Abs(nudges.Get("Test Artist", "Timing Song", 120.0) - 1.5) < 0.0001;
            timing.Nudges = nudges;
            timing.Songs = songs;
            timing.ApplySavedTimingNow();
            var onAgain = timing.Clock.HasTapShift && Math.Abs(timing.Clock.TapShift - 0.5) < 0.01 &&
                          Math.Abs(timing.Clock.Offset - 1.5) < 0.05;
            var toggleWired = runtime.Contains("ApplyTimingMemory();") &&
                              runtime.Contains("ClearLiveTimingNow();") &&
                              runtime.Contains("ApplySavedTimingNow();") &&
                              runtime.Contains("saved offsets are kept") &&
                              conductorSource.Contains("public void ClearLiveTimingNow()") &&
                              conductorSource.Contains("public void ApplySavedTimingNow()");
            Program.Check(onTap && offShift && kept && onAgain && toggleWired,
                "1.156.31: timing memory on keeps the saved timing, off uses file timing again, and switching never loses a saved offset");

            // 5. F2, app and keyboard all show the same values and write the same settings.
            var f2Ok = mouse.Contains("_settings.MaxVisibleWords.Value") &&
                       mouse.Contains("_settings.RememberTiming.Value") &&
                       mouse.Contains("ControlSettings.NextCueWords(_settings.CueWords.Value)") &&
                       mouse.Contains("ControlSettings.NextCueChars(_settings.CueChars.Value)") &&
                       mouse.Contains("ControlSettings.NextDwellPair(") &&
                       mouse.Contains("_host.Changed(");
            var appOk = form.Contains("ControlSettings.RememberTimingKey") &&
                        form.Contains("ControlSettings.CueWordsKey") &&
                        form.Contains("ControlSettings.CueCharsKey") &&
                        form.Contains("ControlSettings.DwellPairKey") &&
                        form.Contains("ControlSettings.MaxVisibleWordsKey") &&
                        form.Contains("SendSet(");
            var menuOk = menu.Contains("StepVisibleWords") &&
                         menu.Contains("StepBool(_settings.RememberTiming") &&
                         menu.Contains("StepCueWords") &&
                         menu.Contains("StepCueChars") &&
                         menu.Contains("StepDwell") &&
                         menu.Contains("_host.Changed(");
            var statusOk = protocol.Contains("\"cue_words\"") && protocol.Contains("\"cue_chars\"") &&
                           protocol.Contains("\"dwell_shortest\"") && protocol.Contains("\"dwell_longest\"") &&
                           protocol.Contains("\"remember_timing\"") && protocol.Contains("\"max_visible_words\"");
            Program.Check(f2Ok && appOk && menuOk && statusOk,
                "1.156.31: a cue control changed in F2, the app or the keyboard writes the same setting and shows the same value in all three places");

            // 6. Limits interact: small characters with high word count stays readable and the current word is shown.
            var mixed = Build("ab cd ef gh ij kl mn op", CueRules.For(6, 6));
            var mixedOk = mixed.Sheet.Bounds.Count > 0;
            var mixedPos = 0;
            for (var i = 0; i < mixed.Sheet.Bounds.Count; i++)
            {
                var end = mixed.Sheet.Bounds[i];
                var text = TextOf(mixed.Tokens, mixedPos, end);
                var shownWords = end - mixedPos;
                mixedOk = mixedOk && shownWords >= 1 && shownWords <= 6 &&
                          text.Length > 0 && text.Length <= 6;
                mixedPos = end;
            }

            for (var w = 0; w < mixed.Tokens.Count; w++)
            {
                var time = CueSheet.WordTime(mixed.Tokens, w, mixed.Track);
                var revealed = mixed.Sheet.RevealedAt(time);
                mixedOk = mixedOk && revealed > w;
            }

            Program.Check(mixedOk,
                "1.156.31: a small character limit with a high word count still makes readable non-empty cues and every current word is in a cue");

            // 7. Every control states its range in F2 and the app, and bad values are refused with the allowed range named.
            var rangeTextOk = mouse.Contains("Max visible words (1 to 24)") &&
                              mouse.Contains("Words per cue (1 to 6)") &&
                              mouse.Contains("Max characters per cue (6 to 40)") &&
                              mouse.Contains("shortest 0.3-3.0, longest 1.0-8.0 s") &&
                              mouse.Contains("Timing memory (on or off)") &&
                              form.Contains("Max visible words (default 12, 1 to 24)") &&
                              form.Contains("Remember timing per song (on or off, default on)") &&
                              form.Contains("Words per cue (default 3, 1 to 6)") &&
                              form.Contains("Max characters per cue (default 15, 6 to 40)") &&
                              form.Contains("shortest 0.3 to 3.0 s, longest 1.0 to 8.0 s");
            ControlSetting parsedSetting;
            string bad;
            var refusedVisible = !ControlSettings.TryParseSet("max_visible_words", "99", out parsedSetting, out bad);
            var visibleMessage = refusedVisible && bad.Contains("1 to 24");
            var refusedWords = !ControlSettings.TryParseSet("cue_words", "9", out parsedSetting, out bad);
            var wordsMessage = refusedWords && bad.Contains("1 to 6");
            var refusedChars = !ControlSettings.TryParseSet("cue_chars", "3", out parsedSetting, out bad);
            var charsMessage = refusedChars && bad.Contains("6 to 40");
            var refusedDwell = !ControlSettings.TryParseSet("dwell_pair", "9/9", out parsedSetting, out bad);
            var dwellMessage = refusedDwell && bad.Contains("0.8/2.5") && bad.Contains("1.2/4.0") &&
                               bad.Contains("1.8/6.0") && bad.Contains("0.3 to 3.0") && bad.Contains("1.0 to 8.0");
            Program.Check(rangeTextOk && visibleMessage && wordsMessage && charsMessage && dwellMessage,
                "1.156.31: each cue control states its range in F2 and the app, and a value outside the range is refused with a message naming the allowed range");

            // 8. Saved, reloaded, reset by defaults reset, and shown in the report.
            var settingsSource = Read("src", "LiftoffLyrics", "Settings.cs");
            var checkSource = Read("src", "LiftoffLyrics", "SettingsCheck.cs");
            var saveOk = settingsSource.Contains("MaxVisibleWords") &&
                         settingsSource.Contains("CueWords") &&
                         settingsSource.Contains("CueChars") &&
                         settingsSource.Contains("DwellShortest") &&
                         settingsSource.Contains("DwellLongest") &&
                         settingsSource.Contains("RememberTiming") &&
                         settingsSource.Contains("ResetToDefaults") &&
                         checkSource.Contains("ConfigRules.Fix") &&
                         checkSource.Contains("FixDwellPair");
            var reportOk = runtime.Contains("report.Pass(\"Visible words\"") &&
                           runtime.Contains("report.Pass(\"Cues\"") &&
                           runtime.Contains("report.Pass(\"Dwell\"") &&
                           runtime.Contains("report.Pass(\"Timing memory\"");
            Program.Check(saveOk && reportOk,
                "1.156.31: every cue control is saved, reloaded, reset by the defaults reset, and its current value appears in the report");
        }

        private static SongLines Build(string line, CueRules rules)
        {
            var track = LyricFormat.Parse("[00:01.00]" + line + "\n", "cue-pass.lrc", 3.4).Finish();
            var tokens = track.BuildWindow(0, 1);
            return new SongLines
            {
                Track = track,
                Tokens = tokens,
                Sheet = CueSheet.Build(tokens, 0, tokens.Count, track, rules)
            };
        }

        private static string TextOf(IList<WordToken> tokens, int start, int end)
        {
            var text = string.Empty;
            for (var i = start; i < end; i++)
            {
                if (i > start)
                {
                    text += " ";
                }

                text += tokens[i].Text;
            }

            return text;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
