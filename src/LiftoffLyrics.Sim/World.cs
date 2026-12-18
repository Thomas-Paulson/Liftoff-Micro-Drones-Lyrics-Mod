using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Sim
{
    /// <summary>
    /// A stand-in level: flat quads (walls, floors, ceilings), boxes and a curved wall. Rays are
    /// answered here instead of by Unity, so the plugin's own search runs with no game. A surface
    /// with <see cref="Surface.Drawn"/> false is a bare collider, the thing the game puts in front
    /// of the wall it draws.
    /// </summary>
    internal sealed class World : IRayWorld
    {
        public enum Shape
        {
            Quad,
            Cylinder
        }

        internal sealed class Surface
        {
            public int Id;
            public string Name;
            public bool Drawn = true;
            public Shape Kind;

            // Quad.
            public Vec3 Centre;
            public Vec3 Right;
            public Vec3 Up;
            public Vec3 Normal;
            public double HalfWidth;
            public double HalfHeight;

            // Cylinder: a vertical wall around an axis, seen from inside.
            public Vec3 Axis;
            public double Radius;
            public double Bottom;
            public double Top;
            public double FromDegrees;
            public double SweepDegrees;

            public Vec3 HalfExtents()
            {
                if (Kind == Shape.Quad)
                {
                    return new Vec3(
                        HalfWidth * Math.Abs(Right.X) + HalfHeight * Math.Abs(Up.X) + 0.05 * Math.Abs(Normal.X),
                        HalfWidth * Math.Abs(Right.Y) + HalfHeight * Math.Abs(Up.Y) + 0.05 * Math.Abs(Normal.Y),
                        HalfWidth * Math.Abs(Right.Z) + HalfHeight * Math.Abs(Up.Z) + 0.05 * Math.Abs(Normal.Z));
                }

                var arc = Radius * SweepDegrees * Math.PI / 180.0;
                var half = Math.Min(arc * 0.5, 6.0) * 0.71;
                return new Vec3(half, (Top - Bottom) * 0.5, half);
            }
        }

        public readonly List<Surface> Surfaces = new List<Surface>();
        private int _nextId = 1;

        public void Quad(Vec3 centre, Vec3 right, Vec3 up, double halfWidth, double halfHeight, string name,
            bool drawn = true)
        {
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            Surfaces.Add(new Surface
            {
                Id = _nextId++,
                Name = name,
                Drawn = drawn,
                Kind = Shape.Quad,
                Centre = centre,
                Right = r,
                Up = u,
                Normal = Vec3.Normalize(Vec3.Cross(r, u)) * -1.0,
                HalfWidth = halfWidth,
                HalfHeight = halfHeight
            });
        }

        /// <summary>A wall across the level, facing -Z, at z.</summary>
        public void Wall(double x, double yBottom, double z, double width, double height, string name,
            bool drawn = true)
        {
            Quad(new Vec3(x, yBottom + height * 0.5, z), new Vec3(1, 0, 0), new Vec3(0, 1, 0), width * 0.5,
                height * 0.5, name, drawn);
        }

        /// <summary>A wall along the level on a side, facing the middle.</summary>
        public void SideWall(double x, double zFrom, double zTo, double height, string name, bool drawn = true,
            double yBottom = 0.0)
        {
            var length = Math.Abs(zTo - zFrom);
            var right = zTo > zFrom ? new Vec3(0, 0, 1) : new Vec3(0, 0, -1);
            var centreZ = (zFrom + zTo) * 0.5;
            Quad(new Vec3(x, yBottom + height * 0.5, centreZ), right, new Vec3(0, 1, 0), length * 0.5,
                height * 0.5, name, drawn);
        }

        public void Floor(double width, double zFrom, double zTo, string name, double y = 0.0)
        {
            var length = Math.Abs(zTo - zFrom);
            Quad(new Vec3(0, y, (zFrom + zTo) * 0.5), new Vec3(1, 0, 0), new Vec3(0, 0, 1), width * 0.5,
                length * 0.5, name);
        }

        public void Ceiling(double width, double zFrom, double zTo, string name, double y)
        {
            Quad(new Vec3(0, y, (zFrom + zTo) * 0.5), new Vec3(1, 0, 0), new Vec3(0, 0, 1), width * 0.5,
                length(zFrom, zTo) * 0.5, name);
        }

        private static double length(double a, double b)
        {
            return Math.Abs(b - a);
        }

        /// <summary>A solid box made of six quads that share one id, like one collider.</summary>
        public void Box(Vec3 min, Vec3 max, string name, bool drawn = true)
        {
            var id = _nextId++;
            var extents = (max - min) * 0.5;
            var centre = (min + max) * 0.5;

            Face(id, name, drawn, centre, new Vec3(1, 0, 0), new Vec3(0, 1, 0), extents.Z, extents.Y,
                centre + new Vec3(0, 0, extents.Z));
            Face(id, name, drawn, centre, new Vec3(-1, 0, 0), new Vec3(0, 1, 0), extents.Z, extents.Y,
                centre - new Vec3(0, 0, extents.Z));
            Face(id, name, drawn, centre, new Vec3(0, 0, 1), new Vec3(0, 1, 0), extents.X, extents.Y,
                centre + new Vec3(extents.X, 0, 0));
            Face(id, name, drawn, centre, new Vec3(0, 0, -1), new Vec3(0, 1, 0), extents.X, extents.Y,
                centre - new Vec3(extents.X, 0, 0));
            Face(id, name, drawn, centre, new Vec3(1, 0, 0), new Vec3(0, 0, -1), extents.X, extents.Z,
                centre + new Vec3(0, extents.Y, 0));
            Face(id, name, drawn, centre, new Vec3(1, 0, 0), new Vec3(0, 0, 1), extents.X, extents.Z,
                centre - new Vec3(0, extents.Y, 0));
        }

        private void Face(int id, string name, bool drawn, Vec3 centre, Vec3 right, Vec3 up, double halfWidth,
            double halfHeight, Vec3 faceCentre)
        {
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            Surfaces.Add(new Surface
            {
                Id = id,
                Name = name,
                Drawn = drawn,
                Kind = Shape.Quad,
                Centre = faceCentre,
                Right = r,
                Up = u,
                Normal = Vec3.Normalize(Vec3.Cross(r, u)) * -1.0,
                HalfWidth = halfWidth,
                HalfHeight = halfHeight
            });
        }

        /// <summary>A vertical curved wall seen from inside: a curved level wall, a pipe, a tunnel.</summary>
        public void Curve(Vec3 axis, double radius, double bottom, double top, double fromDegrees,
            double sweepDegrees, string name)
        {
            Surfaces.Add(new Surface
            {
                Id = _nextId++,
                Name = name,
                Drawn = true,
                Kind = Shape.Cylinder,
                Axis = axis,
                Radius = radius,
                Bottom = bottom,
                Top = top,
                FromDegrees = fromDegrees,
                SweepDegrees = sweepDegrees
            });
        }

        public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
        {
            hit = new RayHit { Distance = double.MaxValue, Id = 0, Name = string.Empty };
            var found = false;
            for (var i = 0; i < Surfaces.Count; i++)
            {
                var surface = Surfaces[i];
                Vec3 point;
                Vec3 normal;
                double distance;
                var got = surface.Kind == Shape.Quad
                    ? CastQuad(surface, origin, direction, maxDistance, out point, out normal, out distance)
                    : CastCylinder(surface, origin, direction, maxDistance, out point, out normal, out distance);

                if (!got || distance >= hit.Distance)
                {
                    continue;
                }

                found = true;
                hit = new RayHit
                {
                    Point = point,
                    Normal = normal,
                    Distance = distance,
                    Id = surface.Id,
                    Name = surface.Name,
                    Drawn = surface.Drawn,
                    Own = false,
                    HalfExtents = surface.HalfExtents()
                };
            }

            return found;
        }

        private static bool CastQuad(Surface quad, Vec3 origin, Vec3 direction, double maxDistance, out Vec3 point,
            out Vec3 normal, out double distance)
        {
            point = Vec3.Zero;
            normal = Vec3.Up;
            distance = 0.0;

            var facing = Vec3.Dot(direction, quad.Normal);
            if (Math.Abs(facing) < 1e-6)
            {
                return false;
            }

            var t = Vec3.Dot(quad.Centre - origin, quad.Normal) / facing;
            if (t <= 0.01 || t > maxDistance)
            {
                return false;
            }

            var local = origin + direction * t - quad.Centre;
            if (Math.Abs(Vec3.Dot(local, quad.Right)) > quad.HalfWidth ||
                Math.Abs(Vec3.Dot(local, quad.Up)) > quad.HalfHeight)
            {
                return false;
            }

            distance = t;
            point = origin + direction * t;
            normal = facing < 0.0 ? quad.Normal : quad.Normal * -1.0;
            return true;
        }

        private static bool CastCylinder(Surface wall, Vec3 origin, Vec3 direction, double maxDistance, out Vec3 point,
            out Vec3 normal, out double distance)
        {
            point = Vec3.Zero;
            normal = Vec3.Up;
            distance = 0.0;

            var ox = origin.X - wall.Axis.X;
            var oz = origin.Z - wall.Axis.Z;
            var dx = direction.X;
            var dz = direction.Z;
            var a = dx * dx + dz * dz;
            if (a < 1e-9)
            {
                return false;
            }

            var b = 2.0 * (ox * dx + oz * dz);
            var c = ox * ox + oz * oz - wall.Radius * wall.Radius;
            var disc = b * b - 4.0 * a * c;
            if (disc < 0.0)
            {
                return false;
            }

            var root = Math.Sqrt(disc);
            var t = (-b - root) / (2.0 * a);
            if (t <= 0.01)
            {
                t = (-b + root) / (2.0 * a);
            }

            if (t <= 0.01 || t > maxDistance)
            {
                return false;
            }

            var hitPoint = origin + direction * t;
            if (hitPoint.Y < wall.Bottom || hitPoint.Y > wall.Top)
            {
                return false;
            }

            var angle = Math.Atan2(hitPoint.Z - wall.Axis.Z, hitPoint.X - wall.Axis.X) * 180.0 / Math.PI;
            var delta = angle - wall.FromDegrees;
            while (delta < 0.0)
            {
                delta += 360.0;
            }

            while (delta >= 360.0)
            {
                delta -= 360.0;
            }

            if (delta > wall.SweepDegrees)
            {
                return false;
            }

            var radial = Vec3.Normalize(new Vec3(hitPoint.X - wall.Axis.X, 0.0, hitPoint.Z - wall.Axis.Z));
            distance = t;
            point = hitPoint;
            normal = radial * -1.0;
            return true;
        }
    }

    /// <summary>One pose of the drone camera.</summary>
    internal struct Pose
    {
        public Vec3 Position;
        public Vec3 Forward;
        public Vec3 Right;
        public Vec3 Up;
        public double TanHorizontal;
        public double TanVertical;

        public static Pose Make(Vec3 position, double yawDegrees, double pitchDegrees, double rollDegrees)
        {
            var yaw = yawDegrees * Math.PI / 180.0;
            var pitch = pitchDegrees * Math.PI / 180.0;
            var forward = Vec3.Normalize(new Vec3(Math.Sin(yaw) * Math.Cos(pitch), Math.Sin(pitch),
                Math.Cos(yaw) * Math.Cos(pitch)));
            var right = new Vec3(Math.Cos(yaw), 0.0, -Math.Sin(yaw));
            var up = Vec3.Normalize(Vec3.Cross(forward, right));

            if (Math.Abs(rollDegrees) > 1e-9)
            {
                var roll = rollDegrees * Math.PI / 180.0;
                var cos = Math.Cos(roll);
                var sin = Math.Sin(roll);
                var rolledRight = right * cos + up * sin;
                var rolledUp = up * cos + right * -sin;
                right = Vec3.Normalize(rolledRight);
                up = Vec3.Normalize(rolledUp);
            }

            var tanV = Math.Tan(30.0 * Math.PI / 180.0);
            var pose = new Pose();
            pose.Position = position;
            pose.Forward = forward;
            pose.Right = right;
            pose.Up = up;
            pose.TanVertical = tanV;
            pose.TanHorizontal = tanV * 16.0 / 9.0;
            return pose;
        }

        public ScanView View()
        {
            var view = new ScanView();
            view.Position = Position;
            view.Forward = Forward;
            view.Right = Right;
            view.Up = Up;
            view.TanHalfHorizontal = TanHorizontal;
            view.TanHalfVertical = TanVertical;
            return view;
        }
    }

    internal struct Waypoint
    {
        public double T;
        public Vec3 Position;
        public double Yaw;
        public double Pitch;
        public double Roll;

        public Waypoint(double t, Vec3 position, double yaw, double pitch, double roll)
        {
            T = t;
            Position = position;
            Yaw = yaw;
            Pitch = pitch;
            Roll = roll;
        }
    }

    /// <summary>The drone's flight through a level: a smooth line through a few waypoints.</summary>
    internal sealed class FlightPath
    {
        private readonly Waypoint[] _points;

        public FlightPath(params Waypoint[] points)
        {
            _points = points;
        }

        public double Duration
        {
            get { return _points[_points.Length - 1].T; }
        }

        public Pose At(double t)
        {
            if (t <= _points[0].T)
            {
                return Make(_points[0].Position, _points[0].Yaw, _points[0].Pitch, _points[0].Roll);
            }

            for (var i = 1; i < _points.Length; i++)
            {
                if (t > _points[i].T)
                {
                    continue;
                }

                var a = _points[i - 1];
                var b = _points[i];
                var span = Math.Max(1e-6, b.T - a.T);
                var u = (t - a.T) / span;
                u = u * u * (3.0 - 2.0 * u);
                var position = a.Position + (b.Position - a.Position) * u;
                return Make(position, a.Yaw + (b.Yaw - a.Yaw) * u, a.Pitch + (b.Pitch - a.Pitch) * u,
                    a.Roll + (b.Roll - a.Roll) * u);
            }

            var last = _points[_points.Length - 1];
            return Make(last.Position, last.Yaw, last.Pitch, last.Roll);
        }

        private static Pose Make(Vec3 position, double yaw, double pitch, double roll)
        {
            return Pose.Make(position, yaw, pitch, roll);
        }
    }

    /// <summary>A level, a flight and what the level is for.</summary>
    internal sealed class Level
    {
        public string Name;
        public string Note;
        public World World;
        public FlightPath Path;
    }
}
