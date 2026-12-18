using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Preview
{
    /// <summary>
    /// Offline shots of what the plugin draws. Uses the plugin's own surface choice, fitting,
    /// orientation and colour code (LiftoffLyrics.Core), in a small stand-in level, seen by a
    /// drone-eye camera. Writes layout JSON for tools/render-previews.py.
    /// </summary>
    internal static class Program
    {
        private const double WordHeight = 0.35;
        private const double LineSpacing = 1.15;
        private const double RowHeight = WordHeight * LineSpacing;
        private const double OutlineWidth = 0.18;
        private const double SceneLightTint = 0.45;

        private const double MinDistance = 1.2;
        private const double MaxDistance = 9.0;
        private const double SurfaceMargin = 0.25;
        private const double MaxBlockWidth = 2.8;
        private const double MinBlockWidth = 0.55;
        private const int MaxRows = 3;
        private const int MaxSurfaces = 8;
        private const int MaxNewPerScan = 2;

        private const double GateWordHeight = 0.55;
        private const double GateColumnWidth = 3.6;
        private const double GateGapWidth = 2.2;
        private const int GateRows = 2;
        private const double GateRowHeight = GateWordHeight * LineSpacing;

        // 1.6.0 proof shots: the sizes come from the plugin's own preset table, never retyped here.
        private static readonly PresetValues MediumPreset = Presets.Get(PresetKind.Medium);
        private static readonly PresetValues LargePreset = Presets.Get(PresetKind.Large);

        /// <summary>The five 1.2.0 shots. numbers.txt keeps to these, so its text does not move.</summary>
        private static readonly string[] OriginalShots =
            { "after-turn", "low-pass", "midair-gate-8m", "spread", "two-walls" };

        private static readonly string[] PaletteHex =
            { "ff8a3d", "7ee787", "79c0ff", "ff7b72", "f2cc60", "e6a0ff" };

        private static readonly List<Rgb> Palette = new List<Rgb>();

        // Same samples as the game scanner.
        private static readonly double[] SampleX = { 0.10, 0.27, 0.50, 0.73, 0.90 };
        private static readonly double[] SampleY = { 0.30, 0.40, 0.50 };
        private const int SampleCount = 15;

        private static readonly Vec3 LightColour = new Vec3(1.0, 0.95, 0.88);

        private static string _outDir = "docs/preview";

        private static int Main(string[] args)
        {
            if (args.Length > 0)
            {
                _outDir = args[0];
            }

            for (var i = 0; i < PaletteHex.Length; i++)
            {
                Palette.Add(ColourMath.FromHex(PaletteHex[i]));
            }

            Directory.CreateDirectory(_outDir);

            ShotTwoWalls();
            ShotSpread();
            ShotLowPass();
            ShotAfterTurn();
            ShotGates();
            ShotWallCloseup();
            ShotGateAtSpeed();
            ShotLargePreset();
            ShotNeonWall();
            ShotNeonGates();
            ShotNeonNight();
            ShotNeonPlacement();
            ShotStyles();
            ShotNeonReflection();
            ShotCueBuild();
            ShotHighlight();
            WriteNumbers();
            WriteProofNumbers();

            Console.WriteLine("preview scenes written to " + Path.GetFullPath(_outDir));
            return 0;
        }

        // ------------------------------------------------------------------ shots

        /// <summary>One lyric line fills the shop wall, then carries on to the next wall.</summary>
        private static void ShotTwoWalls()
        {
            var scene = new Scene();
            scene.Floor(0.0, 0.0, 20.0, 30.0, "road", 4.0);
            // A street corner: a brick wall on the left and the next building at the end.
            scene.SideWall(-3.6, 2.0, 16.0, 4.6, "brick", 2.4, true);
            scene.Wall(-1.0, 0.0, 8.5, 9.0, 5.2, "brick2", 2.4);
            scene.Wall(-1.0, 0.0, 18.0, 22.0, 8.0, "farwall", 6.0);
            var cam = Camera.Make(new Vec3(0.5, 1.8, 0.0), -8.0, 0.5);

            var track = LyricFormat.Parse("[00:10.00]say it ain't so, i will not go, carry me home\n", "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 4);

            WriteShot("two-walls", "One line fills a wall, then carries on to the next",
                "camera 1.8 m up, looking into the corner",
                scene, cam, pages, null, new List<string>
                {
                    "The line starts on the first surface the scan finds.",
                    "The words that do not fit continue on the next wall in song order.",
                    "Both blocks keep one colour for the line, angled to their own surface."
                });
        }

        /// <summary>Several surfaces carry words at once, spread left, middle and right.</summary>
        private static void ShotSpread()
        {
            var scene = new Scene();
            AddPlaza(scene);
            var cam = Camera.Make(new Vec3(0.0, 1.8, 0.0), 0.0, 0.5);

            var track = LyricFormat.Parse(
                "[00:10.00]tonight we are young, so let's set the world on fire, we can burn brighter\n",
                "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 10);

            WriteShot("spread", "Several surfaces carry words at the same time",
                "camera 1.8 m up, looking down the street",
                scene, cam, pages, null, new List<string>
                {
                    "The scan spreads across the view, so words land left, middle and right.",
                    "Each block hangs below its aim point: no words in the sky.",
                    "One colour per lyric line, even when the line crosses two surfaces."
                });
        }

        /// <summary>A fast pass 1 m off the ground.</summary>
        private static void ShotLowPass()
        {
            var scene = new Scene();
            AddStreet(scene);
            scene.SideWall(-3.2, 3.0, 9.0, 2.6, "brick", 2.4, true);
            scene.SideWall(3.2, 5.0, 13.0, 2.4, "concrete", 3.0, false);
            // Wooden decking on the right, like the outside areas in the levels.
            scene.Floor(1.6, 3.0, 3.0, 8.0, "wood", 1.6, 0.45);
            scene.SideWall(3.2, 9.0, 14.0, 2.0, "brick2", 2.4, false);
            scene.SideWall(-3.2, 8.5, 12.0, 2.4, "brick2", 2.4, true);
            var cam = Camera.Make(new Vec3(0.4, 1.0, 0.0), -4.0, 1.0);

            var track = LyricFormat.Parse(
                "[00:10.00]i'm gonna take my horse\n",
                "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 5);

            WriteShot("low-pass", "A low, fast pass: 1 m off the ground",
                "camera 1.0 m up, 7 deg down, words low on walls and on the decking",
                scene, cam, pages, null, new List<string>
                {
                    "At 1 m the drone sees the lower half of each wall.",
                    "The scan still aims low, so words sit at eye height or below.",
                    "No block covers the flight line ahead."
                });
        }

        /// <summary>Right after a hard 90 degree turn: the old words are behind, the line is repainted.</summary>
        private static void ShotAfterTurn()
        {
            var scene = new Scene();
            scene.Floor(0.0, 0.0, 24.0, 24.0, "road", 4.0);
            // A brick wall, straight ahead after a right turn (faces -X, toward the drone),
            // with the next building at the end of the side street.
            scene.SideWall(6.0, -6.0, 6.0, 4.4, "brick", 2.4, false);
            scene.Wall(0.0, 0.0, 8.0, 12.0, 5.0, "brick2", 2.4);
            scene.Wall(0.0, 0.0, 14.0, 20.0, 8.0, "farwall", 6.0);
            var cam = Camera.Make(new Vec3(0.0, 1.7, 0.0), 90.0, 0.5);

            var track = LyricFormat.Parse("[00:10.00]say it ain't so, i will not go\n", "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 4);

            WriteShot("after-turn", "Straight after a hard 90 degree turn",
                "camera turned right 90 deg: the old wall is behind it",
                scene, cam, pages, null, new List<string>
                {
                    "The words on the old wall are out of view: nothing follows the camera.",
                    "The plugin notices the line is not in view and paints it again on a surface ahead.",
                    "That is why the same line appears on the new wall, not in the middle of the view."
                });
        }

        /// <summary>The midair gates, 8 m ahead.</summary>
        private static void ShotGates()
        {
            var scene = new Scene();
            AddStreet(scene);
            scene.SideWall(-4.42, 4.0, 7.6, 3.2, "brick", 2.4, true);
            scene.SideWall(4.42, 6.0, 10.0, 3.4, "concrete", 3.0, false);
            scene.Wall(-1.2, 2.4, 16.0, 5.2, 2.8, "billboard", 6.0);
            var cam = Camera.Make(new Vec3(0.0, 2.2, 0.0), 0.0, 0.5);

            var track = LyricFormat.Parse(
                "[00:10.00]all the other kids with the pumped up kicks, you'd better run, better run, outrun my gun\n",
                "shot.lrc", 3.4);
            var tokens = track.BuildWindow(0, 1);
            var measure = new BlockMeasure(GateWordHeight);
            var gates = new List<GatePlacement>();
            var layout = GateLayout.Create(GateColumnWidth, GateGapWidth, GateRowHeight, GateRows);
            var plan = MidairPlanner.Plan(tokens, 0, 3, layout, measure, 9.0, 13.0);

            for (var g = plan.Count - 1; g >= 0; g--)
            {
                var page = plan[g];
                var centre = cam.Position + cam.Forward * page.Distance;
                gates.Add(new GatePlacement
                {
                    Index = g,
                    Centre = centre,
                    Forward = cam.Forward,
                    Right = cam.Right,
                    Up = cam.Up,
                    Page = page,
                    Distance = page.Distance,
                    PanelWidth = layout.PanelWidth,
                    PanelHeight = layout.PanelHeight,
                    GapWidth = layout.GapWidth,
                    ColumnCentre = GateGapWidth * 0.5 + layout.PanelWidth * 0.25,
                    RowHeight = GateRowHeight,
                    WordHeight = GateWordHeight,
                    LineIndex = 0
                });
            }

            WriteShot("midair-gate-8m", "Midair gates, 8 m ahead",
                "gate 1 at 8 m, gate 2 at 21 m: the hole in the middle is clear",
                scene, cam, null, gates, new List<string>
                {
                    "Two columns of words, one clear hole in the middle to fly through.",
                    "The next gate is already ahead, visible through the hole.",
                    "Passed gates fade out; four gates exist at most."
                });
        }

        // ------------------------------------------------------------------ 1.6.0 proof shots

        private static string Caption(string presetName, double wordHeight)
        {
            return "Drawn from the plugin's own numbers, not a game screenshot. Preset " + presetName +
                   ", words " + wordHeight.ToString("0.00", Inv) + " m high.";
        }

        /// <summary>A wall close up: one line at the Medium size, a little over 2 m away.</summary>
        private static void ShotWallCloseup()
        {
            var preset = MediumPreset;
            var scene = new Scene();
            scene.Floor(0.0, 0.0, 10.0, 16.0, "pavement", 2.0);
            // A long brick wall at 3.2 m, seen at a slight angle, so it fills the frame and
            // the scan lands near the middle of it. Nothing else is within reach of the scan.
            // The front wall starts just right of where the side samples land, so the middle
            // sample wins and the block sits in the middle of the frame, not off the edge.
            scene.Wall(3.8, 0.0, 3.2, 10.0, 4.2, "brick", 2.4);
            scene.SideWall(-1.4, 0.4, 12.0, 4.2, "brick2", 2.4, true);
            var cam = Camera.Make(new Vec3(0.0, 1.75, 0.0), 0.0, 0.0);

            var track = LyricFormat.Parse("[00:10.00]say it ain't so, i will not go\n", "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 3, ShotSettings.FromPreset(preset));
            var capHeight = pages.Count > 0 ? pages[0].CapHeight : LetterHeight.At(3.2, preset.WordHeight);
            var distance = pages.Count > 0 ? pages[0].Distance : 3.2;

            WriteShot("wall-closeup", "A wall close up: the Medium preset at " +
                      distance.ToString("0.0", Inv) + " m",
                "one lyric line of words " + capHeight.ToString("0.00", Inv) + " m high on a brick wall",
                scene, cam, pages, null, new List<string>
                {
                    "A letter here is " + capHeight.ToString("0.00", Inv) +
                    " m high: a fiftieth of the distance, held between 0.40 m and 1.80 m.",
                    "Text angle, letter height, line colour and outline: the plugin's own code.",
                    "One word is " + PixelsAt(cam, pages.Count > 0 ? pages[0].Point : new Vec3(0, 0, 3.2),
                        capHeight).ToString("0", Inv) + " px high on a 1080 line screen."
                },
                Caption(preset.Name, capHeight));
        }

        /// <summary>The Large preset gate, seen in a pass at 25 m/s.</summary>
        private static void ShotGateAtSpeed()
        {
            var preset = LargePreset;
            var layout = GateLayout.Create(preset.GateColumnWidth, preset.GateGapWidth,
                preset.GateRowHeight, preset.GateRows);

            // A plain corridor: road, one brick wall left, one concrete wall right, sky ahead.
            // Few surfaces, so nothing can be drawn over the gates by mistake.
            // The walls start behind the camera, so every corner is in front of the lens and
            // the renderer keeps the whole wall in the picture.
            var scene = new Scene();
            scene.Floor(0.0, 1.5, 16.0, 70.0, "road", 4.0);
            scene.SideWall(-7.0, 1.5, 60.0, 6.0, "brick", 2.4, true);
            scene.SideWall(7.0, 1.5, 60.0, 6.0, "concrete", 3.0, false);
            scene.Wall(0.0, 0.0, 60.0, 26.0, 10.0, "farwall", 6.0);

            // Rolled 3 deg and yawed 3 deg: a hint of the lean of a fast pass. The gates stay
            // upright, because the plugin places them with world up, so they tilt in the frame.
            var cam = Camera.Make(new Vec3(0.0, 2.4, 0.0), 3.0, 3.0, 3.0);

            var track = LyricFormat.Parse(
                "[00:10.00]all the other kids with the pumped up kicks, you'd better run, better run, outrun my gun\n",
                "shot.lrc", 3.4);
            var tokens = track.BuildWindow(0, 1);
            var measure = new BlockMeasure(preset.GateWordHeight);
            var plan = MidairPlanner.Plan(tokens, 0, 3, layout, measure,
                preset.GateFirstDistance, preset.GateSpacing);

            var forward = Vec3.Normalize(new Vec3(cam.Forward.X, 0.0, cam.Forward.Z));
            var right = Vec3.Normalize(Vec3.Cross(Vec3.Up, forward));

            var gates = new List<GatePlacement>();
            for (var g = plan.Count - 1; g >= 0; g--)
            {
                var page = plan[g];
                gates.Add(new GatePlacement
                {
                    Index = g,
                    Centre = cam.Position + forward * page.Distance,
                    Forward = forward,
                    Right = right,
                    Up = Vec3.Up,
                    Page = page,
                    Distance = page.Distance,
                    PanelWidth = layout.PanelWidth,
                    PanelHeight = layout.PanelHeight,
                    GapWidth = layout.GapWidth,
                    ColumnCentre = layout.ColumnCentre,
                    RowHeight = preset.GateRowHeight,
                    WordHeight = preset.GateWordHeight,
                    LineIndex = 0
                });
            }

            var seconds = Presets.GateSeconds(preset, 25.0);
            WriteShot("gate-at-speed", "A gate at 25 m/s: the Large preset",
                "first gate " + preset.GateFirstDistance.ToString("0.0", Inv) + " m out, next " +
                preset.GateSpacing.ToString("0.0", Inv) + " m behind it, " +
                seconds.ToString("0.00", Inv) + " s between them",
                scene, cam, null, gates, new List<string>
                {
                    "Gate numbers from the Large preset: words " +
                    preset.GateWordHeight.ToString("0.00", Inv) + " m, hole " +
                    layout.GapWidth.ToString("0.00", Inv) + " m, panel " +
                    layout.PanelWidth.ToString("0.00", Inv) + " m wide.",
                    "The hole is " + Presets.HoleDegrees(preset).ToString("0.0", Inv) +
                    " deg across from the first gate; one gate word is " +
                    Presets.GateWordPixels(preset).ToString("0", Inv) + " px high.",
                    "One gate every " + seconds.ToString("0.00", Inv) +
                    " s at 25 m/s, so the words can still be read.",
                    "The small words seen in the hole belong to the next gate, 17 m further on;",
                    "they stand " + layout.ColumnCentre.ToString("0.0", Inv) +
                    " m to each side of the flight line, so the hole itself is empty."
                },
                Caption(preset.Name, preset.GateWordHeight));
        }

        /// <summary>The Large preset down a street: bigger words, a longer search, more surfaces.</summary>
        private static void ShotLargePreset()
        {
            var preset = LargePreset;
            // A wide street and a sign at the end: several far surfaces, all inside the Large
            // distance window, and all of them inside the frame, so no block of words is cut
            // by the edge of the picture.
            var scene = new Scene();
            scene.Floor(0.0, 0.0, 20.0, 30.0, "road", 4.0);
            scene.SideWall(-20.0, 0.0, 26.0, 8.0, "brick2", 2.4, true);
            scene.SideWall(20.0, 0.0, 26.0, 8.0, "brick2", 2.4, false);
            scene.Wall(0.0, 0.0, 13.0, 26.0, 10.0, "brick", 2.4);
            scene.Wall(-3.5, 0.0, 9.0, 6.0, 3.2, "billboard", 6.0);
            var cam = Camera.Make(new Vec3(0.0, 2.2, 0.0), 0.0, 2.0);

            var track = LyricFormat.Parse(
                "[00:10.00]turn it up we own the night and we are never going home alone\n",
                "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 14, ShotSettings.FromPreset(preset));
            var first = pages.Count > 0 ? pages[0] : null;
            var firstCap = first != null ? first.CapHeight : LetterHeight.At(13.0, preset.WordHeight);

            WriteShot("large-preset", "The Large preset: a wall 13 m away",
                "letters " + firstCap.ToString("0.00", Inv) + " m high at " +
                (first != null ? first.Distance.ToString("0.0", Inv) : "13.0") + " m, search " +
                preset.MinDistance.ToString("0.0", Inv) + " to " + preset.MaxDistance.ToString("0.0", Inv) +
                " m, up to " + preset.MaxSurfaces + " surfaces at once",
                scene, cam, pages, null, new List<string>
                {
                    "Letter height from the distance, as the reference mod does it: 0.40 m to 1.80 m.",
                    "Distance window and surface count: Large preset, read from Presets.cs.",
                    "Far surfaces now carry bigger letters, so a fast pass reads words ahead of the drone.",
                    "Far words stay about the same height on screen as near ones."
                },
                Caption(preset.Name, firstCap));
        }

        // ------------------------------------------------------------------ 1.7.0 neon shots

        private static NeonGlyphSet _neonGlyphs;

        /// <summary>The shipping stroke table: the same file the plugin reads at run time.</summary>
        private static NeonGlyphSet NeonSet()
        {
            if (_neonGlyphs == null)
            {
                _neonGlyphs = NeonGlyphSet.Load(Path.Combine("src", "LiftoffLyrics", "NeonGlyphs.txt"));
            }

            return _neonGlyphs;
        }

        /// <summary>A line on a brick wall, built as a neon sign.</summary>
        private static void ShotNeonWall()
        {
            var preset = MediumPreset;
            var scene = new Scene();
            scene.Floor(0.0, 0.0, 10.0, 16.0, "pavement", 2.0);
            scene.Wall(3.8, 0.0, 3.2, 10.0, 4.2, "brick", 2.4);
            scene.SideWall(-1.4, 0.4, 12.0, 4.2, "brick2", 2.4, true);
            var cam = Camera.Make(new Vec3(0.0, 1.75, 0.0), 0.0, 0.0);

            var track = LyricFormat.Parse("[00:10.00]say it ain't so, i will not go\n", "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 3, ShotSettings.FromPreset(preset));
            var neon = NeonJson(pages, null, cam, 0.030, 0.30, 0.12);
            var capHeight = pages.Count > 0 ? pages[0].CapHeight : LetterHeight.At(3.3, preset.WordHeight);

            WriteShot("neon-wall", "The neon style: glass tubes on a brick wall",
                "letters " + capHeight.ToString("0.00", Inv) +
                " m high, tube radius 10 mm, no backing plate",
                scene, cam, pages, null, new List<string>
                {
                    "Every letter is a set of bent tubes from NeonGlyphs.txt, with both ends curled into the sign.",
                    "The sign is two meshes: the glass and its halo. There is no plate, no standoff and no cable stub.",
                    "Glass brighter than white is picked up by the game's bloom: it ships the Unity post-processing stack and Amplify Bloom."
                },
                Caption(preset.Name, capHeight), neon);
        }

        /// <summary>Gates: each column a sign, hung from a top bar.</summary>
        private static void ShotNeonGates()
        {
            var preset = MediumPreset;
            var layout = GateLayout.Create(preset.GateColumnWidth, preset.GateGapWidth, preset.GateRowHeight,
                preset.GateRows);

            var scene = new Scene();
            scene.Floor(0.0, 1.5, 16.0, 70.0, "road", 4.0);
            scene.SideWall(-7.0, 1.5, 60.0, 6.0, "brick", 2.4, true);
            scene.SideWall(7.0, 1.5, 60.0, 6.0, "concrete", 3.0, false);
            scene.Wall(0.0, 0.0, 60.0, 26.0, 10.0, "farwall", 6.0);
            var cam = Camera.Make(new Vec3(0.0, 2.4, 0.0), 0.0, 1.0);

            var track = LyricFormat.Parse(
                "[00:10.00]all the other kids with the pumped up kicks, you'd better run, better run\n",
                "shot.lrc", 3.4);
            var tokens = track.BuildWindow(0, 1);
            var measure = new BlockMeasure(preset.GateWordHeight);
            var plan = MidairPlanner.Plan(tokens, 0, 2, layout, measure, preset.GateFirstDistance,
                preset.GateSpacing);

            var gates = new List<GatePlacement>();
            for (var g = plan.Count - 1; g >= 0; g--)
            {
                var page = plan[g];
                gates.Add(new GatePlacement
                {
                    Index = g,
                    Centre = cam.Position + cam.Forward * page.Distance,
                    Forward = cam.Forward,
                    Right = cam.Right,
                    Up = cam.Up,
                    Page = page,
                    Distance = page.Distance,
                    PanelWidth = layout.PanelWidth,
                    PanelHeight = layout.PanelHeight,
                    GapWidth = layout.GapWidth,
                    ColumnCentre = layout.ColumnCentre,
                    RowHeight = preset.GateRowHeight,
                    WordHeight = preset.GateWordHeight,
                    LineIndex = 0
                });
            }

            var neon = NeonJson(null, gates, cam, 0.030, 0.45, 0.10);

            WriteShot("neon-gates", "The neon style on the gates",
                "each column hangs from a top bar, tube radius " +
                (preset.GateWordHeight * 0.030 * 1000.0).ToString("0", Inv) + " mm",
                scene, cam, null, gates, new List<string>
                {
                    "A gate sign is the same glass and halo, hung from a bar across the top.",
                    "The hole in the middle is still clear: the signs stand on the sides, as before.",
                    "One colour per lyric line, the same palette as the painted words."
                },
                Caption(preset.Name, preset.GateWordHeight), neon);
        }

        /// <summary>The same wall in a dark room: a wider halo and a cooler glass.</summary>
        private static void ShotNeonNight()
        {
            var preset = MediumPreset;
            var scene = new Scene();
            scene.Floor(0.0, 0.0, 10.0, 18.0, "road", 4.0);
            scene.Wall(3.8, 0.0, 3.4, 10.0, 4.4, "concrete", 3.0);
            scene.SideWall(-1.4, 0.4, 12.0, 4.4, "brick", 2.4, true);
            var cam = Camera.Make(new Vec3(0.0, 1.8, 0.0), 0.0, 0.0);

            var track = LyricFormat.Parse("[00:10.00]tonight we are young\n", "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 2, ShotSettings.FromPreset(preset));
            var neon = NeonJson(pages, null, cam, 0.030, 0.92, -0.25);
            var capHeight = pages.Count > 0 ? pages[0].CapHeight : LetterHeight.At(3.4, preset.WordHeight);

            WriteShot("neon-night", "The same sign in a dark room",
                "the glass runs brighter and cooler, and the halo opens up",
                scene, cam, pages, null, new List<string>
                {
                    "Night is read from the scene: ambient light and the nearest lamp, four times a second.",
                    "The halo is a wider tube around the glass; in a dark room it grows and its alpha rises.",
                    "A warm lamp nearby warms the glass; shade leaves it darker and cooler."
                },
                Caption(preset.Name, capHeight), neon);
        }

        /// <summary>
        /// 1.8.0: where the words go when a gate is ahead and a wall with a doorway is behind it.
        /// The gate takes the line; the wall behind it is skipped; the next line waits for the
        /// wall, inside its edge and clear of the opening.
        /// </summary>
        private static void ShotNeonPlacement()
        {
            var preset = MediumPreset;
            var scene = new Scene();
            scene.Floor(0.0, 0.0, 20.0, 20.0, "pavement", 2.5);
            // An end wall with a doorway: two pieces, the opening between them.
            scene.Wall(-1.2, 0.0, 11.0, 9.6, 5.6, "brick", 2.4);
            scene.Wall(7.4, 0.0, 11.0, 2.8, 5.6, "brick2", 2.4);
            var cam = Camera.Make(new Vec3(0.0, 2.1, 0.0), 0.0, 0.0);

            var track = LyricFormat.Parse(
                "[00:10.00]all the other kids with the pumped up kicks\n[00:14.00]hold the line\n",
                "shot.lrc", 3.4);

            // The gate ahead: one page, the words the gate carries.
            var layout = GateLayout.Create(preset.GateColumnWidth, preset.GateGapWidth, preset.GateRowHeight,
                preset.GateRows);
            var tokens = track.BuildWindow(0, 1);
            var gateMeasure = new BlockMeasure(preset.GateWordHeight);
            var plan = MidairPlanner.Plan(tokens, 0, 1, layout, gateMeasure, 7.0, preset.GateSpacing);

            var gates = new List<GatePlacement>();
            for (var g = 0; g < plan.Count; g++)
            {
                var page = plan[g];
                gates.Add(new GatePlacement
                {
                    Index = g,
                    Centre = cam.Position + cam.Forward * page.Distance,
                    Forward = cam.Forward,
                    Right = cam.Right,
                    Up = cam.Up,
                    Page = page,
                    Distance = page.Distance,
                    PanelWidth = layout.PanelWidth,
                    PanelHeight = layout.PanelHeight,
                    GapWidth = layout.GapWidth,
                    ColumnCentre = layout.ColumnCentre,
                    RowHeight = preset.GateRowHeight,
                    WordHeight = preset.GateWordHeight,
                    LineIndex = 0
                });
            }

            // The next line waits for the wall: inside its edge, clear of the doorway.
            var wallNormal = new Vec3(0.0, 0.0, -1.0);
            var frame = PlacementMath.Frame(wallNormal, cam.Forward, cam.Right);
            var placementDistance = 11.0;
            var placementCap = LetterHeight.At(placementDistance, preset.WordHeight);
            var placementRow = placementCap * LineSpacing;
            var wallMeasure = new BlockMeasure(placementCap);
            var wallTokens = track.BuildWindow(1, 1);
            var capacity = new SurfaceCapacity(preset.MaxBlockWidth * placementCap / preset.WordHeight,
                placementRow * 3.0, placementRow, 3);
            var fitted = SurfaceFitter.Fit(wallTokens, 0, capacity, wallMeasure);

            var pages = new List<PagePlacement>();
            if (!fitted.IsEmpty)
            {
                pages.Add(new PagePlacement
                {
                    Settings = ShotSettings.FromPreset(preset),
                    QuadIndex = 0,
                    Point = new Vec3(-4.6, 4.0, 10.96),
                    Frame = frame,
                    Page = fitted,
                    LineIndex = 1,
                    Width = capacity.Width,
                    Height = placementRow * fitted.Rows.Count,
                    CapHeight = placementCap,
                    RowHeight = placementRow,
                    Distance = placementDistance,
                    ViewX = 0.30,
                    ViewY = 0.70
                });
            }

            var neon = NeonJson(pages, gates, cam, 0.030, 0.32, 0.05);

            WriteShot("neon-placement", "Placement: a gate ahead takes the line, the wall gets the next one",
                "lines aim " + preset.LineAhead.ToString("0.0", Inv) + " m ahead and " +
                preset.LineGap.ToString("0.0", Inv) + " m past the last one, " +
                Presets.LineSeconds(preset).ToString("0.00", Inv) + " s at " +
                Presets.RhythmSpeed.ToString("0", Inv) + " m/s",
                scene, cam, pages, gates, new List<string>
                {
                    "The gate is ahead, so the gate carries the line: the wall behind it is skipped, not painted through the gate.",
                    "The opening in the wall keeps a margin: the block stays inside the wall and clear of the doorway, so no line is cut in half.",
                    "One line, one place: a new block that would overlap the last one moves to the next surface, and a line never appears at the screen edge."
                },
                Caption(preset.Name, pages.Count > 0 ? pages[0].CapHeight : placementCap), neon);
        }

        /// <summary>
        /// 1.9.0: the same line on the same wall, once in each style. Same room, same camera, so
        /// the three pictures can be compared side by side.
        /// </summary>
        private static void ShotStyles()
        {
            var preset = MediumPreset;
            // The same wall as the 1.7.0 neon picture, so the three styles can be compared directly.
            var scene = new Scene();
            scene.Floor(0.0, 0.0, 10.0, 16.0, "pavement", 2.0);
            scene.Wall(3.8, 0.0, 3.2, 10.0, 4.2, "brick", 2.4);
            scene.SideWall(-1.4, 0.4, 12.0, 4.2, "brick2", 2.4, true);
            var cam = Camera.Make(new Vec3(0.0, 1.75, 0.0), 0.0, 0.0);

            var track = LyricFormat.Parse("[00:10.00]say it ain't so, i will not go\n", "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 3, ShotSettings.FromPreset(preset));
            var caption = Caption(preset.Name, pages.Count > 0 ? pages[0].CapHeight : preset.WordHeight);

            WriteShot("style-block", "Style 1: Block, painted words on the wall",
                "the same line, the same wall and the same camera as the next two pictures",
                scene, cam, pages, null, new List<string>
                {
                    "One text mesh per block, with a dark outline. There is no second copy behind the words.",
                    "This is the painted look, kept as the default.",
                    "The letters are a stand-in font in this drawing; the game uses its own."
                }, caption);

            WriteShot("neon-style", "Style 2: Neon, glass tubes on the wall",
                "the same line, the same wall and the same camera as the other two pictures",
                scene, cam, pages, null, new List<string>
                {
                    "Every letter is bent from tubes from NeonGlyphs.txt, with its ends curled into the sign.",
                    "The halo is tight in a bright room, so the tube reads as a lit sign and not as a blob.",
                    "A dim copy of the glow also lands on the floor under the sign and on the wall beside it."
                }, caption, NeonJson(pages, null, cam, 0.030, 0.05, 0.0));

            WriteShot("neon-led", "Style 3: LED, a matrix board of lit dots",
                "the same line, the same wall and the same camera as the other two pictures",
                scene, cam, pages, null, new List<string>
                {
                    "The same stroke table, drawn as lit dots: seven dots per cap height, dark dots between.",
                    "A flat panel with a frame, two wall brackets and no scrolling: the board is fixed in the world.",
                    "The dots run brighter than the glass in the same room, like a real LED board."
                }, caption, null, null, LedJson(pages, cam, 0.05));
        }

        /// <summary>
        /// 1.12.2: the same phrase on the same wall, twice: with the first cue up and the
        /// second one arriving, then complete. The words come from the plugin's cue split, and
        /// the letters come from the sign the plugin builds at each step.
        /// </summary>
        private static void ShotCueBuild()
        {
            var preset = MediumPreset;
            var scene = new Scene();
            scene.Floor(0.0, 0.0, 10.0, 16.0, "pavement", 2.0);
            scene.Wall(3.8, 0.0, 3.2, 10.0, 4.2, "brick", 2.4);
            scene.SideWall(-1.4, 0.4, 12.0, 4.2, "brick2", 2.4, true);
            var cam = Camera.Make(new Vec3(0.0, 1.75, 0.0), 0.0, 0.0);

            var track = LyricFormat.Parse("[00:10.00]we can burn brighter than the sun\n", "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 3, ShotSettings.FromPreset(preset));
            if (pages.Count == 0)
            {
                return;
            }

            var page = pages[0];
            var tokens = track.BuildWindow(0, 1);
            var phrase = PhrasePlan.Build(tokens, page.Page, track, CueRules.Defaults());
            if (phrase.Cues.Count < 2)
            {
                return;
            }

            var set = NeonSet();
            if (set == null)
            {
                return;
            }

            var fullText = phrase.TextAt(phrase.TotalWords);
            var firstCue = phrase.TextAt(phrase.Cues.Bounds[0]);
            var capHeight = page.CapHeight > 0.0 ? page.CapHeight : preset.WordHeight;
            var firstGlyphs = GlyphsIn(set, firstCue, capHeight, 0.030);
            var allGlyphs = GlyphsIn(set, fullText, capHeight, 0.030);
            var colour = LineColour(0);
            var dim = new Rgb(colour.R * 0.55, colour.G * 0.55, colour.B * 0.55);
            var normal = page.Frame.Away * -1.0;
            var anchor = page.Point;

            var first = new List<string>();
            first.Add(NeonSignJson(set, fullText, anchor, page.Frame.Right, page.Frame.Up, normal,
                capHeight, 0.030, false, colour, cam, 0.12, 0.12, 0, firstGlyphs));
            first.Add(NeonSignJson(set, fullText, anchor, page.Frame.Right, page.Frame.Up, normal,
                capHeight, 0.030, false, dim, cam, 0.12, 0.12, firstGlyphs,
                allGlyphs - firstGlyphs));

            WriteShot("neon-cue-first", "A phrase that builds: the first cue up, the second arriving",
                "the same wall and camera as the next picture; the first cue is lit, the second is still coming up",
                scene, cam, pages, null, new List<string>
                {
                    "The line is cut into cues of at most 3 words and 15 characters.",
                    "Cue one is up and stays put; cue two is arriving at its own place in the phrase.",
                    "The sign already has the whole phrase's width, so it does not jump when the rest lands."
                },
                Caption(preset.Name, capHeight), "[" + string.Join(",", first.ToArray()) + "]");

            var complete = new List<string>();
            complete.Add(NeonSignJson(set, fullText, anchor, page.Frame.Right, page.Frame.Up, normal,
                capHeight, 0.030, false, colour, cam, 0.12, 0.12, 0, allGlyphs));

            WriteShot("neon-cue-complete", "The same phrase one cue later: complete",
                "the same wall and camera as the picture before; nothing that was up has moved",
                scene, cam, pages, null, new List<string>
                {
                    "The second cue landed: the phrase is whole and the words already up did not move.",
                    "Every step is a sign of its own, so the next cue is prefetched while this one is read.",
                    "Drawn from the plugin's cue split and its sign geometry, not a game screenshot."
                },
                Caption(preset.Name, capHeight), "[" + string.Join(",", complete.ToArray()) + "]");
        }

        /// <summary>
        /// 1.25.0: the split-layer highlight. The same phrase on the same wall with one word,
        /// half the words and every word lit. The dim base is the whole phrase. The bright
        /// words are a second sign 12 mm in front of it, built from the same sign geometry.
        /// </summary>
        private static void ShotHighlight()
        {
            var preset = MediumPreset;
            var scene = new Scene();
            scene.Floor(0.0, 0.0, 10.0, 16.0, "pavement", 2.0);
            // One wall only, so the whole phrase lands on it and the frame stays centred.
            scene.Wall(3.8, 0.0, 3.2, 10.0, 4.2, "brick", 2.4);
            var cam = Camera.Make(new Vec3(0.0, 1.75, 0.0), 0.0, 0.0);

            var track = LyricFormat.Parse("[00:10.00]we can burn brighter than the sun and never fade away\n",
                "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 3, ShotSettings.FromPreset(preset));
            if (pages.Count == 0)
            {
                return;
            }

            var page = pages[0];
            var tokens = track.BuildWindow(0, 1);
            var phrase = PhrasePlan.Build(tokens, page.Page, track, CueRules.Defaults());
            if (phrase.TotalWords < 4)
            {
                return;
            }

            var set = NeonSet();
            if (set == null)
            {
                return;
            }

            var fullText = phrase.TextAt(phrase.TotalWords);
            var capHeight = page.CapHeight > 0.0 ? page.CapHeight : preset.WordHeight;
            var mounting = NeonMounting.For(capHeight, 0.030, false);
            var plan = NeonTypesetter.Plan(fullText, set, capHeight, 1.15, mounting.TubeRadius);
            var colour = LineColour(0);
            // Drawn darker than the setting so the split is easy to see in a still picture.
            var dim = new Rgb(colour.R * 0.42, colour.G * 0.42, colour.B * 0.42);
            var normal = page.Frame.Away * -1.0;
            // Lift the phrase a little so the picture caption never covers the bottom row.
            var anchor = page.Point + page.Frame.Up * 0.35;
            var times = phrase.WordTimes;

            // A state the plugin really has: one word is fully lit and the whole base is up.
            var dimTime = times[0] + Math.Max(0.12, WordHighlight.AttackSeconds);
            var halfWord = Math.Max(0, phrase.TotalWords / 2 - 1);

            WriteHighlightShot("highlight-dim", "Word highlight 1: the first word is lit",
                "the whole phrase waits dim; the first word is a separate bright object",
                scene, cam, pages, set, fullText, plan, anchor, page, normal, capHeight, 0.030,
                dim, colour, cam, phrase.FullyLitWordCount(dimTime),
                "The dim base is the whole phrase, not just the words written so far.",
                "The bright word is a second sign 12 mm in front of the base.",
                "Drawn from PhrasePlan.FullyLitWordCount, not a game screenshot.");

            WriteHighlightShot("highlight-half", "Word highlight 2: half the phrase is sung",
                "the first half is bright, the rest is still dim",
                scene, cam, pages, set, fullText, plan, anchor, page, normal, capHeight, 0.030,
                dim, colour, cam, halfWord + 1,
                "The bright sign is one object for the piece, rebuilt when a whole word is lit.",
                "The base keeps every word, so no shader has to read a vertex colour.",
                "The next word lights over 0.08 s, set by the word's own start time.",
                "Drawn from PhrasePlan.FullyLitWordCount, not a game screenshot.");

            WriteHighlightShot("highlight-all", "Word highlight 3: every word is sung",
                "the whole phrase is bright",
                scene, cam, pages, set, fullText, plan, anchor, page, normal, capHeight, 0.030,
                dim, colour, cam, phrase.TotalWords,
                "The bright sign now covers every word of the phrase.",
                "The dim base is still behind it, so the sign reads as fully lit.",
                "Drawn from PhrasePlan.FullyLitWordCount, not a game screenshot.");
        }

        private static void WriteHighlightShot(string name, string title, string subtitle, Scene scene, Camera cam,
            List<PagePlacement> pages, NeonGlyphSet set, string fullText, NeonSignPlan plan, Vec3 anchor,
            PagePlacement page, Vec3 normal, double capHeight, double tubeRatio, Rgb dimColour, Rgb litColour,
            Camera camera, int litWords, params string[] notes)
        {
            var glyphs = GlyphsUpToWord(plan, litWords);
            var signs = new List<string>();
            signs.Add(NeonSignJson(set, fullText, anchor, page.Frame.Right, page.Frame.Up, normal,
                capHeight, tubeRatio, false, dimColour, camera, 0.12, 0.12, 0, plan.Glyphs.Count));
            if (glyphs > 0)
            {
                // The bright sign is a separate object, 12 mm in front of the base.
                var brightAnchor = anchor + normal * 0.012;
                signs.Add(NeonSignJson(set, fullText, brightAnchor, page.Frame.Right, page.Frame.Up, normal,
                    capHeight, tubeRatio, false, litColour, camera, 0.12, 0.12, 0, glyphs));
            }

            var noteList = new List<string>();
            noteList.Add("Words lit: " + litWords + " of " + GlyphWords(plan) + ".");
            noteList.AddRange(notes);
            WriteShot(name, title, subtitle, scene, cam, pages, null, noteList,
                Caption(MediumPreset.Name, capHeight), "[" + string.Join(",", signs.ToArray()) + "]");
        }

        /// <summary>How many letters belong to the first <paramref name="words"/> words.</summary>
        private static int GlyphsUpToWord(NeonSignPlan plan, int words)
        {
            var count = 0;
            for (var g = 0; g < plan.Glyphs.Count; g++)
            {
                if (plan.Glyphs[g].Word >= words)
                {
                    break;
                }

                count++;
            }

            return count;
        }

        private static int GlyphWords(NeonSignPlan plan)
        {
            var most = 0;
            for (var g = 0; g < plan.Glyphs.Count; g++)
            {
                if (plan.Glyphs[g].Word > most)
                {
                    most = plan.Glyphs[g].Word;
                }
            }

            return most + 1;
        }

        /// <summary>How many letters a sign has: the glyphs the typesetter places for this text.</summary>
        private static int GlyphsIn(NeonGlyphSet set, string text, double capHeight, double tubeRatio)
        {
            var mounting = NeonMounting.For(capHeight, tubeRatio, false);
            var plan = NeonTypesetter.Plan(text, set, capHeight, 1.15, mounting.TubeRadius);
            return plan.Glyphs.Count;
        }

        /// <summary>1.9.0: a neon sign and the glow it puts on the floor under it.</summary>
        private static void ShotNeonReflection()
        {
            var preset = MediumPreset;
            var scene = new Scene();
            scene.Floor(0.0, -2.0, 12.0, 9.0, "concrete", 3.0);
            scene.Wall(3.8, 0.0, 3.2, 10.0, 4.2, "brick", 2.4);
            // Standing back and looking a little down: the sign sits on the wall, the floor under
            // it fills the lower part of the picture.
            var cam = Camera.Make(new Vec3(0.0, 1.70, -1.2), 0.0, -7.0);

            var track = LyricFormat.Parse("[00:10.00]carry me home\n", "shot.lrc", 3.4);
            var pages = Paint(scene, cam, track, 0, 2, ShotSettings.FromPreset(preset));
            var neon = NeonJson(pages, null, cam, 0.030, 0.55, 0.0);
            var reflection = ReflectionJson(scene, pages, cam, preset);

            WriteShot("neon-reflection", "The glow of a sign on the floor under it",
                "flat patches of light, faded by distance and angle, on the surface the rays hit",
                scene, cam, pages, null, new List<string>
                {
                    "Fourteen points of the glass send rays down and to the sides; every hit becomes one patch of glow.",
                    "Each patch sits 12 mm off the surface it hit, so rough ground and a level floor both work.",
                    "The patches are ordinary depth-tested geometry: a wall between the eye and the glow hides it."
                }, Caption(preset.Name, pages.Count > 0 ? pages[0].CapHeight : preset.WordHeight), neon,
                reflection);
        }

        /// <summary>The reflection patches of these pages, as flat quads with a fade.</summary>
        private static string ReflectionJson(Scene scene, List<PagePlacement> pages, Camera cam,
            PresetValues preset)
        {
            if (pages == null || pages.Count == 0)
            {
                return "[]";
            }

            var page = pages[0];
            var normal = page.Frame.Away * -1.0;
            var right = page.Frame.Right;
            var up = page.Frame.Up;
            var samples = new List<Vec3>();
            for (var i = 0; i < 9; i++)
            {
                var x = -1.2 + i * 0.30;
                samples.Add(page.Point + right * x + normal * 0.03);
            }

            var probe = new SceneProbe { Level = scene };
            var quads = new List<ReflectionQuad>();
            ReflectionPlanner.Plan(samples, page.Point, right, up, normal, probe, ReflectionSettings.Default,
                quads);

            var items = new List<string>();
            for (var i = 0; i < quads.Count; i++)
            {
                var quad = quads[i];
                var a = quad.Centre - quad.Right * quad.HalfWidth - quad.Up * quad.HalfHeight;
                var b = quad.Centre + quad.Right * quad.HalfWidth - quad.Up * quad.HalfHeight;
                var c = quad.Centre + quad.Right * quad.HalfWidth + quad.Up * quad.HalfHeight;
                var d = quad.Centre - quad.Right * quad.HalfWidth + quad.Up * quad.HalfHeight;
                var shape = Quad2(cam, a, b, c, d);
                if (shape == "null")
                {
                    continue;
                }

                items.Add("{\"p\":" + shape + ",\"a\":" + Number(quad.Alpha) + "}");
            }

            Console.WriteLine("reflection: " + items.Count + " patch(es) of " + quads.Count + " planned");
            return "[" + string.Join(",", items.ToArray()) + "]";
        }

        /// <summary>The preview's own scene, as the planner's ray probe.</summary>
        private sealed class SceneProbe : IReflectionProbe
        {
            public Scene Level;

            public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out ReflectionHit hit)
            {
                hit = new ReflectionHit();
                SceneHit found;
                if (!Level.Raycast(origin, direction, maxDistance, out found))
                {
                    return false;
                }

                hit.Point = found.Point;
                hit.Normal = found.Normal;
                hit.Distance = found.Distance;
                return true;
            }
        }

        /// <summary>The LED board of these pages, as screen-space dots and a panel.</summary>
        private static string LedJson(List<PagePlacement> pages, Camera cam, double night)
        {
            var set = NeonSet();
            if (set == null || pages == null || pages.Count == 0)
            {
                return "null";
            }

            var page = pages[0];
            var text = string.Join("\n", page.Page.Rows.ToArray());
            var capHeight = page.CapHeight > 0.0 ? page.CapHeight : page.Settings.WordHeight;
            var plan = LedBoards.Plan(set, text, capHeight, 1.15);
            var mounting = LedMounting.For(capHeight, false);
            var normal = page.Frame.Away * -1.0;
            var right = page.Frame.Right;
            var up = page.Frame.Up;
            var origin = page.Point;

            var halfWidth = plan.Width * 0.5 + mounting.FrameWidth;
            var halfHeight = plan.Height * 0.5 + mounting.FrameWidth;
            var board = Quad2(cam,
                origin - right * halfWidth - up * halfHeight,
                origin + right * halfWidth - up * halfHeight,
                origin + right * halfWidth + up * halfHeight,
                origin - right * halfWidth + up * halfHeight);

            var frame = new List<string>();
            var corners = new[]
            {
                origin - right * halfWidth - up * halfHeight,
                origin + right * halfWidth - up * halfHeight,
                origin + right * halfWidth + up * halfHeight,
                origin - right * halfWidth + up * halfHeight
            };
            for (var i = 0; i < 4; i++)
            {
                var line = Polyline(cam, new List<Vec3> { corners[i], corners[(i + 1) % 4] });
                if (line != null)
                {
                    frame.Add(line);
                }
            }

            var dots = new List<string>();
            var dotPlane = origin + normal * mounting.Standoff;
            var radiusMetres = plan.DotSize * 0.5;
            for (var i = 0; i < plan.Dots.Count; i++)
            {
                var dot = plan.Dots[i];
                var centre = dotPlane + right * dot.X + up * dot.Y;
                double px, py, ex, ey;
                if (!cam.Project(centre, out px, out py))
                {
                    continue;
                }

                if (!cam.Project(centre + right * radiusMetres, out ex, out ey))
                {
                    continue;
                }

                var radius = Math.Abs(ex - px);
                dots.Add("[" + Number(px) + "," + Number(py) + "," + Number(Math.Max(0.6, radius)) + "]");
            }

            Console.WriteLine("led: " + dots.Count + " dots, board " + board);
            return "{\"colour\":\"" + Hex(LineColour(page.LineIndex)) + "\",\"night\":" + Number(night) +
                   ",\"board\":" + board +
                   ",\"frame\":[" + string.Join(",", frame.ToArray()) + "],\"dots\":[" +
                   string.Join(",", dots.ToArray()) + "]}";
        }

        /// <summary>
        /// The neon geometry of these blocks and gates, as projected tube paths. Built with the
        /// plugin's own typesetter, curl and mounting code, so the picture follows the mod.
        /// </summary>
        private static string NeonJson(List<PagePlacement> pages, List<GatePlacement> gates, Camera cam,
            double tubeRatio, double night, double warmth)
        {
            var set = NeonSet();
            if (set == null)
            {
                return "[]";
            }

            var items = new List<string>();
            if (pages != null)
            {
                for (var p = 0; p < pages.Count; p++)
                {
                    var page = pages[p];
                    var text = string.Join("\n", page.Page.Rows.ToArray());
                    var capHeight = page.CapHeight > 0.0 ? page.CapHeight : page.Settings.WordHeight;
                    items.Add(NeonSignJson(set, text, page.Point, page.Frame.Right, page.Frame.Up,
                        page.Frame.Away * -1.0, capHeight, tubeRatio, false,
                        LineColour(page.LineIndex), cam, night, warmth));
                }
            }

            if (gates != null)
            {
                for (var g = 0; g < gates.Count; g++)
                {
                    var gate = gates[g];
                    var normal = gate.Forward * -1.0;
                    var left = string.Join("\n", gate.Page.LeftRows.ToArray());
                    var right = string.Join("\n", gate.Page.RightRows.ToArray());
                    if (left.Length > 0)
                    {
                        items.Add(NeonSignJson(set, left, gate.Centre + gate.Right * (gate.ColumnCentre * -1.0),
                            gate.Right, gate.Up, normal, gate.WordHeight, tubeRatio, true,
                            LineColour(gate.LineIndex), cam, night, warmth));
                    }

                    if (right.Length > 0)
                    {
                        items.Add(NeonSignJson(set, right, gate.Centre + gate.Right * gate.ColumnCentre,
                            gate.Right, gate.Up, normal, gate.WordHeight, tubeRatio, true,
                            LineColour(gate.LineIndex), cam, night, warmth));
                    }
                }
            }

            return "[" + string.Join(",", items.ToArray()) + "]";
        }

        private static string NeonSignJson(NeonGlyphSet set, string text, Vec3 centre, Vec3 right, Vec3 up,
            Vec3 normal, double capHeight, double tubeRatio, bool hang, Rgb colour, Camera cam, double night,
            double warmth)
        {
            return NeonSignJson(set, text, centre, right, up, normal, capHeight, tubeRatio, hang, colour, cam,
                night, warmth, 0, int.MaxValue);
        }

        /// <summary>
        /// One sign, or part of one. <paramref name="skipGlyphs"/> and <paramref name="maxGlyphs"/> cut
        /// the letters, so a phrase can be drawn as its cues: same layout, same left edge. A neon
        /// sign is glass and halo only: there is no backing plate and no hardware.
        /// </summary>
        private static string NeonSignJson(NeonGlyphSet set, string text, Vec3 centre, Vec3 right, Vec3 up,
            Vec3 normal, double capHeight, double tubeRatio, bool hang, Rgb colour, Camera cam, double night,
            double warmth, int skipGlyphs, int maxGlyphs)
        {
            var mounting = NeonMounting.For(capHeight, tubeRatio, hang);
            var plan = NeonTypesetter.Plan(text, set, capHeight, 1.15, mounting.TubeRadius);
            // The sign is centred on its placement point, like the plugin's own geometry.
            var origin = centre;
            var halfWidthWords = plan.Width * 0.5;
            var halfHeightWords = plan.Height * 0.5;
            var json = new StringBuilder();

            json.Append("{\"colour\":\"").Append(Hex(colour)).Append("\",");
            json.Append("\"radius\":").Append(Number(mounting.TubeRadius)).Append(",");
            json.Append("\"distance\":").Append(Number(Math.Max(0.5, Vec3.Dot(centre - cam.Position, cam.Forward))))
                .Append(",");
            json.Append("\"night\":").Append(Number(night)).Append(",");
            json.Append("\"warmth\":").Append(Number(warmth)).Append(",");

            // No backing plate and no hardware: a neon sign is the glass and its halo.
            json.Append("\"plate\":null,\"hardware\":[],");

            // The glass: every stroke of every letter, with both ends curled into the sign.
            json.Append("\"paths\":[");
            var written = 0;
            for (var g = 0; g < plan.Glyphs.Count; g++)
            {
                if (g < skipGlyphs || g >= skipGlyphs + maxGlyphs)
                {
                    continue;
                }

                var placement = plan.Glyphs[g];
                NeonGlyph glyph;
                if (!set.TryGet(placement.Code, out glyph))
                {
                    continue;
                }

                for (var s = 0; s < glyph.Strokes.Length; s++)
                {
                    var points = glyph.Strokes[s].Points;
                    var metres = new List<Vec3>(points.Length);
                    for (var i = 0; i < points.Length; i++)
                    {
                        metres.Add(new Vec3(points[i].X * capHeight, points[i].Y * capHeight, 0.0));
                    }

                    var path = NeonTube.WithCurls(metres, Vec3.Zero, mounting.TubeRadius, mounting.Standoff);
                    var flat = new List<Vec3>(path.Count);
                    for (var i = 0; i < path.Count; i++)
                    {
                        flat.Add(origin + right * (placement.X - halfWidthWords + path[i].X) +
                                 up * (placement.Y - halfHeightWords + path[i].Y) +
                                 normal * (mounting.Standoff - path[i].Z));
                    }

                    var line = Polyline(cam, flat);
                    if (line == null)
                    {
                        continue;
                    }

                    if (written > 0)
                    {
                        json.Append(",");
                    }

                    json.Append(line);
                    written++;
                }
            }

            json.Append("]}");
            return json.ToString();
        }

        private static string Quad2(Camera cam, Vec3 a, Vec3 b, Vec3 c, Vec3 d)
        {
            var points = new[] { a, b, c, d };
            var json = new StringBuilder();
            json.Append('[');
            for (var i = 0; i < points.Length; i++)
            {
                double px, py;
                if (!cam.Project(points[i], out px, out py))
                {
                    return "null";
                }

                if (i > 0)
                {
                    json.Append(",");
                }

                json.Append('[').Append(Number(px)).Append(',').Append(Number(py)).Append(']');
            }

            json.Append(']');
            return json.ToString();
        }

        private static string Polyline(Camera cam, List<Vec3> points)
        {
            var json = new StringBuilder();
            json.Append('[');
            var written = 0;
            for (var i = 0; i < points.Count; i++)
            {
                double px, py;
                if (!cam.Project(points[i], out px, out py))
                {
                    return null;
                }

                if (written > 0)
                {
                    json.Append(',');
                }

                json.Append('[').Append(Number(px)).Append(',').Append(Number(py)).Append(']');
                written++;
            }

            json.Append(']');
            return written > 1 ? json.ToString() : null;
        }

        // ------------------------------------------------------------------ the level

        /// <summary>An open corner with single panels left, right and in the middle.</summary>
        private static void AddPlaza(Scene scene)
        {
            scene.Floor(0.0, 0.0, 14.0, 30.0, "pavement", 2.0);
            scene.SideWall(-5.0, 2.0, 22.0, 6.0, "brick", 2.4, true);
            scene.SideWall(5.0, 2.0, 22.0, 6.0, "brick2", 2.4, false);
            scene.Wall(-4.95, 0.4, 5.6, 2.4, 2.6, "concrete", 3.0);
            scene.Wall(4.95, 0.4, 6.4, 2.4, 2.6, "concrete", 3.0);
            scene.Wall(-1.8, 0.0, 8.4, 3.6, 3.2, "billboard", 6.0);
            scene.Wall(0.0, 0.0, 24.0, 18.0, 10.0, "farwall", 6.0);
        }

        private static void AddStreet(Scene scene)
        {
            // A wide street with a brick block on the left and a plain block on the right.
            scene.Floor(0.0, 0.0, 16.0, 64.0, "road", 4.0);
            scene.Floor(-8.6, 0.0, 2.0, 64.0, "pavement", 2.0, 0.14);
            scene.Floor(8.6, 0.0, 2.0, 64.0, "pavement", 2.0, 0.14);
            scene.SideWall(-6.6, 0.0, 34.0, 7.0, "brick", 2.4, true);
            scene.SideWall(-6.6, 34.0, 48.0, 6.0, "brick2", 2.4, true);
            scene.SideWall(6.6, 0.0, 26.0, 6.5, "brick2", 2.4, false);
            scene.SideWall(6.6, 26.0, 48.0, 7.5, "concrete", 3.0, false);
            // Distant block, so the street does not end in nothing.
            scene.Wall(0.0, 0.0, 52.0, 30.0, 12.0, "farwall", 6.0);
        }

        // ------------------------------------------------------------------ painting

        private sealed class PagePlacement
        {
            public ShotSettings Settings;
            public int QuadIndex;
            public Vec3 Point;
            public SurfaceFrame Frame;
            public TextPage Page;
            public int LineIndex;
            public double Width;
            public double Height;
            public double CapHeight;
            public double RowHeight;
            public double Distance;
            public double Score;
            public double ViewX;
            public double ViewY;
        }

        /// <summary>Word size, distance window and block limits of one shot, from a preset.</summary>
        private sealed class ShotSettings
        {
            public string PresetName;
            public double WordHeight;
            public double RowHeight;
            public double MinDistance;
            public double MaxDistance;
            public double MaxBlockWidth;
            public double MinBlockWidth = 0.55;
            public int MaxRows = 3;
            public int MaxSurfaces;
            public int MaxNewPerScan = 2;

            public static ShotSettings FromPreset(PresetValues preset)
            {
                return new ShotSettings
                {
                    PresetName = preset.Name,
                    WordHeight = preset.WordHeight,
                    RowHeight = preset.RowHeight,
                    MinDistance = preset.MinDistance,
                    MaxDistance = preset.MaxDistance,
                    MaxBlockWidth = preset.MaxBlockWidth,
                    MaxSurfaces = preset.MaxSurfaces
                };
            }

            /// <summary>The 1.2.0 numbers, so the five older pictures do not move by one pixel.</summary>
            public static ShotSettings Original()
            {
                return new ShotSettings
                {
                    PresetName = "Medium",
                    WordHeight = Program.WordHeight,
                    RowHeight = Program.RowHeight,
                    MinDistance = Program.MinDistance,
                    MaxDistance = Program.MaxDistance,
                    MaxBlockWidth = Program.MaxBlockWidth,
                    MinBlockWidth = Program.MinBlockWidth,
                    MaxRows = Program.MaxRows,
                    MaxSurfaces = Program.MaxSurfaces,
                    MaxNewPerScan = Program.MaxNewPerScan
                };
            }
        }

        private sealed class GatePlacement
        {
            public int Index;
            /// <summary>Distance from the gate centre to each column centre, from the gate layout.</summary>
            public double ColumnCentre;
            public Vec3 Centre;
            public Vec3 Forward;
            public Vec3 Right;
            public Vec3 Up;
            public GatePanelPlan Page;
            public double Distance;
            public double PanelWidth;
            public double PanelHeight;
            public double GapWidth;
            public double RowHeight;
            public double WordHeight;
            public int LineIndex;
        }

        /// <summary>
        /// The game's painting loop, on the stand-in level: cast the sample fan, score the
        /// hits, take the best, fit words, repeat. Same maths as SurfaceScanner/SurfacePainter.
        /// </summary>
        private static List<PagePlacement> Paint(Scene scene, Camera cam, LyricTrack track, int lineIndex,
            int maxScans)
        {
            return Paint(scene, cam, track, lineIndex, maxScans, ShotSettings.Original());
        }

        /// <summary>The same painting loop, with the word size and the distances of one preset.</summary>
        private static List<PagePlacement> Paint(Scene scene, Camera cam, LyricTrack track, int lineIndex,
            int maxScans, ShotSettings settings)
        {
            var pages = new List<PagePlacement>();
            var tokens = track.BuildWindow(lineIndex, 1);
            if (tokens.Count == 0)
            {
                return pages;
            }

            var measure = new BlockMeasure(settings.WordHeight);
            var taken = new List<Vec3>();
            var startIndex = 0;
            var remaining = new List<WordToken>(tokens);

            for (var scan = 0; scan < maxScans && remaining.Count > 0 && pages.Count < settings.MaxSurfaces; scan++)
            {
                var candidates = new List<PagePlacement>();
                for (var i = 0; i < SampleCount; i++)
                {
                    var sample = (startIndex + i) % SampleCount;
                    var x = SampleX[sample % SampleX.Length];
                    var y = SampleY[sample / SampleX.Length];
                    var dir = cam.Ray(x, y);
                    SceneHit hit;
                    if (!scene.Raycast(cam.Position, dir, settings.MaxDistance, out hit))
                    {
                        continue;
                    }

                    if (hit.Distance < settings.MinDistance || hit.Distance > settings.MaxDistance)
                    {
                        continue;
                    }

                    var facing = Vec3.Dot(hit.Normal, dir * -1.0);
                    if (facing < 0.45)
                    {
                        continue;
                    }

                    var frame = PlacementMath.Frame(hit.Normal, cam.Forward, cam.Right);
                    var quad = scene.Quads[hit.QuadIndex];

                    // The letters grow with the distance, as the reference mod does, and the
                    // block grows with them, so the same words fit a row at any distance.
                    var capHeight = LetterHeight.At(hit.Distance, settings.WordHeight);
                    var sizeFactor = capHeight / settings.WordHeight;
                    var rowHeight = capHeight * LineSpacing;
                    var maxWidth = settings.MaxBlockWidth * sizeFactor;

                    var halfWidth = Math.Abs(Vec3.Dot(quad.Right, frame.Right)) * quad.HalfWidth +
                                    Math.Abs(Vec3.Dot(quad.Up, frame.Right)) * quad.HalfHeight;
                    var halfHeight = Math.Abs(Vec3.Dot(quad.Right, frame.Up)) * quad.HalfWidth +
                                     Math.Abs(Vec3.Dot(quad.Up, frame.Up)) * quad.HalfHeight;
                    var capacity = PlacementMath.Capacity(halfWidth * 2.0, halfHeight * 2.0, SurfaceMargin,
                        settings.MinBlockWidth, maxWidth, rowHeight, settings.MaxRows);
                    if (capacity.Rows <= 0 || capacity.Width <= 0.05)
                    {
                        continue;
                    }

                    var takenBy = false;
                    for (var t = 0; t < taken.Count; t++)
                    {
                        if ((taken[t] - hit.Point).SqrLength < 1.44)
                        {
                            takenBy = true;
                            break;
                        }
                    }

                    if (takenBy)
                    {
                        continue;
                    }

                    var duplicate = false;
                    for (var c = 0; c < candidates.Count; c++)
                    {
                        if (candidates[c].QuadIndex == hit.QuadIndex)
                        {
                            duplicate = true;
                            break;
                        }
                    }

                    for (var p = 0; p < pages.Count; p++)
                    {
                        if (pages[p].QuadIndex == hit.QuadIndex)
                        {
                            duplicate = true;
                            break;
                        }
                    }

                    if (duplicate)
                    {
                        continue;
                    }

                    var vertical = 1.0 - Math.Abs(hit.Normal.Y);
                    var score = PlacementMath.Score(facing, vertical, hit.Distance, x, y);
                    candidates.Add(new PagePlacement
                    {
                        QuadIndex = hit.QuadIndex,
                        Point = hit.Point + hit.Normal * 0.012,
                        Frame = frame,
                        LineIndex = lineIndex,
                        Settings = settings,
                        Width = capacity.Width,
                        Height = capacity.Height,
                        CapHeight = capHeight,
                        RowHeight = rowHeight,
                        Distance = hit.Distance,
                        Score = score,
                        ViewX = x,
                        ViewY = y
                    });
                }

                startIndex = (startIndex + 5) % SampleCount;
                candidates.Sort(delegate(PagePlacement a, PagePlacement b) { return b.Score.CompareTo(a.Score); });

                var added = 0;
                for (var c = 0; c < candidates.Count && added < settings.MaxNewPerScan && remaining.Count > 0; c++)
                {
                    var candidate = candidates[c];
                    var capacity = new SurfaceCapacity(candidate.Width, candidate.Height, candidate.RowHeight,
                        Math.Max(1, (int)Math.Round(candidate.Height / candidate.RowHeight)));
                    var planned = SurfaceFitter.Plan(remaining, new List<SurfaceCapacity> { capacity },
                        new BlockMeasure(candidate.CapHeight));
                    if (planned.Count == 0 || planned[0].Rows.Count == 0)
                    {
                        continue;
                    }

                    candidate.Page = planned[0];
                    var used = planned[0].WordCount;
                    if (used <= 0)
                    {
                        continue;
                    }

                    remaining = remaining.GetRange(used, remaining.Count - used);
                    pages.Add(candidate);
                    taken.Add(candidate.Point);
                    added++;
                }
            }

            return pages;
        }

        // ------------------------------------------------------------------ writing

        private static void WriteShot(string name, string title, string subtitle, Scene scene, Camera cam,
            List<PagePlacement> pages, List<GatePlacement> gates, List<string> notes, string caption = null,
            string neonJson = null, string reflectionJson = null, string ledJson = null)
        {
            var json = new StringBuilder();
            json.Append("{\n");
            json.Append("  \"name\": \"").Append(name).Append("\",\n");
            json.Append("  \"title\": \"").Append(Escape(title)).Append("\",\n");
            json.Append("  \"subtitle\": \"").Append(Escape(subtitle)).Append("\",\n");
            json.Append("  \"footer\": \"Offline preview: layout, surface choice, angle and colour from the plugin code. Letters are a system font.\",\n");
            json.Append("  \"caption\": \"").Append(Escape(caption ?? string.Empty)).Append("\",\n");
            json.Append("  \"view\": { \"width\": ").Append(cam.Width).Append(", \"height\": ").Append(cam.Height)
                .Append(", \"hfovDeg\": ").Append(Number(cam.HorizontalFovDeg)).Append(" },\n");
            json.Append("  \"camera\": { \"pos\": ").Append(Vec(cam.Position))
                .Append(", \"forward\": ").Append(Vec(cam.Forward)).Append(" },\n");

            // Surfaces the camera can see, in drawing order (far first).
            var surfaces = new List<Quad>();
            var depths = new List<double>();
            for (var i = 0; i < scene.Quads.Count; i++)
            {
                var quad = scene.Quads[i];
                if (quad.HalfWidth <= 0.01 || quad.HalfHeight <= 0.01)
                {
                    continue;
                }

                var visible = true;
                var depth = 0.0;
                for (var c = 0; c < 4; c++)
                {
                    double px, py;
                    if (!cam.Project(quad.Corner(c), out px, out py))
                    {
                        visible = false;
                        break;
                    }

                    depth += Vec3.Dot(quad.Corner(c) - cam.Position, cam.Forward) * 0.25;
                }

                // Off-screen quads add nothing to the picture.
                if (visible)
                {
                    var minX = double.MaxValue;
                    var maxX = double.MinValue;
                    var minY = double.MaxValue;
                    var maxY = double.MinValue;
                    for (var c = 0; c < 4; c++)
                    {
                        double px, py;
                        cam.Project(quad.Corner(c), out px, out py);
                        minX = Math.Min(minX, px);
                        maxX = Math.Max(maxX, px);
                        minY = Math.Min(minY, py);
                        maxY = Math.Max(maxY, py);
                    }

                    if (maxX < 0 || minX > cam.Width || maxY < 0 || minY > cam.Height)
                    {
                        visible = false;
                    }
                }

                if (!visible)
                {
                    continue;
                }

                surfaces.Add(quad);
                depths.Add(depth);
            }

            var order = new List<int>();
            for (var i = 0; i < surfaces.Count; i++)
            {
                order.Add(i);
            }

            order.Sort(delegate(int a, int b) { return depths[b].CompareTo(depths[a]); });

            json.Append("  \"surfaces\": [\n");
            for (var s = 0; s < order.Count; s++)
            {
                var quad = surfaces[order[s]];
                // Light and air: walls facing the sun are brighter, far things fade a little.
                var normal = quad.Normal;
                var lit = Math.Max(0.0, Vec3.Dot(normal, new Vec3(-0.35, 0.75, -0.55)));
                var shade = 0.62 + 0.38 * lit;
                var fog = Math.Min(0.55, Math.Max(0.0, (depths[order[s]] - 8.0) / 90.0));
                json.Append("    { \"material\": \"").Append(quad.Material).Append("\", \"tile\": ")
                    .Append(Number(quad.TileMetres)).Append(", \"shade\": ").Append(Number(shade))
                    .Append(", \"fog\": ").Append(Number(fog)).Append(", \"points\": [");
                for (var c = 0; c < 4; c++)
                {
                    double px, py;
                    cam.Project(quad.Corner(c), out px, out py);
                    if (c > 0)
                    {
                        json.Append(", ");
                    }

                    json.Append('[').Append(Number(px)).Append(", ").Append(Number(py)).Append(']');
                }

                json.Append("], \"uv\": [");
                for (var c = 0; c < 4; c++)
                {
                    var sx = (c == 1 || c == 2) ? 1.0 : -1.0;
                    var sy = (c == 2 || c == 3) ? 1.0 : -1.0;
                    if (c > 0)
                    {
                        json.Append(", ");
                    }

                    json.Append('[').Append(Number(sx * quad.HalfWidth / quad.TileMetres)).Append(", ")
                        .Append(Number(sy * quad.HalfHeight / quad.TileMetres)).Append(']');
                }

                json.Append("] }").Append(s < order.Count - 1 ? "," : "").Append('\n');
            }

            json.Append("  ],\n  \"words\": [\n");

            var words = new List<string>();
            if (pages != null)
            {
                for (var p = 0; p < pages.Count; p++)
                {
                    words.AddRange(BlockWords(pages[p], cam, pages[p].Width));
                }
            }

            if (gates != null)
            {
                for (var g = 0; g < gates.Count; g++)
                {
                    words.AddRange(GateWords(gates[g], cam));
                }
            }

            for (var w = 0; w < words.Count; w++)
            {
                json.Append("    ").Append(words[w]).Append(w < words.Count - 1 ? "," : "").Append('\n');
            }

            json.Append("  ],\n");
            if (!string.IsNullOrEmpty(neonJson))
            {
                json.Append("  \"neon\": ").Append(neonJson).Append(",\n");
            }

            if (!string.IsNullOrEmpty(ledJson))
            {
                json.Append("  \"led\": ").Append(ledJson).Append(",\n");
            }

            if (!string.IsNullOrEmpty(reflectionJson))
            {
                json.Append("  \"reflection\": ").Append(reflectionJson).Append(",\n");
            }

            json.Append("  \"notes\": [");
            for (var n = 0; n < notes.Count; n++)
            {
                json.Append(n > 0 ? ", " : "").Append('"').Append(Escape(notes[n])).Append('"');
            }

            json.Append("]\n}\n");

            File.WriteAllText(Path.Combine(_outDir, "layout-" + name + ".json"), json.ToString());

            // One plain line to the console: what landed where.
            Console.WriteLine(name + ": " + (pages != null ? pages.Count + " surfaces" : "0 surfaces") +
                              (gates != null ? ", " + gates.Count + " gates" : ""));

            if (pages != null)
            {
                for (var p = 0; p < pages.Count; p++)
                {
                    var page = pages[p];
                    Console.WriteLine("  surface " + (p + 1) + " (" + scene.Quads[page.QuadIndex].Material +
                                      ") at " + page.Distance.ToString("0.0", Inv) +
                                      " m, " + page.Width.ToString("0.00", Inv) + " m wide, " +
                                      page.Page.Rows.Count + " rows: " +
                                      string.Join(" / ", page.Page.Rows.ToArray()));
                }
            }
        }

        /// <summary>Word quads for one block, in the plugin's own frame.</summary>
        private static List<string> BlockWords(PagePlacement placement, Camera cam, double width)
        {
            var wordHeight = placement.CapHeight;
            var rowHeight = placement.RowHeight;
            var measure = new BlockMeasure(wordHeight);
            var list = new List<string>();
            var height = placement.Page.Rows.Count * rowHeight;
            var colour = LineColour(placement.LineIndex);

            for (var r = 0; r < placement.Page.Rows.Count; r++)
            {
                var rowWords = WordSplitter.Split(placement.Page.Rows[r]);
                var rowWidth = 0.0;
                for (var i = 0; i < rowWords.Length; i++)
                {
                    rowWidth += measure.Measure(rowWords[i]);
                    if (i > 0)
                    {
                        rowWidth += measure.SpaceWidth;
                    }
                }

                // A row is centred in the block, like the centred text mesh in the game.
                var x = -rowWidth * 0.5;
                var y = height * 0.5 - (r + 0.5) * rowHeight;
                for (var i = 0; i < rowWords.Length; i++)
                {
                    var w = measure.Measure(rowWords[i]);
                    var centre = placement.Point + placement.Frame.Right * (x + w * 0.5) +
                                 placement.Frame.Up * y;
                    list.Add(WordJson(rowWords[i], centre, placement.Frame.Right, placement.Frame.Up, w,
                        wordHeight, colour, cam, "word"));
                    x += w + measure.SpaceWidth;
                }
            }

            _ = width;
            return list;
        }

        private static List<string> GateWords(GatePlacement gate, Camera cam)
        {
            var measure = new BlockMeasure(gate.WordHeight);
            var list = new List<string>();
            var colour = LineColour(gate.LineIndex);

            for (var column = 0; column < 2; column++)
            {
                var rows = column == 0 ? gate.Page.LeftRows : gate.Page.RightRows;
                for (var r = 0; r < rows.Count; r++)
                {
                    var rowWords = WordSplitter.Split(rows[r]);
                    var rowWidth = 0.0;
                    for (var i = 0; i < rowWords.Length; i++)
                    {
                        rowWidth += measure.Measure(rowWords[i]);
                        if (i > 0)
                        {
                            rowWidth += measure.SpaceWidth;
                        }
                    }

                    var side = column == 0 ? -1.0 : 1.0;
                    var columnCentre = side * gate.ColumnCentre;
                    var x = columnCentre - rowWidth * 0.5;
                    var y = (gate.Page.RowCount * 0.5 - (r + 0.5)) * gate.RowHeight;
                    for (var i = 0; i < rowWords.Length; i++)
                    {
                        var w = measure.Measure(rowWords[i]);
                        var centre = gate.Centre + gate.Right * (x + w * 0.5) + gate.Up * y;
                        var alpha = gate.Index == 0 ? 1.0 : 0.55;
                        list.Add(WordJson(rowWords[i], centre, gate.Right, gate.Up, w, gate.WordHeight,
                            colour, cam, "gate", alpha));
                        x += w + measure.SpaceWidth;
                    }
                }
            }

            return list;
        }

        private static string WordJson(string text, Vec3 centre, Vec3 right, Vec3 up, double width,
            double height, Rgb colour, Camera cam, string kind, double alpha = 1.0)
        {
            var corners = new Vec3[4];
            corners[0] = centre - right * (width * 0.5) - up * (height * 0.5);
            corners[1] = centre + right * (width * 0.5) - up * (height * 0.5);
            corners[2] = centre + right * (width * 0.5) + up * (height * 0.5);
            corners[3] = centre - right * (width * 0.5) + up * (height * 0.5);

            var json = new StringBuilder();
            json.Append("{ \"text\": \"").Append(Escape(text)).Append("\", \"kind\": \"").Append(kind).Append("\", \"colour\": \"")
                .Append(Hex(colour))                .Append("\", \"outline\": ").Append(Number(OutlineWidth))
                .Append(", \"alpha\": ").Append(Number(alpha))
                .Append(", \"quad\": [");
            for (var c = 0; c < 4; c++)
            {
                double px, py;
                cam.Project(corners[c], out px, out py);
                if (c > 0)
                {
                    json.Append(", ");
                }

                json.Append('[').Append(Number(px)).Append(", ").Append(Number(py)).Append(']');
            }

            json.Append("] }");
            return json.ToString();
        }

        /// <summary>The rendered word height on screen, in pixels, at the block centre.</summary>
        private static double PixelsAt(Camera cam, Vec3 point, double metres)
        {
            var z = Vec3.Dot(point - cam.Position, cam.Forward);
            if (z <= 0.05)
            {
                return 0;
            }

            return metres / z / cam.TanHalfV * cam.Height * 0.5;
        }

        private static Rgb LineColour(int lineIndex)
        {
            var baseColour = ColourMath.Pick(lineIndex, Palette);
            return ColourMath.Tint(baseColour, new Rgb(LightColour.X, LightColour.Y, LightColour.Z),
                SceneLightTint, 1.0, 0.0);
        }

        // ------------------------------------------------------------------ numbers

        private static void WriteNumbers()
        {
            var text = new StringBuilder();
            text.AppendLine("Liftoff Lyrics 1.38.0 - numbers behind the preview pictures");
            text.AppendLine("Made by the plugin's own code: surface choice, fitting, angle, colour.");
            text.AppendLine("View: 90 deg across, 1920 x 1080, one camera for both eyes.");
            text.AppendLine();
            text.AppendLine("Placement settings used in every picture");
            text.AppendLine("  word height        " + WordHeight.ToString("0.000", Inv) +
                            " m (the size setting; a letter is " + LetterHeight.At(3.0, WordHeight).ToString("0.00", Inv) +
                            " m at 3 m and " + LetterHeight.At(12.0, WordHeight).ToString("0.00", Inv) + " m at 12 m)");
            text.AppendLine("  max block width    " + MaxBlockWidth.ToString("0.00", Inv) + " m");
            text.AppendLine("  max rows           " + MaxRows);
            text.AppendLine("  distance window    " + MinDistance.ToString("0.0", Inv) + " m to " +
                             MaxDistance.ToString("0.0", Inv) + " m");
            text.AppendLine("  search fan         90 deg, samples at 10/27/50/73/90 % across, 24/34/45 % up");
            text.AppendLine("  outline            " + OutlineWidth.ToString("0.00", Inv) + " of the glyph");
            text.AppendLine("  letter height      a fiftieth of the distance, 0.40 m to 1.80 m, times the preset");
            text.AppendLine("  colours            " + string.Join(", ", PaletteHex));
            text.AppendLine();

            var files = Directory.GetFiles(_outDir, "layout-*.json");
            Array.Sort(files);
            foreach (var file in files)
            {
                var name = Path.GetFileNameWithoutExtension(file).Substring("layout-".Length);
                if (Array.IndexOf(OriginalShots, name) < 0)
                {
                    continue;
                }

                text.AppendLine("[" + name + "]");
                var json = File.ReadAllText(file);
                text.AppendLine("  title              " + Between(json, "\"title\": \"", "\""));
                text.AppendLine("  subtitle           " + Between(json, "\"subtitle\": \"", "\""));
                text.AppendLine("  words on screen    " + CountOf(json, "\"text\": \""));
                text.AppendLine("  surfaces in view   " + CountOf(json, "\"material\": \""));
                text.AppendLine("  camera             " + Between(json, "\"camera\": { \"pos\": [", "]") + " m");
                text.AppendLine("  letter at 5 m      " + PixelsAt(Camera.Make(Vec3.Zero, 0, 0), new Vec3(0, 0, 5), LetterHeight.At(5.0, WordHeight)).ToString("0.0", Inv) + " px, " + LetterHeight.At(5.0, WordHeight).ToString("0.00", Inv) + " m");
                text.AppendLine("  letter at 8 m      " + PixelsAt(Camera.Make(Voc3Zero(), 0, 0), new Vec3(0, 0, 8), LetterHeight.At(8.0, WordHeight)).ToString("0.0", Inv) + " px, " + LetterHeight.At(8.0, WordHeight).ToString("0.00", Inv) + " m");
                text.AppendLine("  gate word at 8 m   " + PixelsAt(Camera.Make(Voc3Zero(), 0, 0), new Vec3(0, 0, 8), GateWordHeight).ToString("0.0", Inv) + " px");
                text.AppendLine("  gate panel         " + (GateGapWidth + 2 * GateColumnWidth).ToString("0.00", Inv) + " m x " +
                                 (GateRows * RowHeight).ToString("0.00", Inv) + " m, hole " + GateGapWidth.ToString("0.00", Inv) + " m");
                text.AppendLine();
            }

            File.WriteAllText(Path.Combine(_outDir, "numbers.txt"), text.ToString());
        }

        /// <summary>The numbers behind the three proof pictures, in one short block.</summary>
        private static void WriteProofNumbers()
        {
            var medium = MediumPreset;
            var large = LargePreset;
            var layout = GateLayout.Create(large.GateColumnWidth, large.GateGapWidth,
                large.GateRowHeight, large.GateRows);
            var seconds = Presets.GateSeconds(large, 25.0);

            var text = new StringBuilder();
            text.AppendLine("Liftoff Lyrics 1.38.0 - numbers behind the three proof pictures");
            text.AppendLine("Every number below is read from the plugin's preset table (Core/Presets.cs).");
            text.AppendLine("The pictures are drawn from these numbers, not captured in the game.");
            text.AppendLine();
            text.AppendLine("Medium preset (wall close up)");
            text.AppendLine("  size               " + medium.WordHeight.ToString("0.00", Inv) +
                             " m (a letter is " + LetterHeight.At(3.3, medium.WordHeight).ToString("0.00", Inv) +
                             " m at 3.3 m and " + LetterHeight.At(12.0, medium.WordHeight).ToString("0.00", Inv) +
                             " m at 12 m)");
            text.AppendLine("  row height         " + (LetterHeight.At(3.3, medium.WordHeight) * 1.15).ToString("0.000", Inv) +
                             " m at 3.3 m");
            text.AppendLine("  distance window    " + medium.MinDistance.ToString("0.0", Inv) + " - " +
                             medium.MaxDistance.ToString("0.0", Inv) + " m");
            text.AppendLine("  max block width    " + medium.MaxBlockWidth.ToString("0.00", Inv) + " m");
            text.AppendLine("  max surfaces       " + medium.MaxSurfaces);
            text.AppendLine("  word at 3.2 m      " + Presets.WordPixels(medium, 3.2).ToString("0", Inv) +
                             " px high (1080 lines, 90 deg across)");
            text.AppendLine();
            text.AppendLine("Large preset (street and gate)");
            text.AppendLine("  size               " + large.WordHeight.ToString("0.00", Inv) +
                             " m (a letter is " + LetterHeight.At(13.0, large.WordHeight).ToString("0.00", Inv) +
                             " m at 13 m)");
            text.AppendLine("  row height         " + (LetterHeight.At(13.0, large.WordHeight) * 1.15).ToString("0.000", Inv) +
                             " m at 13 m");
            text.AppendLine("  distance window    " + large.MinDistance.ToString("0.0", Inv) + " - " +
                             large.MaxDistance.ToString("0.0", Inv) + " m");
            text.AppendLine("  max block width    " + large.MaxBlockWidth.ToString("0.00", Inv) + " m");
            text.AppendLine("  max surfaces       " + large.MaxSurfaces);
            text.AppendLine("  word at 8 m        " + Presets.WordPixels(large, 8.0).ToString("0", Inv) + " px high");
            text.AppendLine();
            text.AppendLine("Large gate");
            text.AppendLine("  gate words         " + large.GateWordHeight.ToString("0.00", Inv) + " m");
            text.AppendLine("  row height         " + large.GateRowHeight.ToString("0.000", Inv) + " m, " +
                             layout.MaxRows + " rows");
            text.AppendLine("  column width       " + layout.ColumnWidth.ToString("0.00", Inv) + " m");
            text.AppendLine("  clear hole         " + layout.GapWidth.ToString("0.00", Inv) + " m wide, " +
                             Presets.HoleDegrees(large).ToString("0.0", Inv) + " deg across at " +
                             large.GateFirstDistance.ToString("0.0", Inv) + " m");
            text.AppendLine("  panel              " + layout.PanelWidth.ToString("0.00", Inv) + " m wide, " +
                             layout.PanelHeight.ToString("0.00", Inv) + " m tall");
            text.AppendLine("  gate word          " + Presets.GateWordPixels(large).ToString("0", Inv) +
                             " px high at the first gate");
            text.AppendLine("  first gate         " + large.GateFirstDistance.ToString("0.0", Inv) + " m");
            text.AppendLine("  gate spacing       " + large.GateSpacing.ToString("0.0", Inv) + " m");
            text.AppendLine("  at 25 m/s          " + seconds.ToString("0.00", Inv) + " s between gates");
            text.AppendLine();

            var files = Directory.GetFiles(_outDir, "layout-*.json");
            Array.Sort(files);
            foreach (var file in files)
            {
                var name = Path.GetFileNameWithoutExtension(file).Substring("layout-".Length);
                if (Array.IndexOf(OriginalShots, name) >= 0)
                {
                    continue;
                }

                var json = File.ReadAllText(file);
                text.AppendLine("[" + name + "]");
                text.AppendLine("  title              " + Between(json, "\"title\": \"", "\""));
                text.AppendLine("  words on screen    " + CountOf(json, "\"text\": \""));
                text.AppendLine("  surfaces in view   " + CountOf(json, "\"material\": \""));
                text.AppendLine("  camera             " + Between(json, "\"camera\": { \"pos\": [", "]") + " m");
                text.AppendLine();
            }

            File.WriteAllText(Path.Combine(_outDir, "numbers-proof.txt"), text.ToString());
        }

        private static Vec3 Voc3Zero()
        {
            return new Vec3(0, 0, 0);
        }

        private static int CountOf(string text, string needle)
        {
            var count = 0;
            var index = 0;
            while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += needle.Length;
            }

            return count;
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            a += start.Length;
            var b = text.IndexOf(end, a, StringComparison.Ordinal);
            return b < 0 ? string.Empty : text.Substring(a, b - a);
        }

        // ------------------------------------------------------------------ small helpers

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static string Number(double value)
        {
            return value.ToString("0.###", Inv);
        }

        private static string Vec(Vec3 v)
        {
            return "[" + Number(v.X) + ", " + Number(v.Y) + ", " + Number(v.Z) + "]";
        }

        private static string Hex(Rgb colour)
        {
            return "#" + ToByte(colour.R).ToString("x2") + ToByte(colour.G).ToString("x2") +
                   ToByte(colour.B).ToString("x2");
        }

        private static int ToByte(double value)
        {
            var v = (int)Math.Round(value * 255.0);
            return v < 0 ? 0 : (v > 255 ? 255 : v);
        }

        private static string Escape(string text)
        {
            return (text ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        /// <summary>
        /// Bold, wide letter widths in em units, close to Arial Black. The renderer stretches
        /// the drawn glyphs to the same box, so the picture matches the block layout.
        /// </summary>
        private sealed class BlockMeasure : IWordMeasure
        {
            private const double CapEm = 0.72;
            private readonly double _wordHeight;

            public BlockMeasure(double wordHeight)
            {
                _wordHeight = wordHeight;
            }

            private static readonly Dictionary<char, double> Widths = new Dictionary<char, double>
            {
                { 'a', 0.60 }, { 'b', 0.64 }, { 'c', 0.57 }, { 'd', 0.64 }, { 'e', 0.58 }, { 'f', 0.41 },
                { 'g', 0.63 }, { 'h', 0.64 }, { 'i', 0.31 }, { 'j', 0.34 }, { 'k', 0.62 }, { 'l', 0.31 },
                { 'm', 0.95 }, { 'n', 0.64 }, { 'o', 0.62 }, { 'p', 0.64 }, { 'q', 0.64 }, { 'r', 0.45 },
                { 's', 0.55 }, { 't', 0.42 }, { 'u', 0.63 }, { 'v', 0.59 }, { 'w', 0.88 }, { 'x', 0.58 },
                { 'y', 0.59 }, { 'z', 0.53 }, { ' ', 0.30 }, { '\'', 0.24 }, { ',', 0.30 }, { '.', 0.28 },
                { '!', 0.36 }, { '?', 0.55 }, { '-', 0.42 }, { '&', 0.75 }
            };

            public double Measure(string word)
            {
                if (string.IsNullOrEmpty(word))
                {
                    return 0.0;
                }

                var em = 0.0;
                for (var i = 0; i < word.Length; i++)
                {
                    var ch = char.ToLowerInvariant(word[i]);
                    double width;
                    if (!Widths.TryGetValue(ch, out width))
                    {
                        width = 0.60;
                    }

                    em += width;
                }

                return em * _wordHeight / CapEm;
            }

            public double SpaceWidth
            {
                get { return 0.30 * _wordHeight / CapEm; }
            }
        }
    }
}
