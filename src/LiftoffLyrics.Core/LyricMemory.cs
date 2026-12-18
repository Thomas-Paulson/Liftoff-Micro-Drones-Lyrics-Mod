using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// A flat estimate of the bytes held by parsed lyric sets: strings, line objects, word
    /// string arrays and list storage. It counts what the mod keeps, not the song file on disk.
    /// </summary>
    public static class LyricMemory
    {
        private const long ObjectBytes = 72;
        private const long ListBytes = 32;
        private const long StringHeaderBytes = 26;

        public static long EstimateBytes(LyricTrack track)
        {
            if (track == null)
            {
                return 0;
            }

            long bytes = ObjectBytes * 2;
            bytes += StringBytes(track.Title);
            bytes += StringBytes(track.Artist);
            bytes += StringBytes(track.Album);
            bytes += StringBytes(track.SourceName);
            bytes += StringBytes(track.SourceId);
            bytes += StringBytes(track.SourcePath);
            bytes += ListBytes + (long)track.Lines.Capacity * 8;
            for (var i = 0; i < track.Lines.Count; i++)
            {
                var line = track.Lines[i];
                bytes += ObjectBytes + StringBytes(line.Text);
                if (line.Words == null)
                {
                    continue;
                }

                bytes += 24 + (long)line.Words.Length * 8;
                for (var w = 0; w < line.Words.Length; w++)
                {
                    bytes += StringBytes(line.Words[w]);
                }
            }

            return bytes;
        }

        /// <summary>Total bytes for a set of tracks, counting the same track object once.</summary>
        public static long EstimateBytes(IEnumerable<LyricTrack> tracks, out int sets)
        {
            long bytes = 0;
            sets = 0;
            if (tracks == null)
            {
                return 0;
            }

            var seen = new HashSet<LyricTrack>();
            foreach (var track in tracks)
            {
                if (track == null || !seen.Add(track))
                {
                    continue;
                }

                bytes += EstimateBytes(track);
                sets++;
            }

            return bytes;
        }

        private static long StringBytes(string text)
        {
            return text == null ? 0 : StringHeaderBytes + 2L * text.Length;
        }
    }
}
