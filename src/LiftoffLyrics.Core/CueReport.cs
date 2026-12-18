using System;

namespace LiftoffLyrics.Core
{
    /// <summary>One line about the cue that is up now, for the first-run report.</summary>
    public static class CueReport
    {
        public static string Line(LyricTrack track, double songTime, CueRules rules)
        {
            if (track == null || track.Count == 0)
            {
                return "no lyric line yet";
            }

            var index = track.IndexAt(songTime);
            if (index < 0)
            {
                return "before the first line, " + track.Count + " line(s) ready";
            }

            var tokens = track.BuildWindow(index, 1);
            var sheet = CueSheet.Build(tokens, 0, tokens.Count, track, rules);
            if (sheet.IsEmpty)
            {
                return "line " + (index + 1) + " of " + track.Count;
            }

            var shown = sheet.CuesAt(songTime);
            var current = Math.Min(sheet.Count, Math.Max(1, shown));
            var time = sheet.Times[current - 1];
            return "line " + (index + 1) + " of " + track.Count + ", cue " + current + " of " +
                   sheet.Count + " at " + time.ToString("0.00",
                       System.Globalization.CultureInfo.InvariantCulture) + " s";
        }
    }
}
