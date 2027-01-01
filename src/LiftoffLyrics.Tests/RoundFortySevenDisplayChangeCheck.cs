using System;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.86 round 47: the display changes while the desktop control app is open.
    /// MainForm fitted its window to the working area only in OnLoad and Shown. It had
    /// no hook for a display change, so after a scale change (for example 100 to 150%),
    /// a resolution change or an unplugged monitor, the window kept its old size and
    /// place and could be left partly off the screen it was on. The app now listens for
    /// display and preference changes and re-fits its window inside the working area of
    /// the screen it is on, using the shared ControlWindowLayout.FitInArea helper.
    /// </summary>
    internal static class RoundFortySevenDisplayChangeCheck
    {
        public static void Run()
        {
            Program.Section("round 47 control app after a display change (1.161.86)");

            // 1. Scale change on the second monitor: the working area shrinks from
            //    1920 x 1040 to 1280 x 720 and the window is left low and right.
            var scaled = ControlWindowLayout.FitInArea(1920f, 0f, 1280f, 720f,
                2700f, 700f, 780f, 716f);
            Program.Check(Inside(scaled, 1920f, 0f, 1280f, 720f) &&
                          Near(scaled.Width, 780f) && Near(scaled.Height, 716f) &&
                          Near(scaled.X, 2420f) && Near(scaled.Y, 4f),
                "a window left low on the second monitor fits its 1280 x 720 working area after a scale change (at " +
                F(scaled.X) + ", " + F(scaled.Y) + ", size " + F(scaled.Width) + " x " + F(scaled.Height) + ")");

            // 2. A working area shorter than the window shrinks the window to fit.
            var shortArea = ControlWindowLayout.FitInArea(1920f, 0f, 1920f, 693f,
                2600f, 100f, 780f, 716f);
            Program.Check(Inside(shortArea, 1920f, 0f, 1920f, 693f) &&
                          Near(shortArea.Width, 780f) && Near(shortArea.Height, 693f) &&
                          Near(shortArea.Y, 0f),
                "a window taller than the new working area shrinks to fit and stays on the second screen (height " +
                F(shortArea.Height) + " on 693)");

            // 3. A window that already fits stays exactly where it is.
            var kept = ControlWindowLayout.FitInArea(1920f, 0f, 1920f, 1040f,
                2000f, 100f, 780f, 716f);
            Program.Check(Near(kept.X, 2000f) && Near(kept.Y, 100f) &&
                          Near(kept.Width, 780f) && Near(kept.Height, 716f),
                "a display change that still fits the window leaves its place and size unchanged");

            // 4. A zero or negative area during a display reset leaves the window alone.
            var reset = ControlWindowLayout.FitInArea(0f, 0f, 0f, 0f, 300f, 200f, 780f, 716f);
            Program.Check(Near(reset.X, 300f) && Near(reset.Y, 200f) &&
                          Near(reset.Width, 780f) && Near(reset.Height, 716f) &&
                          reset.Width > 0f && reset.Height > 0f,
                "a zero-size working area during a display reset leaves a positive window size and place");

            // 5. Source: the app re-fits on a display change on the screen it is on.
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var layout = Norm(Read("src", "LiftoffLyrics.Core", "ControlWindowLayout.cs"));
            var load = Between(form, "protected override void OnLoad(EventArgs e)", "private void DisplayChanged(");
            var closed = Between(form, "FormClosed += (sender, args) =>", "protected override void OnLoad");
            var fit = Between(form, "private void FitToWorkingArea()", "private void BuildLayout()");
            var handler = Between(form, "private void RefitAfterDisplayChange()", "private void FitToWorkingArea()");
            var wired = load.Contains("SystemEvents.DisplaySettingsChanged += DisplayChanged;") &&
                        load.Contains("SystemEvents.UserPreferenceChanged += PreferenceChanged;") &&
                        closed.Contains("SystemEvents.DisplaySettingsChanged -= DisplayChanged;") &&
                        closed.Contains("SystemEvents.UserPreferenceChanged -= PreferenceChanged;") &&
                        form.Contains("private void DisplayChanged(object sender, EventArgs e)") &&
                        form.Contains("private void PreferenceChanged(object sender, UserPreferenceChangedEventArgs e)") &&
                        handler.Contains("FitToWorkingArea();");
            var fits = fit.Contains("Screen.FromControl(this).WorkingArea") &&
                       !fit.Contains("Screen.PrimaryScreen") &&
                       fit.Contains("ControlWindowLayout.FitInArea(area.Left, area.Top, area.Width,") &&
                       layout.Contains("public static WindowBox FitInArea(float areaX, float areaY, float areaWidth,");
            Program.Check(wired && fits,
                "the control app re-fits with the shared FitInArea helper on a display or scale change, inside the working area of the screen it is on");
        }

        private static bool Inside(WindowBox box, float areaX, float areaY, float areaWidth, float areaHeight)
        {
            return box.X >= areaX - 1e-3f && box.Y >= areaY - 1e-3f &&
                   box.X + box.Width <= areaX + areaWidth + 1e-3f &&
                   box.Y + box.Height <= areaY + areaHeight + 1e-3f &&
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
