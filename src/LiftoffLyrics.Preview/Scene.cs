using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Preview
{
    /// <summary>One flat rectangle in the world, with the material the renderer draws on it.</summary>
    internal sealed class Quad
    {
        public Vec3 Centre;
        public Vec3 Right;
        public Vec3 Up;
        public Vec3 Normal;
        public double HalfWidth;
        public double HalfHeight;
        public string Material;
        public double TileMetres;

        public static Quad Make(Vec3 centre, Vec3 right, Vec3 up, double halfWidth, double halfHeight,
            string material, double tileMetres)
        {
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            return new Quad
            {
                Centre = centre,
                Right = r,
                Up = u,
                Normal = Vec3.Normalize(Vec3.Cross(r, u)) * -1.0,
                HalfWidth = halfWidth,
                HalfHeight = halfHeight,
                Material = material,
                TileMetres = tileMetres
            };
        }

        /// <summary>Corner i: 0 bottom-left, 1 bottom-right, 2 top-right, 3 top-left.</summary>
        public Vec3 Corner(int index)
        {
            var sx = (index == 1 || index == 2) ? 1.0 : -1.0;
            var sy = (index == 2 || index == 3) ? 1.0 : -1.0;
            return Centre + Right * (HalfWidth * sx) + Up * (HalfHeight * sy);
        }
    }

    /// <summary>A camera with a symmetric perspective view, like the drone camera in the game.</summary>
    internal sealed class Camera
    {
        public Vec3 Position;
        public Vec3 Forward;
        public Vec3 Right;
        public Vec3 Up;
        public double HorizontalFovDeg = 90.0;
        public int Width = 1920;
        public int Height = 1080;

        /// <summary>
        /// A camera looking along yaw and pitch. <paramref name="rollDeg"/> tilts the view
        /// around the look direction, the way a drone rolls in a fast turn. Zero leaves the
        /// picture exactly as before.
        /// </summary>
        public static Camera Make(Vec3 position, double yawDeg, double pitchDeg, double rollDeg = 0.0)
        {
            var yaw = yawDeg * Math.PI / 180.0;
            var pitch = pitchDeg * Math.PI / 180.0;
            var forward = new Vec3(Math.Sin(yaw) * Math.Cos(pitch), Math.Sin(pitch),
                Math.Cos(yaw) * Math.Cos(pitch));
            var right = new Vec3(Math.Cos(yaw), 0, -Math.Sin(yaw));
            var up = Vec3.Normalize(Vec3.Cross(forward, right));

            if (Math.Abs(rollDeg) > 1e-9)
            {
                var roll = rollDeg * Math.PI / 180.0;
                var cos = Math.Cos(roll);
                var sin = Math.Sin(roll);
                var rolledRight = right * cos + up * sin;
                var rolledUp = up * cos + right * -sin;
                right = Vec3.Normalize(rolledRight);
                up = Vec3.Normalize(rolledUp);
            }

            return new Camera { Position = position, Forward = forward, Right = right, Up = up };
        }

        public double TanHalfH
        {
            get { return Math.Tan(HorizontalFovDeg * 0.5 * Math.PI / 180.0); }
        }

        public double TanHalfV
        {
            get { return TanHalfH * Height / (double)Width; }
        }

        /// <summary>Ray direction through a viewport point, 0..1 with 0 at the bottom.</summary>
        public Vec3 Ray(double x, double y)
        {
            var nx = (2.0 * x - 1.0) * TanHalfH;
            var ny = (2.0 * y - 1.0) * TanHalfV;
            return Vec3.Normalize(Forward + Right * nx + Up * ny);
        }

        /// <summary>Screen position in pixels. False when the point is behind the camera.</summary>
        public bool Project(Vec3 point, out double px, out double py)
        {
            var rel = point - Position;
            var z = Vec3.Dot(rel, Forward);
            if (z <= 0.05)
            {
                px = 0;
                py = 0;
                return false;
            }

            var nx = Vec3.Dot(rel, Right) / z / TanHalfH;
            var ny = Vec3.Dot(rel, Up) / z / TanHalfV;
            px = (nx * 0.5 + 0.5) * Width;
            py = (0.5 - ny * 0.5) * Height;
            return true;
        }
    }

    internal struct SceneHit
    {
        public int QuadIndex;
        public Vec3 Point;
        public Vec3 Normal;
        public double Distance;
    }

    /// <summary>A small level: walls, floors, signs. Only what the preview needs.</summary>
    internal sealed class Scene
    {
        public readonly List<Quad> Quads = new List<Quad>();

        public void Add(Quad quad)
        {
            Quads.Add(quad);
        }

        /// <summary>A wall that faces -Z (into the street) unless a normal is given by the corner order.</summary>
        public void Wall(double x, double y, double z, double width, double height, string material, double tile)
        {
            Add(Quad.Make(new Vec3(x, y + height * 0.5, z), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                width * 0.5, height * 0.5, material, tile));
        }

        /// <summary>
        /// A wall along the street, from zNear to zFar. leftSide walls sit on -X and face +X;
        /// rightSide walls sit on +X and face -X. Text reads correctly on both.
        /// </summary>
        public void SideWall(double x, double zNear, double zFar, double height, string material, double tile,
            bool leftSide, double yBottom = 0.0)
        {
            var length = Math.Abs(zFar - zNear);
            var right = leftSide ? new Vec3(0, 0, 1) : new Vec3(0, 0, -1);
            var centreZ = leftSide ? Math.Min(zNear, zFar) + length * 0.5 : Math.Max(zNear, zFar) - length * 0.5;
            Add(Quad.Make(new Vec3(x, yBottom + height * 0.5, centreZ), right,
                new Vec3(0, 1, 0), length * 0.5, height * 0.5, material, tile));
        }

        public void Floor(double x, double z, double width, double length, string material, double tile,
            double y = 0.0)
        {
            Add(Quad.Make(new Vec3(x, y, z + length * 0.5), new Vec3(1, 0, 0), new Vec3(0, 0, 1),
                width * 0.5, length * 0.5, material, tile));
        }

        public bool Raycast(Vec3 origin, Vec3 direction, double maxDistance, out SceneHit hit)
        {
            hit = new SceneHit { Distance = double.MaxValue, QuadIndex = -1 };
            var found = false;
            for (var i = 0; i < Quads.Count; i++)
            {
                var quad = Quads[i];
                var facing = Vec3.Dot(direction, quad.Normal);
                if (Math.Abs(facing) < 1e-6)
                {
                    continue;
                }

                var t = Vec3.Dot(quad.Centre - origin, quad.Normal) / facing;
                if (t <= 0.05 || t > maxDistance || t >= hit.Distance)
                {
                    continue;
                }

                var point = origin + direction * t;
                var local = point - quad.Centre;
                if (Math.Abs(Vec3.Dot(local, quad.Right)) > quad.HalfWidth ||
                    Math.Abs(Vec3.Dot(local, quad.Up)) > quad.HalfHeight)
                {
                    continue;
                }

                var normal = facing < 0 ? quad.Normal : quad.Normal * -1.0;
                hit = new SceneHit { QuadIndex = i, Point = point, Normal = normal, Distance = t };
                found = true;
            }

            return found;
        }
    }
}
