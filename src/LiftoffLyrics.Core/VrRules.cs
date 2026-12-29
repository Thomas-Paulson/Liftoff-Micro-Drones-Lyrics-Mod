using System;

namespace LiftoffLyrics.Core
{
    /// <summary>One eye's view of a fixed world point, in the shared headless camera model.</summary>
    public struct EyeProjection
    {
        public Vec3 Eye;
        public double ScreenX;
        public double ScreenY;
        public double Depth;
        public double Distance;
        public bool InFront;
    }

    /// <summary>
    /// The headset rules, measured in metres and kept independent of Unity so the tests and the
    /// parity report run the same numbers as the plugin. The words are ordinary world geometry:
    /// one transform serves both eyes, never one offset or one billboard per eye.
    /// </summary>
    public static class VrRules
    {
        /// <summary>Average distance between the two eyes: 64 mm (32 mm to each side of the head point).</summary>
        public const double EyeSeparationMetres = 0.064;
        public const double HalfEyeOffsetMetres = 0.032;

        /// <summary>A piece clears the near plane only when its nearest corner is this far past it.</summary>
        public const double NearPlaneMarginMetres = 0.05;

        /// <summary>Fixed time constant for smoothing the scan gaze when the head turns fast, in seconds.</summary>
        public const double SmoothingSeconds = 0.08;

        /// <summary>A very long frame does not move the smoothed gaze more than this step, in seconds.</summary>
        public const double SmoothingMaxStepSeconds = 0.10;

        /// <summary>Comfort guard: full brightness at or beyond 0.50 m from either eye.</summary>
        public const double ComfortFullMetres = 0.50;

        /// <summary>Comfort guard: fully faded out at or inside 0.30 m from either eye.</summary>
        public const double ComfortGoneMetres = 0.30;

        /// <summary>The model is in metres: one world unit is one metre, for both eyes.</summary>
        public const double WorldScaleMetres = 1.0;

        /// <summary>Half thickness of a painted piece used for the near-plane corner test, in metres.</summary>
        public const double PieceHalfThicknessMetres = 0.006;

        private const double DegToRad = Math.PI / 180.0;

        /// <summary>The two eye positions around the head point, 64 mm apart along the camera right axis.</summary>
        public static void Eyes(Vec3 headPosition, Vec3 camRight, out Vec3 leftEye, out Vec3 rightEye)
        {
            var right = Vec3.Normalize(camRight);
            if (right.Length < 0.5)
            {
                right = new Vec3(1.0, 0.0, 0.0);
            }

            leftEye = headPosition - right * HalfEyeOffsetMetres;
            rightEye = headPosition + right * HalfEyeOffsetMetres;
        }

        /// <summary>Project one fixed world point from one eye. The point is never moved for that eye.</summary>
        public static EyeProjection ProjectPoint(Vec3 eyePosition, Vec3 forward, Vec3 up, double verticalFovDegrees,
            double aspect, Vec3 worldPoint)
        {
            var view = ScanView.Make(eyePosition, forward, up, verticalFovDegrees, aspect);
            double x, y, z;
            var front = view.Project(worldPoint, out x, out y, out z);
            var result = new EyeProjection();
            result.Eye = eyePosition;
            result.ScreenX = x;
            result.ScreenY = y;
            result.Depth = z;
            result.Distance = (worldPoint - eyePosition).Length;
            result.InFront = front;
            return result;
        }

        /// <summary>
        /// The nearest forward depth of the piece's box. The piece has half width, half height and
        /// half thickness around its centre, with its three axes. All eight corners are checked
        /// by projecting the half extents onto the view direction.
        /// </summary>
        public static double NearestDepth(Vec3 eyePosition, Vec3 forward, Vec3 centre, Vec3 right, Vec3 up,
            Vec3 away, double halfWidth, double halfHeight, double halfThickness)
        {
            var f = Vec3.Normalize(forward);
            var w = Math.Max(0.0, halfWidth) * Math.Abs(Vec3.Dot(f, Vec3.Normalize(right)));
            var h = Math.Max(0.0, halfHeight) * Math.Abs(Vec3.Dot(f, Vec3.Normalize(up)));
            var t = Math.Max(0.0, halfThickness) * Math.Abs(Vec3.Dot(f, Vec3.Normalize(away)));
            return Vec3.Dot(centre - eyePosition, f) - (w + h + t);
        }

        /// <summary>True when the whole piece is safely past the near plane from this eye.</summary>
        public static bool ClearsNearPlane(Vec3 eyePosition, Vec3 forward, double nearPlaneMetres, Vec3 centre,
            Vec3 right, Vec3 up, Vec3 away, double halfWidth, double halfHeight, double halfThickness)
        {
            var near = nearPlaneMetres < 0.0 ? 0.0 : nearPlaneMetres;
            return NearestDepth(eyePosition, forward, centre, right, up, away, halfWidth, halfHeight,
                       halfThickness) > near + NearPlaneMarginMetres;
        }

        /// <summary>True when the piece is safely past the near plane from both eyes.</summary>
        public static bool BothEyesClearNearPlane(Vec3 headPosition, Vec3 forward, Vec3 camRight,
            double nearPlaneMetres, Vec3 centre, Vec3 right, Vec3 up, Vec3 away, double halfWidth,
            double halfHeight, double halfThickness)
        {
            Vec3 leftEye, rightEye;
            Eyes(headPosition, camRight, out leftEye, out rightEye);
            return ClearsNearPlane(leftEye, forward, nearPlaneMetres, centre, right, up, away, halfWidth,
                       halfHeight, halfThickness) &&
                   ClearsNearPlane(rightEye, forward, nearPlaneMetres, centre, right, up, away, halfWidth,
                       halfHeight, halfThickness);
        }

        /// <summary>Distance from one eye to the closest point on the piece's rectangle, in metres.</summary>
        public static double DistanceToPiece(Vec3 eyePosition, Vec3 centre, Vec3 right, Vec3 up, double halfWidth,
            double halfHeight)
        {
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            var local = eyePosition - centre;
            var x = Vec3.Dot(local, r);
            var y = Vec3.Dot(local, u);
            var limitX = Math.Max(0.0, halfWidth);
            var limitY = Math.Max(0.0, halfHeight);
            if (x > limitX)
            {
                x = limitX;
            }
            else if (x < -limitX)
            {
                x = -limitX;
            }

            if (y > limitY)
            {
                y = limitY;
            }
            else if (y < -limitY)
            {
                y = -limitY;
            }

            var nearest = centre + r * x + u * y;
            return (eyePosition - nearest).Length;
        }

        /// <summary>The shorter distance from either eye to the piece's rectangle, in metres.</summary>
        public static double NearestEyeDistance(Vec3 headPosition, Vec3 camRight, Vec3 centre, Vec3 right, Vec3 up,
            double halfWidth, double halfHeight)
        {
            Vec3 leftEye, rightEye;
            Eyes(headPosition, camRight, out leftEye, out rightEye);
            var left = DistanceToPiece(leftEye, centre, right, up, halfWidth, halfHeight);
            var rightDistance = DistanceToPiece(rightEye, centre, right, up, halfWidth, halfHeight);
            return left < rightDistance ? left : rightDistance;
        }

        /// <summary>
        /// Comfort guard: 1 at 0.50 m or more from the nearest eye, smooth fade to 0 at 0.30 m or less.
        /// </summary>
        public static double ComfortAlpha(double distanceToNearestEye)
        {
            if (double.IsNaN(distanceToNearestEye) || distanceToNearestEye <= ComfortGoneMetres)
            {
                return 0.0;
            }

            if (distanceToNearestEye >= ComfortFullMetres)
            {
                return 1.0;
            }

            var t = (distanceToNearestEye - ComfortGoneMetres) / (ComfortFullMetres - ComfortGoneMetres);
            return t * t * (3.0 - 2.0 * t);
        }

        /// <summary>Comfort alpha from the two eyes around a head point.</summary>
        public static double ComfortAlphaForEyes(Vec3 headPosition, Vec3 camRight, Vec3 centre, Vec3 right,
            Vec3 up, double halfWidth, double halfHeight)
        {
            return ComfortAlpha(NearestEyeDistance(headPosition, camRight, centre, right, up, halfWidth,
                halfHeight));
        }

        /// <summary>Exponential smoothing weight for a frame of <paramref name="dt"/> seconds.</summary>
        public static double SmoothFactor(double dt)
        {
            if (double.IsNaN(dt) || dt <= 0.0)
            {
                return 0.0;
            }

            var step = dt > SmoothingMaxStepSeconds ? SmoothingMaxStepSeconds : dt;
            return 1.0 - Math.Exp(-step / SmoothingSeconds);
        }

        /// <summary>
        /// Smooth a direction with the fixed time constant <see cref="SmoothingSeconds"/> (0.08 s).
        /// A quick head turn moves the placement gaze by one exponential step, not by the whole jump.
        /// </summary>
        public static Vec3 SmoothDirection(Vec3 current, Vec3 target, double dt)
        {
            var to = Vec3.Normalize(target);
            if (to.Length < 0.5)
            {
                return current;
            }

            var from = Vec3.Normalize(current);
            if (from.Length < 0.5)
            {
                return to;
            }

            var k = SmoothFactor(dt);
            if (k <= 0.0)
            {
                return from;
            }

            // 1.161.79: opposite directions (a full roll of the view, or a 180 degree turn)
            // have no straight blend: the blend stays on the old axis and never turns, so
            // the scan gaze up stayed inverted after the roll ended. Turn by the step
            // fraction about a fixed axis across both directions instead.
            if (Vec3.Dot(from, to) < -0.9999)
            {
                var axis = Vec3.Cross(from, Vec3.Up);
                if (axis.SqrLength < 0.01)
                {
                    axis = Vec3.Cross(from, new Vec3(1.0, 0.0, 0.0));
                }

                if (axis.SqrLength < 0.01)
                {
                    axis = Vec3.Cross(from, new Vec3(0.0, 0.0, 1.0));
                }

                axis = Vec3.Normalize(axis);
                var turn = k * Math.PI;
                return Vec3.Normalize(from * Math.Cos(turn) + axis * Math.Sin(turn));
            }

            var mixed = Vec3.Normalize(from * (1.0 - k) + to * k);
            return mixed.Length < 0.5 ? to : mixed;
        }

        /// <summary>
        /// How tall a piece of <paramref name="heightMetres"/> projects at a forward depth, in pixels.
        /// World scale is metres for both eyes; this is the same projection used by the renderer.
        /// </summary>
        public static double ProjectedHeightPixels(double heightMetres, double forwardDepth,
            double tanHalfVertical, double screenHeightPixels)
        {
            if (forwardDepth <= 0.0001 || tanHalfVertical <= 0.0001)
            {
                return 0.0;
            }

            return heightMetres / (2.0 * forwardDepth * tanHalfVertical) * screenHeightPixels;
        }

        /// <summary>
        /// 1.156.15: one HUD world point at a fixed stereo depth. Both eyes see this same
        /// world point; the offsets use the head camera axes and the cached view tangents,
        /// so a stereo projection matrix or an eye offset can never move it.
        /// </summary>
        public static Vec3 HudPoint(Vec3 headPosition, Vec3 forward, Vec3 right, Vec3 up,
            double tanHalfVertical, double aspect, double viewportX, double viewportY,
            double distanceMetres)
        {
            var f = Vec3.Normalize(forward);
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            var tan = tanHalfVertical < 0.05 ? 0.05 : tanHalfVertical;
            var wide = aspect > 0.001 ? aspect : 1.0;
            var halfHeight = tan * distanceMetres;
            var halfWidth = halfHeight * wide;
            return headPosition + f * distanceMetres +
                   r * ((viewportX * 2.0 - 1.0) * halfWidth) +
                   u * ((viewportY * 2.0 - 1.0) * halfHeight);
        }

        /// <summary>
        /// 1.156.15: a dock fly-in point that never crosses through the head. When the head
        /// turns during the slide, an old world start behind the face is pulled forward to
        /// the near comfort depth; both path ends then sit in front, and every point between
        /// them stays in front by the same interpolation.
        /// </summary>
        public static Vec3 SafeFlyPoint(Vec3 start, Vec3 target, double easedProgress,
            Vec3 cameraPosition, Vec3 cameraForward, double minForwardMetres)
        {
            var f = Vec3.Normalize(cameraForward);
            if (f.Length < 0.5)
            {
                return start + (target - start) * easedProgress;
            }

            var minDepth = minForwardMetres < 0.0 ? 0.0 : minForwardMetres;
            var safeStart = start;
            var startDepth = Vec3.Dot(start - cameraPosition, f);
            if (startDepth < minDepth)
            {
                safeStart = start + f * (minDepth - startDepth);
            }

            var safeTarget = target;
            var targetDepth = Vec3.Dot(target - cameraPosition, f);
            if (targetDepth < minDepth)
            {
                safeTarget = target + f * (minDepth - targetDepth);
            }

            return safeStart + (safeTarget - safeStart) * easedProgress;
        }

        /// <summary>Angle in degrees between two directions, for turning checks and reports.</summary>
        public static double AngleDegrees(Vec3 a, Vec3 b)
        {
            var na = Vec3.Normalize(a);
            var nb = Vec3.Normalize(b);
            var d = Vec3.Dot(na, nb);
            if (d > 1.0)
            {
                d = 1.0;
            }
            else if (d < -1.0)
            {
                d = -1.0;
            }

            return Math.Acos(d) / DegToRad;
        }
    }
}
