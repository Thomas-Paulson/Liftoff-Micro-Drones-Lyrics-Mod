using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.87 round 42: the lyric choices of a song that keeps playing across a map reload.
    /// A scene reset clears map objects and wall state, but it also cleared the playing
    /// song's built lyric choices, choice position and fit state while the conductor keeps
    /// the same track. After a map reload the next-file key then finds no lyric choices
    /// with a live track and moves to the next song file instead of the next lyric set,
    /// and the panel's fit and source state is blank for the rest of the song. The scene
    /// reset now keeps the song's lyric choices, choice position and fit state.
    /// </summary>
    internal static class RoundFortyTwoMapReloadLyricsCheck
    {
        public static void Run()
        {
            Program.Section("round 42 map reload keeps the playing song's lyric state (1.161.87)");
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var conductor = Norm(Read("src", "LiftoffLyrics.Core", "LyricConductor.cs"));

            var reset = Between(runtime,
                "private void ResetForSceneChange(string reason, int sceneHandle)",
                "private static int CurrentSceneHandle()");
            var nextShort = Between(runtime, "private void NextFileShort(double now)", "private void ");
            var conductorReset = Between(conductor, "public void ResetForSceneChange()", "public void ");

            Program.Check(conductorReset.Contains("_track") || !conductorReset.Contains("_track = null"),
                "the conductor keeps the playing track across a map reload (reset body: " + OneLine(conductorReset) + ")");

            Program.Check(reset.Length > 0 && nextShort.Length > 0 &&
                          nextShort.Contains("_lyricChoices.Count > 0") &&
                          nextShort.Contains("_music.Next(true)"),
                "the next-file key chooses a lyric set when lyric choices exist and otherwise moves to the next song file");

            Program.Check(reset.Length > 0 &&
                          !reset.Contains("_lyricChoices.Clear()") &&
                          !reset.Contains("_lyricChoiceIndex = -1") &&
                          !reset.Contains("_lyricFit = string.Empty") &&
                          !reset.Contains("_lyricMatchReason = string.Empty") &&
                          !reset.Contains("_lyricOrigin = StateLyricSources.None"),
                "a map reload keeps the playing song's lyric choices, choice position and fit state for the next-file key and the panel");

            Program.Check(reset.Length > 0 &&
                          reset.Contains("_conductor.ResetForSceneChange()") &&
                          reset.Contains("_painter.ResetForSceneChange(sceneHandle)") &&
                          reset.Contains("_midair.ResetForSceneChange()") &&
                          reset.Contains("_workshop.ResetForSceneChange()") &&
                          reset.Contains("_manualLyricChoice = true") == false,
                "the map reload still resets the conductor, wall painter, gate words and neon workshop without forcing a manual flag");
        }

        private static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var clean = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
            return clean.Length > 120 ? clean.Substring(0, 120) : clean;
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
