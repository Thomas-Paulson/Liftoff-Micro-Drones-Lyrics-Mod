using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// A small fake room and its fake hit source. The room has four walls, a floor, a
    /// doorway gap in the front wall, a pillar and a low ceiling. Cast answers rays with
    /// the same fields the game fills from a Unity ray: point, normal, distance, collider
    /// id, collider name and bounds. The real placement code runs against it unchanged.
    /// </summary>
    public sealed class FakeRoom : IRayWorld
    {
        public const double LeftX = -5.0;
        public const double RightX = 5.0;
        public const double BackZ = -4.0;
        public const double FrontZ = 9.0;
        public const double FloorY = 0.0;
        public const double CeilingY = 3.0;
        public const double FrontTop = CeilingY;
        public const double BackTop = CeilingY;

        /// <summary>The open doorway in the front wall: x from -1 to 1, y from 0 to 2.3.</summary>
        public const double DoorMinX = -1.0;
        public const double DoorMaxX = 1.0;
        public const double DoorTop = 2.3;

        /// <summary>The pillar in the room: a solid box on the right side.</summary>
        public const double PillarMinX = 1.4;
        public const double PillarMaxX = 2.1;
        public const double PillarMinZ = 5.0;
        public const double PillarMaxZ = 5.7;
        public const double PillarTop = 4.6;

        public static readonly Vec3 CameraPosition = new Vec3(0.0, 1.7, -1.5);
        public static readonly Vec3 CameraForward = new Vec3(0.0, 0.0, 1.0);

        public sealed class RoomSurface
        {
            public int Id;
            public string Name;
            public bool Drawn = true;
            public Vec3 Centre;
            public Vec3 Right;
            public Vec3 Up;
            public Vec3 Normal;
            public double HalfWidth;
            public double HalfHeight;
            public string Kind;

            public Vec3 HalfExtents()
            {
                return new Vec3(
                    HalfWidth * Math.Abs(Right.X) + HalfHeight * Math.Abs(Up.X) + 0.05 * Math.Abs(Normal.X),
                    HalfWidth * Math.Abs(Right.Y) + HalfHeight * Math.Abs(Up.Y) + 0.05 * Math.Abs(Normal.Y),
                    HalfWidth * Math.Abs(Right.Z) + HalfHeight * Math.Abs(Up.Z) + 0.05 * Math.Abs(Normal.Z));
            }
        }

        public readonly List<RoomSurface> Surfaces = new List<RoomSurface>();
        private int _nextId = 1;

        public FakeRoom()
        {
            Build();
        }

        private void Build()
        {
            // Floor and four walls. The front wall is cut around the doorway.
            Quad(new Vec3(0.0, FloorY, 2.5), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 5.0, 6.5,
                "floor", "floor");
            Quad(new Vec3(LeftX, 2.3, 2.5), new Vec3(0, 0, 1), new Vec3(0, 1, 0), 6.5, 2.3,
                "left wall", "wall");
            Quad(new Vec3(RightX, 2.3, 2.5), new Vec3(0, 0, -1), new Vec3(0, 1, 0), 6.5, 2.3,
                "right wall", "wall");
            Quad(new Vec3(0.0, 3.0, BackZ), new Vec3(-1, 0, 0), new Vec3(0, 1, 0), 5.0, 3.0,
                "back wall", "wall");

            // Front wall at z = FrontZ, split by the open doorway. There is no collider
            // inside the gap, so a ray through the doorway finds nothing.
            Quad(new Vec3(-3.0, 2.3, FrontZ), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 2.0, 2.3,
                "front wall left", "wall");
            Quad(new Vec3(3.0, 2.3, FrontZ), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 2.0, 2.3,
                "front wall right", "wall");
            Quad(new Vec3(0.0, (DoorTop + FrontTop) * 0.5, FrontZ), new Vec3(1, 0, 0),
                new Vec3(0, 1, 0), (DoorMaxX - DoorMinX) * 0.5, (FrontTop - DoorTop) * 0.5,
                "front wall lintel", "wall");

            // Low flat ceiling: it blocks high words and makes the room low overhead.
            Quad(new Vec3(0.0, CeilingY, (BackZ + FrontZ) * 0.5),
                new Vec3(1, 0, 0), new Vec3(0, 0, -1), 5.0, (FrontZ - BackZ) * 0.5,
                "low ceiling", "ceiling");

            Box(new Vec3(PillarMinX, FloorY, PillarMinZ),
                new Vec3(PillarMaxX, PillarTop, PillarMaxZ), "pillar", "pillar");
        }

        private void Quad(Vec3 centre, Vec3 right, Vec3 up, double halfWidth, double halfHeight,
            string name, string kind)
        {
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            Surfaces.Add(new RoomSurface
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

        private void Box(Vec3 min, Vec3 max, string name, string kind)
        {
            var id = _nextId++;
            var extents = (max - min) * 0.5;
            var centre = (min + max) * 0.5;
            Face(id, name, kind, centre, new Vec3(1, 0, 0), new Vec3(0, 1, 0), extents.Z, extents.Y,
                centre + new Vec3(0, 0, extents.Z));
            Face(id, name, kind, centre, new Vec3(-1, 0, 0), new Vec3(0, 1, 0), extents.Z, extents.Y,
                centre - new Vec3(0, 0, extents.Z));
            Face(id, name, kind, centre, new Vec3(0, 0, 1), new Vec3(0, 1, 0), extents.X, extents.Y,
                centre + new Vec3(extents.X, 0, 0));
            Face(id, name, kind, centre, new Vec3(0, 0, -1), new Vec3(0, 1, 0), extents.X, extents.Y,
                centre - new Vec3(extents.X, 0, 0));
            Face(id, name, kind, centre, new Vec3(1, 0, 0), new Vec3(0, 0, -1), extents.X, extents.Z,
                centre + new Vec3(0, extents.Y, 0));
            Face(id, name, kind, centre, new Vec3(1, 0, 0), new Vec3(0, 0, 1), extents.X, extents.Z,
                centre - new Vec3(0, extents.Y, 0));
        }

        private void Face(int id, string name, string kind, Vec3 centre, Vec3 right, Vec3 up,
            double halfWidth, double halfHeight, Vec3 faceCentre)
        {
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            Surfaces.Add(new RoomSurface
            {
                Id = id,
                Name = name,
                Kind = kind,
                Centre = faceCentre,
                Right = r,
                Up = u,
                Normal = Vec3.Normalize(Vec3.Cross(r, u)) * -1.0,
                HalfWidth = halfWidth,
                HalfHeight = halfHeight
            });
        }

        public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
        {
            hit = new RayHit { Distance = double.MaxValue, Name = string.Empty };
            var found = false;
            for (var i = 0; i < Surfaces.Count; i++)
            {
                var surface = Surfaces[i];
                Vec3 point;
                Vec3 normal;
                double distance;
                if (!CastQuad(surface, origin, direction, maxDistance, out point, out normal, out distance))
                {
                    continue;
                }

                if (distance >= hit.Distance)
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

        private static bool CastQuad(RoomSurface quad, Vec3 origin, Vec3 direction, double maxDistance,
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

        public string SurfaceName(int id)
        {
            for (var i = 0; i < Surfaces.Count; i++)
            {
                if (Surfaces[i].Id == id)
                {
                    return Surfaces[i].Name;
                }
            }

            return "unknown";
        }

        public bool IsFrontWall(int id)
        {
            return SurfaceName(id).StartsWith("front wall", StringComparison.Ordinal);
        }

        /// <summary>True when a word rectangle on the front wall covers part of the doorway gap.</summary>
        public bool TouchesDoorway(int surfaceId, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height)
        {
            if (!IsFrontWall(surfaceId))
            {
                return false;
            }

            double minX = double.MaxValue;
            double maxX = double.MinValue;
            double minY = double.MaxValue;
            double maxY = double.MinValue;
            Corners(centre, right, up, width, height, delegate(Vec3 p)
            {
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
            });
            return minX < DoorMaxX - 1e-6 && maxX > DoorMinX + 1e-6 &&
                   minY < DoorTop - 1e-6 && maxY > FloorY + 1e-6;
        }

        /// <summary>True when any point of the word box lies inside the pillar box.</summary>
        public bool TouchesPillar(Vec3 centre, Vec3 right, Vec3 up, double width, double height)
        {
            // A 9 x 5 grid over the rectangle, plus the four corners, is fine for the
            // metre-sized words here. The pillar is 0.7 m across.
            var hit = false;
            for (var ix = 0; ix <= 8 && !hit; ix++)
            {
                var fx = -1.0 + 2.0 * ix / 8.0;
                for (var iy = 0; iy <= 4 && !hit; iy++)
                {
                    var fy = -1.0 + 2.0 * iy / 4.0;
                    var p = centre + right * (fx * width * 0.5) + up * (fy * height * 0.5);
                    hit = p.X >= PillarMinX && p.X <= PillarMaxX &&
                           p.Y >= FloorY && p.Y <= PillarTop &&
                           p.Z >= PillarMinZ && p.Z <= PillarMaxZ;
                }
            }

            return hit;
        }

        /// <summary>
        /// True when the pillar hides any part of the word from the camera. Rays go from
        /// the camera to a grid across the word; a ray that meets the pillar first means
        /// the word crosses the pillar on screen.
        /// </summary>
        public bool PillarBlocks(Vec3 eye, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height)
        {
            var blocked = false;
            var cols = 4;
            var rows = 2;
            var done = false;
            for (var ix = 0; ix <= cols && !done; ix++)
            {
                var fx = -1.0 + 2.0 * ix / cols;
                for (var iy = 0; iy <= rows && !done; iy++)
                {
                    var fy = -1.0 + 2.0 * iy / rows;
                    var target = centre + right * (fx * width * 0.5) + up * (fy * height * 0.5);
                    var to = target - eye;
                    var length = to.Length;
                    if (length < 0.05)
                    {
                        continue;
                    }

                    RayHit hit;
                    if (!Cast(eye, to * (1.0 / length), length, out hit))
                    {
                        continue;
                    }

                    if (string.Equals(hit.Name, "pillar", StringComparison.Ordinal) &&
                        hit.Distance < length - 0.05)
                    {
                        blocked = true;
                        done = true;
                    }
                }
            }

            return blocked;
        }

        private static void Corners(Vec3 centre, Vec3 right, Vec3 up, double width, double height,
            Action<Vec3> take)
        {
            var r = right * (width * 0.5);
            var u = up * (height * 0.5);
            take(centre - r - u);
            take(centre + r - u);
            take(centre + r + u);
            take(centre - r + u);
        }
    }
}
