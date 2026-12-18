using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.106.0 non-word line checks: instrumental markers, song symbols, dashes,
    /// bracketed labels, repeat counts, lone punctuation and blank lines are dropped
    /// at load time in LRC, SRT, VTT and plain text. Their time stays in the gap:
    /// the previous line is not cut short and the next line keeps its start time.
    /// A line with one real word next to symbols still shows.
    /// </summary>
    internal static class NonWordLinesCheck
    {
        private const double Tolerance = 1e-6;

        public static void Run()
        {
            Program.Section("1.106.0 non-word lines: markers, symbols, labels and gap folding");

            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.106.0 non-word line report");
            report.AppendLine("Cases: song symbols, instrumental markers, dashes, repeat counts,");
            report.AppendLine("lone punctuation, blank lines, timed labels, mixed real words, gap fold,");
            report.AppendLine("SRT, VTT and plain text.");
            report.AppendLine();
            report.AppendLine("Result  Case                                  Detail");
            report.AppendLine("------  ------------------------------------  ------------------------------------------");

            var failed = 0;
            CheckLrcMarker(report, ref failed, "only note symbol \u266A", "\u266A");
            CheckLrcMarker(report, ref failed, "only beamed notes \u266B", "\u266B");
            CheckLrcMarker(report, ref failed, "only ellipsis ...", "...");
            CheckLrcMarker(report, ref failed, "only dash -", "-");
            CheckLrcMarker(report, ref failed, "only double dash --", "--");
            CheckLrcMarker(report, ref failed, "only em dash", "\u2014");
            CheckLrcMarker(report, ref failed, "only en dash", "\u2013");
            CheckLrcMarker(report, ref failed, "bracketed [Instrumental]", "[Instrumental]");
            CheckLrcMarker(report, ref failed, "parenthesised (Instrumental)", "(Instrumental)");
            CheckLrcMarker(report, ref failed, "repeat count (x2)", "(x2)");
            CheckLrcMarker(report, ref failed, "repeat count (2x)", "(2x)");
            CheckLrcMarker(report, ref failed, "repeat count (\u00D74)", "(\u00D74)");
            CheckLrcMarker(report, ref failed, "lone punctuation ?", "?");
            CheckLrcMarker(report, ref failed, "lone punctuation !", "!");
            CheckLrcMarker(report, ref failed, "line of spaces only", "     ");
            CheckLrcMarker(report, ref failed, "timed label [Chorus]", "[Chorus]");
            CheckLrcMarker(report, ref failed, "timed label [Verse 2]", "[Verse 2]");
            CheckMultiTimeMarker(report, ref failed);
            CheckMixedRealWords(report, ref failed);
            CheckSungLabel(report, ref failed);
            CheckSrtMarkers(report, ref failed);
            CheckVttMarkers(report, ref failed);
            CheckPlainTextMarkers(report, ref failed);
            CheckNoMarkerOutput(report, ref failed);

            var reportPath = Path.Combine("testout", "non-word-lines.txt");
            Directory.CreateDirectory("testout");
            var clean = failed == 0;
            report.AppendLine();
            report.AppendLine("Cases failed: " + failed.ToString(CultureInfo.InvariantCulture));
            report.AppendLine("Result: " + (clean ? "PASS" : "FAIL"));
            File.WriteAllText(reportPath, report.ToString());
            Program.Check(clean && File.Exists(reportPath) &&
                          report.ToString().Contains("Liftoff Lyrics 1.106.0 non-word line report") &&
                          report.ToString().Contains("Result: PASS"),
                "the non-word line report is written to testout/non-word-lines.txt");
            Program.Note("non-word line check: " + failed + " failed case(s)");
        }

        private static void CheckLrcMarker(StringBuilder report, ref int failed, string name, string marker)
        {
            var input =
                "[00:01.00]real line one\r\n" +
                "[00:02.00]" + marker + "\r\n" +
                "[00:05.00]real line two\r\n";
            var track = LyricFormat.Parse(input, "marker.lrc", 3.4).Finish();
            var raw = LrcParser.Parse(input);
            var ok = LyricLineFilter.HasRealWords(marker) == false &&
                     track.Lines.Count == 2 &&
                     raw.Lines.Count == 2 &&
                     track.Lines[0].Text == "real line one" &&
                     track.Lines[1].Text == "real line two" &&
                     Near(track.Lines[0].Start, 1.0) &&
                     Near(track.Lines[1].Start, 5.0) &&
                     Near(track.Lines[0].End, 5.0) &&
                     track.Lines[0].CueEnd > 2.0 &&
                     track.Lines[0].Words.Length == 3 &&
                     track.Lines[1].Words.Length == 3 &&
                     track.BuildWindow(0, 2).Count == 6;
            var detail = ok
                ? "dropped; 2 lines, prev end 5.00 s, cue end " +
                  track.Lines[0].CueEnd.ToString("0.000", CultureInfo.InvariantCulture) +
                  " s, next start 5.00 s"
                : "lines=" + track.Lines.Count + " raw=" + raw.Lines.Count +
                  " starts=" + StartList(track) +
                  " end0=" + NumberAt(track, 0, true) +
                  " cue0=" + NumberAt(track, 0, false);
            Record(report, ref failed, name, ok, detail);
        }

        private static void CheckMultiTimeMarker(StringBuilder report, ref int failed)
        {
            const string input =
                "[00:01.00]real line one\r\n" +
                "[00:02.00][00:08.00]\u266B\r\n" +
                "[00:05.00]real line two\r\n";
            var track = LyricFormat.Parse(input, "multi-marker.lrc", 3.4).Finish();
            var ok = track.Lines.Count == 2 &&
                     Near(track.Lines[0].Start, 1.0) &&
                     Near(track.Lines[1].Start, 5.0) &&
                     Near(track.Lines[0].End, 5.0) &&
                     track.Lines[0].CueEnd > 2.0 &&
                     track.Lines[1].Text == "real line two";
            Record(report, ref failed, "multi-time marker drops all times",
                ok, ok ? "both marker times dropped; 2 lines at 1 and 5 s" :
                "lines=" + track.Lines.Count + " starts=" + StartList(track) +
                " end0=" + NumberAt(track, 0, true));
        }

        private static void CheckMixedRealWords(StringBuilder report, ref int failed)
        {
            const string input =
                "[00:01.00]real line one\r\n" +
                "[00:03.00]\u266A Hello \u266A\r\n" +
                "[00:05.00]... wait ...\r\n" +
                "[00:07.00]real line two\r\n";
            var track = LyricFormat.Parse(input, "mixed.lrc", 3.4).Finish();
            var hello = track.Lines.Count == 4 && track.Lines[1].Text == "\u266A Hello \u266A" &&
                        Contains(track.Lines[1].Words, "Hello") &&
                        LyricLineFilter.HasRealWords(track.Lines[1].Text);
            var wait = track.Lines.Count == 4 && track.Lines[2].Text == "... wait ..." &&
                       Contains(track.Lines[2].Words, "wait") &&
                       LyricLineFilter.HasRealWords(track.Lines[2].Text);
            var ok = hello && wait &&
                     Near(track.Lines[1].Start, 3.0) &&
                     Near(track.Lines[2].Start, 5.0);
            Record(report, ref failed, "one real word next to symbols shows",
                ok, ok ? "lines '\u266A Hello \u266A' and '... wait ...' kept at 3 and 5 s" :
                "lines=" + track.Lines.Count + " text1='" + TextAt(track, 1) +
                "' text2='" + TextAt(track, 2) + "'");
        }

        private static void CheckSungLabel(StringBuilder report, ref int failed)
        {
            const string input =
                "[00:01.00]real line one\r\n" +
                "[00:02.00][Chorus] sing it now\r\n" +
                "[00:05.00]sing the chorus\r\n";
            var track = LyricFormat.Parse(input, "sung-label.lrc", 3.4).Finish();
            var ok = track.Lines.Count == 3 &&
                     track.Lines[0].Text == "real line one" &&
                     track.Lines[1].Text == "sing it now" &&
                     Near(track.Lines[1].Start, 2.0) &&
                     track.Lines[2].Text == "sing the chorus" &&
                     Near(track.Lines[2].Start, 5.0);
            Record(report, ref failed, "label with sung words keeps the words",
                ok, ok ? "'[Chorus] sing it now' -> 'sing it now'; 'sing the chorus' kept" :
                "lines=" + track.Lines.Count + " text1='" + TextAt(track, 1) +
                "' text2='" + TextAt(track, 2) + "'");
        }

        private static void CheckSrtMarkers(StringBuilder report, ref int failed)
        {
            const string input =
                "1\r\n00:00:01,000 --> 00:00:03,000\r\nreal srt one\r\n\r\n" +
                "2\r\n00:00:03,000 --> 00:00:04,500\r\n\u266A\r\n\r\n" +
                "3\r\n00:00:04,500 --> 00:00:06,000\r\n[Instrumental]\r\n\r\n" +
                "4\r\n00:00:06,000 --> 00:00:07,000\r\n(x2)\r\n\r\n" +
                "5\r\n00:00:07,000 --> 00:00:07,500\r\n...\r\n\r\n" +
                "6\r\n00:00:08,000 --> 00:00:10,000\r\nreal srt two\r\n";
            var track = LyricFormat.Parse(input, "markers.srt", 3.4).Finish();
            var ok = track.Lines.Count == 2 &&
                     track.Lines[0].Text == "real srt one" &&
                     track.Lines[1].Text == "real srt two" &&
                     Near(track.Lines[0].Start, 1.0) &&
                     Near(track.Lines[0].End, 3.0) &&
                     Near(track.Lines[1].Start, 8.0) &&
                     Near(track.Lines[1].End, 10.0);
            Record(report, ref failed, "SRT marker cues dropped",
                ok, ok ? "4 marker cues dropped; real cues keep 1-3 s and 8-10 s" :
                "lines=" + track.Lines.Count + " starts=" + StartList(track));
        }

        private static void CheckVttMarkers(StringBuilder report, ref int failed)
        {
            const string input =
                "WEBVTT\r\n\r\n" +
                "00:00:01.000 --> 00:00:03.000\r\nreal vtt one\r\n\r\n" +
                "00:00:03.000 --> 00:00:04.000\r\n\u266B\r\n\r\n" +
                "00:00:04.000 --> 00:00:05.000\r\n(2x)\r\n\r\n" +
                "00:00:05.000 --> 00:00:06.000\r\n\u2014\r\n\r\n" +
                "00:00:07.000 --> 00:00:09.000\r\nreal vtt two\r\n";
            var track = LyricFormat.Parse(input, "markers.vtt", 3.4).Finish();
            var ok = track.Lines.Count == 2 &&
                     track.Lines[0].Text == "real vtt one" &&
                     track.Lines[1].Text == "real vtt two" &&
                     Near(track.Lines[0].Start, 1.0) &&
                     Near(track.Lines[0].End, 3.0) &&
                     Near(track.Lines[1].Start, 7.0) &&
                     Near(track.Lines[1].End, 9.0);
            Record(report, ref failed, "VTT marker cues dropped",
                ok, ok ? "3 marker cues dropped; real cues keep 1-3 s and 7-9 s" :
                "lines=" + track.Lines.Count + " starts=" + StartList(track));
        }

        private static void CheckPlainTextMarkers(StringBuilder report, ref int failed)
        {
            const string input =
                "real plain one\r\n\u266A\r\n\u266B\r\n...\r\n[Instrumental]\r\n(x2)\r\n?\r\n   \r\n" +
                "real plain two\r\n";
            var track = LyricFormat.Parse(input, "markers.txt", 3.4).Finish();
            var ok = track.Lines.Count == 2 &&
                     track.Lines[0].Text == "real plain one" &&
                     track.Lines[1].Text == "real plain two" &&
                     Near(track.Lines[0].Start, 0.0) &&
                     Near(track.Lines[1].Start, 3.4);
            Record(report, ref failed, "plain text marker lines dropped",
                ok, ok ? "2 real lines only; markers do not take a time slot" :
                "lines=" + track.Lines.Count + " starts=" + StartList(track));
        }

        private static void CheckNoMarkerOutput(StringBuilder report, ref int failed)
        {
            const string input =
                "[00:01.00]one real line\r\n" +
                "[00:02.00]\u266A\r\n" +
                "[00:03.00](x2)\r\n" +
                "[00:04.00]...\r\n" +
                "[00:05.00]two real line\r\n";
            var track = LyricFormat.Parse(input, "guard.lrc", 3.4).Finish();
            var words = new List<string>();
            for (var i = 0; i < track.Lines.Count; i++)
            {
                for (var w = 0; w < track.Lines[i].Words.Length; w++)
                {
                    words.Add(track.Lines[i].Words[w]);
                }
            }

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            var hudWords = 0;
            if (font != null)
            {
                var measure = new FontWordMeasure(font, 0.35);
                var viewHeight = 2.0 * HudDockRules.DistanceMetres * 0.5773502691896257;
                var plan = HudLineLayout.PlanWords(words, measure, 0.35, viewHeight, 16.0 / 9.0);
                hudWords = plan.Items.Count;
            }

            var window = track.BuildWindow(0, track.Lines.Count);
            var ok = track.Lines.Count == 2 &&
                     words.Count == 6 &&
                     window.Count == 6 &&
                     hudWords == 6;
            var bad = new List<string>();
            for (var i = 0; i < words.Count; i++)
            {
                if (!LyricLineFilter.HasRealWords(words[i]))
                {
                    bad.Add(words[i]);
                }
            }

            ok = ok && bad.Count == 0;
            Record(report, ref failed, "no marker in 3D words, HUD or phrase words",
                ok, ok ? "6 real words only; 0 marker words in track, window or HUD" :
                "lines=" + track.Lines.Count + " words=" + words.Count +
                " hud=" + hudWords + " bad=" + string.Join(",", bad.ToArray()));
        }

        private static void Record(StringBuilder report, ref int failed, string name, bool pass, string detail)
        {
            if (!pass)
            {
                failed++;
            }

            report.AppendLine((pass ? "PASS" : "FAIL").PadRight(6) + "  " +
                              name.PadRight(38) + "  " + detail);
            Program.Check(pass, "1.106.0: " + name +
                (detail.Length > 0 ? " (" + detail + ")" : string.Empty));
        }

        private static bool Near(double actual, double expected)
        {
            return Math.Abs(actual - expected) <= Tolerance;
        }

        private static bool Contains(string[] values, string wanted)
        {
            for (var i = 0; i < values.Length; i++)
            {
                if (string.Equals(values[i], wanted, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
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

        private static string NumberAt(LyricTrack track, int index, bool end)
        {
            if (track == null || index < 0 || index >= track.Lines.Count)
            {
                return "none";
            }

            var value = end ? track.Lines[index].End : track.Lines[index].CueEnd;
            return value.ToString("0.000", CultureInfo.InvariantCulture);
        }
    }
}
