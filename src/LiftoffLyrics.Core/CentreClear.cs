using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.12 keep the middle of the view clear. A line rectangle near the screen centre
    /// is moved by choosing another normal candidate that sits wholly to one side or above
    /// the centre. All values are viewport fractions, 0..1 from the left and the bottom.
    /// </summary>
    public static class CentreClear
    {
        public const double CentreX = 0.5;
        public const double CentreY = 0.5;
        public const double OverlapHalfWidth = 0.10;
        public const double OverlapHalfHeight = 0.12;
        public const double ClearGap = 0.12;

        /// <summary>The small central screen area that must stay clear.</summary>
        public static ScreenBox CentreBox
        {
            get { return ScreenBox.From(CentreX, CentreY, OverlapHalfWidth, OverlapHalfHeight); }
        }

        /// <summary>True when the line rectangle covers part of the central screen area.</summary>
        public static bool OverlapsCentre(ScreenBox rect)
        {
            if (rect.IsEmpty)
            {
                return false;
            }

            return ScreenBox.Overlaps(rect, CentreBox, 0.0);
        }

        /// <summary>True when the whole line sits clearly left, right or above the centre.</summary>
        public static bool IsSideOrAbove(ScreenBox rect)
        {
            if (rect.IsEmpty)
            {
                return false;
            }

            return rect.X1 <= CentreX - ClearGap ||
                   rect.X0 >= CentreX + ClearGap ||
                   rect.Y0 >= CentreY + ClearGap;
        }
    }
}
