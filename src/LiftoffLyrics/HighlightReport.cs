namespace LiftoffLyrics
{
    /// <summary>
    /// The one line that says the split-layer highlight is live, with the material and
    /// shader each layer uses. It is noted when the first piece is painted, never per frame.
    /// </summary>
    internal static class HighlightReport
    {
        public const string PanelLine = "HIGHLIGHT: split layers";

        public static bool Noted { get; private set; }

        public static string Detail { get; private set; } = "HIGHLIGHT: split layers - not painted yet";

        public static string BaseDetail { get; private set; } = "base: not painted yet";

        public static string BrightDetail { get; private set; } = "bright: not painted yet";

        public static void Note(string style, string baseMaterial, string baseShader, string brightMaterial,
            string brightShader)
        {
            if (Noted)
            {
                return;
            }

            Noted = true;
            BaseDetail = "base: " + baseMaterial + " (" + baseShader + ")";
            BrightDetail = "bright: " + brightMaterial + " (" + brightShader + ")";
            Detail = PanelLine + " - " + style + " " + BaseDetail + ", " + BrightDetail;
        }
    }
}
