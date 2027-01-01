using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.85 round 43: prediction state at the end of a song with no next track.
    /// The conductor clears the title and artist when a song ends. SpotMemory and
    /// SongLookMemory both stop on that empty song, but PredictionRuntime.Update did not:
    /// it turned the empty song into the "unknown song" key, saved and forgot the finished
    /// song, loaded a fresh unknown-song cache, logged a new "Prediction: map ..." line at
    /// song end, then sampled the flight and wrote cells for the gap into that cache file.
    /// It now returns at once on an empty song and only clears the ghost.
    /// </summary>
    internal static class RoundFortyThreeEndPredictionCheck
    {
        public static void Run()
        {
            Program.Section("round 43 song end keeps prediction quiet until the next song (1.161.85)");
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var predictor = Norm(Read("src", "LiftoffLyrics", "PredictionRuntime.cs"));
            var spots = Norm(Read("src", "LiftoffLyrics.Core", "SpotMemory.cs"));
            var looks = Norm(Read("src", "LiftoffLyrics.Core", "SongLookMemory.cs"));
            var conductor = Norm(Read("src", "LiftoffLyrics.Core", "LyricConductor.cs"));

            // The ended song leaves the conductor with no title and no artist. The cache
            // key rule then names that empty song "unknown song" and the store builds a
            // real file path for it, so unguarded prediction work makes a real cache file.
            var keys = new SongKeyCache();
            var emptyKey = keys.Key(string.Empty, string.Empty);
            var folder = Path.Combine(Path.GetTempPath(), "ll-round43-end-predict-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var engine = new PredictionEngine();
            engine.Configure(true, 0.60, folder);
            engine.Open(emptyKey, "Test Map");
            var path = engine.FilePath;
            var sampled = engine.Sample(0.0, new Vec3(0.5, 1.7, 0.5), new Vec3(0, 0, 1), Vec3.Up);
            sampled = engine.Sample(0.6, new Vec3(1.2, 1.7, 0.5), new Vec3(0, 0, 1), Vec3.Up) || sampled;
            engine.Save();
            try
            {
                Program.Check(emptyKey == "unknown song" && path.EndsWith(".pred", StringComparison.OrdinalIgnoreCase),
                    "an empty song turns into the 'unknown song' cache key with a real cache file path (" +
                    emptyKey + ", " + Path.GetFileName(path) + ")");
            }
            finally
            {
                try
                {
                    if (Directory.Exists(folder))
                    {
                        Directory.Delete(folder, true);
                    }
                }
                catch (Exception)
                {
                }
            }

            // The conductor really clears title and artist on Ended, so the empty song
            // state is what the prediction step sees after a song ends.
            var endSong = Between(conductor, "private ConductorEvent EndSong()", "private void UpdateLines()");
            Program.Check(endSong.Contains("_artist = string.Empty;") && endSong.Contains("_title = string.Empty;"),
                "the conductor clears the title and artist when a song ends");

            // The sibling per-song memories stop on an empty song; the prediction step and
            // runtime must stop too, before the key switch, sample, save or log line.
            var spotEmpty = spots.Contains("string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist)");
            var lookEmpty = looks.Contains("var noSong = string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist);") &&
                            Between(looks, "if (noSong)", "if (_current != null &&").Contains("return;");
            var update = Between(predictor, "public void Update(double now, Camera cam, string title, string artist", "public void NoteLinePlaced(");
            var keyAt = update.IndexOf("_songKeyCache.Key(artist, title)", StringComparison.Ordinal);
            var guardAt = update.IndexOf("string.IsNullOrEmpty(title) && string.IsNullOrEmpty(artist)", StringComparison.Ordinal);
            var guardBlock = guardAt >= 0 ? update.Substring(guardAt, Math.Min(260, update.Length - guardAt)) : string.Empty;
            var guardOk = guardAt >= 0 && keyAt > guardAt &&
                          guardBlock.Contains("ClearGhost()") && guardBlock.Contains("return;") &&
                          guardAt < update.IndexOf("_engine.Open(", StringComparison.Ordinal) &&
                          guardAt < update.IndexOf("_engine.Sample(", StringComparison.Ordinal) &&
                          guardAt < update.IndexOf("Log(\"Prediction: map", StringComparison.Ordinal);
            Program.Check(spotEmpty && lookEmpty && guardOk,
                "spot memory and look memory stop on an empty song and the prediction step stops too, before the cache switch, sample, save or log line");

            // The end-of-song path still clears the visible ghost and the next line preview.
            var endedBlock = Between(runtime, "if (evt == ConductorEvent.Ended)", "else if (_conductor.SongKey != before)");
            Program.Check(endedBlock.Contains("_prediction.ClearGhost();") &&
                          endedBlock.Contains("_nextLinePreview.Clear(\"song ended\");"),
                "a song end still clears the prediction ghost and the next-line preview at once");
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
