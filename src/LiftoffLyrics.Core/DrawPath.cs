using System;
using System.Collections.Generic;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The names and rules for the two independent choices this round makes: how the camera
    /// and song are read (polling or patched) and how the words are drawn (mesh or canvas).
    /// No Unity type is used, so a headless check can prove every rule.
    /// </summary>
    public static class DrawPaths
    {
        public const string Polling = "polling";
        public const string Patched = "patched";
        public const string Mesh = "mesh";
        public const string Canvas = "canvas";
        public const string None = "none";

        /// <summary>
        /// Polling is the default. Harmony patches turn on only when they were asked for and
        /// every hook target reported PASS with a real method.
        /// </summary>
        public static string HookPath(bool harmonyRequested, IList<HookCheckResult> checks)
        {
            return harmonyRequested && AllPass(checks) ? Patched : Polling;
        }

        public static bool AllPass(IList<HookCheckResult> checks)
        {
            if (checks == null || checks.Count == 0)
            {
                return false;
            }

            for (var i = 0; i < checks.Count; i++)
            {
                var check = checks[i];
                if (check == null || !check.Found || check.Method == null ||
                    !string.Equals(check.State, "PASS", StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        public static string NormalizeHookPath(string value)
        {
            return string.Equals(value, Patched, StringComparison.OrdinalIgnoreCase) ? Patched : Polling;
        }

        public static string NormalizeWordPath(string value)
        {
            if (string.Equals(value, Mesh, StringComparison.OrdinalIgnoreCase)) return Mesh;
            if (string.Equals(value, Canvas, StringComparison.OrdinalIgnoreCase)) return Canvas;
            return None;
        }

        /// <summary>The exact report and state line for a drawn self-test.</summary>
        public static string SelfTestDrawn(string wordPath)
        {
            var path = NormalizeWordPath(wordPath);
            if (path == None)
            {
                path = Mesh;
            }

            return "selftest: drawn: " + path;
        }

        /// <summary>The path drawn by a self-test, or none when it did not draw one.</summary>
        public static string WordPathFromSelfTest(string line)
        {
            var clean = (line ?? string.Empty).Trim();
            if (string.Equals(clean, "selftest: drawn: mesh", StringComparison.Ordinal)) return Mesh;
            if (string.Equals(clean, "selftest: drawn: canvas", StringComparison.Ordinal)) return Canvas;
            return None;
        }

        public static string BothFailed(string meshReason, string canvasReason)
        {
            return "both draw paths failed: mesh: " + Clean(meshReason, "did not draw") +
                   "; canvas: " + Clean(canvasReason, "did not draw");
        }

        private static string Clean(string value, string fallback)
        {
            if (string.IsNullOrEmpty(value))
            {
                return fallback;
            }

            var clean = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (clean.Length == 0)
            {
                return fallback;
            }

            return clean.Length > 160 ? clean.Substring(0, 160).TrimEnd() + "..." : clean;
        }
    }

    /// <summary>
    /// Tries the main mesh path first, then the independent Canvas path. It has no Unity
    /// types: the self-test and the headless proof feed it a real drawing function for each
    /// path, and it returns the path that drew the words or the reason both failed.
    /// </summary>
    public sealed class WordDrawRouter
    {
        public string ActivePath { get; private set; } = DrawPaths.None;

        /// <summary>Empty when a path drew; otherwise the plain reason both paths failed.</summary>
        public string LastFailure { get; private set; } = string.Empty;

        public bool MeshTried { get; private set; }
        public bool CanvasTried { get; private set; }

        /// <summary>
        /// Try mesh first then canvas. A disabled or throwing path is skipped, never fatal.
        /// </summary>
        public bool Draw(string text, bool meshEnabled, Func<bool> drawMesh,
            bool canvasEnabled, Func<bool> drawCanvas)
        {
            ActivePath = DrawPaths.None;
            LastFailure = string.Empty;

            var reasons = new List<string>(2);
            if (meshEnabled)
            {
                MeshTried = true;
                string reason;
                if (TryOne(drawMesh, out reason))
                {
                    ActivePath = DrawPaths.Mesh;
                    return true;
                }

                reasons.Add("mesh: " + reason);
            }
            else
            {
                reasons.Add("mesh: disabled");
            }

            if (canvasEnabled)
            {
                CanvasTried = true;
                string reason;
                if (TryOne(drawCanvas, out reason))
                {
                    ActivePath = DrawPaths.Canvas;
                    return true;
                }

                reasons.Add("canvas: " + reason);
            }
            else
            {
                reasons.Add("canvas: disabled");
            }

            LastFailure = "both draw paths failed: " + string.Join("; ", reasons.ToArray());
            return false;
        }

        private static bool TryOne(Func<bool> draw, out string reason)
        {
            if (draw == null)
            {
                reason = "no drawer";
                return false;
            }

            try
            {
                if (draw())
                {
                    reason = string.Empty;
                    return true;
                }

                reason = "did not draw";
                return false;
            }
            catch (Exception exception)
            {
                var message = string.IsNullOrEmpty(exception.Message) ? "threw" : exception.Message;
                reason = message.Replace('\r', ' ').Replace('\n', ' ').Trim();
                return false;
            }
        }
    }

    /// <summary>
    /// The lines a Canvas fallback shows: the current lyric line and up to two lines after
    /// it. Shared by the game view and the headless proof so both use the same three lines.
    /// </summary>
    public static class WordStanza
    {
        public const int DefaultLines = 3;

        /// <summary>
        /// The Canvas words ask for the same three-line stanza every frame. The cache builds
        /// the string once for a given track, line and width and returns the same string on
        /// every later frame, so an unchanged word set causes zero string builds.
        /// </summary>
        public sealed class Cache
        {
            private LyricTrack _track;
            private int _line = -1;
            private int _maxLines;
            private int _count = -1;
            private string _text = string.Empty;

            /// <summary>Total string builds since the cache was made.</summary>
            public int Builds { get; private set; }

            public string Get(LyricTrack track, int lineIndex, int maxLines)
            {
                var count = track != null ? track.Count : -1;
                if (ReferenceEquals(_track, track) && _line == lineIndex &&
                    _maxLines == maxLines && _count == count)
                {
                    return _text;
                }

                _track = track;
                _line = lineIndex;
                _maxLines = maxLines;
                _count = count;
                _text = WordStanza.Join(track, lineIndex, maxLines);
                Builds++;
                return _text;
            }

            /// <summary>Forget the cached stanza; the next Get builds a new string.</summary>
            public void Reset()
            {
                _track = null;
                _line = -1;
                _maxLines = 0;
                _count = -1;
                _text = string.Empty;
            }
        }

        public static string Join(LyricTrack track, int lineIndex, int maxLines)
        {
            if (track == null || lineIndex < 0 || lineIndex >= track.Count)
            {
                return string.Empty;
            }

            var lines = new List<string>(Math.Max(1, maxLines));
            for (var i = lineIndex; i < track.Count && lines.Count < Math.Max(1, maxLines); i++)
            {
                lines.Add(track.Lines[i].Text ?? string.Empty);
            }

            return string.Join("\n", lines.ToArray());
        }

        public static string Join(IList<string> lines, int firstLine, int maxLines)
        {
            if (lines == null || firstLine < 0 || firstLine >= lines.Count)
            {
                return string.Empty;
            }

            var count = Math.Max(1, maxLines);
            var builder = new StringBuilder(96);
            var taken = 0;
            for (var i = firstLine; i < lines.Count && taken < count; i++, taken++)
            {
                if (taken > 0)
                {
                    builder.Append('\n');
                }

                builder.Append(lines[i] ?? string.Empty);
            }

            return builder.ToString();
        }
    }
}
