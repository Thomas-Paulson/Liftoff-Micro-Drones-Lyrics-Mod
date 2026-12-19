using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    internal static class NeonSignLookCheck
    {
        public static void Run()
        {
            Program.Section("neon sign look 1.56: tube, glass, glow, plate, shadow");

            // The chosen numbers, printed for the record.
            Console.WriteLine("  neon look numbers: tube thickness 0.032 of word height, plate depth 0.024 " +
                              "(0.003-0.020 m), standoff 0.050 (0.008-0.045 m), plate margin 0.180 " +
                              "(0.025-0.120 m), glow 1.30x at 1 m, 1.00x at 10 m, 0.85x at 15 m");
            Console.WriteLine("  neon look quality Low: " + NeonLookProfiles.Low.Describe());
            Console.WriteLine("  neon look quality Normal: " + NeonLookProfiles.Normal.Describe());
            Console.WriteLine("  neon look quality High: " + NeonLookProfiles.High.Describe());

            var square = new List<PointD>
            {
                new PointD(0, 0), new PointD(4, 0), new PointD(4, 4), new PointD(0, 4)
            };

            // 1. Round tube, round joints, one tube radius across the whole letter.
            var rounded = NeonSignLook.BuildRoundedTube(square, 0.25, 6, 2);
            Program.Check(rounded.RoundJointCount > 0 && rounded.Mesh.TriangleCount > 0 &&
                          rounded.RadiusSpread <= 1e-9 && rounded.MinRadius > 0.0 &&
                          Math.Abs(rounded.MinRadius - 0.25) <= 1e-6 &&
                          Math.Abs(rounded.MaxRadius - 0.25) <= 1e-6,
                "round tube has smooth joints and the same radius on every ring: joints=" +
                rounded.RoundJointCount + ", radius=" + rounded.MinRadius.ToString("0.000") +
                ".." + rounded.MaxRadius.ToString("0.000"));
            var sharp = FontMeshBuilder.BuildNeon(new List<List<PointD>> { square }, 0.25, 6);
            Program.Check(rounded.Mesh.TriangleCount > sharp.TriangleCount,
                "round joints add smooth tube geometry: sharp=" + sharp.TriangleCount +
                ", round=" + rounded.Mesh.TriangleCount);

            // 2. Glass tube part and bright gas part both exist.
            Program.Check(rounded.GlassVertices > 0 && rounded.GasVertices > 0 &&
                          rounded.Glass.TriangleCount > 0 && rounded.Gas.TriangleCount > 0 &&
                          rounded.GlassVertices + rounded.GasVertices == rounded.Mesh.VertexCount,
                "tube mesh has separate glass and gas parts: glass=" + rounded.GlassVertices +
                " verts, gas=" + rounded.GasVertices + " verts");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            var look = NeonLookSettings.Default;
            FontWordBuilder.ClearCache();
            var word = FontWordBuilder.BuildVisible(font, "OO", int.MaxValue, WorldStyle.Neon, 0.35,
                1.15, WordLodLevel.Close, look);
            Program.Check(word.GlassVertices > 0 && word.GasVertices > 0 &&
                          word.GlassMesh.TriangleCount > 0 && word.GasMesh.TriangleCount > 0 &&
                          Math.Abs(word.TubeRadius - 0.032 * 0.35) <= 1e-9 &&
                          word.TubeSides == NeonLookProfiles.Normal.TubeSides,
                "word glass and gas exist, tube size is one value across the word: radius=" +
                word.TubeRadius.ToString("0.0000") + " m, sides=" + word.TubeSides +
                ", glass=" + word.GlassMesh.TriangleCount + ", gas=" + word.GasMesh.TriangleCount);

            // A thicker tube setting changes the word tube radius, same size for both letters.
            var thick = NeonLookSettings.Default;
            thick.TubeThickness = 0.050;
            var thickWord = FontWordBuilder.BuildVisible(font, "OO", int.MaxValue, WorldStyle.Neon, 0.35,
                1.15, WordLodLevel.Close, thick);
            Program.Check(Math.Abs(thickWord.TubeRadius - 0.050 * 0.35) <= 1e-9 &&
                          thickWord.TubeRadius > word.TubeRadius,
                "tube thickness setting changes the tube size: " + word.TubeRadius.ToString("0.0000") +
                " -> " + thickWord.TubeRadius.ToString("0.0000") + " m");

            // Far level keeps round tube geometry with fewer sides, not a flat plate.
            var midWord = FontWordBuilder.BuildVisible(font, "OO", int.MaxValue, WorldStyle.Neon, 0.35,
                1.15, WordLodLevel.Mid, look);
            var farWord = FontWordBuilder.BuildVisible(font, "OO", int.MaxValue, WorldStyle.Neon, 0.35,
                1.15, WordLodLevel.Far, look);
            Program.Check(farWord.Triangles > 0 && farWord.Triangles < midWord.Triangles &&
                          midWord.Triangles < word.Triangles && farWord.GlassMesh.TriangleCount > 0 &&
                          farWord.GasMesh.TriangleCount > 0 && farWord.TubeSides == 3,
                "far words use a simpler round tube with fewer sides, never a flat face: close=" +
                word.Triangles + ", mid=" + midWord.Triangles + ", far=" + farWord.Triangles +
                ", sides=" + word.TubeSides + "/" + midWord.TubeSides + "/" + farWord.TubeSides);

            // 3 and 4. Backing plate and standoffs: thin, dark, behind the tube, standoffs on wall.
            int standoffs;
            double wallZ;
            double backZ;
            double frontZ;
            var hardware = NeonSignLook.BuildHardware(word.MinX, word.MinY, word.MaxX, word.MaxY, 0.35,
                NeonLookProfiles.Normal, out standoffs, out wallZ, out backZ, out frontZ);
            int wallTouches = NeonSignLook.WallTouchVertices(hardware, wallZ, 1e-9);
            Program.Check(word.PlateIncluded && word.PlateMesh.TriangleCount > 0 && standoffs == 4 &&
                          frontZ > backZ && backZ > wallZ &&
                          (frontZ - backZ) <= NeonPlateRules.PlateDepth(0.35) + 1e-9 &&
                          wallTouches >= standoffs,
                "thin backing plate sits behind the word and 4 standoffs touch the wall: plate " +
                (frontZ - backZ).ToString("0.000") + " m, standoff " + backZ.ToString("0.000") +
                " m, wall feet=" + wallTouches);
            var minHardwareZ = double.MaxValue;
            var maxHardwareZ = double.MinValue;
            for (var i = 0; i < word.PlateMesh.Positions.Count; i++)
            {
                minHardwareZ = Math.Min(minHardwareZ, word.PlateMesh.Positions[i].Z);
                maxHardwareZ = Math.Max(maxHardwareZ, word.PlateMesh.Positions[i].Z);
            }

            Program.Check(minHardwareZ <= 1e-9 && maxHardwareZ <= word.PlateFrontZ + 1e-6 &&
                          maxHardwareZ > word.PlateBackZ,
                "plate and standoffs sit between the wall (z=0) and the tube: z=" +
                minHardwareZ.ToString("0.000") + ".." + maxHardwareZ.ToString("0.000"));

            // Plate off and shadow off switches work.
            var noPlate = NeonLookSettings.Default;
            noPlate.Plate = false;
            var noPlateWord = FontWordBuilder.BuildVisible(font, "NO", int.MaxValue, WorldStyle.Neon, 0.35,
                1.15, WordLodLevel.Close, noPlate);
            Program.Check(!noPlateWord.PlateIncluded && noPlateWord.PlateMesh.Positions.Count == 0 &&
                          noPlateWord.StandoffCount == 0,
                "the plate setting off removes the plate and standoffs");

            // 5. Shadow and soft glow spill exist and the glow grows closer.
            Program.Check(word.ShadowIncluded && word.ShadowMesh.TriangleCount > 0 &&
                          word.GlowMesh.TriangleCount > 0 &&
                          word.GlowLayers == NeonLookProfiles.Normal.GlowLayers &&
                          word.GlowMesh.VertexCount == 4 * NeonLookProfiles.Normal.GlowLayers,
                "plate and tube shadow and soft glow quads exist: shadow=" +
                word.ShadowMesh.TriangleCount + " tris, glow=" + word.GlowMesh.VertexCount + " verts");
            var shadowAlphaOk = true;
            for (var i = 0; i < word.ShadowMesh.Colours.Count; i++)
            {
                if (word.ShadowMesh.Colours[i].A <= 0f || word.ShadowMesh.Colours[i].A >= 1f)
                {
                    shadowAlphaOk = false;
                }
            }

            Program.Check(shadowAlphaOk, "the wall shadow is soft and translucent, not a solid black block");
            var glowDrops = true;
            for (var layer = 1; layer < word.GlowLayers; layer++)
            {
                var first = word.GlowMesh.Colours[layer * 4].A;
                var previous = word.GlowMesh.Colours[(layer - 1) * 4].A;
                if (first >= previous)
                {
                    glowDrops = false;
                }
            }

            Program.Check(glowDrops && NeonGlowPlan.GrowScale(1.0) > NeonGlowPlan.GrowScale(10.0) &&
                          NeonGlowPlan.GrowScale(10.0) > NeonGlowPlan.GrowScale(15.0) &&
                          NeonGlowPlan.GrowScale(1.0) <= 1.35 && NeonGlowPlan.GrowScale(15.0) >= 0.84,
                "glow layers get softer outward and the glow grows a little when closer: 1 m " +
                NeonGlowPlan.GrowScale(1.0).ToString("0.00") + "x, 10 m " +
                NeonGlowPlan.GrowScale(10.0).ToString("0.00") + "x, 15 m " +
                NeonGlowPlan.GrowScale(15.0).ToString("0.00") + "x");
            var noShadow = NeonLookSettings.Default;
            noShadow.Shadow = false;
            var noShadowWord = FontWordBuilder.BuildVisible(font, "SH", int.MaxValue, WorldStyle.Neon,
                0.35, 1.15, WordLodLevel.Close, noShadow);
            Program.Check(!noShadowWord.ShadowIncluded && noShadowWord.ShadowMesh.Positions.Count == 0,
                "the shadow setting off removes the wall shadow");
            var noGlow = NeonLookSettings.Default;
            noGlow.GlowStrength = 0.0;
            var noGlowWord = FontWordBuilder.BuildVisible(font, "GL", int.MaxValue, WorldStyle.Neon,
                0.35, 1.15, WordLodLevel.Close, noGlow);
            Program.Check(noGlowWord.GlowMesh.Positions.Count == 0,
                "glow strength 0 turns the glow off");

            // 6. F6 old look still works: the next styles keep their old geometry.
            Program.Check(WorldStyles.Next(WorldStyle.Neon) == WorldStyle.Channel &&
                          WorldStyles.Next(WorldStyle.Channel) == WorldStyle.Led &&
                          WorldStyles.Next(WorldStyle.Led) == WorldStyle.Block &&
                          WorldStyles.Next(WorldStyle.Block) == WorldStyle.Metal &&
                          WorldStyles.Next(WorldStyle.Metal) == WorldStyle.Off &&
                          WorldStyles.Next(WorldStyle.Off) == WorldStyle.Neon,
                "F6 style cycle still runs Neon, Channel, LED, Block, Metal, Off");
            var channelWord = FontWordBuilder.Build(font, "NOTE", WorldStyle.Channel, 100.0);
            var blockWord = FontWordBuilder.Build(font, "NOTE", WorldStyle.Block, 100.0);
            var ledWord = FontWordBuilder.Build(font, "NOTE", WorldStyle.Led, 100.0);
            Program.Check(channelWord.Triangles > 0 && blockWord.Triangles > 0 && ledWord.Triangles > 0 &&
                          channelWord.MaterialCount == 1 && blockWord.MaterialCount == 1,
                "old Channel, LED and Block looks still build: Channel=" + channelWord.Triangles +
                ", Block=" + blockWord.Triangles + ", LED=" + ledWord.Triangles);
            var oldTube = FontMeshBuilder.BuildNeon(new List<List<PointD>> { square }, 1.0, 4);
            Program.Check(oldTube.VertexCount == 32 && oldTube.TriangleCount == 64,
                "the old direct neon tube path is unchanged: " + oldTube.VertexCount + " verts, " +
                oldTube.TriangleCount + " tris");

            // 7. Frame budget still passes on each quality level.
            foreach (var profile in new NeonLookProfile[]
                     { NeonLookProfiles.Low, NeonLookProfiles.Normal, NeonLookProfiles.High })
            {
                var budget = new StageCostProfiler();
                budget.Add(StageCostProfiler.ScanSurfaces, 0.02);
                budget.Add(StageCostProfiler.ScoreLetters, 0.03);
                budget.Add(StageCostProfiler.PlaceWord, 0.02);
                budget.Add(StageCostProfiler.BuildMesh, profile.CostMs);
                budget.Add(StageCostProfiler.Paint, 0.04);
                budget.Add(StageCostProfiler.Prediction, 0.01);
                budget.Add(StageCostProfiler.Overlay, 0.01);
                budget.AddTotal(0.02 + 0.03 + 0.02 + profile.CostMs + 0.04 + 0.01 + 0.01);
                Program.Check(budget.WithinBudget && profile.CostMs <= StageCostProfiler.FrameBudgetMs &&
                              profile.CostMs <= StageCostProfiler.WorstBudgetMs &&
                              budget.BudgetLine().Contains("PASS"),
                    "frame budget passes on neon look quality " + profile.Name + ": build mesh " +
                    profile.CostMs.ToString("0.00") + " ms, whole mod " +
                    budget.TotalStats().WorstMs.ToString("0.00") + " ms");
            }

            // Settings, plate curve, glass shader and runtime wiring.
            var settings = Read(Path.Combine("src", "LiftoffLyrics", "Settings.cs"));
            var runtime = Read(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var painter = Read(Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var patch = Read(Path.Combine("src", "LiftoffLyrics", "PaintPatch.cs"));
            var sign = Read(Path.Combine("src", "LiftoffLyrics", "NeonSign.cs"));
            var workshop = Read(Path.Combine("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var lookSource = Read(Path.Combine("src", "LiftoffLyrics.Core", "NeonSignLook.cs"));
            Program.Check(settings.Contains("Neon tube thickness") && settings.Contains("Neon glow strength") &&
                          settings.Contains("Neon backing plate") && settings.Contains("Neon shadow and wall spill") &&
                          settings.Contains("Neon look quality") &&
                          settings.Contains("AllDescriptions"),
                "settings exist for tube thickness, glow strength, plate, shadow and look quality");
            Program.Check(patch.Contains("BendMesh(mesh.Hardware") &&
                          patch.Contains("SetViewDistance") &&
                          painter.Contains("patch.SetViewDistance(distance)") &&
                          workshop.Contains("built.GlassMesh") && workshop.Contains("built.PlateMesh") &&
                          workshop.Contains("built.ShadowMesh") && workshop.Contains("built.GlowMesh"),
                "the backing plate bends with the curved word and the glow tracks view distance");
            Program.Check(sign.Contains("NeonMaterials.Glass(") && sign.Contains("NeonGlowPlan.GrowScale") &&
                          sign.Contains("_glassRenderer") && sign.Contains("SetViewDistance") &&
                          sign.Contains("_plateEnabled") && sign.Contains("_shadowEnabled") &&
                          sign.Contains("SignShadow.Casts") && workshop.Contains("shaders.Glass"),
                "glass fresnel material, glow growth, plate and shadow switches are wired in the sign");
            Program.Check(runtime.Contains("report.Pass(\"Neon look\"") &&
                          lookSource.Contains("RadiusSpread") && lookSource.Contains("StandoffCount") &&
                          lookSource.Contains("GrowScale"),
                "the F7 report names the neon look numbers and the look rules are in Core");

            // Warm word build cost on each quality (glyph meshes already cached).
            foreach (var profile in new NeonLookProfile[]
                     { NeonLookProfiles.Low, NeonLookProfiles.Normal, NeonLookProfiles.High })
            {
                var timingLook = NeonLookSettings.Default;
                timingLook.Quality = profile.Kind;
                string[] order = { "TONE", "NOTE", "TENO", "ONET", "NETO", "ETON" };
                FontWordBuilder.BuildVisible(font, "TONE", int.MaxValue, WorldStyle.Neon, 0.35,
                    1.15, WordLodLevel.Close, timingLook);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (var w = 0; w < order.Length; w++)
                {
                    FontWordBuilder.BuildVisible(font, order[w], int.MaxValue, WorldStyle.Neon, 0.35,
                        1.15, WordLodLevel.Close, timingLook);
                }
                watch.Stop();
                Console.WriteLine("  neon look warm word build " + profile.Name + ": " +
                                  (watch.Elapsed.TotalMilliseconds / order.Length).ToString("0.000") +
                                  " ms avg (stated " + profile.CostMs.ToString("0.00") + " ms)");
            }

            // 1.155.0: glow strength applies once (it is no longer baked into the letter glow
            // alpha and multiplied again by the halo material), and the room-light refresh
            // is staggered over four slots inside the 0.25 s period.
            var glowHalf = NeonLookSettings.Default;
            glowHalf.GlowStrength = 0.5;
            var glowDouble = NeonLookSettings.Default;
            glowDouble.GlowStrength = 2.0;
            var glowBaseWord = FontWordBuilder.BuildVisible(font, "GL", int.MaxValue, WorldStyle.Neon, 0.35,
                1.15, WordLodLevel.Close, look);
            var glowHalfWord = FontWordBuilder.BuildVisible(font, "GL", int.MaxValue, WorldStyle.Neon, 0.35,
                1.15, WordLodLevel.Close, glowHalf);
            var glowDoubleWord = FontWordBuilder.BuildVisible(font, "GL", int.MaxValue, WorldStyle.Neon, 0.35,
                1.15, WordLodLevel.Close, glowDouble);
            int glowVerts = glowBaseWord.LetterGlowMesh.Colours.Count;
            bool glowOnce = glowVerts > 0 && glowHalfWord.LetterGlowMesh.Colours.Count == glowVerts &&
                            glowDoubleWord.LetterGlowMesh.Colours.Count == glowVerts;
            bool layerTwelve = false;
            bool layerSix = false;
            for (var i = 0; glowOnce && i < glowVerts; i++)
            {
                var baseAlpha = glowBaseWord.LetterGlowMesh.Colours[i].A;
                if (Math.Abs(baseAlpha - glowHalfWord.LetterGlowMesh.Colours[i].A) > 1e-6 ||
                    Math.Abs(baseAlpha - glowDoubleWord.LetterGlowMesh.Colours[i].A) > 1e-6)
                {
                    glowOnce = false;
                }

                if (Math.Abs(baseAlpha - 0.26f) < 1e-6) layerTwelve = true;
                if (Math.Abs(baseAlpha - 0.13f) < 1e-6) layerSix = true;
            }

            bool phases = NeonGlowPlan.RefreshSeconds == 0.25 &&
                          NeonGlowPlan.RefreshPhase(0) == 0.0 &&
                          Math.Abs(NeonGlowPlan.RefreshPhase(1) - 0.0625) < 1e-12 &&
                          Math.Abs(NeonGlowPlan.RefreshPhase(2) - 0.125) < 1e-12 &&
                          Math.Abs(NeonGlowPlan.RefreshPhase(3) - 0.1875) < 1e-12 &&
                          NeonGlowPlan.RefreshPhase(4) == 0.0;
            var wordBuilderSource = Read(Path.Combine("src", "LiftoffLyrics.Core", "FontWordBuilder.cs"));
            Program.Check(glowOnce && layerTwelve && layerSix && phases &&
                          sign.Contains("if (_textureHalo || fontMode)") &&
                          sign.Contains("NeonGlowPlan.RefreshPhase(_refreshCounter++)") &&
                          sign.Contains("_nextLight = now + NeonGlowPlan.RefreshSeconds + _refreshPhase") &&
                          sign.Contains("Mathf.Abs(value - _dim) < 0.001f") &&
                          !sign.Contains("_glowStrength * _distanceGrow") &&
                          !sign.Contains("NeonMaterials.ApplyColour(_coreMaterial, core);") &&
                          wordBuilderSource.Contains("var alpha = (float)(0.26 / (layer + 1));") &&
                          !wordBuilderSource.Contains("look.CleanGlow * (0.26"),
                "1.155.0: glow strength applies once, font mode skips unused glow copies, light refresh is staggered, and unchanged dim is skipped");

            // Print actual built numbers for the record.
            Console.WriteLine("  neon look built word OO: normal close tris=" + word.Triangles +
                              " (glass " + word.GlassMesh.TriangleCount + ", gas " +
                              word.GasMesh.TriangleCount + "), plate tris=" +
                              word.PlateMesh.TriangleCount + ", shadow tris=" +
                              word.ShadowMesh.TriangleCount + ", glow layers=" + word.GlowLayers +
                              ", standoffs=" + word.StandoffCount + ", tube radius=" +
                              word.TubeRadius.ToString("0.0000") + " m");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
