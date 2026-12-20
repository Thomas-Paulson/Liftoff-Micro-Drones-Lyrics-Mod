using System;

namespace LiftoffLyrics.Core
{
    /// <summary>The fitted on-screen line: where its centre sits and how much it must shrink.</summary>
    public struct OsdLayoutFit
    {
        public double CentreX;
        public double CentreY;
        public double WidthShare;
        public double HeightShare;
        public double Scale;
        public bool InSafeArea;
        public bool ClearOfHud;
    }

    /// <summary>
    /// 1.156.32: keep the on-screen lyric line inside the safe margin at every aspect
    /// ratio and out of the centre HUD area. Pure maths, so the offline suite can prove it.
    /// </summary>
    public static class OsdLayout
    {
        public const double SafeMarginX = HudDockRules.EdgeMarginX;
        public const double SafeMarginY = HudDockRules.EdgeMarginY;

        // The game draws the crosshair and the centre flight HUD here. The line stays
        // below (or above) this box and never covers those elements.
        public const double HudLeft = 0.34;
        public const double HudRight = 0.66;
        public const double HudBottom = 0.40;
        public const double HudTop = 0.60;

        /// <summary>
        /// Fit a line of the given natural size in metres, at the configured distance,
        /// into the safe area. A preferred viewport height in the lower half picks the
        /// bottom band; one in the upper half picks the top band.
        /// </summary>
        public static OsdLayoutFit Fit(double naturalWidthMetres, double naturalHeightMetres,
            double distanceMetres, double verticalFovDegrees, double aspect, double preferredViewportY)
        {
            var distance = Clamp(distanceMetres, 0.15, 5.0, 0.5);
            var fov = Clamp(verticalFovDegrees, 20.0, 130.0, 60.0);
            var ratio = Clamp(aspect, 0.4, 5.0, 16.0 / 9.0);
            var halfHeight = distance * Math.Tan(fov * Math.PI / 360.0);
            var halfWidth = halfHeight * ratio;

            var safeWidth = Math.Max(0.001, halfWidth * 2.0 * (1.0 - 2.0 * SafeMarginX));
            var safeHeight = Math.Max(0.001, halfHeight * 2.0 * (1.0 - 2.0 * SafeMarginY));
            var width = Math.Max(0.001, naturalWidthMetres);
            var height = Math.Max(0.001, naturalHeightMetres);

            var top = !(preferredViewportY > HudTop) && preferredViewportY > 0.5;
            var bandBottom = top ? HudTop : SafeMarginY;
            var bandTop = top ? 1.0 - SafeMarginY : HudBottom;
            var bandHeight = Math.Max(0.001, halfHeight * 2.0 * (bandTop - bandBottom));

            var scale = 1.0;
            if (width > safeWidth)
            {
                scale = Math.Min(scale, safeWidth / width);
            }

            if (height > bandHeight)
            {
                scale = Math.Min(scale, bandHeight / height);
            }

            // The line can also be wider than the band is tall; fit both ways.
            if (height > safeHeight)
            {
                scale = Math.Min(scale, safeHeight / height);
            }

            scale = Clamp(scale, 0.05, 1.0, 1.0);
            var fit = new OsdLayoutFit
            {
                Scale = scale,
                WidthShare = width * scale / (2.0 * halfWidth),
                HeightShare = height * scale / (2.0 * halfHeight),
                CentreX = 0.5
            };
            var low = bandBottom + fit.HeightShare * 0.5;
            var high = bandTop - fit.HeightShare * 0.5;
            fit.CentreY = high < low ? (bandBottom + bandTop) * 0.5 : Clamp(preferredViewportY, low, high, low);
            fit.InSafeArea = fit.CentreX - fit.WidthShare * 0.5 >= SafeMarginX - 1e-9 &&
                             fit.CentreX + fit.WidthShare * 0.5 <= 1.0 - SafeMarginX + 1e-9 &&
                             fit.CentreY - fit.HeightShare * 0.5 >= SafeMarginY - 1e-9 &&
                             fit.CentreY + fit.HeightShare * 0.5 <= 1.0 - SafeMarginY + 1e-9;
            fit.ClearOfHud = fit.CentreY + fit.HeightShare * 0.5 <= HudBottom + 1e-9 ||
                             fit.CentreY - fit.HeightShare * 0.5 >= HudTop - 1e-9 ||
                             fit.CentreX + fit.WidthShare * 0.5 <= HudLeft + 1e-9 ||
                             fit.CentreX - fit.WidthShare * 0.5 >= HudRight - 1e-9;
            return fit;
        }

        private static double Clamp(double value, double low, double high, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0)
            {
                return fallback;
            }

            return value < low ? low : (value > high ? high : value);
        }
    }
}
