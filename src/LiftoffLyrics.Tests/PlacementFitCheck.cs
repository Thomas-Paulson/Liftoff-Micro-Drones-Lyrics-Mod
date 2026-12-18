using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for fitting a sign to real wall space: scale limits, standoff and
    /// rejection of corners, openings and copied surfaces.
    /// </summary>
    internal static class PlacementFitCheck
    {
        private sealed class FitWorld : IRayWorld
        {
            private sealed class Quad
            {
                public int Id;
                public string Name;
                public Vec3 Centre;
                public Vec3 Right;
                public Vec3 Up;
                public Vec3 Normal;
                public double HalfWidth;
                public double HalfHeight;
            }

            private readonly List<Quad> _quads = new List<Quad>();
            private int _nextId = 1;

            public int AddWall(double centreX, double centreY, double z, double width, double height,
                string name)
            {
                return AddWall(0, centreX, centreY, z, width, height, name);
            }

            public int AddWall(int id, double centreX, double centreY, double z, double width,
                double height, string name)
            {
                if (id <= 0)
                {
                    id = _nextId++;
                }
                else if (id >= _nextId)
                {
                    _nextId = id + 1;
                }

                var right = new Vec3(1.0, 0.0, 0.0);
                var up = new Vec3(0.0, 1.0, 0.0);
                _quads.Add(new Quad
                {
                    Id = id,
                    Name = name,
                    Centre = new Vec3(centreX, centreY, z),
                    Right = right,
                    Up = up,
                    Normal = Vec3.Normalize(Vec3.Cross(right, up)),
                    HalfWidth = width * 0.5,
                    HalfHeight = height * 0.5
                });
                return id;
            }

            public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
            {
                hit = new RayHit { Distance = double.MaxValue, Id = 0, Name = string.Empty };
                var found = false;
                for (var i = 0; i < _quads.Count; i++)
                {
                    var q = _quads[i];
                    var facing = Vec3.Dot(direction, q.Normal);
                    if (Math.Abs(facing) < 1e-6)
                    {
                        continue;
                    }

                    var t = Vec3.Dot(q.Centre - origin, q.Normal) / facing;
                    if (t <= 0.01 || t > maxDistance || t >= hit.Distance)
                    {
                        continue;
                    }

                    var point = origin + direction * t;
                    var local = point - q.Centre;
                    if (Math.Abs(Vec3.Dot(local, q.Right)) > q.HalfWidth + 1e-9 ||
                        Math.Abs(Vec3.Dot(local, q.Up)) > q.HalfHeight + 1e-9)
                    {
                        continue;
                    }

                    found = true;
                    hit = new RayHit
                    {
                        Point = point,
                        Normal = facing < 0.0 ? q.Normal : q.Normal * -1.0,
                        Distance = t,
                        Id = q.Id,
                        Name = q.Name,
                        Drawn = true,
                        Own = false,
                        HalfExtents = new Vec3(q.HalfWidth, q.HalfHeight, 0.05)
                    };
                }

                return found;
            }
        }

        public static void Run()
        {
            Program.Section("surface fit: whole word, scale floor and standoff");

            var full = WallFit.Decide(2.0, 0.6, 1.0, 0.4, 0.4, 0.46);
            Program.Check(full.Valid && Math.Abs(full.Scale - 1.0) < 1e-9,
                "a word that fits is not scaled, scale=" + full.Scale.ToString("0.00"));
            Program.Near(full.Width, 1.0, 1e-9, "the full word keeps its width");
            Program.Near(full.Height, 0.4, 1e-9, "the full word keeps its height");

            var scaled = WallFit.Decide(0.65, 0.6, 1.0, 0.4, 0.4, 0.46);
            Program.Check(scaled.Valid && scaled.Scale < 1.0 && scaled.Scale >= WallFit.MinScale,
                "a word that is too big scales down inside the limits, scale=" + scaled.Scale.ToString("0.00"));
            Program.Near(scaled.Scale, 0.65, 1e-9, "the scale is the free width over the word width");
            Program.Near(scaled.CapHeight, 0.26, 1e-9, "the scaled word keeps the same proportions");

            var tooSmall = WallFit.Decide(0.50, 0.6, 1.0, 0.4, 0.4, 0.46);
            Program.Check(!tooSmall.Valid && Math.Abs(tooSmall.Scale - WallFit.MinScale) < 1e-9,
                "a word below the 60 percent floor is skipped at the minimum scale, scale=" +
                tooSmall.Scale.ToString("0.00"));
            Program.Check(Math.Abs(WallFit.MinScale - 0.60) < 1e-9, "the scale floor is 60 percent");

            var normal = new Vec3(0.0, 0.0, -1.0);
            var right = new Vec3(1.0, 0.0, 0.0);
            var up = new Vec3(0.0, 1.0, 0.0);
            var forward = new Vec3(0.0, 0.0, 1.0);

            var world = new FitWorld();
            var wallId = world.AddWall(0.0, 2.5, 4.0, 6.0, 5.0, "wide wall");
            FreeSpace space;
            var fits = WallFit.Fit(world, new Vec3(0.0, 2.5, 4.0), normal, right, up, wallId, 1.0, 0.4, 0.4,
                0.46, WorldStyle.Neon, 0.03, out space);
            Program.Check(space.Valid && fits.Valid && Math.Abs(fits.Scale - 1.0) < 1e-9,
                "a wide wall keeps the word at full size, scale=" + fits.Scale.ToString("0.00"));
            Program.Check(space.Width >= 1.0 && space.Height >= 0.4,
                "short rays measure the real free size, " + space.Width.ToString("0.00") + " x " +
                space.Height.ToString("0.00") + " m");

            var narrowWorld = new FitWorld();
            var narrowId = narrowWorld.AddWall(0.0, 2.5, 6.0, 0.75, 4.0, "narrow wall");
            var narrow = WallFit.Fit(narrowWorld, new Vec3(0.0, 2.5, 6.0), normal, right, up, narrowId, 1.0, 0.4,
                0.4, 0.46, WorldStyle.Channel, 0.03, out space);
            Program.Check(narrow.Valid && narrow.Scale < 1.0 && narrow.Scale >= WallFit.MinScale,
                "a narrow wall scales the word down but keeps it, scale=" + narrow.Scale.ToString("0.00"));

            var tinyWorld = new FitWorld();
            var tinyId = tinyWorld.AddWall(0.0, 2.5, 6.0, 0.50, 4.0, "tiny wall");
            var tiny = WallFit.Fit(tinyWorld, new Vec3(0.0, 2.5, 6.0), normal, right, up, tinyId, 1.0, 0.4,
                0.4, 0.46, WorldStyle.Channel, 0.03, out space);
            Program.Check(!tiny.Valid && Math.Abs(tiny.Scale - WallFit.MinScale) < 1e-9,
                "a wall that is too small skips the spot at the 60 percent floor");

            // A window opening beside the hit: the word would cross the gap.
            var windowWorld = new FitWorld();
            var windowId = windowWorld.AddWall(0, -0.90, 1.5, 8.0, 2.20, 3.0, "wall left of window");
            windowWorld.AddWall(windowId, 1.30, 1.5, 8.0, 1.40, 3.0, "wall right of window");
            windowWorld.AddWall(windowId, 0.40, 0.50, 8.0, 0.40, 1.00, "wall under window");
            windowWorld.AddWall(windowId, 0.40, 2.75, 8.0, 0.40, 0.50, "wall over window");
            var windowFit = WallFit.Fit(windowWorld, new Vec3(0.0, 1.5, 8.0), normal, right, up, windowId, 1.2,
                0.4, 0.4, 0.46, WorldStyle.Neon, 0.03, out space);
            Program.Check(!windowFit.Valid, "a window opening in the word rectangle rejects the spot, " +
                                            windowFit.Reason);

            // A hit on the wall corner has no room on one side.
            var cornerWorld = new FitWorld();
            var cornerId = cornerWorld.AddWall(0.0, 2.0, 10.0, 2.0, 2.0, "wall corner");
            var cornerSpace = WallFit.Measure(cornerWorld, new Vec3(1.0, 2.0, 10.0), normal, right, up, cornerId,
                1.0, 1.0);
            Program.Check(!cornerSpace.Valid, "a corner hit is rejected, " + cornerSpace.Reason);
            var cornerFit = WallFit.Fit(cornerWorld, new Vec3(1.0, 2.0, 10.0), normal, right, up, cornerId, 0.6,
                0.3, 0.4, 0.46, WorldStyle.Neon, 0.03, out space);
            Program.Check(!cornerFit.Valid, "no word is placed on a corner hit");

            // Another copied surface on the same plane is not the wall that was hit.
            var copyWorld = new FitWorld();
            copyWorld.AddWall(0.0, 2.5, 12.0, 6.0, 5.0, "original wall");
            var copyId = copyWorld.AddWall(0.0, 2.5, 12.0, 6.0, 5.0, "copied wall");
            var copyFit = WallFit.Fit(copyWorld, new Vec3(0.0, 2.5, 12.0), normal, right, up, copyId, 0.6, 0.3,
                0.4, 0.46, WorldStyle.Neon, 0.03, out space);
            Program.Check(!copyFit.Valid, "another copied surface on the same wall rejects the spot");

            Program.Check(Math.Abs(PiecePlacement.LiftMetres - 0.02) < 1e-9,
                "the minimum wall standoff is 2 cm, got " + PiecePlacement.LiftMetres.ToString("0.000") + " m");
            var piece = PiecePlacement.For(new Vec3(0.0, 2.5, 4.0), normal, forward, right);
            Program.Near(piece.Position.Z, 4.0 - 0.02, 1e-9, "a wall piece stands 2 cm off the wall");
            Program.Check(Math.Abs(Vec3.Dot(piece.Away, normal) + 1.0) < 1e-9,
                "the piece stays flat on the wall it was given");

            var blockStandoff = WallFit.Standoff(WorldStyle.Block, 0.4);
            Program.Near(blockStandoff, 0.02, 1e-9, "Block keeps the 2 cm standoff");
            var neonStandoff = WallFit.Standoff(WorldStyle.Neon, 0.4);
            Program.Check(neonStandoff >= 0.02, "Neon keeps at least the 2 cm standoff, got " +
                                                neonStandoff.ToString("0.000") + " m");
            var neonPoint = WallFit.PlacementPoint(new Vec3(0.0, 2.5, 4.0), normal, WorldStyle.Neon, 0.4);
            Program.Check(4.0 - neonPoint.Z >= 0.02 - 1e-9,
                "the Neon sign root stays at least 2 cm off the wall, got " +
                (4.0 - neonPoint.Z).ToString("0.000") + " m");
        }
    }
}
