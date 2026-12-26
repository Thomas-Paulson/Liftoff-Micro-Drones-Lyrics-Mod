using System;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.65 round 45: the game window changing size mid-song.
    /// The F2 control window was fitted to the screen once per session in
    /// MouseWindow.Draw (`_sizedForScreen`) and never looked at the screen size again.
    /// After the game window shrank the window kept its old size and place: a 640 x 680
    /// window on an 800 x 600 screen had its bottom 140 px off the screen (more when
    /// dragged lower), and the end-of-frame clamp only kept 120 x 60 px on screen.
    /// The window now re-fits to the new screen size when it changes.
    /// </summary>
    internal static class RoundFortyFiveWindowResizeCheck
    {
        public static void Run()
        {
            Program.Section("round 45 control window after a game window size change (1.161.65)");

            // Old behaviour: size set once at 1920 x 1080, then the game window shrinks to
            // 800 x 600. The stale rect is cut off at the bottom; the fit keeps it inside.
            var opened = ControlWindowLayout.FitScreen(1920f, 1080f, 60f, 60f, 640f, 680f);
            var firstOpenOk = Near(opened.X, 60f) && Near(opened.Y, 60f) &&
                              Near(opened.Width, 640f) && Near(opened.Height, 680f);
            var staleBottom = 60f + 680f;
            var staleCut = staleBottom > 600f + 1e-3f;
            var fit = ControlWindowLayout.FitScreen(800f, 600f, 60f, 60f, 640f, 680f);
            var insideWide = Inside(fit, 800f, 600f);
            Program.Check(firstOpenOk && staleCut && insideWide &&
                          Near(fit.Width, 640f) && Near(fit.Height, 560f) &&
                          Near(fit.X, 60f) && Near(fit.Y, 40f),
                "a 640 x 680 window opened on 1920 x 1080 is cut off at 800 x 600 (bottom " +
                F(staleBottom) + " px) and the fit moves it inside the 800 x 600 screen (bottom " +
                F(fit.Y + fit.Height) + " px, size " + F(fit.Width) + " x " + F(fit.Height) + ")");

            // Small screen after a drag low on the old screen: both size and place shrink.
            var small = ControlWindowLayout.FitScreen(500f, 400f, 900f, 700f, 640f, 680f);
            Program.Check(Inside(small, 500f, 400f) &&
                          Near(small.Width, 460f) && Near(small.Height, 360f) &&
                          Near(small.X, 40f) && Near(small.Y, 40f),
                "a window dragged low on the old screen fits a 500 x 400 screen fully inside it (at " +
                F(small.X) + ", " + F(small.Y) + ", size " + F(small.Width) + " x " + F(small.Height) + ")");

            // A resize that still fits the same window must leave it exactly where it was.
            var same = ControlWindowLayout.FitScreen(1600f, 900f, 60f, 60f, 640f, 680f);
            Program.Check(Near(same.X, 60f) && Near(same.Y, 60f) &&
                          Near(same.Width, 640f) && Near(same.Height, 680f),
                "a resize that still fits the window leaves its place and size unchanged");

            // Tiny screen: the window fits the screen exactly.
            var tiny = ControlWindowLayout.FitScreen(100f, 80f, 50f, 50f, 640f, 680f);
            Program.Check(Inside(tiny, 100f, 80f) &&
                          Near(tiny.Width, 100f) && Near(tiny.Height, 80f),
                "a tiny 100 x 80 screen keeps the window fully on screen");

            // Source: Draw tracks the screen size and re-fits when it changes.
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var draw = Between(mouse, "public void Draw()", "private void EnsureStyles()");
            var tracked = mouse.Contains("_fitScreenWidth") && mouse.Contains("_fitScreenHeight") &&
                          draw.Contains("Screen.width != _fitScreenWidth") &&
                          draw.Contains("Screen.height != _fitScreenHeight") &&
                          draw.Contains("_fitScreenWidth = Screen.width;") &&
                          draw.Contains("_fitScreenHeight = Screen.height;") &&
                          draw.Contains("ControlWindowLayout.FitScreen(Screen.width, Screen.height,") &&
                          draw.Contains("_rect = new Rect(fit.X, fit.Y, fit.Width, fit.Height);");
            Program.Check(tracked,
                "the F2 control window re-fits with ControlWindowLayout.FitScreen when the screen size changes");
        }

        private static bool Inside(WindowBox box, float screenWidth, float screenHeight)
        {
            return box.X >= -1e-3f && box.Y >= -1e-3f &&
                   box.X + box.Width <= screenWidth + 1e-3f &&
                   box.Y + box.Height <= screenHeight + 1e-3f &&
                   box.Width > 0f && box.Height > 0f;
        }

        private static bool Near(float a, float b)
        {
            return Math.Abs(a - b) < 1e-3f;
        }

        private static string F(float value)
        {
            return value.ToString("0.#", CultureInfo.InvariantCulture);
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
