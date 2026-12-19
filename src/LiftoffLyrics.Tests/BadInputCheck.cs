using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.153.0 bad-input robustness checks: malformed lyric files, missing glyphs,
    /// deleted or rewritten lyric files and damaged config/offset files.
    /// All fixtures are short made-up lines.
    /// </summary>
    internal static class BadInputCheck
    {
        public static void Run()
        {
            Program.Section("bad input robustness: lyrics, glyphs, files, config and offsets");
            var root = Path.Combine("testout", "bad-input-check");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);

            MalformedLyrics();
            MissingGlyphs(root);
            DeletedOrRewrittenLyrics(root);
            ConfigAndOffsets(root);
        }

        private static LyricTrack ParseSafe(string name, string content, string fileName, List<string> failures)
        {
            try
            {
                return LyricFormat.Parse(content, fileName, 3.4).Finish();
            }
            catch (Exception exception)
            {
                failures.Add(name + ": " + exception.GetType().Name + ": " + exception.Message);
                return null;
            }
        }

        private static bool Finite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static bool TrackSane(LyricTrack track)
        {
            if (track == null)
            {
                return false;
            }

            for (var i = 0; i < track.Lines.Count; i++)
            {
                var line = track.Lines[i];
                if (!Finite(line.Start) || !Finite(line.End) || !Finite(line.CueSpan) ||
                    line.End < line.Start)
                {
                    return false;
                }

                if (i > 0 && line.Start < track.Lines[i - 1].Start - 1e-9)
                {
                    return false;
                }

                if (line.WordTimes != null)
                {
                    for (var w = 0; w < line.WordTimes.Length; w++)
                    {
                        var time = line.WordTimes[w];
                        if (time >= 0.0 && !Finite(time))
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        private static bool HasDueCue(LyricTrack track)
        {
            if (track == null || track.Count == 0)
            {
                return false;
            }

            for (var i = 0; i < track.Count; i++)
            {
                var line = track.Lines[i];
                var start = track.IndexAtStartOfGroup(line.Start);
                if (start < 0)
                {
                    return false;
                }

                var window = track.BuildWindow(start, 2);
                var queue = new WordQueue();
                queue.Reset(window);
                queue.SkipBefore(line.Start, track, CueRules.Defaults());
                if (queue.Remaining <= 0 || queue.Window[queue.Cursor].Line != start)
                {
                    return false;
                }

                var cue = CueSheet.WordTime(queue.Window, queue.Cursor, track);
                if (!Finite(cue) || cue > line.Start + PieceRules.LateCueSeconds + 1e-6)
                {
                    return false;
                }
            }

            return true;
        }

        private static void MalformedLyrics()
        {
            var failures = new List<string>();
            var checkedTracks = new List<KeyValuePair<string, LyricTrack>>();

            var bom = ParseSafe("bom-crlf-mac",
                "\uFEFF[ti:Bom Test]\r\n[00:01.00]first made-up line\r[00:02.00]second made-up line\n[00:03.00]third made-up line\n",
                "bom.lrc", failures);
            Program.Check(bom != null && bom.Count == 3 && bom.Title == "Bom Test" &&
                          bom.Lines[0].Text == "first made-up line" &&
                          bom.Lines[1].Text == "second made-up line" &&
                          bom.Lines[2].Text == "third made-up line",
                "BOM, CRLF and old Mac CR line endings keep all timed lines");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("bom", bom));

            var outOfOrder = ParseSafe("out-of-order",
                "[00:10.00]ten line\n[00:02.00]two line\n[00:05.00]five line\n[00:04.00][00:01.00]repeat line\n",
                "order.lrc", failures);
            Program.Check(outOfOrder != null && outOfOrder.Count == 5 &&
                          Math.Abs(outOfOrder.Lines[0].Start - 1.0) < 1e-6 &&
                          Math.Abs(outOfOrder.Lines[1].Start - 2.0) < 1e-6 &&
                          Math.Abs(outOfOrder.Lines[2].Start - 4.0) < 1e-6 &&
                          Math.Abs(outOfOrder.Lines[3].Start - 5.0) < 1e-6 &&
                          Math.Abs(outOfOrder.Lines[4].Start - 10.0) < 1e-6,
                "out-of-order and backwards line tags sort into song order");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("order", outOfOrder));

            var duplicates = ParseSafe("duplicates",
                "[00:05.00]first shared time\n[00:05.00]second shared time\n[00:09.00]later line\n",
                "dups.lrc", failures);
            Program.Check(duplicates != null && duplicates.Count == 3 &&
                          duplicates.IndexAtStartOfGroup(5.0) == 0 &&
                          duplicates.BuildWindow(0, 2).Count == 6 &&
                          duplicates.Lines[0].Duration >= 0.3 - 1e-9,
                "duplicate timestamps keep both lines in one due group");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("dups", duplicates));

            var broken = ParseSafe("broken-times",
                "[00:01.00]good first line\n[xx:yy]broken tag line\n[00:03.00\nmissing close tag line\n[]empty tag line\n[00:00.00]zero line\n[99999:00.00]huge tag line\n[00:04.00]good last line\n",
                "broken.lrc", failures);
            Program.Check(broken != null && broken.Count == 3 &&
                          broken.Lines[0].Text == "zero line" &&
                          broken.Lines[1].Text == "good first line" &&
                          broken.Lines[2].Text == "good last line",
                "missing or broken timestamps are skipped and good lines stay");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("broken", broken));

            var tagAtEnd = ParseSafe("tag-at-end",
                "[00:01.00]first made-up line\n[00:02.00]\n[ti:End Tag]\n",
                "endtag.lrc", failures);
            Program.Check(tagAtEnd != null && tagAtEnd.Count == 1 && tagAtEnd.Title == "End Tag" &&
                          tagAtEnd.Lines[0].Text == "first made-up line",
                "a metadata tag at the very end is read and an empty timed line is dropped");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("endtag", tagAtEnd));

            var blanks = ParseSafe("blanks",
                "\n   \n\t\n[00:01.00]   \n[00:02.00]real made-up line\n",
                "blanks.lrc", failures);
            Program.Check(blanks != null && blanks.Count == 1 &&
                          blanks.Lines[0].Text == "real made-up line",
                "blank and spaces-only lines are dropped while the real line stays");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("blanks", blanks));

            var longText = new string('a', 20000);
            var manyWords = new StringBuilder();
            for (var i = 0; i < 600; i++)
            {
                if (i > 0)
                {
                    manyWords.Append(' ');
                }

                manyWords.Append("made");
            }

            var longLine = ParseSafe("very-long",
                "[00:01.00]" + longText + "\n[00:02.00]" + manyWords.ToString() + "\n",
                "long.lrc", failures);
            var longSane = longLine != null && longLine.Count == 2;
            var longWordCap = longSane && longLine.Lines[0].Text.Length <= LyricTrack.MaxLineCharacters &&
                              longLine.Lines[0].Words.Length > 0 &&
                              longLine.Lines[0].Words[0].Length <= LyricTrack.MaxWordCharacters;
            var manyCap = longSane && longLine.Lines[1].Text.Length <= LyricTrack.MaxLineCharacters;
            for (var w = 0; longSane && w < longLine.Lines[1].Words.Length; w++)
            {
                if (longLine.Lines[1].Words[w].Length > LyricTrack.MaxWordCharacters)
                {
                    manyCap = false;
                }
            }

            Program.Check(longLine != null && longSane && longWordCap && manyCap,
                "a very long line and a 600-word line are bounded before layout");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("long", longLine));

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (longLine != null && font != null)
            {
                var built = FontWordBuilder.Build(font, longLine.Lines[0].Words[0], WorldStyle.Neon, 0.35);
                Program.Check(built.Triangles > 0 && built.Triangles <= FontWordBuilder.MaxTriangles,
                    "the capped first word of a very long line builds inside the triangle budget");
            }

            var empty = ParseSafe("empty", string.Empty, "empty.lrc", failures);
            Program.Check(empty != null && empty.Count == 0,
                "an empty lyric file parses to an empty track without a throw");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("empty", empty));

            var metadataOnly = ParseSafe("metadata-only",
                "[ti:Only Metadata]\n[ar:Made Up Artist]\n[al:Made Up Album]\n[length:3:20]\n[offset:+100]\n",
                "meta.lrc", failures);
            Program.Check(metadataOnly != null && metadataOnly.Count == 0 &&
                          metadataOnly.Title == "Only Metadata" &&
                          metadataOnly.Artist == "Made Up Artist" &&
                          Math.Abs(metadataOnly.LengthSeconds - 200.0) < 1e-6,
                "a metadata-only lyric file is read as metadata with no timed lines");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("meta", metadataOnly));

            var accentsEmoji = ParseSafe("accents-emoji",
                "[00:01.00]caf\u00e9 na\u00efve se\u00f1or \u00fcber\n[00:02.00]made up \U0001F600\U0001F525 \u4E2D\u6587\n",
                "accents.lrc", failures);
            Program.Check(accentsEmoji != null && accentsEmoji.Count == 2 &&
                          accentsEmoji.Lines[0].Text.IndexOf("caf\u00e9", StringComparison.Ordinal) >= 0 &&
                          accentsEmoji.Lines[1].Text.IndexOf("\U0001F600", StringComparison.Ordinal) >= 0,
                "accents and emoji stay in the line text without a throw");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("accents", accentsEmoji));

            var shared = ParseSafe("shared-word-tag",
                "[00:01.00]<00:01.00>One <00:01.40>two three\n[00:04.00]next made-up line\n",
                "shared.lrc", failures);
            Program.Check(shared != null && shared.Count == 2 &&
                          shared.Lines[0].WordTimes != null && shared.Lines[0].WordTimes.Length == 3 &&
                          Math.Abs(shared.Lines[0].WordTimes[0] - 1.0) < 1e-6 &&
                          Math.Abs(shared.Lines[0].WordTimes[1] - 1.4) < 1e-6 &&
                          shared.Lines[0].WordTimes[2] > 1.4 &&
                          shared.Lines[0].WordTimes[2] < 4.0,
                "a word-timed tag shared by two words gives both words a bounded time");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("shared", shared));

            var earlyWord = ParseSafe("early-word-tag",
                "[00:10.00]<00:05.00>early <00:12.00>late made-up\n[00:11.00]next made-up line\n",
                "earlyword.lrc", failures);
            Program.Check(earlyWord != null && earlyWord.Count == 2 &&
                          earlyWord.Lines[0].WordTimes != null &&
                          earlyWord.Lines[0].WordTimes[0] >= 10.0 - 1e-9 &&
                          earlyWord.Lines[0].WordTimes[1] <= 11.0 + 1e-9,
                "word tags before the line or past the next line are kept inside the line window");
            checkedTracks.Add(new KeyValuePair<string, LyricTrack>("earlyword", earlyWord));

            var allSane = true;
            var allDue = true;
            for (var i = 0; i < checkedTracks.Count; i++)
            {
                if (!TrackSane(checkedTracks[i].Value))
                {
                    allSane = false;
                }

                if (checkedTracks[i].Value != null && checkedTracks[i].Value.Count > 0 &&
                    !HasDueCue(checkedTracks[i].Value))
                {
                    allDue = false;
                }
            }

            Program.Check(failures.Count == 0,
                "no malformed lyric fixture throws (" +
                (failures.Count == 0 ? "none" : string.Join("; ", failures.ToArray())) + ")");
            Program.Check(allSane, "every parsed malformed fixture has finite ordered line and word times");
            Program.Check(allDue, "every due line in every malformed fixture has a cue ready at its start");

            // Non-UTF-8 bytes through the real file loader.
            var folder = Path.Combine("testout", "bad-input-check", "encodings");
            Directory.CreateDirectory(folder);
            var latinPath = Path.Combine(folder, "latin.lrc");
            File.WriteAllBytes(latinPath, new byte[]
            {
                (byte)'[', (byte)'0', (byte)'0', (byte)':', (byte)'0', (byte)'1', (byte)'.', (byte)'0', (byte)'0',
                (byte)']', (byte)'c', (byte)'a', (byte)'f', 0xE9, (byte)'\n'
            });
            var latinLibrary = new LyricLibrary(folder);
            var latinTrack = latinLibrary.Load(latinPath, 3.4);
            Program.Check(latinTrack != null && latinTrack.Count == 1 &&
                          latinTrack.Lines[0].Text == "caf\u00e9" &&
                          latinLibrary.LastProblem.IndexOf("Latin-1", StringComparison.Ordinal) >= 0,
                "non-UTF-8 accent bytes load as Latin-1 with a plain note");

            var garbagePath = Path.Combine(folder, "garbage.lrc");
            File.WriteAllBytes(garbagePath, new byte[] { 0xFF, 0xFE, 0x00, 0x41, 0x00, 0x42 });
            var garbageLibrary = new LyricLibrary(folder);
            LyricTrack garbageTrack = null;
            var garbageThrew = false;
            try
            {
                garbageTrack = garbageLibrary.Load(garbagePath, 3.4);
            }
            catch (Exception)
            {
                garbageThrew = true;
            }

            Program.Check(!garbageThrew && garbageTrack == null &&
                          garbageLibrary.LastProblem.Length > 0,
                "broken non-UTF-8 bytes are skipped with a plain problem note, never a throw");
        }

        private static void MissingGlyphs(string root)
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the missing-glyph checks");
            if (font != null)
            {
                GlyphOutline ignored;
                Program.Check(!font.TryGetGlyph(0x1F600, out ignored) &&
                              !font.TryGetGlyph('\u4E2D', out ignored) &&
                              font.TryGetGlyph('\u00E9', out ignored),
                    "missing emoji and CJK code points are gaps while an accented glyph is real");

                var styles = new[]
                {
                    WorldStyle.Neon, WorldStyle.Led, WorldStyle.Channel, WorldStyle.Block, WorldStyle.Metal
                };
                var noBoxes = true;
                var allLetters = true;
                for (var s = 0; s < styles.Length; s++)
                {
                    var built = FontWordBuilder.Build(font, "caf\u00e9 \U0001F600\u4E2D", styles[s], 0.35);
                    if (built.Letters.Count != 4)
                    {
                        allLetters = false;
                    }

                    for (var i = 0; i < built.Letters.Count; i++)
                    {
                        var c = built.Letters[i].Character;
                        if (char.IsSurrogate(c) || c == '\u4E2D')
                        {
                            noBoxes = false;
                        }
                    }

                    if (built.Triangles <= 0 || built.Triangles > FontWordBuilder.MaxTriangles)
                    {
                        noBoxes = false;
                    }
                }

                Program.Check(allLetters && noBoxes,
                    "every outline style skips emoji and CJK as gaps and draws no missing-glyph box");
            }

            var set = NeonGlyphSet.Parse(
                "A 1 : M 0 0 L 1 1\n" +
                "SPACE 0.3\n" +
                "TRACKING 0.18\n");
            Program.Check(set.Count == 1, "a small made-up neon glyph set parses");

            var missing = set.MissingCharacters("caf\u00e9 \U0001F600\u4E2D");
            Program.Check(missing == "CF\u00C9\U0001F600\u4E2D",
                "missing neon characters are reported once each as whole code points");
            Program.Check(missing.Length == 6 &&
                          NeonGlyphSet.CharacterLength(missing, 3) == 2 &&
                          missing.IndexOf("\uDE00", StringComparison.Ordinal) ==
                          missing.IndexOf("\U0001F600", StringComparison.Ordinal) + 1,
                "an emoji is not split into two lone surrogate reports");

            var plan = NeonTypesetter.Plan("A\U0001F600A", set, 1.0, 1.0, 0.05);
            Program.Check(plan.GlyphCount == 2 && Finite(plan.Width) && plan.Width > 0.0 &&
                          plan.Glyphs[0].Code == 'A' && plan.Glyphs[1].Code == 'A',
                "a neon phrase with an unknown emoji lays out as a quiet gap");
            Program.Check(Finite(set.MeasureText("A\U0001F600A")) &&
                          Math.Abs(set.MeasureText("\U0001F600") -
                                   set.MeasureText("\uFFFD")) < 1e-9,
                "neon measure keeps one gap per unknown code point and never returns NaN");

            var badSet = NeonGlyphSet.Parse(
                "A NaN : M 0 0 L 1 1\n" +
                "B 0.5 : M NaN 0 L 1 1\n" +
                "C 0.5 : M 0 Infinity L 1 1\n" +
                "D 0.5 : M 0 0 L 10001 1\n" +
                "SPACE NaN\n" +
                "TRACKING Infinity\n" +
                "E 1 : M 0 0 L 1 1\n");
            Program.Check(badSet.Count == 1 && badSet.Problems.Count >= 6 &&
                          Finite(badSet.SpaceWidth) && Finite(badSet.Tracking) &&
                          Finite(badSet.Advance('A')) && Finite(badSet.MeasureText("AE")),
                "the neon glyph parser rejects NaN, infinity and absurd values with defaults kept");

            var missingParse = NeonGlyphSet.Parse(
                "A 1 : M 0 0 L 1 1\nSPACE 0.3\nTRACKING 0.18\n");
            Program.Check(missingParse.MeasureText("A \U0001F600 A").ToString().IndexOf("NaN", StringComparison.Ordinal) < 0,
                "a made-up neon phrase with an unknown character has a usable finite width");
        }

        private static void DeletedOrRewrittenLyrics(string root)
        {
            var folder = Path.Combine(root, "song-change");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "Made Up Artist - Made Up Song.lrc");
            const string firstText =
                "[00:01.00]first made-up line\n[00:02.00]second made-up line\n";
            const string secondText =
                "[00:01.00]rewritten first line\n[00:02.00]rewritten second line\n";
            File.WriteAllText(path, firstText, new UTF8Encoding(false));

            var library = new LyricLibrary(folder);
            library.Refresh();
            var held = library.Load(path, 3.4);
            Program.Check(held != null && held.Count == 2 && library.Files.Count == 1,
                "a lyric file loads before the mid-song change");

            File.Delete(path);
            library.Refresh();
            var afterDelete = library.Load(path, 3.4);
            var heldStillWorks = held != null && held.Count == 2 &&
                                 held.Lines[0].Text == "first made-up line";
            Program.Check(afterDelete == null && library.Files.Count == 0 && heldStillWorks &&
                          library.LastProblem.IndexOf("not found", StringComparison.Ordinal) >= 0,
                "deleting the lyric file mid-song keeps the loaded track and clears the folder scan quietly");

            File.WriteAllBytes(path, new byte[] { 0xFF, 0xFE, 0x00, 0x41 });
            library.Refresh();
            var afterBadRewrite = library.Load(path, 3.4);
            Program.Check(afterBadRewrite == null && library.LastProblem.Length > 0 &&
                          heldStillWorks,
                "rewriting the lyric file with broken bytes mid-song gives no throw and keeps the loaded track");

            File.WriteAllText(path, secondText, new UTF8Encoding(false));
            library.Refresh();
            var afterGoodRewrite = library.Load(path, 3.4);
            Program.Check(afterGoodRewrite != null && afterGoodRewrite.Count == 2 &&
                          afterGoodRewrite.Lines[0].Text == "rewritten first line",
                "rewriting the lyric file with good text mid-song loads the new words on the next scan");

            // A song change while the old file is gone clears the old track cleanly.
            var conductor = new LyricConductor();
            conductor.UseTrack(held);
            var changed = false;
            var cleared = false;
            try
            {
                conductor.ResetForNewSong();
                changed = conductor.Track == null && conductor.LineIndex == -1 &&
                          conductor.Queue.Remaining == 0;
                cleared = true;
            }
            catch (Exception)
            {
                cleared = false;
            }

            Program.Check(cleared && changed,
                "a song change clears the old lyric track and queue without a throw");
        }

        private static bool BackupExists(string path)
        {
            var directory = Path.GetDirectoryName(path);
            var name = Path.GetFileName(path);
            return !string.IsNullOrEmpty(directory) && Directory.Exists(directory) &&
                   Directory.GetFiles(directory, name + ".bad-*").Length > 0;
        }

        private static void ConfigAndOffsets(string root)
        {
            var folder = Path.Combine(root, "config-offsets");
            Directory.CreateDirectory(folder);

            var emptyConfigPath = Path.Combine(folder, "empty.cfg");
            File.WriteAllBytes(emptyConfigPath, new byte[0]);
            var emptyConfig = SettingsFileGuard.Prepare(emptyConfigPath, null);
            Program.Check(emptyConfig.State == SettingsFileState.Corrupt &&
                          emptyConfig.NeedsDefaults && BackupExists(emptyConfigPath),
                "an empty config falls back to defaults and keeps a backup");

            var truncatedPath = Path.Combine(folder, "truncated.cfg");
            File.WriteAllText(truncatedPath,
                "[1 - General]\nSettings version = 1\nWord height (m) = 0.35\n[2 - Placement\n");
            var truncated = SettingsFileGuard.Prepare(truncatedPath, null);
            Program.Check(truncated.State == SettingsFileState.Corrupt &&
                          truncated.NeedsDefaults && BackupExists(truncatedPath),
                "a truncated config section falls back to defaults and keeps a backup");

            var wrongVersionPath = Path.Combine(folder, "wrong-type-version.cfg");
            File.WriteAllText(wrongVersionPath,
                "[1 - General]\nSettings version = many\nWord height (m) = 0.35\n");
            var wrongVersion = SettingsFileGuard.Prepare(wrongVersionPath, null);
            Program.Check(wrongVersion.State == SettingsFileState.Corrupt &&
                          wrongVersion.NeedsDefaults && BackupExists(wrongVersionPath),
                "a config with a non-number version falls back to defaults and keeps a backup");

            var wrongValuePath = Path.Combine(folder, "wrong-type-value.cfg");
            File.WriteAllText(wrongValuePath,
                "[1 - General]\nSettings version = 1\nWord height (m) = banana\nVisible words = lots\n");
            var wrongValue = SettingsFileGuard.Prepare(wrongValuePath, null);
            double used;
            Program.Check(wrongValue.State == SettingsFileState.Current &&
                          !wrongValue.NeedsDefaults &&
                          ConfigRules.WordHeight.Check(double.NaN, out used) &&
                          Math.Abs(used - ConfigRules.WordHeight.Fallback) < 1e-9 &&
                          ConfigRules.VisibleWords.Check(999.0, out used) &&
                          Math.Abs(used - ConfigRules.VisibleWords.Max) < 1e-9,
                "wrong-type config text is left for the loader defaults while damaged numbers use fallback or range defaults");

            var nanPath = Path.Combine(folder, "nan.cfg");
            File.WriteAllText(nanPath,
                "[1 - General]\nSettings version = 1\nWord height (m) = NaN\n");
            var nan = SettingsFileGuard.Prepare(nanPath, null);
            Program.Check(nan.State == SettingsFileState.Current &&
                          ConfigRules.WordHeight.Check(double.NaN, out used) &&
                          Math.Abs(used - 0.35) < 1e-9 &&
                          ConfigRules.WordHeight.Check(double.PositiveInfinity, out used) &&
                          Math.Abs(used - 0.35) < 1e-9,
                "damaged config numbers fall back to the shipped default");

            var outOfRangePath = Path.Combine(folder, "out-of-range.cfg");
            File.WriteAllText(outOfRangePath,
                "[1 - General]\nSettings version = 1\nWord height (m) = 99\nVisible words = 999\n");
            var outOfRange = SettingsFileGuard.Prepare(outOfRangePath, null);
            double height;
            double visible;
            Program.Check(outOfRange.State == SettingsFileState.Current &&
                          ConfigRules.WordHeight.Check(99.0, out height) && height <= ConfigRules.WordHeight.Max &&
                          ConfigRules.VisibleWords.Check(999.0, out visible) && visible <= ConfigRules.VisibleWords.Max,
                "out-of-range config numbers are put back inside their safe range");

            var offsetCases = new[]
            {
                new[] { "empty.txt", string.Empty, "empty" },
                new[] { "truncated.txt", "made|up", "truncated" },
                new[] { "truncated-tab.txt", "made|up\t", "truncated after the tab" },
                new[] { "wrong-text.txt", "made|up\tnot-a-number", "wrong type" },
                new[] { "wrong-nan.txt", "made|up\tNaN", "NaN" },
                new[] { "wrong-infinity.txt", "made|up\tInfinity", "infinity" },
                new[] { "too-late.txt", "made|up\t700", "out of range high" },
                new[] { "too-early.txt", "made|up\t-700", "out of range low" }
            };
            var offsetsOk = true;
            for (var i = 0; i < offsetCases.Length; i++)
            {
                var path = Path.Combine(folder, offsetCases[i][0]);
                File.WriteAllText(path, offsetCases[i][1]);
                var store = new NudgeFile(path);
                if (store.Count != 0 || Math.Abs(store.Get("Made", "Up")) > 1e-9 ||
                    !store.UsedDefault || !BackupExists(path))
                {
                    offsetsOk = false;
                }
            }

            Program.Check(offsetsOk,
                "empty, truncated, wrong-type and out-of-range offset files fall back to 0.0 s with a backup");

            var goodOffsetPath = Path.Combine(folder, "good.txt");
            File.WriteAllText(goodOffsetPath, "made|up\t0.25\n");
            var goodOffset = new NudgeFile(goodOffsetPath);
            Program.Check(goodOffset.Count == 1 && Math.Abs(goodOffset.Get("Made", "Up") - 0.25) < 1e-9 &&
                          !goodOffset.UsedDefault,
                "a good offset file still loads its saved value");
        }
    }
}
