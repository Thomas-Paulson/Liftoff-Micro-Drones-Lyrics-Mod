using System;

namespace LiftoffLyrics.Core
{
    public sealed partial class EmphasisSource
    {
        public static EmphasisSource FromTrack(LyricTrack track, string lyricPath)
        {
            var source = new EmphasisSource();
            source.LyricPath = lyricPath ?? string.Empty;
            if (track == null)
            {
                return source;
            }

            source.Artist = track.Artist ?? string.Empty;
            source.Title = track.Title ?? string.Empty;
            source.Song = BuildSongName(source.Artist, source.Title, lyricPath);
            if (track.Lines == null)
            {
                return source;
            }

            for (var l = 0; l < track.Lines.Count; l++)
            {
                var line = track.Lines[l];
                var words = line != null && line.Words != null ? line.Words : new string[0];
                var row = new EmphasisSourceLine
                {
                    Words = words,
                    Times = new double[words.Length],
                    Start = line != null ? line.Start : 0.0
                };
                for (var w = 0; w < words.Length; w++)
                {
                    var time = line != null && line.WordTimes != null && w < line.WordTimes.Length
                        ? line.WordTimes[w]
                        : (line != null ? line.Start : 0.0);
                    row.Times[w] = double.IsNaN(time) || double.IsInfinity(time) || time < 0.0
                        ? (line != null ? line.Start : 0.0)
                        : time;
                }

                source.Lines.Add(row);
            }

            return source;
        }
    }

    public static partial class EmphasisAi
    {
        public static bool MakeMarksForTrack(LyricTrack track, string lyricPath, out string message)
        {
            message = string.Empty;
            var source = EmphasisSource.FromTrack(track, lyricPath);
            if (source.TotalWords == 0)
            {
                message = "Make AI marks: no words in the lyric file; rule-based emphasis is used.";
                return false;
            }

            return MakeMarks(source, out message);
        }
    }
}
