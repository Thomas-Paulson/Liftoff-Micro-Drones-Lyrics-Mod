using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.65 check for the on-screen line box width. OsdView.Attach read the on-screen
    /// distance setting once, when the camera object changed, and stored the line box
    /// width in _width. BuildLine wraps the words with SurfaceCapacity(_width, ...).
    /// After the user changed the on-screen distance (or the camera aspect or FOV
    /// changed), the line kept wrapping at the old width. OsdHeight was the same: BuildLine
    /// read it only when the line itself changed. OsdView now re-reads both every frame
    /// and rebuilds the line when the width or the row height changed, and FitLine
    /// re-fits when the row height changed.
    /// </summary>
    internal static class RoundFourteenOsdWidthCheck
    {
        public static void Run()
        {
            Program.Section("On-screen line re-reads its width and row height after a change (1.161.65)");
            var source = File.Exists("src/LiftoffLyrics/OsdView.cs")
                ? File.ReadAllText("src/LiftoffLyrics/OsdView.cs")
                : string.Empty;
            var updateStart = source.IndexOf("public void Update(", StringComparison.Ordinal);
            var buildStart = source.IndexOf("private string BuildLine(", updateStart, StringComparison.Ordinal);
            var update = updateStart >= 0 && buildStart > updateStart
                ? source.Substring(updateStart, buildStart - updateStart)
                : string.Empty;
            var attachStart = source.IndexOf("private void Attach(", StringComparison.Ordinal);
            var attachEnd = source.IndexOf("private TextFxSettings TextEffects", attachStart, StringComparison.Ordinal);
            var attach = attachStart >= 0 && attachEnd > attachStart
                ? source.Substring(attachStart, attachEnd - attachStart)
                : string.Empty;
            var fitStart = source.IndexOf("private void FitLine(", StringComparison.Ordinal);
            var fitEnd = source.IndexOf("private void Attach(", fitStart, StringComparison.Ordinal);
            var fitLine = fitStart >= 0 && fitEnd > fitStart
                ? source.Substring(fitStart, fitEnd - fitStart)
                : string.Empty;

            var helper = source.Contains("private float LineWidth(Camera cam)") &&
                         source.Contains("_settings.OsdDistance.Value") &&
                         source.Contains("cam.fieldOfView") && source.Contains("cam.aspect");
            var updateReads = update.Contains("LineWidth(cam)") &&
                              update.Contains("_settings.OsdHeight.Value") &&
                              update.Contains("_builtWidth") && update.Contains("_builtRowHeight");
            var attachUses = attach.Contains("LineWidth(cam)");
            var fitHeight = fitLine.Contains("_fitRowHeight");

            Program.Check(helper && updateReads && attachUses && fitHeight,
                "the on-screen line box width and row height are re-read from the current settings and " +
                "camera on every frame, the line rebuilds when either changes, and FitLine re-fits when " +
                "the row height changes (helper " + helper + ", update " + updateReads +
                ", attach " + attachUses + ", fit " + fitHeight + ")");
        }
    }
}
