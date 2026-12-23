using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.159.0 offline checks for the Painted sign style: one thick extruded painted metal
    /// letter with a raised painted rim and an off-white plastic face, taken from the
    /// proportions of the user's Blender reference letter. 1.161.1: the painted shell is the
    /// glyph offset OUTWARD and the plastic face is the original glyph, like the reference.
    /// </summary>
    internal static class SignStylePaintedCheck
    {
        private const double Cap = 0.35;
        private const double Spacing = 1.15;

        public static void Run()
        {
            Program.Section("sign style Painted 1.161.1: outward painted shell around the original letter face");
            CheckProfile();
            CheckEveryGlyphOutwardRim();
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
                          SignGeometry.PaintedRimOffsetShare > 0.03 && SignGeometry.PaintedRimOffsetShare < 0.055 &&
                          SignGeometry.PaintedChamferInset > 0.005 && SignGeometry.PaintedChamferInset < SignGeometry.PaintedRimOffsetShare,
                "Painted depth profile matches the reference letter: depth 0.18 h, rim raised 0.054 h above the face, outward rim offset " +
                SignGeometry.PaintedRimOffsetShare.ToString("0.000", CultureInfo.InvariantCulture) + " h, chamfer " +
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

                Program.Check(litAtFace, "Painted Close '" + word + "': the white plastic face is a flat face at the recessed depth " +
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
                    "Painted Close '" + word + "': the plastic face sits inside the painted rim on every side");
            }
        }

        // ------------------------------------------------------------------ 1.161.1 outward rim

        private static void CheckEveryGlyphOutwardRim()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style Painted outward rim for every glyph (font file not found)");
                return;
            }

            var lh = Cap * SignGeometry.PaintedLetterShare;
            var offsetShare = SignGeometry.PaintedRimOffsetShare;

            // Synthetic donut: the offset helper must grow the outer contour, keep the hole open
            // and keep one point per original vertex for the chamfer pairing.
            var square = new List<PointD>
            {
                new PointD(0.0, 0.0), new PointD(1.0, 0.0), new PointD(1.0, 1.0), new PointD(0.0, 1.0)
            };
            var hole = new List<PointD>
            {
                new PointD(0.3, 0.3), new PointD(0.3, 0.7), new PointD(0.7, 0.7), new PointD(0.7, 0.3)
            };
            var donut = SignGeometry.OffsetContoursOutward(new List<List<PointD>> { square, hole }, 0.1);
            var outerArea = Math.Abs(PolygonArea(donut[0]));
            var holeArea = Math.Abs(PolygonArea(donut[1]));
            Program.Check(donut.Count == 2 && donut[0].Count == 4 && donut[1].Count == 4 &&
                          outerArea > 1.4 && holeArea > 0.01 && holeArea < 0.16,
                "Painted outward offset helper grows a square by 0.1 on every side (area " +
                Math.Abs(PolygonArea(square)).ToString("0.00", CultureInfo.InvariantCulture) + " to " +
                outerArea.ToString("0.00", CultureInfo.InvariantCulture) + ") and keeps a 0.4 square hole open and smaller (area " +
                Math.Abs(PolygonArea(hole)).ToString("0.00", CultureInfo.InvariantCulture) + " to " +
                holeArea.ToString("0.00", CultureInfo.InvariantCulture) + ")");

            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,!?'-:;/&()";
            var capUnits = Math.Max(1.0, font.CapHeightUnits);
            var scale = lh / capUnits;
            var zBack = SignGeometry.PaintedBackZ * lh;
            var zRim = SignGeometry.PaintedRimZ * lh;
            var zFace = SignGeometry.PaintedFaceZ * lh;
            var tested = 0;
            var failed = 0;
            var failureList = new List<string>();
            var worstRimMin = double.MaxValue;
            var worstRimMax = 0.0;
            for (var ci = 0; ci < chars.Length; ci++)
            {
                GlyphOutline glyph;
                if (!font.TryGetGlyph(chars[ci], out glyph))
                {
                    continue;
                }

                var ch = chars[ci].ToString();
                var flat = glyph.FlattenedContours(0.002);
                if (flat.Count == 0)
                {
                    continue;
                }

                var mapped = new List<List<PointD>>(flat.Count);
                var glyphArea = 0.0;
                var bigIndex = 0;
                var bigArea = 0.0;
                for (var c = 0; c < flat.Count; c++)
                {
                    var m = new List<PointD>(flat[c].Count);
                    for (var i = 0; i < flat[c].Count; i++)
                    {
                        m.Add(new PointD((flat[c][i].X - glyph.XMin) * scale, flat[c][i].Y * scale));
                    }

                    mapped.Add(m);
                    glyphArea += PolygonArea(m);
                    if (Math.Abs(PolygonArea(m)) > bigArea)
                    {
                        bigArea = Math.Abs(PolygonArea(m));
                        bigIndex = c;
                    }
                }

                glyphArea = Math.Abs(glyphArea);
                var outerSign = Math.Sign(PolygonArea(mapped[bigIndex]));
                var glyphWidth = (glyph.XMax - glyph.XMin) * scale;
                var advance = FontWordBuilder.Measure(font, ch, Cap);
                var ok = true;
                var why = string.Empty;
                for (var li = 0; li < 2; li++)
                {
                    var level = li == 0 ? WordLodLevel.Close : WordLodLevel.Far;
                    var r = SignGeometry.Build(font, ch, 0, 1, SignStyle.Painted, Cap, Spacing, level, false);
                    if (r.Triangles == 0 || r.Paint.Positions.Count == 0 || r.Lit.Positions.Count == 0)
                    {
                        ok = false;
                        why += level + ":empty ";
                        continue;
                    }

                    double pl, pr, pb, pt, plz, ptz;
                    MeshExtent(r.Paint, out pl, out pr, out pb, out pt, out plz, out ptz);
                    double ll, lr, lb, lt, llz, ltz;
                    MeshExtent(r.Lit, out ll, out lr, out lb, out lt, out llz, out ltz);
                    var rimMin = Math.Min(Math.Min(ll - pl, pr - lr), Math.Min(lb - pb, pt - lt)) / lh;
                    var rimMax = Math.Max(Math.Max(ll - pl, pr - lr), Math.Max(lb - pb, pt - lt)) / lh;
                    if (li == 0)
                    {
                        if (rimMin < worstRimMin) worstRimMin = rimMin;
                        if (rimMax > worstRimMax) worstRimMax = rimMax;
                    }

                    if (rimMin < offsetShare * 0.20 || rimMax > offsetShare * 2.2)
                    {
                        ok = false;
                        why += level + ":rim " + rimMin.ToString("0.000", CultureInfo.InvariantCulture) + "-" +
                               rimMax.ToString("0.000", CultureInfo.InvariantCulture) + "h ";
                    }

                    // The plastic face is the original glyph, not a shrunk copy. The glyph sits
                    // at the layout origin of the word, so compare its size, not its origin.
                    var tol = 0.015 * lh;
                    var faceZ = level == WordLodLevel.Far ? zRim : zFace;
                    if (Math.Abs((lr - ll) - glyphWidth) > tol ||
                        Math.Abs((lt - lb) - (glyph.YMax - glyph.YMin) * scale) > tol)
                    {
                        ok = false;
                        why += level + ":face-not-original ";
                    }

                    var faceArea = MeshAreaAtZ(r.Lit, faceZ, true);
                    if (Math.Abs(faceArea - glyphArea) > glyphArea * 0.06)
                    {
                        ok = false;
                        why += level + ":face-area " + (faceArea / glyphArea).ToString("0.000", CultureInfo.InvariantCulture) + " ";
                    }

                    var backArea = MeshAreaAtZ(r.Paint, zBack, false);
                    if (backArea <= faceArea * 1.05)
                    {
                        ok = false;
                        why += level + ":shell-not-bigger ";
                    }

                    var rimArea = MeshAreaAtZ(r.Paint, zRim, true);
                    if (rimArea <= 0.0)
                    {
                        ok = false;
                        why += level + ":no-rim ";
                    }

                    // The larger centred letters lean a little past the word box at tall
                    // ascenders and deep descenders, like the outline word styles do.
                    if (r.MinX < -1e-6 || r.MaxX > advance + 1e-6 ||
                        r.MinY < -Cap * 0.07 - 1e-6 || r.MaxY > Cap * 1.06 + 1e-6)
                    {
                        ok = false;
                        why += level + ":box ";
                    }

                    if (!MeshFacesOut(r.Paint) || !MeshFacesOut(r.Lit))
                    {
                        ok = false;
                        why += level + ":flipped-or-degenerate ";
                    }

                    // Holes stay open through both the face and the painted rim.
                    var shiftX = ll;
                    var shiftY = lb - glyph.YMin * scale;
                    for (var c = 0; c < mapped.Count; c++)
                    {
                        if (c == bigIndex || Math.Sign(PolygonArea(mapped[c])) == outerSign)
                        {
                            continue;
                        }

                        var cx = 0.0;
                        var cy = 0.0;
                        for (var i = 0; i < mapped[c].Count; i++)
                        {
                            cx += mapped[c][i].X;
                            cy += mapped[c][i].Y;
                        }

                        cx /= mapped[c].Count;
                        cy /= mapped[c].Count;
                        if (PointCovered(r.Lit, faceZ, cx + shiftX, cy + shiftY))
                        {
                            ok = false;
                            why += level + ":face-hole-closed ";
                        }

                        if (!HoleOpen(r.Paint, zRim, mapped[c], shiftX, shiftY))
                        {
                            ok = false;
                            why += level + ":rim-hole-closed ";
                        }
                    }
                }

                tested++;
                if (!ok)
                {
                    failed++;
                    if (failureList.Count < 8)
                    {
                        failureList.Add(ch + "(" + why.Trim() + ")");
                    }
                }
            }

            Program.Check(tested >= 70 && failed == 0,
                "Painted outward rim holds for every glyph in the font at Close and Far: " + tested +
                " letters, digits and punctuation; the plastic face is the original glyph outline (area within 6 percent), " +
                "the painted shell is wider than the face on every side and bigger in area, holes stay open, nothing is flipped or out of the box" +
                (failed == 0 ? string.Empty : "; failed " + failed + ": " + string.Join(", ", failureList.ToArray())));

            // Reference ratio: the reference S is 0.386 wide with a 0.456 painted shell on a
            // 0.770 letter, so each side is offset by 0.035 = 0.0455 h. Archivo Black S has a
            // different glyph width, so check the offset in letter-height units, not the ratio.
            var sCap = 0.77;
            var sBuild = SignGeometry.Build(font, "S", 0, 1, SignStyle.Painted, sCap, Spacing, WordLodLevel.Close, false);
            double sl, sr, sb, st, slz, stz, fl, fr, fb, ft, flz, ftz;
            MeshExtent(sBuild.Paint, out sl, out sr, out sb, out st, out slz, out stz);
            MeshExtent(sBuild.Lit, out fl, out fr, out fb, out ft, out flz, out ftz);
            var sLh = sCap * SignGeometry.PaintedLetterShare;
            var sOffset = ((sr - sl) - (fr - fl)) * 0.5 / sLh;
            var sWide = ((st - sb) - (ft - fb)) * 0.5 / sLh;
            Program.Check(Math.Abs(sOffset - offsetShare) < 0.006 && Math.Abs(sWide - offsetShare) < 0.006 &&
                          (sr - sl) / (fr - fl) > 1.08,
                "Painted 'S' at the reference 0.77 m height gets a painted shell wider than the white face by " +
                ((sr - sl) - (fr - fl)).ToString("0.000", CultureInfo.InvariantCulture) + " m (" +
                sOffset.ToString("0.0000", CultureInfo.InvariantCulture) + " h each side, reference 0.035 m = 0.0455 h); shell/face width ratio " +
                ((sr - sl) / (fr - fl)).ToString("0.000", CultureInfo.InvariantCulture) + ", like the reference 0.456/0.386 = 1.181 for its narrower S");
        }

        private static double PolygonArea(IList<PointD> contour)
        {
            var sum = 0.0;
            for (var i = 0; i < contour.Count; i++)
            {
                var a = contour[i];
                var b = contour[(i + 1) % contour.Count];
                sum += a.X * b.Y - b.X * a.Y;
            }

            return sum * 0.5;
        }

        private static double MeshAreaAtZ(SimpleMesh mesh, double z, bool front)
        {
            var area = 0.0;
            var positions = mesh.Positions;
            var normals = mesh.Normals;
            for (var t = 0; t + 2 < mesh.Triangles.Count; t += 3)
            {
                var p = positions[mesh.Triangles[t]];
                var q = positions[mesh.Triangles[t + 1]];
                var r = positions[mesh.Triangles[t + 2]];
                if (Math.Abs(p.Z - z) > 1e-6 || Math.Abs(q.Z - z) > 1e-6 || Math.Abs(r.Z - z) > 1e-6)
                {
                    continue;
                }

                var n = normals[mesh.Triangles[t]];
                if ((front && n.Z < 0.99) || (!front && n.Z > -0.99))
                {
                    continue;
                }

                area += Math.Abs((q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X)) * 0.5;
            }

            return area;
        }

        private static bool MeshFacesOut(SimpleMesh mesh)
        {
            var positions = mesh.Positions;
            var normals = mesh.Normals;
            for (var t = 0; t + 2 < mesh.Triangles.Count; t += 3)
            {
                var a = positions[mesh.Triangles[t]];
                var b = positions[mesh.Triangles[t + 1]];
                var c = positions[mesh.Triangles[t + 2]];
                var n = normals[mesh.Triangles[t]];
                if (double.IsNaN(a.X + a.Y + a.Z + b.X + b.Y + b.Z + c.X + c.Y + c.Z))
                {
                    return false;
                }

                var ux = b.X - a.X;
                var uy = b.Y - a.Y;
                var uz = b.Z - a.Z;
                var vx = c.X - a.X;
                var vy = c.Y - a.Y;
                var vz = c.Z - a.Z;
                var nx = uy * vz - uz * vy;
                var ny = uz * vx - ux * vz;
                var nz = ux * vy - uy * vx;
                var len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len < 1e-10)
                {
                    return false;
                }

                if ((nx * n.X + ny * n.Y + nz * n.Z) / len < 0.5)
                {
                    return false;
                }

                if (Math.Abs(Math.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z) - 1.0) > 1e-3)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool PointCovered(SimpleMesh mesh, double z, double x, double y)
        {
            var positions = mesh.Positions;
            for (var t = 0; t + 2 < mesh.Triangles.Count; t += 3)
            {
                var a = positions[mesh.Triangles[t]];
                var b = positions[mesh.Triangles[t + 1]];
                var c = positions[mesh.Triangles[t + 2]];
                if (Math.Abs(a.Z - z) > 1e-6 || Math.Abs(b.Z - z) > 1e-6 || Math.Abs(c.Z - z) > 1e-6)
                {
                    continue;
                }

                var d1 = (x - b.X) * (a.Y - b.Y) - (a.X - b.X) * (y - b.Y);
                var d2 = (x - c.X) * (b.Y - c.Y) - (b.X - c.X) * (y - c.Y);
                var d3 = (x - a.X) * (c.Y - a.Y) - (c.X - a.X) * (y - a.Y);
                var neg = d1 < 0.0 || d2 < 0.0 || d3 < 0.0;
                var pos = d1 > 0.0 || d2 > 0.0 || d3 > 0.0;
                if (!(neg && pos))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when some point inside the hole outline is not covered by the rim.</summary>
        private static bool HoleOpen(SimpleMesh rim, double zRim, List<PointD> hole, double shiftX, double shiftY)
        {
            var cx = 0.0;
            var cy = 0.0;
            for (var i = 0; i < hole.Count; i++)
            {
                cx += hole[i].X;
                cy += hole[i].Y;
            }

            cx /= hole.Count;
            cy /= hole.Count;
            if (!PointCovered(rim, zRim, cx + shiftX, cy + shiftY))
            {
                return true;
            }

            // The hole centre can sit under the rim lip on a coarse outline; look for any
            // uncovered point between the centre and the hole edge.
            for (var i = 0; i < hole.Count; i++)
            {
                for (var k = 0; k < 5; k++)
                {
                    var f = 0.15 + 0.12 * k;
                    var px = cx + (hole[i].X - cx) * f + shiftX;
                    var py = cy + (hole[i].Y - cy) * f + shiftY;
                    if (!PointCovered(rim, zRim, px, py))
                    {
                        return true;
                    }
                }
            }

            return false;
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
                    "Painted Far '" + word + "': closed wall, flat rim ring and the plastic face at rim height, with no recess or chamfer");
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
                SignBuildResult first = null;
                foreach (var level in new[] { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far })
                {
                    var b = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, Cap, Spacing, level, false);
                    var budget = SignGeometry.WordBudget(SignStyle.Painted, level, CountLetters(word));
                    var lit = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, Cap, Spacing, level, true);
                    // The larger Painted letters share the width and placement box of every
                    // style; only their ascenders and descenders lean past the box vertically.
                    if (Math.Abs(b.Width - reference.Width) > 1e-9 || Math.Abs(b.Height - reference.Height) > 1e-9 ||
                        Math.Abs(b.MinX - reference.MinX) > 1e-9 || Math.Abs(b.MaxX - reference.MaxX) > 1e-9 ||
                        b.MinY < reference.MinY - Cap * 0.07 - 1e-6 ||
                        b.MinY > reference.MinY + 1e-6 ||
                        b.MaxY > reference.MaxY + Cap * 0.07 + 1e-6 ||
                        b.MaxY < reference.MaxY - 1e-9 ||
                        (first != null &&
                         (Math.Abs(b.MinY - first.MinY) > 5e-4 || Math.Abs(b.MaxY - first.MaxY) > 5e-4)) ||
                        b.Letters != reference.Letters || b.MinZ < -1e-9 || b.MaxZ > Cap * 0.40 || b.MaxZ < Cap * 0.04 ||
                        b.Triangles > Math.Min(20000, budget * 1.25 + 300) ||
                        lit.Triangles <= 0 || lit.Triangles >= b.Triangles || lit.Letters != b.Letters)
                    {
                        ok = false;
                        detail += level + " tris=" + b.Triangles + "/" + budget + " Z=" +
                                  b.MaxZ.ToString("0.000", CultureInfo.InvariantCulture) + " ";
                    }

                    if (first == null)
                    {
                        first = b;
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
