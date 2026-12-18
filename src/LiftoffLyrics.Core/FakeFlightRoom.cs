using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// A narrow fake room for the placement-rule checks. It has a narrow front wall that
    /// forces a long line to wrap, a large floor for the pitch gate, a ceiling, side walls
    /// and a back wall. It answers rays the same way the game does.
    /// </summary>
    public sealed class FakeFlightRoom : IRayWorld
    {
        public const double LeftX = -4.0;
        public const double RightX = 4.0;
        public const double BackZ = -3.0;
        public const double FrontZ = 6.0;
        public const double FloorY = 0.0;
        public const double CeilingY = 3.2;
        public const double NarrowWallWidth = 2.6;
        public const double NarrowWallHeight = 3.2;

        private readonly FakeSurfaceRoom _room = new FakeSurfaceRoom();

        public FakeFlightRoom()
        {
            // Floor, ceiling, side walls and back wall close the room. The front is only
            // the narrow wall, so a long line has to wrap on it.
            _room.Quad(new Vec3(0.0, FloorY, 1.5), new Vec3(1, 0, 0), new Vec3(0, 0, 1),
                6.0, 5.5, "floor", "floor");
            _room.Quad(new Vec3(0.0, CeilingY, 1.5), new Vec3(1, 0, 0), new Vec3(0, 0, -1),
                6.0, 5.5, "ceiling", "ceiling");
            _room.Quad(new Vec3(LeftX, 1.6, 1.5), new Vec3(0, 0, 1), new Vec3(0, 1, 0),
                5.5, 1.6, "left wall", "wall");
            _room.Quad(new Vec3(RightX, 1.6, 1.5), new Vec3(0, 0, -1), new Vec3(0, 1, 0),
                5.5, 1.6, "right wall", "wall");
            _room.Quad(new Vec3(0.0, 1.6, BackZ), new Vec3(-1, 0, 0), new Vec3(0, 1, 0),
                4.0, 1.6, "back wall", "wall");
            _room.Quad(new Vec3(0.0, 1.6, FrontZ), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                NarrowWallWidth * 0.5, NarrowWallHeight * 0.5, "narrow wall", "wall");
        }

        public IList<FakeSurfaceRoom.Surface> Surfaces
        {
            get { return _room.Surfaces; }
        }

        public FakeSurfaceRoom.Surface Find(string name)
        {
            for (var i = 0; i < _room.Surfaces.Count; i++)
            {
                if (string.Equals(_room.Surfaces[i].Name, name, StringComparison.Ordinal))
                {
                    return _room.Surfaces[i];
                }
            }

            return null;
        }

        public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
        {
            return _room.Cast(origin, direction, maxDistance, out hit);
        }
    }

    /// <summary>One frame of a scripted flight path: where the camera is and where it looks.</summary>
    public struct FlightSample
    {
        public double Time;
        public Vec3 Position;
        public Vec3 Forward;
        public double PitchDownDegrees;
    }

    /// <summary>
    /// A scripted flight through the fake flight room. The level samples look straight
    /// ahead along the room, then the path tips down to check the floor pitch gate.
    /// </summary>
    public static class ScriptedFlightPath
    {
        public static List<FlightSample> RoomPass()
        {
            var path = new List<FlightSample>();
            path.Add(Level(0.0, new Vec3(0.0, 1.7, -0.5), new Vec3(0.0, 0.0, 1.0)));
            path.Add(Level(0.6, new Vec3(0.25, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0)));
            path.Add(Level(1.2, new Vec3(0.45, 1.75, 0.5), new Vec3(0.0, 0.0, 1.0)));
            path.Add(Pitched(1.8, new Vec3(0.60, 1.8, 0.9), 35.0));
            path.Add(Level(2.4, new Vec3(0.70, 1.8, 1.2), new Vec3(0.0, 0.0, 1.0)));
            path.Add(Pitched(3.0, new Vec3(0.80, 1.8, 1.4), 10.0));
            return path;
        }

        public static ScanView ViewAt(FlightSample sample)
        {
            return ScanView.Make(sample.Position, sample.Forward, Vec3.Up, 60.0, 16.0 / 9.0);
        }

        private static FlightSample Level(double time, Vec3 position, Vec3 forward)
        {
            return new FlightSample
            {
                Time = time,
                Position = position,
                Forward = Vec3.Normalize(forward),
                PitchDownDegrees = SurfaceRules.PitchDownDegrees(forward)
            };
        }

        private static FlightSample Pitched(double time, Vec3 position, double downDegrees)
        {
            var radians = downDegrees * Math.PI / 180.0;
            var forward = Vec3.Normalize(new Vec3(0.0, -Math.Sin(radians), Math.Cos(radians)));
            return new FlightSample
            {
                Time = time,
                Position = position,
                Forward = forward,
                PitchDownDegrees = SurfaceRules.PitchDownDegrees(forward)
            };
        }
    }
}
