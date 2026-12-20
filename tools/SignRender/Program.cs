using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace SignRender
{
    /// <summary>
    /// Export the real sign geometry and textures from LiftoffLyrics.Core for the offline
    /// preview renderer (tools/render-sign-styles.py). It uses the same Build calls the
    /// game uses, at the Close level, cap height 0.35 m and line spacing 1.15.
    /// Output: testout/sign-render-data.bin
    /// </summary>
    internal static class Program
    {
        private const double CapHeight = 0.35;
        private const double LineSpacing = 1.15;

        private static int Main(string[] args)
        {
            var fontPath = args.Length > 0 ? args[0] : "tools/fonts/ArchivoBlack-Regular.ttf";
            var outPath = args.Length > 1 ? args[1] : "testout/sign-render-data.bin";
            if (!File.Exists(fontPath))
            {
                Console.Error.WriteLine("font not found: " + fontPath);
                return 1;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var font = TrueTypeFont.Load(fontPath);
            var styles = new[]
            {
                SignStyles.ParseOrDefault("Neon"), SignStyles.ParseOrDefault("Rooftop"),
                SignStyles.ParseOrDefault("Industrial"), SignStyles.ParseOrDefault("Marquee"),
                SignStyles.ParseOrDefault("Bracket"),
                SignStyles.ParseOrDefault("Painted")
            };
            var texts = new[] { ("hello", "HELLO WORLD"), ("long", "Flying through the night") };

            using (var stream = File.Create(outPath))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(1); // format version
                writer.Write(SignTextures.All.Length);
                foreach (var texture in SignTextures.All)
                {
                    writer.Write(texture.Name);
                    writer.Write(texture.Size);
                    writer.Write(texture.Pixels);
                }

                writer.Write(styles.Length * texts.Length);
                foreach (var style in styles)
                {
                    foreach (var text in texts)
                    {
                        var parts = new List<(string name, SimpleMesh mesh)>();
                        double width, height;
                        if (style == SignStyle.Neon)
                        {
                            // The shipping neon font word, same call the workshop makes.
                            var word = FontWordBuilder.Build(font, text.Item2, WorldStyle.Neon, CapHeight,
                                LineSpacing, WordLodLevel.Close);
                            width = word.Width;
                            height = CapHeight * 1.20;
                            parts.Add(("lit", word.GasMesh));
                            parts.Add(("glass", word.GlassMesh));
                            parts.Add(("halo", word.GlowMesh));
                            parts.Add(("metal", word.PlateMesh));
                            parts.Add(("shadow", word.ShadowMesh));
                        }
                        else
                        {
                            var built = SignGeometry.Build(font, text.Item2, 0, text.Item2.Length, style,
                                CapHeight, LineSpacing, WordLodLevel.Close, false);
                            width = built.Width;
                            height = built.Height;
                            parts.Add(("lit", built.Lit));
                            parts.Add(("glass", built.Glass));
                            parts.Add(("halo", built.Halo));
                            parts.Add(("metal", built.Metal));
                            parts.Add(("paint", built.Paint));
                            parts.Add(("detail", built.Detail));
                            parts.Add(("shadow", built.Shadow));
                        }

                        writer.Write(SignStyles.Name(style));
                        writer.Write(text.Item1);
                        writer.Write(text.Item2);
                        writer.Write(width);
                        writer.Write(height);
                        var used = parts.FindAll(p => p.mesh != null && p.mesh.TriangleCount > 0);
                        writer.Write(used.Count);
                        var total = 0;
                        foreach (var part in used)
                        {
                            var mesh = part.mesh;
                            writer.Write(part.name);
                            writer.Write(mesh.TriangleCount);
                            total += mesh.TriangleCount;
                            for (var t = 0; t + 2 < mesh.Triangles.Count; t += 3)
                            {
                                var a = mesh.Triangles[t];
                                var b = mesh.Triangles[t + 1];
                                var c = mesh.Triangles[t + 2];
                                WriteVertex(writer, mesh, a);
                                WriteVertex(writer, mesh, b);
                                WriteVertex(writer, mesh, c);
                                // Centroid UV for texture lookup.
                                var u = (Uv(mesh, a).X + Uv(mesh, b).X + Uv(mesh, c).X) / 3.0;
                                var v = (Uv(mesh, a).Y + Uv(mesh, b).Y + Uv(mesh, c).Y) / 3.0;
                                writer.Write((float)u);
                                writer.Write((float)v);
                            }
                        }

                        Console.WriteLine(style + " " + text.Item1 + ": " + used.Count + " parts, " + total +
                                          " triangles, width " + width.ToString("0.000") + " m");
                    }
                }
            }

            Console.WriteLine("wrote " + outPath + " (" + new FileInfo(outPath).Length + " bytes)");
            return 0;
        }

        private static PointD Uv(SimpleMesh mesh, int index)
        {
            return index >= 0 && index < mesh.UVs.Count ? mesh.UVs[index] : new PointD(0.0, 0.0);
        }

        private static void WriteVertex(BinaryWriter writer, SimpleMesh mesh, int index)
        {
            var p = index >= 0 && index < mesh.Positions.Count ? mesh.Positions[index] : new Point3D(0.0, 0.0, 0.0);
            var n = index >= 0 && index < mesh.Normals.Count ? mesh.Normals[index] : new Point3D(0.0, 0.0, 1.0);
            writer.Write((float)p.X);
            writer.Write((float)p.Y);
            writer.Write((float)p.Z);
            writer.Write((float)n.X);
            writer.Write((float)n.Y);
            writer.Write((float)n.Z);
        }
    }
}
