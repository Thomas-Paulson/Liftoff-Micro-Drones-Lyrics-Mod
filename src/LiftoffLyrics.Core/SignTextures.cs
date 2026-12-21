using System;

namespace LiftoffLyrics.Core
{
    /// <summary>One small RGBA32 albedo texture generated in code. No image file and no download.</summary>
    public sealed class SignTexture
    {
        public string Name;
        public int Size;
        public byte[] Pixels;

        public int ByteCount
        {
            get { return Pixels != null ? Pixels.Length : 0; }
        }

        public double MeanLuma
        {
            get
            {
                if (Pixels == null || Pixels.Length < 4)
                {
                    return 0.0;
                }

                var sum = 0.0;
                var count = Pixels.Length / 4;
                for (var i = 0; i < count; i++)
                {
                    sum += 0.2126 * Pixels[i * 4] + 0.7152 * Pixels[i * 4 + 1] +
                           0.0722 * Pixels[i * 4 + 2];
                }

                return sum / count / 255.0;
            }
        }

        /// <summary>Standard deviation of luma, 0..1. Proves the texture is not one flat colour.</summary>
        public double LumaVariation
        {
            get
            {
                if (Pixels == null || Pixels.Length < 4)
                {
                    return 0.0;
                }

                var count = Pixels.Length / 4;
                var mean = MeanLuma;
                var sum = 0.0;
                for (var i = 0; i < count; i++)
                {
                    var luma = (0.2126 * Pixels[i * 4] + 0.7152 * Pixels[i * 4 + 1] +
                                0.0722 * Pixels[i * 4 + 2]) / 255.0;
                    var d = luma - mean;
                    sum += d * d;
                }

                return Math.Sqrt(sum / count);
            }
        }
    }

    /// <summary>
    /// Procedural albedo textures for the new sign styles: brushed steel, chipped enamel paint,
    /// rust, dark ribbed acrylic and a weathered pale face. They are pure albedo and weathering:
    /// no light, shadow or depth is baked in. Everything is deterministic, so the offline checks
    /// can read the same pixels the game uploads to a Texture2D.
    /// </summary>
    public static class SignTextures
    {
        public const int DefaultSize = 128;

        /// <summary>World size of one texture repeat, in metres.</summary>
        public const double TileMetres = 0.25;

        private static readonly object Gate = new object();
        private static SignTexture _steel;
        private static SignTexture _paint;
        private static SignTexture _rust;
        private static SignTexture _acrylic;
        private static SignTexture _face;
        private static SignTexture _wornBlue;

        public static SignTexture Steel
        {
            get
            {
                lock (Gate)
                {
                    if (_steel == null) _steel = BuildSteel(DefaultSize);
                    return _steel;
                }
            }
        }

        /// <summary>Chipped enamel paint over steel: warm red-cream paint with dark chips and bare metal.</summary>
        public static SignTexture Paint
        {
            get
            {
                lock (Gate)
                {
                    if (_paint == null) _paint = BuildPaint(DefaultSize);
                    return _paint;
                }
            }
        }

        public static SignTexture Rust
        {
            get
            {
                lock (Gate)
                {
                    if (_rust == null) _rust = BuildRust(DefaultSize);
                    return _rust;
                }
            }
        }

        /// <summary>Dark smoky acrylic with moulded vertical ribs, for the inside of channel letters.</summary>
        public static SignTexture Acrylic
        {
            get
            {
                lock (Gate)
                {
                    if (_acrylic == null) _acrylic = BuildAcrylic(DefaultSize);
                    return _acrylic;
                }
            }
        }

        /// <summary>Pale weathered enamel for letter faces and bulb glass; it takes the line colour.</summary>
        public static SignTexture Face
        {
            get
            {
                lock (Gate)
                {
                    if (_face == null) _face = BuildFace(DefaultSize);
                    return _face;
                }
            }
        }

        /// <summary>
        /// 1.159.0: weathered blue paint over white primer and steel, with scratches and rust,
        /// for the Painted letter style. Matches the look of the user's Blender reference.
        /// </summary>
        public static SignTexture WornBlue
        {
            get
            {
                lock (Gate)
                {
                    if (_wornBlue == null) _wornBlue = BuildWornBlue(DefaultSize);
                    return _wornBlue;
                }
            }
        }

        public static SignTexture[] All
        {
            get { return new[] { Steel, Paint, Rust, Acrylic, Face, WornBlue }; }
        }

        public static SignTexture ForName(string name)
        {
            switch ((name ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "paint":
                    return Paint;
                case "rust":
                    return Rust;
                case "acrylic":
                    return Acrylic;
                case "face":
                    return Face;
                case "wornblue":
                case "worn blue":
                    return WornBlue;
                default:
                    return Steel;
            }
        }

        // ------------------------------------------------------------------ deterministic noise

        private static uint Hash(int x, int y, uint seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return h;
            }
        }

        private static double Value(int x, int y, uint seed)
        {
            return (Hash(x, y, seed) & 0xffffff) / 16777215.0;
        }

        /// <summary>Smooth value noise that wraps at <paramref name="period"/> texels.</summary>
        private static double Noise(double x, double y, int period, uint seed)
        {
            int x0 = (int)Math.Floor(x);
            int y0 = (int)Math.Floor(y);
            double fx = x - x0;
            double fy = y - y0;
            fx = fx * fx * (3.0 - 2.0 * fx);
            fy = fy * fy * (3.0 - 2.0 * fy);
            int ax = ((x0 % period) + period) % period;
            int ay = ((y0 % period) + period) % period;
            int bx = (ax + 1) % period;
            int by = (ay + 1) % period;
            double v00 = Value(ax, ay, seed);
            double v10 = Value(bx, ay, seed);
            double v01 = Value(ax, by, seed);
            double v11 = Value(bx, by, seed);
            double top = v00 + (v10 - v00) * fx;
            double bottom = v01 + (v11 - v01) * fx;
            return top + (bottom - top) * fy;
        }

        private static double Fbm(double x, double y, int basePeriod, uint seed, int octaves)
        {
            double sum = 0.0;
            double amp = 0.5;
            double norm = 0.0;
            int period = basePeriod;
            double fx = x * period;
            double fy = y * period;
            for (var o = 0; o < octaves; o++)
            {
                sum += amp * Noise(fx, fy, period, seed + (uint)o * 17u);
                norm += amp;
                amp *= 0.5;
                fx *= 2.0;
                fy *= 2.0;
                period *= 2;
            }

            return sum / norm;
        }

        private static byte ToByte(double v)
        {
            if (v <= 0.0) return 0;
            if (v >= 1.0) return 255;
            return (byte)(v * 255.0 + 0.5);
        }

        private static void Put(byte[] pixels, int index, double r, double g, double b)
        {
            pixels[index] = ToByte(r);
            pixels[index + 1] = ToByte(g);
            pixels[index + 2] = ToByte(b);
            pixels[index + 3] = 255;
        }

        // ------------------------------------------------------------------ textures

        private static SignTexture BuildSteel(int size)
        {
            var pixels = new byte[size * size * 4];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    double u = (double)x / size;
                    double v = (double)y / size;
                    // Brushed streaks: long along u, thin along v.
                    double brush = Fbm(u, v * 6.0, 6, 11u, 3);
                    double grain = Fbm(u, v, 3, 29u, 4);
                    double specks = Value(x / 2, y / 2, 53u);
                    byte n0 = ToByte(brush);
                    double scratch = n0 % 17 == 0 ? 0.10 : 0.0;
                    double baseTone = 0.42 + 0.16 * brush + 0.06 * grain + 0.05 * specks - scratch;
                    // A little rust creeping in from blotches: warm oxide tint.
                    double rust = Fbm(u, v, 2, 97u, 4);
                    double rustBand = rust > 0.66 ? (rust - 0.66) / 0.34 : 0.0;
                    double r = baseTone + 0.28 * rustBand;
                    double g = baseTone + 0.06 * rustBand;
                    double b = baseTone * 1.06 - 0.14 * rustBand;
                    Put(pixels, (y * size + x) * 4, r, g, b);
                }
            }

            return new SignTexture { Name = "steel", Size = size, Pixels = pixels };
        }

        private static SignTexture BuildPaint(int size)
        {
            var pixels = new byte[size * size * 4];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    double u = (double)x / size;
                    double v = (double)y / size;
                    double mottle = Fbm(u, v, 3, 211u, 4);
                    double chipsField = Fbm(u, v, 5, 307u, 4);
                    double fine = Fbm(u, v, 16, 401u, 2);
                    double chipThreshold = 0.63 + 0.08 * fine;
                    // Enamel paint: deep oxide red with a cream stripe band baked as paint, not light.
                    double band = (v > 0.08 && v < 0.16) ? 1.0 : 0.0;
                    double r = 0.56 + 0.10 * mottle;
                    double g = 0.14 + 0.05 * mottle;
                    double b = 0.11 + 0.04 * mottle;
                    if (band > 0.5)
                    {
                        r = 0.86 + 0.05 * mottle;
                        g = 0.80 + 0.05 * mottle;
                        b = 0.66 + 0.05 * mottle;
                    }

                    if (chipsField > chipThreshold)
                    {
                        // Chipped paint shows bare dark steel then rust at the chip edge.
                        double edge = (chipsField - chipThreshold) / (1.0 - chipThreshold + 1e-6);
                        if (edge < 0.35)
                        {
                            r = 0.36 + 0.20 * fine;
                            g = 0.30 + 0.08 * fine;
                            b = 0.26 + 0.05 * fine;
                        }
                        else
                        {
                            r = 0.24 + 0.12 * fine;
                            g = 0.23 + 0.10 * fine;
                            b = 0.25 + 0.10 * fine;
                        }
                    }
                    else if (chipsField > chipThreshold - 0.035)
                    {
                        // Scuffed paint just before a chip: lighter edge.
                        r += 0.10;
                        g += 0.08;
                        b += 0.06;
                    }

                    // Rust streak below a few chips.
                    double streak = Fbm(u * 7.0, v * 0.6, 5, 503u, 3);
                    if (streak > 0.72 && !(band > 0.5))
                    {
                        double s = (streak - 0.72) / 0.28;
                        r = r * (1.0 - 0.5 * s) + 0.48 * 0.5 * s;
                        g = g * (1.0 - 0.5 * s) + 0.20 * 0.5 * s;
                        b = b * (1.0 - 0.5 * s) + 0.08 * 0.5 * s;
                    }

                    Put(pixels, (y * size + x) * 4, r, g, b);
                }
            }

            return new SignTexture { Name = "paint", Size = size, Pixels = pixels };
        }

        private static SignTexture BuildRust(int size)
        {
            var pixels = new byte[size * size * 4];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    double u = (double)x / size;
                    double v = (double)y / size;
                    double blotch = Fbm(u, v, 4, 613u, 4);
                    double pit = Fbm(u, v, 24, 701u, 2);
                    double scale = 0.62 + 0.38 * blotch;
                    double r = 0.42 * scale + 0.20 * pit;
                    double g = 0.22 * scale + 0.10 * pit;
                    double b = 0.10 * scale + 0.05 * pit;
                    if (pit > 0.70)
                    {
                        // Dark pitted metal where rust has flaked away.
                        r *= 0.55;
                        g *= 0.55;
                        b *= 0.55;
                    }

                    Put(pixels, (y * size + x) * 4, r, g, b);
                }
            }

            return new SignTexture { Name = "rust", Size = size, Pixels = pixels };
        }

        private static SignTexture BuildAcrylic(int size)
        {
            var pixels = new byte[size * size * 4];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    double u = (double)x / size;
                    double v = (double)y / size;
                    // Moulded vertical ribs: a repeat of eight ribs per tile.
                    double rib = Math.Sin(u * Math.PI * 2.0 * 8.0);
                    double ribTone = 0.5 + 0.5 * rib;
                    double haze = Fbm(u, v, 4, 811u, 3);
                    double r = 0.085 + 0.050 * ribTone + 0.030 * haze;
                    double g = 0.100 + 0.060 * ribTone + 0.032 * haze;
                    double b = 0.135 + 0.080 * ribTone + 0.035 * haze;
                    Put(pixels, (y * size + x) * 4, r, g, b);
                }
            }

            return new SignTexture { Name = "acrylic", Size = size, Pixels = pixels };
        }

        private static SignTexture BuildFace(int size)
        {
            var pixels = new byte[size * size * 4];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    double u = (double)x / size;
                    double v = (double)y / size;
                    double grain = Fbm(u, v, 6, 907u, 3);
                    double speck = Fbm(u, v, 20, 991u, 2);
                    double dirt = Fbm(u, v, 2, 1013u, 4);
                    double dirtBand = dirt > 0.58 ? (dirt - 0.58) / 0.42 : 0.0;
                    double tone = 0.82 + 0.13 * grain + 0.05 * speck - 0.20 * dirtBand;
                    Put(pixels, (y * size + x) * 4, tone, tone * 0.98, tone * 0.94);
                }
            }

            return new SignTexture { Name = "face", Size = size, Pixels = pixels };
        }

        /// <summary>
        /// 1.159.0 Painted: chipped, weathered blue paint. Mid blue enamel with big irregular
        /// patches worn through to off-white primer, raw dark steel and brown rust, plus thin
        /// light scratches. Pure albedo: no light or shadow is baked in.
        /// </summary>
        private static SignTexture BuildWornBlue(int size)
        {
            var pixels = new byte[size * size * 4];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    double u = (double)x / size;
                    double v = (double)y / size;
                    double mottle = Fbm(u, v, 4, 1201u, 4);
                    double field = Fbm(u, v, 6, 1307u, 4);
                    double fine = Fbm(u, v, 20, 1409u, 2);
                    // 1.161.1: isotropic grain scale, so the worn blue and chipped paint never
                    // look smeared or stretched on tall or wide letters.
                    double streak = Fbm(u * 3.0, v * 3.0, 5, 1601u, 3);
                    // Blue enamel base, slightly uneven like brushed or rolled paint.
                    double r = 0.15 + 0.06 * mottle;
                    double g = 0.35 + 0.08 * mottle;
                    double b = 0.62 + 0.09 * mottle;
                    double chipThreshold = 0.575 + 0.05 * fine;
                    if (field > chipThreshold)
                    {
                        double edge = (field - chipThreshold) / (1.0 - chipThreshold + 1e-6);
                        if (edge < 0.26)
                        {
                            // Worn through to off-white primer.
                            r = 0.80 + 0.07 * fine;
                            g = 0.81 + 0.07 * fine;
                            b = 0.80 + 0.06 * fine;
                        }
                        else
                        {
                            // Deeper chips show brown rust and dark raw steel.
                            double pit = fine > 0.55 ? 0.72 : 1.0;
                            r = (0.44 + 0.12 * fine) * pit;
                            g = (0.25 + 0.08 * fine) * pit;
                            b = (0.12 + 0.05 * fine) * pit;
                        }
                    }
                    else if (field > chipThreshold - 0.045)
                    {
                        // Scuffed paint just before a chip: lighter, chalkier edge.
                        r += 0.16;
                        g += 0.14;
                        b += 0.12;
                    }

                    // Thin light scratches across the blue paint, at the same grain scale in
                    // both directions so no letter stretches them.
                    double scratch = Fbm(u * 3.2, v * 3.2, 18, 1511u, 2);
                    if (scratch > 0.76 && field <= chipThreshold)
                    {
                        double s = Math.Min(1.0, (scratch - 0.76) / 0.16) * 0.75;
                        r = r * (1.0 - s) + 0.78 * s;
                        g = g * (1.0 - s) + 0.79 * s;
                        b = b * (1.0 - s) + 0.78 * s;
                    }

                    // Rust streak running down from a chip.
                    if (streak > 0.70 && field <= chipThreshold)
                    {
                        double s = Math.Min(1.0, (streak - 0.70) / 0.30) * 0.45;
                        r = r * (1.0 - s) + 0.46 * s;
                        g = g * (1.0 - s) + 0.24 * s;
                        b = b * (1.0 - s) + 0.11 * s;
                    }

                    Put(pixels, (y * size + x) * 4, r, g, b);
                }
            }

            return new SignTexture { Name = "wornblue", Size = size, Pixels = pixels };
        }
    }
}
