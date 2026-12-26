using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    internal static class OsdRowCapCheck
    {
        public static void Run()
        {
            Program.Section("on-screen line long line keeps its tail (1.161.54)");

            var words = new List<WordToken>(7);
            string[] ws = { "one", "two", "three", "four", "five", "six", "seven" };
            for (var i = 0; i < ws.Length; i++)
            {
                words.Add(new WordToken(ws[i], 0, i));
            }

            var measure = new FixedWidthMeasure(0.1, 0.02);
            var cap4 = new SurfaceCapacity(0.7, 0.05 * 4, 0.05, 4);
            var page4 = SurfaceFitter.Fit(words, 0, cap4, measure);
            Program.Check(page4.WordCount < ws.Length,
                "with the old 4-row cap a 7-word line loses its tail (showed " + page4.WordCount +
                " of " + ws.Length + " words)");

            var osd = Read("src", "LiftoffLyrics", "OsdView.cs");
            var fixedCap = osd.Contains("new SurfaceCapacity(_width, _rowHeight * 8f, _rowHeight, 8)");
            var cap8 = new SurfaceCapacity(0.7, 0.05 * 8, 0.05, 8);
            var page8 = SurfaceFitter.Fit(words, 0, cap8, measure);
            Program.Check(fixedCap && page8.WordCount == ws.Length,
                "on-screen line: the 8-row cap keeps every word of a long line (showed " +
                page8.WordCount + " of " + ws.Length + " words)");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path)
                ? File.ReadAllText(path).Replace("\r\n", "\n")
                : string.Empty;
        }
    }
}