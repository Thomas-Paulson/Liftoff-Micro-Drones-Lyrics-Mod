using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>Small double vector, so the placement maths can be tested without Unity.</summary>
    public struct Vec3
    {
        public double X;
        public double Y;
        public double Z;

        public Vec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static readonly Vec3 Up = new Vec3(0, 1, 0);
        public static readonly Vec3 Zero = new Vec3(0, 0, 0);

        public static Vec3 operator +(Vec3 a, Vec3 b)
        {
            return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static Vec3 operator -(Vec3 a, Vec3 b)
        {
            return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public static Vec3 operator *(Vec3 a, double s)
        {
            return new Vec3(a.X * s, a.Y * s, a.Z * s);
        }

        public static double Dot(Vec3 a, Vec3 b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }

        public double SqrLength
        {
            get { return X * X + Y * Y + Z * Z; }
        }

        public double Length
        {
            get { return Math.Sqrt(SqrLength); }
        }

        public static Vec3 Normalize(Vec3 v)
        {
            var length = v.Length;
            return length < 1e-9 ? Zero : new Vec3(v.X / length, v.Y / length, v.Z / length);
        }

        public static Vec3 ProjectOnPlane(Vec3 v, Vec3 normal)
        {
            return v - normal * Dot(v, normal);
        }
    }

    /// <summary>How a block of words sits on a surface: its own up and right axes.</summary>
    public struct SurfaceFrame
    {
        /// <summary>Direction of the text's local +Z. Points away from the viewer.</summary>
        public Vec3 Away;
        public Vec3 Up;
        public Vec3 Right;
    }

    /// <summary>Room on one surface after the margin and the config caps.</summary>
    public struct CapacityResult
    {
        public double Width;
        public int Rows;
        public double Height;
    }

    /// <summary>
    /// The surface choice maths, shared by the game plugin and the offline preview, so the
    /// pictures show what the plugin really does.
    /// </summary>
    public static class PlacementMath
    {
        /// <summary>
        /// Build the text frame for a surface. Text reads left to right only when its own +Z
        /// points away from the viewer, so Away = -normal, Up is world up flattened onto the
        /// surface (or the camera forward for a floor), Right = up x away.
        /// </summary>
        public static SurfaceFrame Frame(Vec3 normalTowardCamera, Vec3 camForward, Vec3 camRight)
        {
            var normal = Vec3.Normalize(normalTowardCamera);
            var frame = new SurfaceFrame();
            frame.Away = normal * -1.0;

            // 1.156.21: screen-vertical on the surface = the direction in the plane that
            // is perpendicular to the camera's right axis. For a level wall this is world
            // up; for a slanted surface it removes the roll so the sign always looks upright
            // to the player, and on the floor it points along the view forward.
            var camUp = Vec3.Cross(camForward, camRight);
            if (camUp.SqrLength < 1e-8)
            {
                camUp = Vec3.Up;
            }

            var up = Vec3.Cross(normal, camRight);
            if (up.SqrLength > 1e-8 && Vec3.Dot(up, camUp) < 0.0)
            {
                // Keep the surface up pointing toward the top of the view: on a level wall
                // this is world up, on the floor it points along the camera forward.
                up = up * -1.0;
            }

            if (up.SqrLength < 1e-8)
            {
                up = Vec3.ProjectOnPlane(Vec3.Up, normal);
            }

            if (up.SqrLength < 1e-8)
            {
                up = Vec3.ProjectOnPlane(camForward, normal);
            }

            if (up.SqrLength < 1e-8)
            {
                up = Vec3.ProjectOnPlane(camRight, normal);
            }

            frame.Up = Vec3.Normalize(up);
            if (frame.Up.SqrLength < 0.5)
            {
                frame.Up = Vec3.Up;
            }

            // Right = up x away keeps the frame right-handed: right x up = away, the
            // direction into the wall. For an upright viewer facing the sign this is
            // also the viewer's right, so the text reads left to right without a flip.
            var right = Vec3.Normalize(Vec3.Cross(frame.Up, frame.Away));
            frame.Right = right.SqrLength < 0.5 ? Vec3.Normalize(camRight) : right;
            return frame;
        }

        /// <summary>
        /// 1.161.16: turn a world word to face the viewer with the viewer's roll. The
        /// heading stays flat and horizontal as before. The right axis comes from the
        /// camera's right vector projected onto the vertical sign plane, so pitch does not
        /// tilt or flip the sign (straight down and straight up keep world up) while roll
        /// turns it continuously and an inverted view flips it once.
        /// </summary>
        public static SurfaceFrame Billboard(Vec3 flatAway, Vec3 camForward, Vec3 camRight)
        {
            var away = Vec3.Normalize(flatAway);
            if (away.SqrLength < 0.5)
            {
                return Frame(flatAway * -1.0, camForward, camRight);
            }

            var frame = new SurfaceFrame();
            frame.Away = away;
            var right = Vec3.ProjectOnPlane(camRight, away);
            if (right.SqrLength < 1e-8)
            {
                // Sign edge-on: keep the old upright pose instead of dividing by zero.
                right = Vec3.Cross(Vec3.Up, away);
            }

            frame.Right = Vec3.Normalize(right);
            frame.Up = Vec3.Normalize(Vec3.Cross(away, frame.Right));
            if (frame.Right.SqrLength < 0.5)
            {
                frame.Right = Vec3.Normalize(Vec3.Cross(Vec3.Up, away));
                frame.Up = Vec3.Up;
            }

            return frame;
        }

        /// <summary>Half-extent of a box along a direction (how much of it the surface shows).</summary>
        public static double ExtentAlong(Vec3 halfExtents, Vec3 direction)
        {
            return halfExtents.X * Math.Abs(direction.X) +
                   halfExtents.Y * Math.Abs(direction.Y) +
                   halfExtents.Z * Math.Abs(direction.Z);
        }

        /// <summary>
        /// Usable block size on a surface: the surface size minus a margin, clamped to the
        /// configured block width and row count.
        /// </summary>
        public static CapacityResult Capacity(double surfaceWidth, double surfaceHeight, double margin,
            double minBlockWidth, double maxBlockWidth, double rowHeight, int maxRows)
        {
            var result = new CapacityResult();
            var availableWidth = surfaceWidth - margin;
            var availableHeight = surfaceHeight - margin;

            // A row needs a full row height, and a short word needs a little width.
            if (availableWidth <= 0.2 || availableHeight < rowHeight || rowHeight <= 0.0)
            {
                result.Width = 0.0;
                result.Rows = 0;
                result.Height = 0.0;
                return result;
            }

            var width = Math.Min(availableWidth, maxBlockWidth);
            if (width < minBlockWidth && availableWidth >= 0.2)
            {
                // Small object: let one short word hang over the edge rather than nothing.
                width = Math.Min(availableWidth, minBlockWidth);
            }

            var rows = (int)Math.Floor(availableHeight / rowHeight + 1e-6);
            rows = Math.Max(1, Math.Min(Math.Max(1, maxRows), rows));

            result.Width = Math.Max(0.05, width);
            result.Rows = rows;
            result.Height = rows * rowHeight;
            return result;
        }

        /// <summary>
        /// How good a surface is for painting. Mirrors the game scan: facing the drone is
        /// best, walls are better than floors, 2-7.5 m is the sweet spot, low is better than
        /// high, and the sides of the view are preferred so the words spread out.
        /// </summary>
        public static double Score(double facing, double surfaceVertical, double distance, double viewX, double viewY)
        {
            var score = facing * 2.0 + surfaceVertical * 1.6;
            score += distance < 2.0 ? -0.4 : (distance < 7.5 ? 1.1 : 0.15);
            score += (0.55 - viewY) * 1.2;
            score += Math.Abs(viewX - 0.5) * 0.7;
            return score;
        }
    }

    /// <summary>Simple colour, 0..1 per channel.</summary>
    public struct Rgb
    {
        public double R;
        public double G;
        public double B;

        public Rgb(double r, double g, double b)
        {
            R = r;
            G = g;
            B = b;
        }

        public static readonly Rgb White = new Rgb(1, 1, 1);

        public static Rgb Clamp(Rgb value)
        {
            return new Rgb(Clamp01(value.R), Clamp01(value.G), Clamp01(value.B));
        }

        private static double Clamp01(double value)
        {
            return value < 0 ? 0 : (value > 1 ? 1 : value);
        }
    }

    /// <summary>Line colour choice and the scene-light tone, shared with the preview.</summary>
    public static class ColourMath
    {
        /// <summary>One colour per lyric line, cycling through the palette.</summary>
        public static Rgb Pick(int lineIndex, IList<Rgb> palette)
        {
            if (palette == null || palette.Count == 0)
            {
                return new Rgb(1, 0.62, 0.28);
            }

            var index = Math.Abs(lineIndex) % palette.Count;
            return palette[index];
        }

        /// <summary>
        /// Tone a line colour with the light of the room. Walls catch less light than floors,
        /// and the strength setting decides how much of the light colour shows.
        /// </summary>
        public static Rgb Tint(Rgb baseColour, Rgb light, double lightStrength, double brightness, double normalY)
        {
            var factor = brightness * (0.9 + 0.15 * Math.Abs(normalY));
            var lit = new Rgb(baseColour.R * light.R * factor, baseColour.G * light.G * factor,
                baseColour.B * light.B * factor);
            var strength = lightStrength < 0 ? 0 : (lightStrength > 1 ? 1 : lightStrength);
            return Rgb.Clamp(new Rgb(
                baseColour.R + (lit.R - baseColour.R) * strength,
                baseColour.G + (lit.G - baseColour.G) * strength,
                baseColour.B + (lit.B - baseColour.B) * strength));
        }

        public static Rgb FromHex(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return Rgb.White;
            }

            var text = value.Trim();
            if (text[0] == '#')
            {
                text = text.Substring(1);
            }

            int packed;
            if (text.Length < 6 ||
                !int.TryParse(text.Substring(0, 6), System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out packed))
            {
                return Rgb.White;
            }

            return new Rgb(((packed >> 16) & 0xFF) / 255.0, ((packed >> 8) & 0xFF) / 255.0, (packed & 0xFF) / 255.0);
        }
    }
}
