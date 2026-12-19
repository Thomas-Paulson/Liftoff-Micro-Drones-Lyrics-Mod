using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.159.0 offline checks for the Painted sign style: one thick extruded painted metal
    /// letter with a raised painted rim and an inset off-white plastic face, taken from the
    /// proportions of the user's Blender reference letter.
    /// </summary>
    internal static class SignStylePaintedCheck
    {
        private const double Cap = 0.35;
        private const double Spacing = 1.15;

        public static void Run()
        {
            Program.Section("sign style Painted 1.159.0: painted shell, raised rim, inset plastic face");
            CheckProfile();
            CheckLevels();
            CheckBudgetAndBox();
            CheckWornBlue();
            CheckWiringAndSwitch();
        }

        private static void CheckProfile()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style Painted profile (font file not found)");
                return;
            }

            var lh = Cap * SignGeometry.PaintedLetterShare;
            var zBack = SignGeometry.PaintedBackZ * lh;
            var zWallTop = SignGeometry.PaintedWallTopZ * lh;
            var zRim = SignGeometry.PaintedRimZ * lh;
            var zFace = SignGeometry.PaintedFaceZ * lh;
            string[] words = { "S", "O", "g", "HELLO WORLD", "Flying through the night" };

            Program.Check(Math.Abs(SignGeometry.PaintedRimZ - 0.18) < 1e-9 &&
                          Math.Abs(SignGeometry.PaintedRimZ - SignGeometry.PaintedFaceZ - 0.054) < 1e-9 &&
                          Math.Abs(SignGeometry.PaintedFaceZ - SignGeometry.PaintedWallTopZ + 0.030) < 1e-9 &&
                          SignGeometry.PaintedRimInset > 0.025 && SignGeometry.PaintedRimInset < 0.05 &&
                          SignGeometry.PaintedChamferInset > 0.005 && SignGeometry.PaintedChamferInset < SignGeometry.PaintedRimInset,
                "Painted depth profile matches the reference letter: depth 0.18 h, rim raised 0.054 h above the face, rim inset " +
                SignGeometry.PaintedRimInset.ToString("0.000", CultureInfo.InvariantCulture) + " h, chamfer " +
                SignGeometry.PaintedChamferInset.ToString("0.000", CultureInfo.InvariantCulture) + " h");

            foreach (var word in words)
            {
                var r = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, Cap, Spacing,
                    WordLodLevel.Close, false);
                var letters = CountLetters(word);
                Program.Check(r.Letters == letters && r.Lit.Positions.Count > 0 && r.Paint.Positions.Count > 0 &&
                              r.Metal.Positions.Count == 0 && r.Detail.Positions.Count == 0 &&
                              r.Glass.Positions.Count == 0 && r.Halo.Positions.Count == 0 && r.Shadow.Positions.Count == 0 &&
                              r.PartCount == 2,
                    "Painted Close '" + word + "': two real parts, the off-white plastic face (lit) and the painted metal shell: " +
                    r.PartLine());

                var litAtFace = true;
                for (var i = 0; i < r.Lit.Positions.Count; i++)
                {
                    var p = r.Lit.Positions[i];
                    var n = r.Lit.Normals[i];
                    if (Math.Abs(p.Z - zFace) > 1e-6 || Math.Abs(n.X) > 1e-9 || Math.Abs(n.Y) > 1e-9 || Math.Abs(n.Z - 1.0) > 1e-9)
                    {
                        litAtFace = false;
                        break;
                    }
                }

                Program.Check(litAtFace, "Painted Close '" + word + "': the white plastic face is a flat inset face at the recessed depth " +
                                         (zFace * 1000.0).ToString("0.00", CultureInfo.InvariantCulture) +
                                         " mm, facing the player, in the lit mesh so colour and emphasis tint it");

                var hasBack = false;
                var hasRim = false;
                var hasBevel = false;
                var hasInnerWall = false;
                var hasOuterWall = false;
                var paint = r.Paint;
                for (var i = 0; i < paint.Positions.Count; i++)
                {
                    var p = paint.Positions[i];
                    var n = paint.Normals[i];
                    if (Math.Abs(p.Z - zBack) < 1e-6 && n.Z < -0.9)
                    {
                        hasBack = true;
                    }

                    if (Math.Abs(p.Z - zRim) < 1e-6 && n.Z > 0.99)
                    {
                        hasRim = true;
                    }

                    if (n.Z > 0.05 && n.Z < 0.95 && p.Z > zWallTop - 1e-6 && p.Z < zRim + 1e-6)
                    {
                        hasBevel = true;
                    }

                    if (Math.Abs(n.Z) < 0.1 && p.Z > zFace - 1e-6 && p.Z < zRim + 1e-6)
                    {
                        hasInnerWall = true;
                    }

                    if (Math.Abs(n.Z) < 0.1 && Math.Abs(p.Z - zBack) < 1e-6)
                    {
                        hasOuterWall = true;
                    }
                }

                Program.Check(hasBack && hasOuterWall, "Painted Close '" + word + "': closed back face on the wall side and vertical outer side walls");
                Program.Check(hasRim && hasBevel, "Painted Close '" + word + "': raised flat painted rim at " +
                                                  (zRim * 1000.0).ToString("0.00", CultureInfo.InvariantCulture) +
                                                  " mm (0.18 letter heights) with a chamfer from the outer wall");
                Program.Check(hasInnerWall && Math.Abs(r.MaxZ - zRim) < 1e-6 &&
                              Math.Abs((r.MaxZ - LitFaceZ(r)) - (zRim - zFace)) < 1e-6,
                    "Painted Close '" + word + "': inner rim wall drops " +
                    ((zRim - zFace) * 1000.0).ToString("0.00", CultureInfo.InvariantCulture) +
                    " mm from the rim to the recessed plastic face; total depth " +
                    (r.MaxZ * 1000.0).ToString("0.00", CultureInfo.InvariantCulture) + " mm");

                // The face sits inside the rim: every lit point is inside the painted shell X/Y extent.
                double pMinX, pMaxX, pMinY, pMaxY;
                MeshExtent(r.Paint, out pMinX, out pMaxX, out pMinY, out pMaxY, out pMinX, out pMaxX);
                double lMinX, lMaxX, lMinY, lMaxY;
                MeshExtent(r.Lit, out lMinX, out lMaxX, out lMinY, out lMaxY, out lMinX, out lMaxX);
                Program.Check(lMinX > pMinX + 1e-6 && lMaxX < pMaxX - 1e-6 &&
                              lMinY > pMinY + 1e-6 && lMaxY < pMaxY - 1e-6,
                    "Painted Close '" + word + "': the plastic face is inset on every side inside the painted rim");
            }
        }

        private static void MeshExtent(SimpleMesh m, out double minX, out double maxX, out double minY, out double maxY,
            out double minZ, out double maxZ)
        {
            minX = minY = minZ = double.MaxValue;
            maxX = maxY = maxZ = double.MinValue;
            for (var i = 0; i < m.Positions.Count; i++)
            {
                var p = m.Positions[i];
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
                if (p.Z < minZ) minZ = p.Z;
                if (p.Z > maxZ) maxZ = p.Z;
            }

            if (m.Positions.Count == 0)
            {
                minX = minY = minZ = maxX = maxY = maxZ = 0.0;
            }
        }

        private static double LitFaceZ(SignBuildResult r)
        {
            return r.Lit.Positions.Count > 0 ? r.Lit.Positions[0].Z : 0.0;
        }

        private static void CheckLevels()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style Painted LOD (font file not found)");
                return;
            }

            var lh = Cap * SignGeometry.PaintedLetterShare;
            var zRim = SignGeometry.PaintedRimZ * lh;
            var zFace = SignGeometry.PaintedFaceZ * lh;
            string[] words = { "HELLO WORLD", "Flying through the night" };
            foreach (var word in words)
            {
                var close = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, Cap, Spacing,
                    WordLodLevel.Close, false);
                var mid = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, Cap, Spacing,
                    WordLodLevel.Mid, false);
                var far = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, Cap, Spacing,
                    WordLodLevel.Far, false);

                Program.Check(HasBevel(close.Paint) && !HasBevel(mid.Paint),
                    "Painted '" + word + "': the chamfer shows at Close and is dropped at Mid");
                Program.Check(Math.Abs(mid.MaxZ - zRim) < 1e-6 && Math.Abs(LitFaceZ(mid) - zFace) < 1e-6 &&
                              HasRim(mid.Paint) && HasInnerWall(mid.Paint, zFace, zRim),
                    "Painted Mid '" + word + "': keeps the raised painted rim, the inner rim wall and the recessed plastic face");
                Program.Check(Math.Abs(far.MaxZ - zRim) < 1e-6 && Math.Abs(LitFaceZ(far) - zRim) < 1e-6 &&
                              HasRim(far.Paint) && !HasInnerWall(far.Paint, zFace, zRim) && HasBack(far.Paint),
                    "Painted Far '" + word + "': closed wall, flat rim ring and the inset face at rim height, with no recess or chamfer");
                Program.Check(far.Triangles < mid.Triangles && mid.Triangles < close.Triangles &&
                              Math.Abs(far.Width - close.Width) < 1e-9 && far.Letters == close.Letters,
                    "Painted '" + word + "': LOD gets lighter with distance and keeps the same layout box: close=" +
                    close.Triangles + ", mid=" + mid.Triangles + ", far=" + far.Triangles);
            }
        }

        private static bool HasBevel(SimpleMesh m)
        {
            for (var i = 0; i < m.Positions.Count; i++)
            {
                var nz = m.Normals[i].Z;
                if (nz > 0.05 && nz < 0.95)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasRim(SimpleMesh m)
        {
            for (var i = 0; i < m.Positions.Count; i++)
            {
                if (m.Normals[i].Z > 0.99 && Math.Abs(m.Normals[i].X) < 1e-9 && Math.Abs(m.Normals[i].Y) < 1e-9)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasBack(SimpleMesh m)
        {
            for (var i = 0; i < m.Positions.Count; i++)
            {
                if (m.Normals[i].Z < -0.99)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasInnerWall(SimpleMesh m, double zFace, double zRim)
        {
            for (var i = 0; i < m.Positions.Count; i++)
            {
                var n = m.Normals[i];
                var p = m.Positions[i];
                if (Math.Abs(n.Z) < 0.1 && p.Z > zFace - 1e-6 && p.Z < zRim - 1e-6)
                {
                    return true;
                }
            }

            return false;
        }

        private static void CheckBudgetAndBox()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style Painted budget (font file not found)");
                return;
            }

            var hello = SignGeometry.Build(font, "HELLO WORLD", 0, 11, SignStyle.Painted, Cap, Spacing,
                WordLodLevel.Close, false);
            var longLine = SignGeometry.Build(font, "Flying through the night", 0, 24, SignStyle.Painted, Cap, Spacing,
                WordLodLevel.Close, false);
            Program.Check(hello.Triangles <= 6000, "Painted Close 'HELLO WORLD' uses " + hello.Triangles +
                                                   " triangles, under the 6000 budget");
            Program.Check(longLine.Triangles <= 15000, "Painted Close long line uses " + longLine.Triangles +
                                                       " triangles, under the 15000 budget");
            Program.Check(longLine.Triangles <= 20000 && longLine.Letters == CountLetters("Flying through the night"),
                "Painted Close long line stays under 20 000 triangles: " + longLine.Triangles);

            string[] words = { "HELLO WORLD", "Flying through the night", "AB\nCDEF", "i l l . , ' !" };
            foreach (var word in words)
            {
                var reference = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Rooftop, Cap, Spacing,
                    WordLodLevel.Close, false);
                var ok = true;
                var detail = string.Empty;
                foreach (var level in new[] { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far })
                {
                    var b = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, Cap, Spacing, level, false);
                    var budget = SignGeometry.WordBudget(SignStyle.Painted, level, CountLetters(word));
                    var lit = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, Cap, Spacing, level, true);
                    if (Math.Abs(b.Width - reference.Width) > 1e-9 || Math.Abs(b.Height - reference.Height) > 1e-9 ||
                        Math.Abs(b.MinX - reference.MinX) > 1e-9 || Math.Abs(b.MaxX - reference.MaxX) > 1e-9 ||
                        Math.Abs(b.MinY - reference.MinY) > 1e-9 || Math.Abs(b.MaxY - reference.MaxY) > 1e-9 ||
                        b.Letters != reference.Letters || b.MinZ < -1e-9 || b.MaxZ > Cap * 0.40 || b.MaxZ < Cap * 0.04 ||
                        b.Triangles > Math.Min(20000, budget * 1.25 + 300) ||
                        lit.Triangles <= 0 || lit.Triangles >= b.Triangles || lit.Letters != b.Letters)
                    {
                        ok = false;
                        detail += level + " tris=" + b.Triangles + "/" + budget + " Z=" +
                                  b.MaxZ.ToString("0.000", CultureInfo.InvariantCulture) + " ";
                    }
                }

                Program.Check(ok, "Painted '" + word.Replace("\n", "\\n") +
                                 "': same placement box as every other style at all three levels, inside the triangle budget" +
                                 (ok ? string.Empty : " (" + detail + ")"));
            }
        }

        private static void CheckWornBlue()
        {
            var t = SignTextures.WornBlue;
            Program.Check(t != null && t.Name == "wornblue" && t.Size == 128 && t.Pixels != null &&
                          t.Pixels.Length == 128 * 128 * 4,
                "WornBlue is a 128 x 128 RGBA32 texture generated in code");
            if (t == null || t.Pixels == null || t.Pixels.Length < 4)
            {
                return;
            }

            var blue = 0;
            var primer = 0;
            var rust = 0;
            var total = t.Pixels.Length / 4;
            var opaque = true;
            for (var i = 0; i < total; i++)
            {
                var r = t.Pixels[i * 4] / 255.0;
                var g = t.Pixels[i * 4 + 1] / 255.0;
                var b = t.Pixels[i * 4 + 2] / 255.0;
                if (t.Pixels[i * 4 + 3] != 255)
                {
                    opaque = false;
                }

                if (b - r > 0.20 && b - g > 0.08)
                {
                    blue++;
                }
                else if (r > 0.62 && g > 0.62 && b > 0.62 && Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) < 0.16)
                {
                    primer++;
                }
                else if (r - g > 0.08 && g - b > 0.03 && r < 0.72 && b < 0.35)
                {
                    rust++;
                }
            }

            var blueShare = (double)blue / total;
            var primerShare = (double)primer / total;
            var rustShare = (double)rust / total;
            Program.Check(opaque && blueShare > 0.20 && primerShare > 0.05 && rustShare > 0.01 &&
                          t.MeanLuma > 0.05 && t.MeanLuma < 0.95 && t.LumaVariation > 0.05,
                "WornBlue has chipped blue paint, off-white primer patches and brown rust with real albedo variation: blue " +
                (blueShare * 100.0).ToString("0.0", CultureInfo.InvariantCulture) + "%, primer " +
                (primerShare * 100.0).ToString("0.0", CultureInfo.InvariantCulture) + "%, rust " +
                (rustShare * 100.0).ToString("0.0", CultureInfo.InvariantCulture) + "%, variation " +
                t.LumaVariation.ToString("0.000", CultureInfo.InvariantCulture));
            Program.Check(ReferenceEquals(SignTextures.WornBlue, SignTextures.WornBlue) &&
                          ReferenceEquals(SignTextures.ForName("wornblue"), SignTextures.WornBlue) &&
                          ReferenceEquals(SignTextures.ForName("WornBlue"), SignTextures.WornBlue),
                "WornBlue is a shared singleton and is found by name ignoring case");
        }

        private static void CheckWiringAndSwitch()
        {
            var settings = ReadText("src/LiftoffLyrics/Settings.cs");
            Program.Check(settings.Contains("Painted is one thick extruded metal letter") &&
                          settings.Contains("SignStyles.Name(SignStyles.ParseOrDefault(SignStyleName.Value))"),
                "the config description names Painted and a bad value still falls back to Neon");

            ControlSetting setting;
            string problem;
            var status = new ControlStatus { Style = "LED", SignStyle = "Painted" };
            var text = ControlProtocol.FormatStatus(status);
            ControlStatus read;
            string canonical;
            Program.Check(ControlSettings.SignStyleNames.Length == 6 && ControlSettings.SignStyleNames[5] == "Painted" &&
                          ControlSettings.TryParseSet("sign_style", "painted", out setting, out problem) &&
                          setting.TextValue == "Painted" &&
                          ControlSettings.TryParseSignStyle("PAINTED", out canonical) && canonical == "Painted" &&
                          ControlProtocol.TryParseStatus(text, out read, out problem) && read.SignStyle == "Painted",
                "Painted sets, reports and reads back through the control protocol and the companion list");

            var form = ReadText("app/LiftoffLyricsControl/MainForm.cs");
            Program.Check(form.Contains("_cmbSignStyle.Items.AddRange(ControlSettings.SignStyleNames);") &&
                          form.Contains("SetSignStyleChoice(_cmbSignStyle, status.SignStyle);"),
                "the companion sign style combo box lists Painted from the shared names and refreshes from the status line");

            var sign = ReadText("src/LiftoffLyrics/NeonSign.cs");
            Program.Check(sign.Contains("mesh.SignStyle == SignStyle.Painted ? \"WornBlue\" : \"Paint\"") &&
                          sign.Contains("SignStyles.IsSignObject(mesh.SignStyle) ? SignTextureBank.Get(\"Face\") : Texture2D.whiteTexture"),
                "the Painted shell uploads the WornBlue paint texture and the plastic face uses the shared Face texture");

            var doc = ReadText(Path.Combine("docs", "SIGN-STYLES.md"));
            Program.Check(doc.Contains("Painted") && doc.Contains("0.18") && doc.Contains("0.126"),
                "docs/SIGN-STYLES.md describes the Painted style and its reference depth numbers");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style Painted switch isolation (font file not found)");
                return;
            }

            SignStyle[] all = { SignStyle.Painted, SignStyle.Rooftop, SignStyle.Industrial, SignStyle.Marquee, SignStyle.Bracket };
            SignGeometry.ClearCache();
            var fresh = new Dictionary<SignStyle, int>();
            foreach (var s in all)
            {
                fresh[s] = SignGeometry.Build(font, "HELLO WORLD", 0, 11, s, Cap, Spacing, WordLodLevel.Close, false).Triangles;
            }

            var ok = true;
            for (var round = 0; round < 3; round++)
            {
                for (var i = 0; i < all.Length; i++)
                {
                    for (var j = 0; j < all.Length; j++)
                    {
                        var s = all[(i + j) % all.Length];
                        var b = SignGeometry.Build(font, "HELLO WORLD", 0, 11, s, Cap, Spacing, WordLodLevel.Close, false);
                        if (b.Triangles != fresh[s])
                        {
                            ok = false;
                        }
                    }

                    SignGeometry.ClearCache();
                }
            }

            SignGeometry.ClearCache();
            Program.Check(ok && fresh[SignStyle.Painted] > 0 && fresh[SignStyle.Painted] != fresh[SignStyle.Bracket],
                "switching to and from Painted never hands out a mesh or glyph of another style: Painted Close 'HELLO WORLD' is " +
                fresh[SignStyle.Painted] + " triangles");
        }

        private static int CountLetters(string text)
        {
            var count = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] != ' ' && text[i] != '\n' && text[i] != '\r')
                {
                    count++;
                }
            }

            return count;
        }

        private static string ReadText(string relativePath)
        {
            return File.Exists(relativePath) ? File.ReadAllText(relativePath) : string.Empty;
        }
    }
}
