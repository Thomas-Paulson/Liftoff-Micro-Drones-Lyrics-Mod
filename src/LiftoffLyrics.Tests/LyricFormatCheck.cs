using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.99.0 lyric file format checks: enhanced LRC word tags, multiple time tags,
    /// LRC offset sign, metadata, timed empty lines, untimed text, SRT/VTT formatting
    /// tags and a guard that no raw tag, timestamp or formatting code reaches the
    /// 3D words or the HUD.
    /// </summary>
    internal static class LyricFormatCheck
    {
        private const double ViewHeightMetres =
            2.0 * HudDockRules.DistanceMetres * 0.5773502691896257; // 60 degree vertical FOV

        private sealed class Sample
        {
            public string Label = string.Empty;
            public LyricTrack Track;
        }

        public static void Run()
        {
            Program.Section("1.99.0 lyric file formats: LRC tags, offset, SRT/VTT formatting and raw code guard");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.106.0 lyric format report");
            report.AppendLine("Cases: enhanced LRC tags, several time tags, offset sign, metadata,");
            report.AppendLine("empty timed lines, untimed text, SRT/VTT formatting, raw code guard.");
            report.AppendLine();
            report.AppendLine("Result  Case                                  Detail");
            report.AppendLine("------  ------------------------------------  ------------------------------------------");
            var failed = 0;

            var samples = new List<Sample>();
            CheckEnhancedLrc(report, ref failed, samples);
            CheckSharedWordTag(report, ref failed, samples);
            CheckMultipleTimeTags(report, ref failed, samples);
            CheckOffsetSign(report, ref failed, samples);
            CheckMetadata(report, ref failed, samples);
            CheckEmptyTimedLines(report, ref failed, samples);
            CheckUntimedText(report, ref failed, samples);
            CheckLrcInlineFormatting(report, ref failed, samples);
            CheckSrtFormatting(report, ref failed, samples);
            CheckSrtEmptyAndUntimed(report, ref failed, samples);
            CheckVttFormattingAndLooseText(report, ref failed, samples);
            CheckPlainTextFormatting(report, ref failed, samples);
            CheckWordAndHudGuard(report, ref failed, samples);

            var reportPath = Path.Combine("testout", "lyric-format.txt");
            Directory.CreateDirectory("testout");
            var clean = failed == 0;
            report.AppendLine();
            report.AppendLine("Cases failed: " + failed.ToString(CultureInfo.InvariantCulture));
            report.AppendLine("Result: " + (clean ? "PASS" : "FAIL"));
            File.WriteAllText(reportPath, report.ToString());
            Program.Check(clean && File.Exists(reportPath) &&
                          report.ToString().Contains("Liftoff Lyrics 1.106.0 lyric format report") &&
                          report.ToString().Contains("Result: PASS"),
                "the lyric format report is written to testout/lyric-format.txt");
            Program.Note("lyric format check: " + failed + " failed case(s)");
        }

        private static void CheckEnhancedLrc(StringBuilder report, ref int failed, List<Sample> samples)
        {
            const string input =
                "[00:10.00]<00:10.00>Hel<00:10.50>lo <00:11.00>world\r\n" +
                "[00:12.34]<00:12.34>next <00:12.70>line\r\n";
            var track = LyricFormat.Parse(input, "enhanced.lrc", 3.4).Finish();
            samples.Add(new Sample { Label = "enhanced LRC", Track = track });
            var ok = track.Lines.Count == 2 &&
                     track.Lines[0].Text == "Hello world" &&
                     track.Lines[0].Words.Length == 2 &&
                     track.Lines[0].Words[0] == "Hello" &&
                     track.Lines[0].Words[1] == "world" &&
                     Math.Abs(track.Lines[0].Start - 10.0) < 1e-6 &&
                     track.Lines[1].Text == "next line" &&
                     Math.Abs(track.Lines[1].Start - 12.34) < 1e-6 &&
                     !HasRawCode(track.Lines[0].Text) && !HasRawCode(track.Lines[1].Text);
            Record(report, ref failed, "enhanced LRC word tags",
                ok, ok ? "text 'Hello world' and 'next line', no tags" :
                "lines=" + track.Lines.Count + " text0='" + TextAt(track, 0) + "' text1='" + TextAt(track, 1) + "'");
        }

        private static void CheckSharedWordTag(StringBuilder report, ref int failed, List<Sample> samples)
        {
            // A short made-up fixture: one tag can cover two or more words. Fully tagged
            // words and line-timed lines sit beside it to check that they do not change.
            const string input =
                "[00:01.00]<00:01.00>One <00:01.40>two three\r\n" +
                "[00:02.20]<00:02.20>four five six\r\n" +
                "[00:04.00]<00:04.00>seven <00:04.50>eight nine <00:05.20>ten\r\n" +
                "[00:06.00]<00:06.00>alpha <00:06.30>beta <00:06.70>gamma\r\n" +
                "[00:08.00]plain line here\r\n";
            var track = LyricFormat.Parse(input, "shared-tag.lrc", 3.4).Finish();
            samples.Add(new Sample { Label = "shared word tag", Track = track });
            var ok = track.Lines.Count == 5;
            var detail = "lines=" + track.Lines.Count;
            if (ok)
            {
                var first = track.Lines[0];
                var t0 = first.WordTimes;
                var firstOk = t0 != null && t0.Length == 3 &&
                              NearValue(t0[0], 1.0) && NearValue(t0[1], 1.4) &&
                              t0[2] > t0[1] + 1e-6 && t0[2] < track.Lines[1].Start - 1e-6 &&
                              NearValue(CueTiming.WordTime(first, 2), t0[2]);
                var tokens = new List<WordToken>
                {
                    new WordToken(first.Words[0], 0, 0),
                    new WordToken(first.Words[1], 0, 1),
                    new WordToken(first.Words[2], 0, 2)
                };
                var cues = CueSheet.Build(tokens, 0, 3, track, CueRules.Defaults());
                var cuesOk = cues.Times.Count == 3 && cues.Times[0] < cues.Times[1] &&
                             cues.Times[1] < cues.Times[2] && cues.Times[2] < track.Lines[1].Start;

                var second = track.Lines[1];
                var t1 = second.WordTimes;
                var groupOk = t1 != null && t1.Length == 3 && NearValue(t1[0], 2.2) &&
                              t1[1] > t1[0] + 1e-6 && t1[2] > t1[1] + 1e-6 &&
                              t1[2] < track.Lines[2].Start - 1e-6;

                var middle = track.Lines[2];
                var t2 = middle.WordTimes;
                var middleOk = t2 != null && t2.Length == 4 && NearValue(t2[0], 4.0) &&
                               NearValue(t2[1], 4.5) && t2[2] > t2[1] + 1e-6 &&
                               t2[2] < 5.2 - 1e-6 && NearValue(t2[3], 5.2);

                var exact = track.Lines[3];
                var t3 = exact.WordTimes;
                var exactOk = t3 != null && t3.Length == 3 && NearValue(t3[0], 6.0) &&
                              NearValue(t3[1], 6.3) && NearValue(t3[2], 6.7) &&
                              NearValue(CueTiming.WordTime(exact, 2), 6.7);

                var plain = track.Lines[4];
                var plainShare = CueTiming.SyllableWeight("plain") /
                                 (CueTiming.SyllableWeight("plain") + CueTiming.SyllableWeight("line") +
                                  CueTiming.SyllableWeight("here"));
                var lineOk = plain.WordTimes == null &&
                             NearValue(CueTiming.WordTime(plain, 1),
                                 plain.Start + plain.CueSpan * plainShare);
                ok = firstOk && cuesOk && groupOk && middleOk && exactOk && lineOk;
                detail = "shared tag fills: " + firstOk + ", cues distinct: " + cuesOk +
                         ", multi-word group: " + groupOk + ", bounded middle group: " + middleOk +
                         ", exact tags unchanged: " + exactOk + ", line timing unchanged: " + lineOk;
            }

            Record(report, ref failed, "shared word tag estimates stay bounded", ok, detail);
        }

        private static bool NearValue(double actual, double expected)
        {
            return Math.Abs(actual - expected) < 0.01;
        }

        private static void CheckMultipleTimeTags(StringBuilder report, ref int failed, List<Sample> samples)
        {
            const string input =
                "[00:10.00][01:20.00]Chorus line\r\n" +
                "[00:30.00][00:45.00]Second line\r\n";
            var track = LyricFormat.Parse(input, "multi.lrc", 3.4).Finish();
            samples.Add(new Sample { Label = "multiple time tags", Track = track });
            var ok = track.Lines.Count == 4 &&
                     Math.Abs(track.Lines[0].Start - 10.0) < 1e-6 &&
                     Math.Abs(track.Lines[1].Start - 30.0) < 1e-6 &&
                     Math.Abs(track.Lines[2].Start - 45.0) < 1e-6 &&
                     Math.Abs(track.Lines[3].Start - 80.0) < 1e-6 &&
                     track.Lines[0].Text == "Chorus line" &&
                     track.Lines[1].Text == "Second line" &&
                     track.Lines[2].Text == "Second line" &&
                     track.Lines[3].Text == "Chorus line" &&
                     !HasRawCode(track.Lines[0].Text) && !HasRawCode(track.Lines[3].Text);
            Record(report, ref failed, "several time tags on one line",
                ok, ok ? "4 lines at 10, 30, 45, 80 s; text repeats" :
                "lines=" + track.Lines.Count + " starts=" + StartList(track));
        }

        private static void CheckOffsetSign(StringBuilder report, ref int failed, List<Sample> samples)
        {
            var later = LyricFormat.Parse("[offset:+500]\r\n[00:10.00]later line\r\n", "later.lrc", 3.4).Finish();
            var earlier = LyricFormat.Parse("[offset:-250]\r\n[00:10.00]earlier line\r\n", "earlier.lrc", 3.4).Finish();
            samples.Add(new Sample { Label = "offset tag", Track = later });
            var laterStart = later.Lines.Count > 0 ? later.Lines[0].Start : double.NaN;
            var earlierStart = earlier.Lines.Count > 0 ? earlier.Lines[0].Start : double.NaN;
            var ok = later.Lines.Count == 1 && earlier.Lines.Count == 1 &&
                     Math.Abs(laterStart - 10.5) < 1e-6 &&
                     Math.Abs(earlierStart - 9.75) < 1e-6;
            Record(report, ref failed, "LRC offset sign",
                ok, ok ? "+500 ms moves later to 10.50 s; -250 ms moves earlier to 9.75 s" :
                "later=" + laterStart.ToString("0.000", CultureInfo.InvariantCulture) +
                " s earlier=" + earlierStart.ToString("0.000", CultureInfo.InvariantCulture) + " s");
        }

        private static void CheckMetadata(StringBuilder report, ref int failed, List<Sample> samples)
        {
            const string input =
                "[ti:Format Title]\r\n[ar:Format Artist]\r\n[al:Format Album]\r\n" +
                "[by:Format Maker]\r\n[length:03:25]\r\n[re:Format Editor]\r\n[ve:1.2]\r\n" +
                "[unknown:ignored value]\r\n[00:01.00]metadata words\r\n";
            var track = LyricFormat.Parse(input, "metadata.lrc", 3.4).Finish();
            samples.Add(new Sample { Label = "metadata", Track = track });
            var ok = track.Title == "Format Title" &&
                     track.Artist == "Format Artist" &&
                     track.Album == "Format Album" &&
                     Math.Abs(track.LengthSeconds - 205.0) < 1e-6 &&
                     track.Lines.Count == 1 &&
                     track.Lines[0].Text == "metadata words" &&
                     !HasRawCode(track.Lines[0].Text);
            Record(report, ref failed, "metadata tags and unknown tags",
                ok, ok ? "title, artist, album, length 205 s; by/re/unknown ignored" :
                "lines=" + track.Lines.Count + " title='" + track.Title + "' artist='" + track.Artist +
                "' album='" + track.Album + "' length=" + track.LengthSeconds.ToString("0.00", CultureInfo.InvariantCulture));
        }

        private static void CheckEmptyTimedLines(StringBuilder report, ref int failed, List<Sample> samples)
        {
            const string input =
                "[00:01.00]real one\r\n[00:02.00]\r\n[00:03.00]   \r\n[00:04.00]<00:04.00>\r\n" +
                "[00:05.00]real two\r\n";
            var parsed = LyricFormat.Parse(input, "empty-timed.lrc", 3.4).Finish();
            var raw = LrcParser.Parse(input);
            samples.Add(new Sample { Label = "empty timed lines", Track = parsed });
            var ok = parsed.Lines.Count == 2 &&
                     parsed.Lines[0].Text == "real one" &&
                     parsed.Lines[1].Text == "real two" &&
                     raw.Lines.Count == 2;
            Record(report, ref failed, "timed lines with no text",
                ok, ok ? "empty and tag-only timed lines dropped: 2 real lines" :
                "parsed lines=" + parsed.Lines.Count + " raw parser lines=" + raw.Lines.Count);
        }

        private static void CheckUntimedText(StringBuilder report, ref int failed, List<Sample> samples)
        {
            const string input =
                "loose words with no time\r\n[00:10.00]timed lrc line\r\nanother loose line\r\n";
            var track = LyricFormat.Parse(input, "untimed.lrc", 3.4).Finish();
            samples.Add(new Sample { Label = "untimed LRC text", Track = track });
            var ok = track.Lines.Count == 1 &&
                     track.Lines[0].Text == "timed lrc line" &&
                     Math.Abs(track.Lines[0].Start - 10.0) < 1e-6;
            Record(report, ref failed, "text lines with no time in LRC",
                ok, ok ? "untimed text lines ignored: 1 timed line" :
                "lines=" + track.Lines.Count + " first='" + TextAt(track, 0) + "'");
        }

        private static void CheckLrcInlineFormatting(StringBuilder report, ref int failed, List<Sample> samples)
        {
            const string input =
                "[00:01.00]<i>italic</i> <b>bold</b> {\\an8}[00:02.00]safe words\r\n";
            var track = LyricFormat.Parse(input, "inline-format.lrc", 3.4).Finish();
            samples.Add(new Sample { Label = "LRC inline formatting", Track = track });
            var text = TextAt(track, 0);
            var ok = track.Lines.Count == 1 && text == "italic bold safe words" &&
                     !HasRawCode(text) && !ContainsFormattingCode(text);
            Record(report, ref failed, "LRC inline formatting and inline time tag",
                ok, ok ? "plain text 'italic bold safe words'" : "text='" + text + "'");
        }

        private static void CheckSrtFormatting(StringBuilder report, ref int failed, List<Sample> samples)
        {
            const string input =
                "1\r\n00:00:01,000 --> 00:00:03,000\r\n<i>Hello</i> <b>bright</b>\r\n" +
                "<font color=\"#ffcc00\">new day</font> {\\an8}\r\n\r\n" +
                "2\r\n00:00:04,000 --> 00:00:06,000\r\n<font face=\"Arial\">second\r\nline</font>\r\n\r\n" +
                "3\r\n00:00:07,000 --> 00:00:08,000\r\n{\\an8}third line\r\n";
            var track = LyricFormat.Parse(input, "formatted.srt", 3.4).Finish();
            samples.Add(new Sample { Label = "SRT formatting", Track = track });
            var ok = track.Lines.Count == 3 &&
                     track.Lines[0].Text == "Hello bright new day" &&
                     track.Lines[1].Text == "second line" &&
                     track.Lines[2].Text == "third line" &&
                     Math.Abs(track.Lines[0].Start - 1.0) < 1e-6 &&
                     Math.Abs(track.Lines[0].End - 3.0) < 1e-6 &&
                     !HasRawCode(track.Lines[0].Text) && !HasRawCode(track.Lines[1].Text) &&
                     !HasRawCode(track.Lines[2].Text);
            Record(report, ref failed, "SRT formatting tags <i>, <b>, <font>, {\\an8}",
                ok, ok ? "3 plain lines, tags removed" :
                "lines=" + track.Lines.Count + " text0='" + TextAt(track, 0) + "' text1='" + TextAt(track, 1) + "'");
        }

        private static void CheckSrtEmptyAndUntimed(StringBuilder report, ref int failed, List<Sample> samples)
        {
            const string input =
                "1\r\n00:00:01,000 --> 00:00:02,000\r\nreal srt line\r\n\r\n" +
                "loose untimed text\r\n\r\n" +
                "2\r\n00:00:03,000 --> 00:00:04,000\r\n\r\n" +
                "3\r\n00:00:05,000 --> 00:00:06,000\r\nnext srt line\r\n";
            var track = LyricFormat.Parse(input, "blocks.srt", 3.4).Finish();
            samples.Add(new Sample { Label = "SRT empty/untimed", Track = track });
            var ok = track.Lines.Count == 2 &&
                     track.Lines[0].Text == "real srt line" &&
                     track.Lines[1].Text == "next srt line";
            Record(report, ref failed, "SRT empty cue and untimed text",
                ok, ok ? "empty cue and untimed block ignored: 2 lines" :
                "lines=" + track.Lines.Count + " text0='" + TextAt(track, 0) + "' text1='" + TextAt(track, 1) + "'");
        }

        private static void CheckVttFormattingAndLooseText(StringBuilder report, ref int failed, List<Sample> samples)
        {
            const string input =
                "WEBVTT - Format test\r\n\r\n" +
                "NOTE this is a comment\r\nwith no cue\r\n\r\n" +
                "STYLE\r\n::cue { color: lime; }\r\n\r\n" +
                "cue-id\r\n00:00:01.000 --> 00:00:03.000 align:start position:10%\r\n" +
                "<v Singer><i>Hello</i> <b>world</b></v>\r\n{\\an8}<font color=\"#fff\">VTT line</font>\r\n\r\n" +
                "00:00:04.000 --> 00:00:06.000\r\nPlain VTT line\r\n";
            var track = LyricFormat.Parse(input, "formatted.vtt", 3.4).Finish();
            samples.Add(new Sample { Label = "VTT formatting", Track = track });
            var ok = track.Lines.Count == 2 &&
                     track.Lines[0].Text == "Hello world VTT line" &&
                     track.Lines[1].Text == "Plain VTT line" &&
                     Math.Abs(track.Lines[0].Start - 1.0) < 1e-6 &&
                     Math.Abs(track.Lines[0].End - 3.0) < 1e-6 &&
                     !HasRawCode(track.Lines[0].Text) && !HasRawCode(track.Lines[1].Text);
            Record(report, ref failed, "VTT header, settings, NOTE/STYLE, formatting tags",
                ok, ok ? "2 cues, tags and header blocks removed" :
                "lines=" + track.Lines.Count + " text0='" + TextAt(track, 0) + "' text1='" + TextAt(track, 1) + "'");
        }

        private static void CheckPlainTextFormatting(StringBuilder report, ref int failed, List<Sample> samples)
        {
            const string input = "<i>plain</i> <b>words</b> {\\an8} stay clean\r\n";
            var track = LyricFormat.Parse(input, "plain.txt", 3.4).Finish();
            samples.Add(new Sample { Label = "plain text formatting", Track = track });
            var text = TextAt(track, 0);
            var ok = track.Lines.Count == 1 && text == "plain words stay clean" &&
                     !HasRawCode(text) && !ContainsFormattingCode(text);
            Record(report, ref failed, "plain .txt formatting tags",
                ok, ok ? "plain text 'plain words stay clean'" : "text='" + text + "'");
        }

        private static void CheckWordAndHudGuard(StringBuilder report, ref int failed, List<Sample> samples)
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Record(report, ref failed, "raw tag guard on 3D words and HUD", false, "real font missing");
                return;
            }

            var measure = new FontWordMeasure(font, 0.35);
            var cueRules = CueRules.Defaults();
            var bad = new List<string>();
            for (var s = 0; s < samples.Count; s++)
            {
                var sample = samples[s];
                var track = sample.Track;
                if (track == null)
                {
                    continue;
                }

                for (var i = 0; i < track.Lines.Count; i++)
                {
                    var line = track.Lines[i];
                    if (HasRawCode(line.Text) || ContainsFormattingCode(line.Text))
                    {
                        bad.Add(sample.Label + " line text: " + line.Text);
                    }

                    for (var w = 0; w < line.Words.Length; w++)
                    {
                        if (HasRawCode(line.Words[w]) || ContainsFormattingCode(line.Words[w]))
                        {
                            bad.Add(sample.Label + " word: " + line.Words[w]);
                        }
                    }

                    var hud = HudLineLayout.PlanWords(new List<string>(line.Words), measure, 0.35,
                        ViewHeightMetres, 16.0 / 9.0);
                    for (var q = 0; q < hud.Items.Count; q++)
                    {
                        var hudText = hud.Items[q].Text;
                        if (HasRawCode(hudText) || ContainsFormattingCode(hudText))
                        {
                            bad.Add(sample.Label + " HUD: " + hudText);
                        }
                    }

                    var window = track.BuildWindow(i, 1);
                    if (window == null)
                    {
                        continue;
                    }

                    var queue = new WordQueue();
                    queue.Reset(window);
                    while (queue.Remaining > 0)
                    {
                        var count = PhrasePlacement.CueCount(queue.Window, queue.Cursor, track, cueRules);
                        if (count <= 0)
                        {
                            break;
                        }

                        var phrase = PhrasePlacement.Text(queue.Window, queue.Cursor, count);
                        if (HasRawCode(phrase) || ContainsFormattingCode(phrase))
                        {
                            bad.Add(sample.Label + " phrase: " + phrase);
                        }

                        queue.Advance(count);
                    }
                }
            }

            var ok = bad.Count == 0;
            Record(report, ref failed, "no raw tag/timestamp/format code in 3D words or HUD",
                ok, ok ? samples.Count + " parsed tracks checked: words, phrases, HUD quads clean" :
                bad.Count + " leak(s): " + string.Join("; ", bad.ToArray()));
        }

        private static void Record(StringBuilder report, ref int failed, string name, bool pass, string detail)
        {
            if (!pass)
            {
                failed++;
            }

            report.AppendLine((pass ? "PASS" : "FAIL").PadRight(6) + "  " +
                              name.PadRight(40) + "  " + detail);
            Program.Check(pass, "1.99.0: " + name +
                (detail.Length > 0 ? " (" + detail + ")" : string.Empty));
        }

        private static string TextAt(LyricTrack track, int index)
        {
            return track != null && index >= 0 && index < track.Lines.Count
                ? track.Lines[index].Text
                : string.Empty;
        }

        private static string StartList(LyricTrack track)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < track.Lines.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }

                sb.Append(track.Lines[i].Start.ToString("0.00", CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        private static bool HasRawCode(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            if (text.IndexOf('<') >= 0 || text.IndexOf('>') >= 0 ||
                text.IndexOf('{') >= 0 || text.IndexOf('}') >= 0 ||
                text.IndexOf('[') >= 0 || text.IndexOf(']') >= 0 ||
                text.IndexOf("-->", StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] != ':')
                {
                    continue;
                }

                var digitBefore = i > 0 && char.IsDigit(text[i - 1]);
                var digitAfter = i + 1 < text.Length && char.IsDigit(text[i + 1]);
                if (digitBefore && digitAfter)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsFormattingCode(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var lower = text.ToLowerInvariant();
            return lower.IndexOf("an8", StringComparison.Ordinal) >= 0 ||
                   lower.IndexOf("font color", StringComparison.Ordinal) >= 0 ||
                   lower.IndexOf("&amp;", StringComparison.Ordinal) >= 0 ||
                   lower.IndexOf("&lt;", StringComparison.Ordinal) >= 0 ||
                   lower.IndexOf("&gt;", StringComparison.Ordinal) >= 0 ||
                   lower.IndexOf("&quot;", StringComparison.Ordinal) >= 0 ||
                   lower.IndexOf("&apos;", StringComparison.Ordinal) >= 0 ||
                   lower.IndexOf("&nbsp;", StringComparison.Ordinal) >= 0 ||
                   lower.IndexOf("&#", StringComparison.Ordinal) >= 0 ||
                   lower.IndexOf("offset:", StringComparison.Ordinal) >= 0 ||
                   lower.IndexOf("length:", StringComparison.Ordinal) >= 0;
        }
    }
}
