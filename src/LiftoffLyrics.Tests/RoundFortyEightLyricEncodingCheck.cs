using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.73 round 48: the encoding of the lyric file.
    /// ReadTextWithLatin1Fallback fell back to Latin-1 for the whole file when strict
    /// UTF-8 failed. Latin-1 leaves bytes 0x80 to 0x9F as control characters, so a plain
    /// ANSI (Windows-1252) lyric file with a curly quote or an en dash showed control
    /// characters instead of the punctuation. The same whole-file fallback turned the
    /// valid UTF-8 lines of a file with one broken byte into double-encoded letters
    /// ("cafÃ©"), so lines that could be read were garbled. The fallback now decodes each
    /// line with strict UTF-8 when that line is valid, and with Windows-1252 when it is
    /// not, so good lines stay clean and the timings never change.
    /// </summary>
    internal static class RoundFortyEightLyricEncodingCheck
    {
        private const string ReferenceText =
            "[00:01.00]caf\u00e9 \u00fcber\r\n" +
            "[00:03.50]don\u2019t stop \u2013 now\r\n" +
            "[00:06.25]\u6771\u4eac \u3055\u304f\u3089\r\n" +
            "[00:09.00]smile \U0001F600 line\r\n";

        public static void Run()
        {
            Program.Section("round 48 lyric file encoding (1.161.73)");

            var folder = Path.Combine("testout", "round48-encoding");
            Directory.CreateDirectory(folder);

            // Reference: the same words saved as UTF-8 with a BOM.
            var reference = Write(folder, "reference-bom.lrc",
                new UTF8Encoding(true).GetBytes(ReferenceText));
            var expected = Load(folder, reference);

            // 1. UTF-8 without a BOM: accented letters, a non-Latin word and an emoji.
            var noBom = Write(folder, "utf8-nobom.lrc",
                new UTF8Encoding(false).GetBytes(ReferenceText));
            var noBomTrack = Load(folder, noBom);
            Program.Check(Matches(noBomTrack, expected),
                "a UTF-8 file without a BOM keeps the same cues, times and words, including a non-Latin word and an emoji");

            // 2. UTF-16 little endian and big endian, both with a BOM.
            var leBytes = new List<byte> { 0xFF, 0xFE };
            leBytes.AddRange(Encoding.Unicode.GetBytes(ReferenceText));
            var beBytes = new List<byte> { 0xFE, 0xFF };
            beBytes.AddRange(Encoding.BigEndianUnicode.GetBytes(ReferenceText));
            var le = Write(folder, "utf16-le.lrc", leBytes.ToArray());
            var be = Write(folder, "utf16-be.lrc", beBytes.ToArray());
            Program.Check(Matches(Load(folder, le), expected) &&
                          Matches(Load(folder, be), expected),
                "UTF-16 little endian and big endian files with a BOM keep the same cues, times and words");

            // 3. Plain ANSI (Windows-1252): 0xE9 e-acute, 0xFC u-umlaut, 0x92 curly
            //    apostrophe, 0x96 en dash, 0x93 and 0x94 curly double quotes.
            var ansiText =
                "[00:01.00]caf\u00e9 \u00fcber\r\n" +
                "[00:03.50]don\u2019t stop \u2013 now\r\n" +
                "[00:06.25]\u201cnow\u201d it\u2019s fine\r\n" +
                "[00:09.00]last line\r\n";
            var ansiBytes = new List<byte>();
            foreach (var ch in ansiText)
            {
                if (ch == '\u00e9') ansiBytes.Add(0xE9);
                else if (ch == '\u00fc') ansiBytes.Add(0xFC);
                else if (ch == '\u2019') ansiBytes.Add(0x92);
                else if (ch == '\u2013') ansiBytes.Add(0x96);
                else if (ch == '\u201c') ansiBytes.Add(0x93);
                else if (ch == '\u201d') ansiBytes.Add(0x94);
                else ansiBytes.Add((byte)ch);
            }

            var ansi = Write(folder, "ansi-1252.lrc", ansiBytes.ToArray());
            var ansiTrack = Load(folder, ansi);
            var ansiOk = ansiTrack != null && ansiTrack.Count == 4 &&
                         ansiTrack.Lines[0].Text == "caf\u00e9 \u00fcber" &&
                         ansiTrack.Lines[1].Text == "don\u2019t stop \u2013 now" &&
                         ansiTrack.Lines[2].Text == "\u201cnow\u201d it\u2019s fine" &&
                         ansiTrack.Lines[3].Text == "last line";
            Program.Check(ansiOk,
                "a plain ANSI Windows-1252 file shows its accents, curly quote, curly double quotes and en dash as the right words");

            // 4. A file with good UTF-8 lines and one broken byte on one line. The good
            //    lines must stay clean, and the broken byte must not lose that line's
            //    timing or the lines after it.
            var mixedBytes = new List<byte>();
            mixedBytes.AddRange(new UTF8Encoding(false).GetBytes(
                "[00:01.00]caf\u00e9 \u00fcber\r\n"));
            mixedBytes.AddRange(new UTF8Encoding(false).GetBytes("[00:03.50]br"));
            mixedBytes.Add(0xFF);
            mixedBytes.AddRange(new UTF8Encoding(false).GetBytes("oken\r\n"));
            mixedBytes.AddRange(new UTF8Encoding(false).GetBytes(
                "[00:06.25]\u6771\u4eac \u3055\u304f\u3089\r\n"));
            mixedBytes.AddRange(new UTF8Encoding(false).GetBytes(
                "[00:09.00]smile \U0001F600 line\r\n"));
            var mixed = Write(folder, "mixed-broken.lrc", mixedBytes.ToArray());
            var mixedTrack = Load(folder, mixed);
            var mixedOk = mixedTrack != null && mixedTrack.Count == 4 &&
                          SameTimes(mixedTrack, expected) &&
                          mixedTrack.Lines[0].Text == "caf\u00e9 \u00fcber" &&
                          mixedTrack.Lines[1].Text.IndexOf("br", StringComparison.Ordinal) == 0 &&
                          mixedTrack.Lines[1].Text.EndsWith("oken", StringComparison.Ordinal) &&
                          mixedTrack.Lines[2].Text == "\u6771\u4eac \u3055\u304f\u3089" &&
                          mixedTrack.Lines[3].Text == "smile \U0001F600 line";
            Program.Check(mixedOk,
                "one broken byte on a line keeps that line's timing and the following lines, and the good UTF-8 lines stay clean");

            // 5. The guess: when the file is not UTF-8, a known ANSI accent letter and
            //    punctuation must not come out as control characters or double-encoded text.
            var hasBadChars = false;
            if (ansiTrack != null)
            {
                for (var i = 0; i < ansiTrack.Lines.Count; i++)
                {
                    var text = ansiTrack.Lines[i].Text;
                    for (var j = 0; j < text.Length; j++)
                    {
                        var ch = text[j];
                        if (ch < ' ' || (ch >= '\u007f' && ch <= '\u009f') || ch == '\uFFFD')
                        {
                            hasBadChars = true;
                        }
                    }
                }
            }

            Program.Check(ansiTrack != null && !hasBadChars &&
                          mixedTrack != null && mixedTrack.Lines[0].Text.IndexOf('\u00c3') < 0,
                "the encoding guess keeps clean words: no control characters, no replacement boxes and no double-encoded letters");
        }

        private static string Write(string folder, string name, byte[] bytes)
        {
            var path = Path.Combine(folder, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static LyricTrack Load(string folder, string path)
        {
            var library = new LyricLibrary(folder);
            return library.Load(path, 3.4);
        }

        private static bool Matches(LyricTrack actual, LyricTrack expected)
        {
            if (actual == null || expected == null || actual.Count != expected.Count)
            {
                return false;
            }

            for (var i = 0; i < expected.Count; i++)
            {
                if (actual.Lines[i].Text != expected.Lines[i].Text ||
                    Math.Abs(actual.Lines[i].Start - expected.Lines[i].Start) > 1e-6)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool SameTimes(LyricTrack actual, LyricTrack expected)
        {
            if (actual == null || expected == null || actual.Count != expected.Count)
            {
                return false;
            }

            for (var i = 0; i < expected.Count; i++)
            {
                if (Math.Abs(actual.Lines[i].Start - expected.Lines[i].Start) > 1e-6)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
