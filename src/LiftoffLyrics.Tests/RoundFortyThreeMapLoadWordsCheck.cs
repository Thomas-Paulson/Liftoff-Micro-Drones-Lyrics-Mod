using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.70 round 43: words placed while a map is loading or just after a map change.
    /// The world word steps did not check the game's loading state, so while a map loaded
    /// a due word could still be placed against the old map's surfaces or in front of the
    /// loading screen; with no new surface in the scan, the near-player air fallback still
    /// gives a valid floating word. The painter, gate words, next-line preview and
    /// prediction ghost now wait for the loaded map, and the scene reset at the end of the
    /// load still clears every old-map word so the first words start near the player.
    /// </summary>
    internal static class RoundFortyThreeMapLoadWordsCheck
    {
        public static void Run()
        {
            Program.Section("round 43 words during a map load and map change (1.161.70)");
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var watch = Norm(Read("src", "LiftoffLyrics.Core", "SceneLifecycle.cs"));

            var stepPaint = Between(runtime, "private void StepPaint()", "private void StepCanvasWords()");
            var paintGate = Line(stepPaint, "_painter.Enabled =");
            Program.Check(paintGate.Length > 0 && paintGate.Contains("!GameIsLoading()"),
                "the wall painter is held off while the game loads a map (gate: " + paintGate + ")");

            var stepGates = Between(runtime, "private void StepGates()", "private void StepReport()");
            var gateGate = Line(stepGates, "var on =");
            var stepPreview = Between(runtime, "private void StepNextLinePreview()", "private void StepPrediction()");
            var previewGate = Line(stepPreview, "var allowed =");
            var stepPrediction = Between(runtime, "private void StepPrediction()", "private static string CurrentSceneName()");
            var predictionGate = Line(stepPrediction, "var painterOn =");
            Program.Check(gateGate.Contains("!GameIsLoading()") &&
                          previewGate.Contains("!GameIsLoading()") &&
                          predictionGate.Contains("!GameIsLoading()"),
                "gate words, the next-line preview and the prediction ghost are held off while the game loads a map");

            // The reason for the hold: when the new map's surfaces are not there yet, the
            // scan finds no wall, and the near-player air fallback still gives a valid
            // floating word. Without the hold that word goes up in the loading world.
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FixedWidthMeasure(0.20, 0.10);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0), Vec3.Up, 60.0,
                16.0 / 9.0);
            var empty = new FakeSurfaceRoom();
            var query = new WordQuery
            {
                Word = "Hello",
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                PlacedWords = new List<PlacedWordShape>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
            var search = new SurfaceSearch(settings);
            var hits = new List<SurfaceHitData>();
            search.Collect(view, empty, new List<Vec3>(), new LinePlacement(), rules, 0, 1, 1.0, hits,
                null, 0.0, null, null, query);
            var air = FallbackPlacement.NearPlayer(view, "Hello", measure, settings.WordHeight,
                settings.LineSpacing, 0, "loading map", new List<ScreenBox>(), new List<PlacedWordShape>(),
                empty);
            Program.Check(hits.Count == 0 && search.LastReason == "no wall in reach" &&
                          air.WordValid && air.Fallback,
                "an empty map scan finds no wall and the near-player fallback still gives a floating air word (hits " +
                hits.Count + ", reason '" + search.LastReason + "', fallback valid " + air.WordValid + ")");

            // The reset at the end of the load, the loading poll and the clear on a held
            // painter stay in place.
            var updateHead = Between(painter, "private void UpdateCore(", "_frameCamera = cam;");
            Program.Check(runtime.Contains("_sceneWatch.Observe(handle, SceneCount(), GameIsLoading())") &&
                          watch.Contains("if (loading || handle < 0)") &&
                          Between(runtime, "private void ResetForSceneChange(string reason, int sceneHandle)",
                              "private static int CurrentSceneHandle()")
                              .Contains("_painter.ResetForSceneChange(sceneHandle)") &&
                          runtime.Contains("_midair.ResetForSceneChange()") &&
                          runtime.Contains("_nextLinePreview.Clear(\"map changed\")") &&
                          updateHead.Contains("if (!Enabled || cam == null)") &&
                          updateHead.Contains("Clear();"),
                "the scene watch still ignores the loading state, the scene reset still clears the painter, gates and preview after the load, and a held painter clears its old-map words");
        }

        private static ScanSettings BuildSettings()
        {
            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = preset.MaxDistance;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = preset.MaxBlockWidth;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = preset.RowHeight;
            settings.WordHeight = preset.WordHeight;
            settings.LineSpacing = preset.RowHeight / preset.WordHeight;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 12;
            return settings;
        }

        private static PlacementRules BuildRules(ScanSettings settings)
        {
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            rules.MinClear = 1.0;
            return rules;
        }

        private static string Line(string text, string start)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var end = text.IndexOf('\n', at);
            return end < 0 ? text.Substring(at) : text.Substring(at, end - at);
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
