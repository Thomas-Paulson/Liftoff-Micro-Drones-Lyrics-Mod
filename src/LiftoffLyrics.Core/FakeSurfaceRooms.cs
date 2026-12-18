using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The fake rooms for the extra surface families: a ramp, a low ceiling, a circle of thin
    /// posts and a rail. Each room answers rays the same way the game does and exposes its
    /// surfaces for the offline checks.
    /// </summary>
    public sealed class FakeSurfaceRoom : IRayWorld
    {
        public sealed class Surface
        {
            public int Id;
            public string Name;
            public string Kind;
            public bool Drawn = true;
            public Vec3 Centre;
            public Vec3 Right;
            public Vec3 Up;
            public Vec3 Normal;
            public double HalfWidth;
            public double HalfHeight;
            public double Thickness = 0.05;

            public Vec3 HalfExtents()
            {
                return new Vec3(
                    HalfWidth * Math.Abs(Right.X) + HalfHeight * Math.Abs(Up.X) +
                    Thickness * Math.Abs(Normal.X),
                    HalfWidth * Math.Abs(Right.Y) + HalfHeight * Math.Abs(Up.Y) +
                    Thickness * Math.Abs(Normal.Y),
                    HalfWidth * Math.Abs(Right.Z) + HalfHeight * Math.Abs(Up.Z) +
                    Thickness * Math.Abs(Normal.Z));
            }
        }

        public sealed class CurvedSurface
        {
            public int Id;
            public string Name;
            public string Kind;
            public bool Drawn = true;
            public double CentreX;
            public double CentreZ;
            public double Radius;
            public double HalfAngle;
            public double MinY;
            public double MaxY;

            public Vec3 HalfExtents()
            {
                var zReach = Radius * (1.0 - Math.Cos(HalfAngle));
                return new Vec3(Radius * Math.Sin(HalfAngle), (MaxY - MinY) * 0.5, zReach * 0.5 + 0.05);
            }
        }

        public readonly List<Surface> Surfaces = new List<Surface>();
        public readonly List<CurvedSurface> CurvedSurfaces = new List<CurvedSurface>();
        private int _nextId = 1;

        /// <summary>
        /// Add a vertical cylindrical wall that bends away from the camera. The near centre
        /// sits at zNear; the radius and half angle set how sharply it curves.
        /// </summary>
        public void CurvedWall(double zNear, double radius, double halfAngleDegrees, double centreX,
            double minY, double maxY, string name, string kind)
        {
            CurvedSurfaces.Add(new CurvedSurface
            {
                Id = _nextId++,
                Name = name,
                Kind = kind,
                CentreX = centreX,
                CentreZ = zNear + radius,
                Radius = radius,
                HalfAngle = halfAngleDegrees * Math.PI / 180.0,
                MinY = minY,
                MaxY = maxY
            });
        }

        public void Quad(Vec3 centre, Vec3 right, Vec3 up, double halfWidth, double halfHeight,
            string name, string kind)
        {
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            Surfaces.Add(new Surface
            {
                Id = _nextId++,
                Name = name,
                Kind = kind,
                Centre = centre,
                Right = r,
                Up = u,
                Normal = Vec3.Normalize(Vec3.Cross(r, u)) * -1.0,
                HalfWidth = halfWidth,
                HalfHeight = halfHeight
            });
        }

        public void Box(Vec3 min, Vec3 max, string name, string kind)
        {
            var id = _nextId++;
            var extents = (max - min) * 0.5;
            var centre = (min + max) * 0.5;
            AddFace(id, name, kind, centre, new Vec3(1, 0, 0), new Vec3(0, 1, 0), extents.Z, extents.Y,
                centre + new Vec3(0, 0, extents.Z));
            AddFace(id, name, kind, centre, new Vec3(-1, 0, 0), new Vec3(0, 1, 0), extents.Z, extents.Y,
                centre - new Vec3(0, 0, extents.Z));
            AddFace(id, name, kind, centre, new Vec3(0, 0, 1), new Vec3(0, 1, 0), extents.X, extents.Y,
                centre + new Vec3(extents.X, 0, 0));
            AddFace(id, name, kind, centre, new Vec3(0, 0, -1), new Vec3(0, 1, 0), extents.X, extents.Y,
                centre - new Vec3(extents.X, 0, 0));
            AddFace(id, name, kind, centre, new Vec3(1, 0, 0), new Vec3(0, 0, -1), extents.X, extents.Z,
                centre + new Vec3(0, extents.Y, 0));
            AddFace(id, name, kind, centre, new Vec3(1, 0, 0), new Vec3(0, 0, 1), extents.X, extents.Z,
                centre - new Vec3(0, extents.Y, 0));
        }

        private void AddFace(int id, string name, string kind, Vec3 centre, Vec3 right, Vec3 up,
            double halfWidth, double halfHeight, Vec3 faceCentre)
        {
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            var normal = Vec3.Normalize(Vec3.Cross(r, u));
            // Make the outward face normal point away from the box centre.
            if (Vec3.Dot(normal, faceCentre - centre) < 0.0)
            {
                normal = normal * -1.0;
            }

            Surfaces.Add(new Surface
            {
                Id = id,
                Name = name,
                Kind = kind,
                Centre = faceCentre,
                Right = r,
                Up = u,
                Normal = normal,
                HalfWidth = halfWidth,
                HalfHeight = halfHeight
            });
        }

        public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
        {
            hit = new RayHit();
            var found = false;
            var nearest = maxDistance;
            for (var i = 0; i < Surfaces.Count; i++)
            {
                var surface = Surfaces[i];
                if (!surface.Drawn)
                {
                    continue;
                }

                Vec3 point, normal;
                double distance;
                if (!CastQuad(surface, origin, direction, nearest, out point, out normal, out distance))
                {
                    continue;
                }

                if (distance >= nearest && found)
                {
                    continue;
                }

                found = true;
                nearest = distance;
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

            for (var i = 0; i < CurvedSurfaces.Count; i++)
            {
                var surface = CurvedSurfaces[i];
                if (!surface.Drawn)
                {
                    continue;
                }

                Vec3 point, normal;
                double distance;
                if (!CastCurved(surface, origin, direction, nearest, out point, out normal, out distance))
                {
                    continue;
                }

                if (distance >= nearest && found)
                {
                    continue;
                }

                found = true;
                nearest = distance;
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

        private static bool CastCurved(CurvedSurface surface, Vec3 origin, Vec3 direction,
            double maxDistance, out Vec3 point, out Vec3 normal, out double distance)
        {
            point = Vec3.Zero;
            normal = Vec3.Up;
            distance = 0.0;
            var ox = origin.X - surface.CentreX;
            var oz = origin.Z - surface.CentreZ;
            var a = direction.X * direction.X + direction.Z * direction.Z;
            if (a < 1e-9)
            {
                return false;
            }

            var b = 2.0 * (ox * direction.X + oz * direction.Z);
            var c = ox * ox + oz * oz - surface.Radius * surface.Radius;
            var disc = b * b - 4.0 * a * c;
            if (disc < 0.0)
            {
                return false;
            }

            var root = Math.Sqrt(disc);
            var best = double.MaxValue;
            for (var k = 0; k < 2; k++)
            {
                var t = (-b + (k == 0 ? -root : root)) / (2.0 * a);
                if (t <= 0.01 || t > maxDistance || t >= best)
                {
                    continue;
                }

                var pointNow = origin + direction * t;
                if (pointNow.Y < surface.MinY || pointNow.Y > surface.MaxY)
                {
                    continue;
                }

                var dx = pointNow.X - surface.CentreX;
                var dz = pointNow.Z - surface.CentreZ;
                var theta = Math.Atan2(dx, -dz);
                if (Math.Abs(theta) > surface.HalfAngle + 1e-6)
                {
                    continue;
                }

                var radial = Vec3.Normalize(new Vec3(dx, 0.0, dz));
                if (Vec3.Dot(radial, origin - pointNow) < 0.0)
                {
                    radial = radial * -1.0;
                }

                best = t;
                distance = t;
                point = pointNow;
                normal = radial;
            }

            return best < double.MaxValue;
        }

        private static bool CastQuad(Surface quad, Vec3 origin, Vec3 direction, double maxDistance,
            out Vec3 point, out Vec3 normal, out double distance)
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

        public Surface Find(string name)
        {
            for (var i = 0; i < Surfaces.Count; i++)
            {
                if (string.Equals(Surfaces[i].Name, name, StringComparison.Ordinal))
                {
                    return Surfaces[i];
                }
            }

            return null;
        }

        /// <summary>A floor, a back wall and a ramp rising away from the camera.</summary>
        public static FakeSurfaceRoom Ramp()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 0.0, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 8.0, 8.0,
                "floor", "floor");
            room.Quad(new Vec3(0.0, 4.0, 12.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 8.0, 4.0,
                "back wall", "wall");
            // Ramp from (z=2, y=0) up to (z=10, y=4). Its up axis points uphill.
            var uphill = Vec3.Normalize(new Vec3(0.0, 4.0, 8.0));
            room.Quad(new Vec3(0.0, 2.0, 6.0), new Vec3(1, 0, 0), uphill, 4.0, 4.47213595,
                "ramp", "ramp");
            return room;
        }

        /// <summary>A low flat ceiling over a floor, with a back wall.</summary>
        public static FakeSurfaceRoom LowCeiling()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 0.0, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 8.0, 8.0,
                "floor", "floor");
            room.Quad(new Vec3(0.0, 4.0, 12.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 8.0, 4.0,
                "back wall", "wall");
            room.Quad(new Vec3(0.0, 2.4, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, -1), 6.0, 5.0,
                "low ceiling", "ceiling");
            return room;
        }

        /// <summary>A ring of thin posts around the camera, over a floor with a back wall.</summary>
        public static FakeSurfaceRoom PillarCircle()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 0.0, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 8.0, 8.0,
                "floor", "floor");
            room.Quad(new Vec3(0.0, 4.0, 12.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 8.0, 4.0,
                "back wall", "wall");
            for (var i = 0; i < 8; i++)
            {
                var angle = i * Math.PI / 4.0;
                var x = Math.Cos(angle) * 3.0;
                var z = 3.0 + Math.Sin(angle) * 3.0;
                room.Box(new Vec3(x - 0.08, 0.0, z - 0.08), new Vec3(x + 0.08, 3.2, z + 0.08),
                    "post " + (i + 1), "post");
            }

            return room;
        }

        /// <summary>A gently curved wall in front of the camera, with a floor and back wall.</summary>
        public static FakeSurfaceRoom CurvedWall(double radius = 6.0, double halfAngleDegrees = 45.0)
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 0.0, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 8.0, 8.0,
                "floor", "floor");
            room.Quad(new Vec3(0.0, 4.0, 16.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 8.0, 4.0,
                "back wall", "wall");
            room.CurvedWall(7.0, radius, halfAngleDegrees, 0.0, 0.0, 5.0, "curved wall", "wall");
            return room;
        }

        /// <summary>A horizontal rail in front of the camera, with a back wall behind it.</summary>
        public static FakeSurfaceRoom Rail()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 0.0, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 8.0, 8.0,
                "floor", "floor");
            room.Quad(new Vec3(0.0, 4.0, 12.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 8.0, 4.0,
                "back wall", "wall");
            room.Box(new Vec3(-3.0, 1.35, 4.4), new Vec3(3.0, 1.50, 4.52), "rail", "rail");
            return room;
        }
    }
}
