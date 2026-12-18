using System;

namespace LiftoffLyrics.Core
{
    /// <summary>Free room around a wall hit, measured with short rays back to the wall.</summary>
    public struct FreeSpace
    {
        public bool Valid;
        public double Width;
        public double Height;
        public double Left;
        public double Right;
        public double Up;
        public double Down;
        public string Reason;
    }

    /// <summary>The scale and standoff chosen for one word against one wall spot.</summary>
    public struct WallFitResult
    {
        public bool Valid;
        public double Scale;
        public double CapHeight;
        public double RowHeight;
        public double Width;
        public double Height;
        public double Standoff;
        public string Reason;
    }

    /// <summary>
    /// Fits one word to the real free space on the wall around its hit point. Short rays
    /// start just in front of the wall and go back to it at points across the word. A ray
    /// that misses the wall, hits a different collider, or lands on another plane means a
    /// corner, doorway, window opening or another surface. The word scales down to
    /// <see cref="MinScale"/> and is skipped when even that size does not fit.
    /// </summary>
    public static class WallFit
    {
        /// <summary>The smallest word size kept, as a share of the normal size.</summary>
        public const double MinScale = 0.60;

        /// <summary>Nearest a word may sit to the wall, in metres.</summary>
        public const double MinStandoff = PiecePlacement.LiftMetres;

        /// <summary>How far in front of the wall a probe starts, in metres.</summary>
        public const double ProbeOut = 0.05;

        /// <summary>How far behind the expected wall a probe looks, in metres.</summary>
        public const double ProbeBack = 0.08;

        /// <summary>Largest gap between the expected point and the ray hit, in metres.</summary>
        public const double PlaneTolerance = 0.06;

        /// <summary>Least normal agreement between the wall hit and a probe hit.</summary>
        public const double NormalDot = 0.95;

        /// <summary>
        /// Distance from the wall to the sign root. The neon glass tube is centred on the
        /// root, so its back half is added to keep the glass itself clear of the wall.
        /// </summary>
        public static double Standoff(WorldStyle style, double capHeight)
        {
            var clear = MinStandoff;
            if (style == WorldStyle.Neon)
            {
                clear += Math.Max(0.0, capHeight) * 0.05;
            }

            return clear;
        }

        /// <summary>The point a sign root sits at, lifted off the wall by the standoff.</summary>
        public static Vec3 PlacementPoint(Vec3 surfacePoint, Vec3 normalTowardCamera, WorldStyle style,
            double capHeight)
        {
            var normal = Vec3.Normalize(normalTowardCamera);
            return surfacePoint + normal * Standoff(style, capHeight);
        }

        /// <summary>
        /// Measure the free width and height around the point. The result is centred on the
        /// point and never larger than the two given half extents. A corner gives no room on
        /// one side and is rejected. A hole or a different surface in the rectangle is
        /// rejected, or the rectangle is shrunk until it clears the hole.
        /// </summary>
        public static FreeSpace Measure(IRayWorld world, Vec3 surfacePoint, Vec3 normalTowardCamera,
            Vec3 right, Vec3 up, int colliderId, double maxHalfWidth, double maxHalfHeight)
        {
            var space = new FreeSpace { Reason = "no wall" };
            if (world == null || maxHalfWidth <= 0.001 || maxHalfHeight <= 0.001)
            {
                return space;
            }

            var normal = Vec3.Normalize(normalTowardCamera);
            right = Vec3.Normalize(right);
            up = Vec3.Normalize(up);
            if (!OnSurface(world, surfacePoint, normal, right, up, colliderId, 0.0, 0.0))
            {
                space.Reason = "corner or other surface";
                return space;
            }

            var rightReach = Reach(world, surfacePoint, normal, right, up, colliderId, right, maxHalfWidth);
            var leftReach = Reach(world, surfacePoint, normal, right, up, colliderId, right * -1.0, maxHalfWidth);
            var upReach = Reach(world, surfacePoint, normal, right, up, colliderId, up, maxHalfHeight);
            var downReach = Reach(world, surfacePoint, normal, right, up, colliderId, up * -1.0, maxHalfHeight);

            var halfWidth = Math.Min(leftReach, rightReach);
            var halfHeight = Math.Min(upReach, downReach);
            space.Left = leftReach;
            space.Right = rightReach;
            space.Up = upReach;
            space.Down = downReach;
            if (halfWidth <= 0.005 || halfHeight <= 0.005)
            {
                space.Reason = "corner";
                return space;
            }

            if (!RectOnSurface(world, surfacePoint, normal, right, up, colliderId, halfWidth, halfHeight))
            {
                var low = 0.0;
                var high = 1.0;
                for (var i = 0; i < 4; i++)
                {
                    var middle = (low + high) * 0.5;
                    if (RectOnSurface(world, surfacePoint, normal, right, up, colliderId, halfWidth * middle,
                            halfHeight * middle))
                    {
                        low = middle;
                    }
                    else
                    {
                        high = middle;
                    }
                }

                if (low * halfWidth <= 0.01 || low * halfHeight <= 0.01)
                {
                    space.Reason = "opening or other surface";
                    return space;
                }

                halfWidth *= low;
                halfHeight *= low;
            }

            space.Valid = true;
            space.Reason = "wall";
            space.Width = halfWidth * 2.0;
            space.Height = halfHeight * 2.0;
            return space;
        }

        /// <summary>Fit the word to the measured space. Full size first, then down to 60%.</summary>
        public static WallFitResult Decide(double availableWidth, double availableHeight, double needWidth,
            double needHeight, double capHeight = 1.0, double rowHeight = 1.0, double margin = 0.0)
        {
            var fit = new WallFitResult
            {
                Scale = MinScale,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                Reason = "too small"
            };
            if (needWidth <= 0.0 || needHeight <= 0.0 || double.IsNaN(needWidth) ||
                double.IsNaN(needHeight) || double.IsNaN(availableWidth) || double.IsNaN(availableHeight))
            {
                return fit;
            }

            var usableWidth = availableWidth - Math.Max(0.0, margin) * 2.0;
            var usableHeight = availableHeight - Math.Max(0.0, margin) * 2.0;
            if (usableWidth <= 0.0 || usableHeight <= 0.0)
            {
                fit.Width = needWidth * MinScale;
                fit.Height = needHeight * MinScale;
                return fit;
            }

            if (usableWidth + 1e-9 >= needWidth && usableHeight + 1e-9 >= needHeight)
            {
                fit.Valid = true;
                fit.Scale = 1.0;
                fit.Width = needWidth;
                fit.Height = needHeight;
                fit.CapHeight = capHeight;
                fit.RowHeight = rowHeight;
                fit.Reason = "fits";
                return fit;
            }

            var scale = Math.Min(usableWidth / needWidth, usableHeight / needHeight);
            if (scale < MinScale)
            {
                fit.Width = needWidth * MinScale;
                fit.Height = needHeight * MinScale;
                fit.CapHeight = capHeight * MinScale;
                fit.RowHeight = rowHeight * MinScale;
                fit.Scale = MinScale;
                fit.Reason = "too small";
                return fit;
            }

            fit.Valid = true;
            fit.Scale = Math.Min(1.0, scale);
            fit.Width = needWidth * fit.Scale;
            fit.Height = needHeight * fit.Scale;
            fit.CapHeight = capHeight * fit.Scale;
            fit.RowHeight = rowHeight * fit.Scale;
            fit.Reason = "scaled";
            return fit;
        }

        /// <summary>Measure around one point and fit a word to it.</summary>
        public static WallFitResult Fit(IRayWorld world, Vec3 surfacePoint, Vec3 normalTowardCamera,
            Vec3 right, Vec3 up, int colliderId, double needWidth, double needHeight, double capHeight,
            double rowHeight, WorldStyle style, double margin, out FreeSpace space)
        {
            var maxHalfWidth = Math.Max(0.05, (needWidth + Math.Max(0.0, margin) * 2.0) * 0.5);
            var maxHalfHeight = Math.Max(0.05, (needHeight + Math.Max(0.0, margin) * 2.0) * 0.5);
            space = Measure(world, surfacePoint, normalTowardCamera, right, up, colliderId, maxHalfWidth,
                maxHalfHeight);
            WallFitResult fit;
            if (!space.Valid)
            {
                fit = new WallFitResult
                {
                    Valid = false,
                    Scale = MinScale,
                    CapHeight = capHeight,
                    RowHeight = rowHeight,
                    Width = needWidth * MinScale,
                    Height = needHeight * MinScale,
                    Standoff = Standoff(style, capHeight),
                    Reason = space.Reason
                };
                return fit;
            }

            fit = Decide(space.Width, space.Height, needWidth, needHeight, capHeight, rowHeight, margin);
            fit.Standoff = Standoff(style, fit.Valid ? fit.CapHeight : capHeight);
            return fit;
        }

        private static double Reach(IRayWorld world, Vec3 surfacePoint, Vec3 normal, Vec3 right, Vec3 up,
            int colliderId, Vec3 direction, double maxReach)
        {
            if (maxReach <= 0.001)
            {
                return 0.0;
            }

            if (OnSurface(world, surfacePoint, normal, right, up, colliderId, direction.X * maxReach,
                    direction.Y * maxReach))
            {
                return maxReach;
            }

            var low = 0.0;
            var high = maxReach;
            for (var i = 0; i < 5; i++)
            {
                var middle = (low + high) * 0.5;
                if (OnSurface(world, surfacePoint, normal, right, up, colliderId, direction.X * middle,
                        direction.Y * middle))
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        /// <summary>True when the ray lands on the same wall collider on the same plane.</summary>
        public static bool OnSurface(IRayWorld world, Vec3 surfacePoint, Vec3 normal, Vec3 right, Vec3 up,
            int colliderId, double dx, double dy)
        {
            if (world == null)
            {
                return false;
            }

            var expected = surfacePoint + right * dx + up * dy;
            var from = expected + normal * ProbeOut;
            RayHit hit;
            if (!world.Cast(from, normal * -1.0, ProbeOut + ProbeBack, out hit))
            {
                return false;
            }

            if (hit.Id != colliderId)
            {
                return false;
            }

            var hitNormal = Vec3.Normalize(hit.Normal);
            if (Vec3.Dot(hitNormal, normal) < NormalDot)
            {
                return false;
            }

            return (hit.Point - expected).Length <= PlaneTolerance;
        }

        private static bool RectOnSurface(IRayWorld world, Vec3 surfacePoint, Vec3 normal, Vec3 right, Vec3 up,
            int colliderId, double halfWidth, double halfHeight)
        {
            if (halfWidth <= 0.001 || halfHeight <= 0.001)
            {
                return false;
            }

            for (var ix = 0; ix < 5; ix++)
            {
                var fx = -1.0 + ix * 0.5;
                for (var iy = 0; iy < 3; iy++)
                {
                    var fy = -1.0 + iy;
                    if (ix == 2 && iy == 1)
                    {
                        continue;
                    }

                    if (!OnSurface(world, surfacePoint, normal, right, up, colliderId, fx * halfWidth,
                            fy * halfHeight))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
