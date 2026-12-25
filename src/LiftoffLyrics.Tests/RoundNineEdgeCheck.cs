using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.49 check for the emphasis score of a one-word line.
    /// Emphasis.Analyse added EdgeWordScore twice to the only word of a one-word line
    /// (w == 0 and w == n - 1 are the same word), so a repeated one-word line scored
    /// 2 + 1 (RepeatedLineScore) = 3 and crossed ThresholdScore = 3. The word takes the
    /// first/last edge point once now, so the same line scores 1 + 1 = 2 and stays normal.
    /// </summary>
    internal static class RoundNineEdgeCheck
    {
        public static void Run()
        {
            Program.Section("emphasis score at the one-word line edge case (1.161.49)");
            const string input =
                "[00:10.00]go\n" +
                "[00:12.00]go\n" +
                "[00:14.00]one two three four\n" +
                "[00:17.00]five six seven eight\n" +
                "[00:20.00]nine ten eleven twelve\n" +
                "[00:23.00]thirteen fourteen fifteen sixteen\n" +
                "[00:26.00]seventeen eighteen nineteen twenty\n";
            var track = LyricFormat.Parse(input, "one-word-edge.lrc", 3.4).Finish();
            var totalWords = 0;
            for (var l = 0; l < track.Lines.Count; l++)
            {
                totalWords += track.Lines[l].Words.Length;
            }

            var plan = Emphasis.For(track);
            var linesOk = track.Lines.Count == 7 && track.Lines[0].Words.Length == 1 &&
                          track.Lines[1].Words.Length == 1 && totalWords == 22;
            var marked = plan.At(0, 0);
            var ok = linesOk && !marked.IsEmphasised && plan.EmphasisedWords == 0;
            Program.Check(ok,
                "a repeated one-word line is not emphasised by counting its single word as both line edges (score " +
                marked.Score + ", tier " + marked.Tier + ", emphasised words " + plan.EmphasisedWords + ")");
        }
    }
}
