using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.143.0: how words behave. Normal follows the player and uses the HUD. Tricks
    /// keeps each word fixed on its surface with collision, never docks it to the HUD,
    /// and lets it stay for 10 s before it fades, so you can fly tricks around it.
    /// </summary>
    public static class TextModes
    {
        /// <summary>Unity layer 2 (Ignore Raycast): holds the Tricks collision boxes.</summary>
        public const int CollisionLayer = 2;

        public const string Normal = "Normal";
        public const string Tricks = "Tricks";
        public const double TricksHoldSeconds = 10.0;

        /// <summary>1.143.3: Tricks words are fully shown at or beyond this distance from the eyes.</summary>
        public const double TricksNearFullMetres = 4.0;

        /// <summary>1.143.3: Tricks words are fully hidden at or inside this distance from the eyes.</summary>
        public const double TricksNearGoneMetres = 2.5;

        /// <summary>
        /// 1.143.4: a Tricks word placed at or beyond this nearest-eye distance gets the near
        /// fade. A closer backup word skips it, so it is never invisible when it appears.
        /// </summary>
        public const double TricksNearFadeMinMetres = TricksNearFullMetres;

        /// <summary>
        /// 1.143.4: true when a word placed at this nearest-eye distance should use the near
        /// fade. It uses the real nearest eye distance to the piece, not the centre distance.
        /// </summary>
        public static bool TricksNearFadeForPlacement(double placementNearestEyeMetres)
        {
            return !double.IsNaN(placementNearestEyeMetres) &&
                   placementNearestEyeMetres >= TricksNearFadeMinMetres;
        }

        /// <summary>
        /// 1.143.4: arm the near fade for a close backup word once the drone has been outside
        /// the near zone. A close word stays visible on spawn, then fades when approached again
        /// from any direction, including from above or below.
        /// </summary>
        public static bool TricksNearFadeArmed(bool nearFade, double nearestEyeMetres)
        {
            return nearFade || TricksNearFadeForPlacement(nearestEyeMetres);
        }

        /// <summary>
        /// 1.143.5: the near fade moves over this many seconds, so a hitch or a fast move
        /// does not snap the alpha from 1 to 0 or from 0 to 1 in one frame. Kept short so
        /// the fade still hides a fast Tricks word before the drone reaches it.
        /// </summary>
        public const double TricksNearFadeSeconds = 0.05;

        /// <summary>
        /// 1.143.5: target near-fade alpha for the current distance and arm state. A word
        /// that skips the near fade targets 1, so the comfort guard alone handles it.
        /// </summary>
        public static double TricksNearTargetAlpha(double nearestEyeMetres, bool nearFade)
        {
            return nearFade ? TricksNearAlpha(nearestEyeMetres) : 1.0;
        }

        /// <summary>
        /// 1.143.5: move the shown near-fade alpha toward the target with the shared smooth
        /// frame clock. A hitch holds the shown alpha, and a normal frame moves at most the
        /// share of TricksNearFadeSeconds (capped at 1/3 for very low frame rates).
        /// </summary>
        public static double TricksStepNearAlpha(double shown, double target, bool hitch, double frameSeconds)
        {
            return SmoothFrameClock.StepFade(shown, target, hitch, frameSeconds, TricksNearFadeSeconds);
        }

        /// <summary>
        /// 1.143.5: Tricks visibility alpha from the comfort guard and the shown (smoothed)
        /// near-fade alpha. The lower of the two wins, so a hidden word has no visible alpha.
        /// </summary>
        public static double TricksComfortAlpha(double comfortAlpha, double shownNearAlpha)
        {
            return shownNearAlpha < comfortAlpha ? shownNearAlpha : comfortAlpha;
        }

        /// <summary>
        /// 1.143.4: the Tricks collision box is on exactly while the word is drawn (and is not
        /// a fading ghost), so a hidden word never has a box and a drawn word never lacks one.
        /// </summary>
        public static bool TricksCollisionOn(bool wordDrawn, bool fadingGhost)
        {
            return wordDrawn && !fadingGhost;
        }

        /// <summary>
        /// 1.143.3: Tricks near fade. 1 at 4 m or more, smooth fade to 0 at 2.5 m or less, so the
        /// word and its collision box go away before the drone reaches it and you can fly through.
        /// </summary>
        public static double TricksNearAlpha(double distanceToPieceMetres)
        {
            if (double.IsNaN(distanceToPieceMetres) || distanceToPieceMetres <= TricksNearGoneMetres)
            {
                return 0.0;
            }

            if (distanceToPieceMetres >= TricksNearFullMetres)
            {
                return 1.0;
            }

            var t = (distanceToPieceMetres - TricksNearGoneMetres) /
                    (TricksNearFullMetres - TricksNearGoneMetres);
            return t * t * (3.0 - 2.0 * t);
        }

        public static readonly string[] Names = { Normal, Tricks };

        public static bool IsTricks(string value)
        {
            return string.Equals((value ?? string.Empty).Trim(), Tricks, StringComparison.OrdinalIgnoreCase);
        }

        public static bool TryParse(string raw, out string name)
        {
            name = Normal;
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            var text = raw.Trim();
            if (string.Equals(text, Normal, StringComparison.OrdinalIgnoreCase))
            {
                name = Normal;
                return true;
            }

            if (string.Equals(text, Tricks, StringComparison.OrdinalIgnoreCase))
            {
                name = Tricks;
                return true;
            }

            return false;
        }

        public static string Label(string value)
        {
            return IsTricks(value) ? Tricks : Normal;
        }
    }
}
