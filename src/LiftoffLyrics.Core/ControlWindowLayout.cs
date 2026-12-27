using System;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Pure layout choices for the F2 control window, so the small-window rules can be
    /// checked offline without Unity. Width is the window width in screen pixels.
    /// </summary>
    public static class ControlWindowLayout
    {
        public const float NarrowWidth = 380f;
        public const float TinyWidth = 150f;

        public static bool IsNarrow(float width)
        {
            return width < NarrowWidth;
        }

        public static string HeaderTitle(float width)
        {
            if (width < TinyWidth)
            {
                return "F2";
            }

            return IsNarrow(width) ? "LYRICS" : "LIFTOFF LYRICS";
        }

        public static bool ShowHeaderExtras(float width)
        {
            return !IsNarrow(width);
        }

        public static string FooterHint(string key, float width)
        {
            var name = string.IsNullOrEmpty(key) ? "F2" : key;
            if (IsNarrow(width))
            {
                return "Drag header to move  |  " + name + " or Esc closes";
            }

            return "Drag the header to move  |  " + name + " or Esc closes";
        }

        public static string CloseButtonText(float width)
        {
            return IsNarrow(width) ? "Close" : "Close and save";
        }

        /// <summary>Normal footer button keeps 150 px; narrow footer uses the full inner width.</summary>
        public static float CloseButtonWidth(float width)
        {
            if (!IsNarrow(width))
            {
                return 150f;
            }

            return Math.Max(40f, Math.Min(150f, width - 28f));
        }

        /// <summary>
        /// 1.161.68: fit the control window inside a new screen size. The window keeps its
        /// place and size when it still fits; it shrinks and moves only as far as the new
        /// screen edge needs, so no part of it stays off the screen after a resize.
        /// </summary>
        public static WindowBox FitScreen(float screenWidth, float screenHeight,
            float x, float y, float width, float height)
        {
            var box = new WindowBox { X = x, Y = y, Width = width, Height = height };
            if (screenWidth <= 0f || screenHeight <= 0f)
            {
                return box;
            }

            box.Width = FitLength(width, screenWidth);
            box.Height = FitLength(height, screenHeight);
            box.X = Clamp(x, 0f, Math.Max(0f, screenWidth - box.Width));
            box.Y = Clamp(y, 0f, Math.Max(0f, screenHeight - box.Height));
            return box;
        }

        /// <summary>
        /// 1.161.68: fit the desktop control app window inside the working area of the
        /// screen it is on. A display change can shrink that area (a scale or resolution
        /// change, or an unplugged monitor), so the window is moved and shrunk only as far
        /// as the new edge needs. A zero or negative area leaves the window alone.
        /// </summary>
        public static WindowBox FitInArea(float areaX, float areaY, float areaWidth,
            float areaHeight, float x, float y, float width, float height)
        {
            var box = new WindowBox { X = x, Y = y, Width = width, Height = height };
            if (areaWidth <= 0f || areaHeight <= 0f)
            {
                return box;
            }

            if (box.Width > areaWidth)
            {
                box.Width = areaWidth;
            }

            if (box.Height > areaHeight)
            {
                box.Height = areaHeight;
            }

            var right = areaX + areaWidth;
            var bottom = areaY + areaHeight;
            if (box.X < areaX)
            {
                box.X = areaX;
            }

            if (box.Y < areaY)
            {
                box.Y = areaY;
            }

            if (box.X + box.Width > right)
            {
                box.X = Math.Max(areaX, right - box.Width);
            }

            if (box.Y + box.Height > bottom)
            {
                box.Y = Math.Max(areaY, bottom - box.Height);
            }

            return box;
        }

        private static float FitLength(float length, float screen)
        {
            var cap = Math.Max(120f, screen - 40f);
            if (cap > screen)
            {
                cap = screen;
            }

            return Math.Min(length, cap);
        }

        private static float Clamp(float value, float low, float high)
        {
            if (value < low)
            {
                return low;
            }

            return value > high ? high : value;
        }
    }

    /// <summary>One control window rectangle in screen pixels.</summary>
    public struct WindowBox
    {
        public float X;
        public float Y;
        public float Width;
        public float Height;
    }

    /// <summary>
    /// Number box checks shared by the desktop control app and the offline self-checks.
    /// A bad value is refused with a short plain message instead of being changed silently.
    /// </summary>
    public static class ControlNumberInput
    {
        public static bool Validate(string text, decimal min, decimal max, int decimals,
            CultureInfo culture, out decimal value, out string problem)
        {
            value = 0m;
            problem = string.Empty;
            var info = culture ?? CultureInfo.InvariantCulture;
            var raw = (text ?? string.Empty).Trim();
            if (raw.Length == 0)
            {
                problem = "Enter a number between " + RangeText(min, max, decimals, info) + ".";
                return false;
            }

            if (!decimal.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    info, out value))
            {
                problem = "Numbers only: type digits" +
                          (decimals > 0 ? " and one decimal point." : ".");
                return false;
            }

            if (value > max || value < min)
            {
                problem = "Value must be between " + RangeText(min, max, decimals, info) + ".";
                value = 0m;
                return false;
            }

            if (decimals <= 0 && value != decimal.Truncate(value))
            {
                problem = "Use a whole number.";
                value = 0m;
                return false;
            }

            var rounded = decimals <= 0 ? decimal.Truncate(value) : Math.Round(value, decimals);
            if (rounded != value)
            {
                problem = "Use at most " + decimals.ToString(info) + " decimal place" +
                          (decimals == 1 ? "." : "s.");
                value = 0m;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Check one typed key against the box limits. A partial value below the minimum is
        /// allowed while typing; the full value is checked again when the box is left.
        /// </summary>
        public static bool AllowsTyping(string text, decimal min, decimal max, int decimals,
            CultureInfo culture, out string problem)
        {
            problem = string.Empty;
            var info = culture ?? CultureInfo.InvariantCulture;
            var raw = (text ?? string.Empty).Trim();
            if (raw.Length == 0)
            {
                return true;
            }

            var sep = info.NumberFormat.NumberDecimalSeparator;
            var at = sep.Length > 0 ? raw.IndexOf(sep, StringComparison.Ordinal) : -1;
            if (at >= 0)
            {
                var places = raw.Length - at - sep.Length;
                if (places > decimals)
                {
                    problem = decimals <= 0
                        ? "Use a whole number."
                        : "Use at most " + decimals.ToString(info) + " decimal place" +
                          (decimals == 1 ? "." : "s.");
                    return false;
                }
            }

            decimal value;
            if (decimal.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    info, out value) && value > max)
            {
                problem = "Value must be between " + RangeText(min, max, decimals, info) + ".";
                return false;
            }

            return true;
        }

        public static string RangeText(decimal min, decimal max, int decimals, CultureInfo culture)
        {
            var info = culture ?? CultureInfo.InvariantCulture;
            var format = decimals <= 0 ? "0" : "0." + new string('0', decimals);
            return min.ToString(format, info) + " and " + max.ToString(format, info);
        }
    }
}
