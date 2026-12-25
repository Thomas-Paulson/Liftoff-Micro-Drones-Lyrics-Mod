using System;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.43 check for a UTF-8 BOM followed by leading spaces before a time tag.
    /// The parsers ran Trim() before TrimStart('\uFEFF'); Trim stops at the BOM, so the
    /// spaces after it stayed and the line no longer began with '['. The first line and its
    /// metadata were skipped as "no time stamp", and a file with only that timed line was
    /// loaded as plain lines starting at 0 s. BOM removal now runs first.
    /// </summary>
    internal static class RoundTenBomIndentCheck
    {
        public static void Run()
        {
            Program.Section("BOM and leading spaces before a time tag (1.161.43)");
            const string input =
                "\uFEFF   [ti:Bom Indent Song]\r\n" +
                "   [00:01.00]  first line  \r\n" +
                "\uFEFF  [00:02.00]  second line  \r\n" +
                "[00:03.00]third line\r\n";
            var track = LyricFormat.Parse(input, "bom-indent.lrc", 3.4);
            var titleOk = track.Title == "Bom Indent Song";
            var linesOk = track.Count == 3 &&
                          track.Lines[0].Text == "first line" &&
                          track.Lines[1].Text == "second line" &&
                          track.Lines[2].Text == "third line" &&
                          Math.Abs(track.Lines[0].Start - 1.0) < 1e-6 &&
                          Math.Abs(track.Lines[1].Start - 2.0) < 1e-6 &&
                          Math.Abs(track.Lines[2].Start - 3.0) < 1e-6;

            const string only = "\uFEFF   [00:01.00]only timed line\r\n";
            var single = LyricFormat.Parse(only, "bom-indent-only.lrc", 3.4);
            var detected = LrcParser.LooksLikeLrc(only);
            var singleOk = single.Count == 1 && !single.LoadedAsPlain &&
                           Math.Abs(single.Lines[0].Start - 1.0) < 1e-6 &&
                           single.Lines[0].Text == "only timed line";

            var ok = titleOk && linesOk && track.SkippedLines == 0 && !track.LoadedAsPlain &&
                     detected && singleOk;
            var detail = "title '" + track.Title + "', lines " + track.Count;
            if (track.Count > 0)
            {
                detail += " starting " + track.Lines[0].Start.ToString("0.###") + ", " +
                          track.Lines[track.Count - 1].Start.ToString("0.###");
            }

            detail += ", skipped " + track.SkippedLines + ", only-timed lines " + single.Count +
                      " start " + (single.Count > 0 ? single.Lines[0].Start.ToString("0.###") : "none") +
                      " as plain " + single.LoadedAsPlain + ", LooksLikeLrc " + detected;
            Program.Check(ok,
                "a BOM followed by leading spaces keeps the metadata and every timed line with its start time, " +
                "and a BOM file with only that timed line is detected as LRC, not plain lines at 0 s (" + detail + ")");
        }
    }
}
