using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.45: offline checks for named effects, the per-song .emph.json/.emph.txt
    /// files, safe fallback, AI validation and the app/plugin wiring. No network is used.
    /// </summary>
    internal static class EmphasisFileCheck
    {
        public static void Run()
        {
            Program.Section("emphasis files (1.156.45): effects, export, validation and fallback");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics emphasis file checks 1.156.45");
            var root = TempFolder("emph35");

            CheckNames();
            CheckEffectsAndWiring();
            CheckFileRoundTrip(root, report);
            CheckBadEntriesFallBack(root, report);
            CheckWrongAndMissingFiles(root);
            CheckAiValidation(root, report);
            CheckAiPromptAndSafety(root);
            CheckBadEntriesExtended(root);
            CheckWordTargeting(root);
            CheckNoMovementAndSizeSwell();
            CheckFrameCostNoAllocations(root);
            CheckExportParityAndZeroMarks(root);
            CheckKeyAndAiDoublePress(root);
            CheckLongSongAndLargeLine(root);
            CheckSpecialNamesAndReload(root);
            CheckCacheAndTitleSafety(root);
            if (string.Equals(Environment.GetEnvironmentVariable("LiftoffLyricsRealEmphasis"), "1",
                    StringComparison.Ordinal))
            {
                RunReal(report);
            }

            Directory.CreateDirectory("testout");
            var path = Path.Combine("testout", "emphasis-file.txt");
            File.WriteAllText(path, report.ToString());
            Program.Note("wrote testout/emphasis-file.txt");
        }

        private static void CheckNames()
        {
            Program.Check(EmphasisEffects.Names.Length == 10 &&
                          EmphasisEffects.Names[0] == "accent" &&
                          EmphasisEffects.Names[1] == "strong" &&
                          EmphasisEffects.Names[2] == "glow" &&
                          EmphasisEffects.Names[3] == "dim" &&
                          EmphasisEffects.Names[4] == "colour" &&
                          EmphasisEffects.Names[5] == "pulse" &&
                          EmphasisEffects.Names[6] == "flicker" &&
                          EmphasisEffects.Names[7] == "bright_tube" &&
                          EmphasisEffects.Names[8] == "outline" &&
                          EmphasisEffects.Names[9] == "size_swell",
                "the named effect set has all 10 names: accent, strong, glow, dim, colour, pulse, flicker, bright_tube, outline, size_swell");
            var all = true;
            for (var i = 0; i < EmphasisEffects.Names.Length; i++)
            {
                var expected = (EmphasisFx)(i + 1);
                EmphasisFx one;
                all &= EmphasisEffects.TryParse(EmphasisEffects.Names[i], out one) && one == expected;
                all &= EmphasisEffects.Name(expected) == EmphasisEffects.Names[i];
            }

            EmphasisFx bad;
            all &= !EmphasisEffects.TryParse("shake", out bad) && bad == EmphasisFx.None;
            all &= !EmphasisEffects.TryParse("", out bad);
            all &= !EmphasisEffects.TryParse("Glow", out bad) &&
                   !EmphasisEffects.TryParse("GLOW", out bad) &&
                   !EmphasisEffects.TryParse("bright tube", out bad) &&
                   !EmphasisEffects.TryParse(" glow ", out bad) &&
                   !EmphasisEffects.TryParse("color", out bad);
            Program.Check(all, "every exact effect name parses and writes back; different case, spaces and unknown names are rejected");
            Program.Check(EmphasisEffects.IsGlueWord("the") && EmphasisEffects.IsGlueWord("And") &&
                          EmphasisEffects.IsGlueWord("to") && !EmphasisEffects.IsGlueWord("golden") &&
                          !EmphasisEffects.IsGlueWord("creep") && !EmphasisEffects.IsGlueWord("feel") &&
                          EmphasisEffects.SongCapFor(100) == 5 && EmphasisEffects.SongCapFor(20) == 1 &&
                          EmphasisEffects.SongCapFor(8) == 1,
                "glue words are blocked and the AI cap is about 5% of the song's words");
            Program.Check(EmphasisEffect.HueHex(0) != EmphasisEffect.HueHex(120) &&
                          EmphasisEffect.HueHex(120) != EmphasisEffect.HueHex(240) &&
                          EmphasisEffect.SizeSwellScale > 1.0 && EmphasisEffect.FileStrongScale > 1.0 &&
                          EmphasisEffect.FxGain(EmphasisFx.Flicker, 0.0) > 0 &&
                          EmphasisEffect.FxGain(EmphasisFx.Flicker, 1.0) == 0 &&
                          EmphasisEffect.FxDim(EmphasisFx.Dim, 1.0) > 0.9 &&
                          EmphasisEffect.FxOutline(EmphasisFx.Outline, 1.0) > 0.9 &&
                          EmphasisEffect.FxGlow(EmphasisFx.Glow, 1.0) > 0.9 &&
                          EmphasisEffect.FxColourMix(EmphasisFx.Colour, 1.0) > 0.5,
                "colour hue, size swell, dim, outline, glow, flicker and colour mix have distinct real values");
        }

        private static void CheckEffectsAndWiring()
        {
            var paint = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var neon = Read("src", "LiftoffLyrics", "NeonSign.cs");
            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var appProject = Read("app", "LiftoffLyricsControl", "LiftoffLyricsControl.csproj");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var library = Read("src", "LiftoffLyrics.Core", "LyricLibrary.cs");
            var gitignore = Read(".gitignore");
            var plugin = Read("src", "LiftoffLyrics", "LyricRuntime.cs") + Read("src", "LiftoffLyrics", "Plugin.cs");
            Program.Check(paint.Contains("_emphasis.Fx != EmphasisFx.None") &&
                          paint.Contains("SetEmphasisFx(fxWhite, _emphasisShown, fxGain, fxDim, fxGlow, fxOutline,") &&
                          paint.Contains("EmphasisEffect.SwellAt(_emphasis.Kind") &&
                          paint.Contains("_sign.SetEmphasis(white, _emphasisShown, gain, markBloom)"),
                "PaintPatch keeps the old accent/strong path and adds the named effect path through the same signs");
            Program.Check(neon.Contains("_emphasisDim") && neon.Contains("_emphasisGlow") &&
                          neon.Contains("_emphasisOutline") && neon.Contains("_emphasisColourMix") &&
                          neon.Contains("SetEmphasisFx(") &&
                          !neon.Substring(neon.IndexOf("public void SetEmphasis(", StringComparison.Ordinal),
                                  Math.Min(3200, neon.Length - neon.IndexOf("public void SetEmphasis(", StringComparison.Ordinal)))
                              .Contains("RebuildLodMesh"),
                "NeonSign changes only existing materials for emphasis and never rebuilds a mesh");
            Program.Check(settings.Contains("config.Bind(style, \"AI emphasis (uses Groq)\", false") &&
                          form.Contains("AI emphasis (uses Groq) (default off)") &&
                          form.Contains("Make AI marks") &&
                          appProject.Contains("EmphasisAi.cs") &&
                          appProject.Contains("EmphasisEffects.cs") &&
                          appProject.Contains("SimpleJson.cs"),
                "AI emphasis is off by default and the companion app has the Make AI marks action");
            Program.Check(library.Contains("EmphasisFile.LoadForTrack(track, path)") &&
                          runtime.Contains("EmphasisFile.LoadForTrack(cached, set.Path)") &&
                          runtime.Contains("status.LyricPath") &&
                          runtime.Contains("case ControlSettings.AiEmphasisKey:") &&
                          !plugin.Contains("EmphasisAi\"") && !plugin.Contains("HttpWebRequest") &&
                          !plugin.Contains("api.groq.com"),
                "the mod loads the emphasis file at song start and the plugin code never calls the network");
            Program.Check(gitignore.Contains("*.key") && gitignore.Contains("groq.key"),
                ".gitignore blocks *.key and groq.key so no API key can enter the repo");
        }

        private static void CheckFileRoundTrip(string root, StringBuilder report)
        {
            var lyricPath = Path.Combine(root, "Example - Song.lrc");
            var track = SampleTrack(lyricPath);
            var entries = new List<EmphasisEntry>
            {
                Entry(track, 0, 2, EmphasisFx.Glow, "main hook word", 0),
                Entry(track, 1, 1, EmphasisFx.Colour, "bright colour hook", 210),
                Entry(track, 2, 0, EmphasisFx.BrightTube, "loud bright tube", 0),
                Entry(track, 3, 1, EmphasisFx.SizeSwell, "sung long and big", 0),
                Entry(track, 4, 2, EmphasisFx.Pulse, "beat pulse", 0),
                Entry(track, 5, 1, EmphasisFx.Flicker, "nervous flicker", 0),
                Entry(track, 6, 2, EmphasisFx.Outline, "dark outline", 0),
                Entry(track, 7, 1, EmphasisFx.Dim, "quiet answer", 0),
                Entry(track, 8, 2, EmphasisFx.Strong, "strong shout", 0)
            };
            string error;
            var wrote = EmphasisFile.WriteFiles(lyricPath, "Example - Song", "Example", "Song", "test", "", entries, out error);
            Program.Check(wrote && File.Exists(EmphasisFile.JsonPathFor(lyricPath)) &&
                          File.Exists(EmphasisFile.TxtPathFor(lyricPath)),
                "WriteFiles writes the .emph.json and .emph.txt next to the lyrics");
            var json = File.ReadAllText(EmphasisFile.JsonPathFor(lyricPath));
            var txt = File.ReadAllText(EmphasisFile.TxtPathFor(lyricPath));
            Program.Check(json.Contains("\"version\": 1") && json.Contains("\"effects\"") &&
                          json.Contains("\"effect\": \"glow\"") && json.Contains("\"hue\": 210") &&
                          json.Contains("\"reason\": \"main hook word\"") && json.Contains("\"time\":"),
                "the JSON file lists line, word, time, effect and reason for every marked word");
            Program.Check(txt.Contains("Liftoff Lyrics emphasis marks - Example - Song") &&
                          txt.Contains("line word") && txt.Contains("glow") && txt.Contains("bright_tube") &&
                          txt.Contains("210") && txt.Contains("main hook word") &&
                          txt.Split('\n').Length == 13,
                "the text file has a header and one readable line per marked word (9 entries -> 13 lines with header/footer)");

            var read = EmphasisFile.LoadForTrack(track, lyricPath);
            var plan = track.Emphasis;
            Program.Check(read.Found && read.Valid && read.Rejected == 0 && read.Entries.Count == 9 &&
                          plan.At(0, 2).Fx == EmphasisFx.Glow && plan.At(0, 2).IsEmphasised &&
                          plan.At(1, 1).Fx == EmphasisFx.Colour && plan.At(1, 1).ColourHex == EmphasisEffect.HueHex(210) &&
                          plan.At(8, 2).Fx == EmphasisFx.Strong && Math.Abs(plan.At(3, 1).HeightScale - EmphasisEffect.SizeSwellScale) < 1e-9 &&
                          plan.Source == "file",
                "the mod loads the file, applies every named effect and uses the size swell height before placement");

            report.AppendLine("Example - Song file plan, effect per word:");
            report.Append(EmphasisFile.DescribePlan(track, plan));
            foreach (var line in EmphasisFile.DescribePlan(track, plan).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Program.Note("file  " + line);
            }
        }

        private static void CheckBadEntriesFallBack(string root, StringBuilder report)
        {
            var lyricPath = Path.Combine(root, "Bad - Entries.lrc");
            var track = SampleTrack(lyricPath);
            var rules = Emphasis.Analyse(track);
            var json = "{\n  \"version\": 1,\n  \"source\": \"test\",\n  \"effects\": [\n" +
                       "    {\"line\": 0, \"word\": 2, \"time\": 1.20, \"text\": \"texture\", \"effect\": \"glow\", \"reason\": \"good entry\", \"hue\": 0},\n" +
                       "    {\"line\": 99, \"word\": 0, \"time\": 0.0, \"text\": \"x\", \"effect\": \"glow\", \"reason\": \"bad line\", \"hue\": 0},\n" +
                       "    {\"line\": 1, \"word\": 999, \"time\": 0.0, \"text\": \"x\", \"effect\": \"glow\", \"reason\": \"bad word\", \"hue\": 0},\n" +
                       "    {\"line\": 2, \"word\": 0, \"time\": 0.0, \"text\": \"Throughout\", \"effect\": \"shake\", \"reason\": \"bad effect\", \"hue\": 0},\n" +
                       "    {\"line\": 3, \"word\": 1, \"time\": 0.0, \"text\": \"a\", \"effect\": \"glow\", \"reason\": \"\", \"hue\": 0},\n" +
                       "    {\"line\": 4, \"word\": 0, \"time\": 999.0, \"text\": \"Every\", \"effect\": \"glow\", \"reason\": \"bad time\", \"hue\": 0},\n" +
                       "    {\"line\": 5, \"word\": 1, \"time\": 0.0, \"text\": \"her\", \"effect\": \"glow\", \"reason\": \"bad hue\", \"hue\": 999},\n" +
                       "    {\"line\": 6, \"word\": 1, \"time\": 0.0, \"text\": \"distant\", \"effect\": \"glow\", \"reason\": \"first on line 6\", \"hue\": 0},\n" +
                       "    {\"line\": 6, \"word\": 0, \"time\": 0.0, \"text\": \"To\", \"effect\": \"pulse\", \"reason\": \"second on same line\", \"hue\": 0},\n" +
                       "    {\"line\": 7, \"word\": 0, \"time\": 0.0, \"text\": \"x\", \"reason\": \"missing effect\", \"hue\": 0}\n" +
                       "  ]\n}\n";
            File.WriteAllText(EmphasisFile.JsonPathFor(lyricPath), json);
            var read = EmphasisFile.LoadForTrack(track, lyricPath);
            var plan = track.Emphasis;
            Program.Check(read.Found && read.Valid && read.Rejected == 8 && read.Entries.Count == 2 &&
                          plan.At(0, 2).Fx == EmphasisFx.Glow && plan.At(6, 1).Fx == EmphasisFx.Glow &&
                          plan.At(6, 0).Fx == EmphasisFx.None &&
                          plan.At(2, 0).Fx == rules.At(2, 0).Fx &&
                          plan.At(2, 0).Tier == rules.At(2, 0).Tier &&
                          plan.At(7, 0).Fx == rules.At(7, 0).Fx &&
                          plan.At(7, 0).Tier == rules.At(7, 0).Tier &&
                          read.Message.Contains("bad entries skipped"),
                "a file with an unknown effect name and an entry with no effect name skips both safely, keeps the valid entries and leaves rule-based marks at the bad words");
            report.AppendLine("Bad - Entries file plan with fallback:");
            report.Append(EmphasisFile.DescribePlan(track, plan));
            foreach (var line in EmphasisFile.DescribePlan(track, plan).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Program.Note("fallback  " + line);
            }

            // The same sample with no file shows what the rule-based pass picks, word by word.
            var ruleTrack = SampleTrack(Path.Combine(root, "Rules - Only.lrc"));
            Program.Check(ruleTrack.Emphasis.Source == "rules",
                "a song with no emphasis file keeps the existing rule-based plan");
            report.AppendLine("Rules - Only rule-based plan, effect per word:");
            report.Append(EmphasisFile.DescribePlan(ruleTrack, ruleTrack.Emphasis));
            foreach (var line in EmphasisFile.DescribePlan(ruleTrack, ruleTrack.Emphasis).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Program.Note("rules  " + line);
            }
        }

        private static void CheckWrongAndMissingFiles(string root)
        {
            var missingPath = Path.Combine(root, "Missing - Song.lrc");
            var track = SampleTrack(missingPath);
            var before = track.Emphasis;
            var missing = EmphasisFile.LoadForTrack(track, missingPath);
            Program.Check(!missing.Found && !missing.Valid && ReferenceEquals(track.Emphasis, before),
                "a missing emphasis file changes nothing and the song keeps rule-based emphasis");

            var wrongPath = Path.Combine(root, "Wrong - Json.lrc");
            var wrongTrack = SampleTrack(wrongPath);
            File.WriteAllText(EmphasisFile.JsonPathFor(wrongPath), "{not valid json");
            var wrong = EmphasisFile.LoadForTrack(wrongTrack, wrongPath);
            Program.Check(wrong.Found && !wrong.Valid && wrong.Message.Contains("not valid JSON") &&
                          wrongTrack.Emphasis.At(0, 2).Fx == EmphasisFx.None,
                "wrong JSON falls back to the rule-based plan with one plain message");

            var versionPath = Path.Combine(root, "Wrong - Version.lrc");
            var versionTrack = SampleTrack(versionPath);
            File.WriteAllText(EmphasisFile.JsonPathFor(versionPath),
                "{\"version\": 99, \"effects\": [{\"line\": 0, \"word\": 0, \"time\": 0, \"effect\": \"glow\", \"reason\": \"x\", \"hue\": 0}]}");
            var version = EmphasisFile.LoadForTrack(versionTrack, versionPath);
            Program.Check(version.Found && !version.Valid && version.Message.Contains("unknown version") &&
                          versionTrack.Emphasis.At(0, 0).Fx == EmphasisFx.None,
                "an unknown file version is rejected and the song still loads with rule-based emphasis");

            var emptyPath = Path.Combine(root, "Empty - List.lrc");
            var emptyTrack = SampleTrack(emptyPath);
            File.WriteAllText(EmphasisFile.JsonPathFor(emptyPath), "{\"version\": 1, \"effects\": []}");
            var empty = EmphasisFile.LoadForTrack(emptyTrack, emptyPath);
            Program.Check(empty.Found && !empty.Valid && empty.Message.Contains("no entries") &&
                          emptyTrack.Emphasis.At(0, 2).Fx == EmphasisFx.None,
                "an empty effects list falls back to the rule-based plan");
        }

        private static void CheckAiValidation(string root, StringBuilder report)
        {
            var lyricPath = Path.Combine(root, "Ai - Song.lrc");
            var lrc = SampleLrc();
            var source = EmphasisAi.ParseSource(lyricPath, lrc);
            Program.Check(source.TotalWords == 200 && source.Lines.Count == 10 && source.Lines[0].Words[0] == "Golden",
                "the app lyric reader keeps all words and enhanced-LRC word times in numbered order");
            var content = "{\"marks\":[" +
                          "{\"line\":0,\"word\":2,\"time\":1.20,\"effect\":\"glow\",\"reason\":\"hook word\",\"hue\":0}," +
                          "{\"line\":99,\"word\":0,\"time\":0,\"effect\":\"glow\",\"reason\":\"bad line\",\"hue\":0}," +
                          "{\"line\":1,\"word\":99,\"time\":0,\"effect\":\"glow\",\"reason\":\"bad word\",\"hue\":0}," +
                          "{\"line\":2,\"word\":0,\"time\":0,\"effect\":\"shake\",\"reason\":\"bad effect\",\"hue\":0}," +
                          "{\"line\":3,\"word\":1,\"time\":0,\"effect\":\"glow\",\"reason\":\"glue word\",\"hue\":0}," +
                          "{\"line\":4,\"word\":1,\"time\":0,\"effect\":\"colour\",\"reason\":\"hue bad\",\"hue\":999}," +
                          "{\"line\":5,\"word\":1,\"time\":999,\"effect\":\"glow\",\"reason\":\"time bad\",\"hue\":0}," +
                          "{\"line\":6,\"word\":1,\"time\":0,\"effect\":\"pulse\",\"reason\":\"first line mark\",\"hue\":0}," +
                          "{\"line\":6,\"word\":2,\"time\":0,\"effect\":\"strong\",\"reason\":\"second same line\",\"hue\":0}," +
                          "{\"line\":7,\"word\":2,\"time\":0,\"effect\":\"colour\",\"reason\":\"real hook\",\"hue\":210}" +
                          "]}";
            List<EmphasisEntry> entries;
            int rejected;
            string problem;
            var ok = EmphasisAi.ValidateMarks(source, content, out entries, out rejected, out problem);
            Program.Check(ok && entries.Count == 3 && rejected == 7 &&
                          entries[0].Line == 0 && entries[0].Word == 2 && entries[0].Fx == EmphasisFx.Glow &&
                          entries[1].Line == 6 && entries[1].Fx == EmphasisFx.Pulse &&
                          entries[2].Line == 7 && entries[2].Fx == EmphasisFx.Colour && entries[2].Hue == 210 &&
                          Math.Abs(entries[0].Time - source.Lines[0].Times[2]) < 1e-9,
                "AI validation accepts 3 good marks and rejects 7 bad ones: range, effect, glue, hue, time and one mark per line");

            var noMarks = EmphasisAi.ValidateMarks(source, "{\"marks\": []}", out entries, out rejected, out problem);
            Program.Check(!noMarks && entries.Count == 0 && problem.Contains("rule-based emphasis is used"),
                "an empty AI reply fails with one plain fallback line");
            var missingEffect = EmphasisAi.ValidateMarks(source,
                "{\"marks\":[{\"line\":0,\"word\":2,\"time\":1.20,\"reason\":\"missing effect\",\"hue\":0}]}",
                out entries, out rejected, out problem);
            Program.Check(!missingEffect && entries.Count == 0 && rejected == 1 &&
                          problem.Contains("rule-based emphasis is used"),
                "an AI mark with no effect name is rejected and rule-based emphasis is used");
            var badJson = EmphasisAi.ValidateMarks(source, "not json", out entries, out rejected, out problem);
            Program.Check(!badJson && problem.Contains("not valid JSON"),
                "a broken AI reply fails safely with one plain line");
            var fenced = "```json\n" + content + "\n```";
            Program.Check(EmphasisAi.ValidateMarks(source, fenced, out entries, out rejected, out problem) &&
                          entries.Count == 3,
                "a fenced JSON reply is still read and validated");

            // Write and reload the AI output to prove the app's export is accepted by the mod.
            File.WriteAllText(lyricPath, lrc);
            var jsonPath = lyricPath.Substring(0, lyricPath.Length - 4) + ".emph.json";
            var sb = new StringBuilder();
            sb.Append("{\"version\": 1, \"source\": \"ai\", \"model\": \"openai/gpt-oss-20b\", \"effects\": [");
            for (var i = 0; i < entries.Count; i++)
            {
                if (i > 0) sb.Append(',');
                var e = entries[i];
                sb.Append("{\"line\": ").Append(e.Line).Append(", \"word\": ").Append(e.Word)
                    .Append(", \"time\": ").Append(e.Time.ToString("0.###", CultureInfo.InvariantCulture))
                    .Append(", \"text\": ").Append(SimpleJson.Escape(e.Text))
                    .Append(", \"effect\": ").Append(SimpleJson.Escape(e.Effect))
                    .Append(", \"reason\": ").Append(SimpleJson.Escape(e.Reason))
                    .Append(", \"hue\": ").Append(e.Hue).Append('}');
            }
            sb.Append("]}");
            File.WriteAllText(jsonPath, sb.ToString());
            var track = LyricFormat.Parse(lrc, lyricPath, 3.0).Finish();
            var read = EmphasisFile.LoadForTrack(track, lyricPath);
            Program.Check(read.Found && read.Valid && read.Source == "ai" && read.Entries.Count == 3 &&
                          track.Emphasis.At(0, 2).Fx == EmphasisFx.Glow &&
                          track.Emphasis.At(7, 2).Fx == EmphasisFx.Colour && track.Emphasis.Source == "file",
                "the exported AI JSON loads back into the mod as the song emphasis plan");
            report.AppendLine("Ai - Song AI plan, effect per word:");
            report.Append(EmphasisFile.DescribePlan(track, track.Emphasis));
        }

        private static void CheckAiPromptAndSafety(string root)
        {
            var source = EmphasisAi.ParseSource("Artist - Song.lrc", SampleLrc());
            var prompt = EmphasisAi.BuildPrompt(source);
            var body = EmphasisAi.BuildRequestBody(source);
            Program.Check(prompt.Contains("whole song") && prompt.Contains("main repeated hook") &&
                          prompt.Contains("glue") && prompt.Contains("one mark per line") &&
                          prompt.Contains("5%") && prompt.Contains("glow, colour and strong") &&
                          prompt.Contains("accent, strong, glow, dim, colour, pulse, flicker, bright_tube, outline, size_swell"),
                "the prompt asks for whole-song marks, every hook, no glue words, one per line, 5% cap and the full effect set");
            Program.Check(body.Contains("\"model\":\"openai/gpt-oss-20b\"") &&
                          body.Contains("\"type\":\"json_schema\"") && body.Contains("\"strict\":true") &&
                          body.Contains("\"effect\"") && body.Contains("\"additionalProperties\":false"),
                "the Groq request uses openai/gpt-oss-20b with a strict JSON schema");
            var ai = Read("src", "LiftoffLyrics.Core", "EmphasisAi.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var saveAt = ai.IndexOf("public static bool SaveKey(string key, out string error)", StringComparison.Ordinal);
            var writeAt = ai.IndexOf("File.WriteAllText", StringComparison.Ordinal);
            var writeCount = writeAt < 0 ? 0 : ai.Split(new[] { "File.WriteAllText" }, StringSplitOptions.None).Length - 1;
            Program.Check(ai.Contains("Environment.GetEnvironmentVariable(\"APPDATA\")") &&
                          ai.Contains("KeyFolderName = \"LiftoffLyrics\"") &&
                          ai.Contains("KeyFileName = \"groq.key\"") &&
                          !ai.Contains("EnvironmentKeyName") && !ai.Contains("Groq_Key") &&
                          !ai.Contains("ApiKey =") &&
                          saveAt >= 0 && writeAt > saveAt && writeCount == 1 &&
                          ai.Contains("File.WriteAllText(temp, clean + \"\\n\", new UTF8Encoding(false));") &&
                          !ai.Contains("Log(") &&
                          form.Contains("EmphasisAi.MakeMarksFromFile(_lastStatus.LyricPath, out message)") &&
                          form.Contains("EmphasisAi.SaveKey(key, out error)"),
                "key lookup reads only %APPDATA%\\LiftoffLyrics\\groq.key, and the app saves a key only to that file (never in the repo or a log)");
            // No cache file may hold a key; cache is the per-song .emph.json itself.
            Program.Check(ai.Contains("IsCachedAiFile(jsonPath)") && ai.Contains("no new call") &&
                          ai.Contains("EmphasisExport.BuildJson") &&
                          ai.Contains("\"ai\", Model"),
                "one Groq call is made per new song and an existing AI file is reused from cache");
        }

        /// <summary>
        /// Optional real run: three word-timed lyric files in testout/real-1.156.45 call
        /// Groq through the same client the companion app uses. Enabled only when
        /// LiftoffLyricsRealEmphasis=1, so the normal offline suite never touches the network.
        /// </summary>
        private static void CheckBadEntriesExtended(string root)
        {
            var lyricPath = Path.Combine(root, "Bad - Extended.lrc");
            var track = SampleTrack(lyricPath);
            var rules = Emphasis.Analyse(track);
            var json = "{\n  \"version\": 1,\n  \"source\": \"test\",\n  \"effects\": [\n" +
                       "    {\"line\": 0, \"word\": 2, \"time\": 2.40, \"text\": \"texture\", \"effect\": \"glow\", \"reason\": \"good\", \"hue\": 0},\n" +
                       "    {\"line\": 1, \"word\": 1, \"time\": 31.20, \"text\": \"me\", \"effect\": \"glow\", \"reason\": \"first word\", \"hue\": 0},\n" +
                       "    {\"line\": 1, \"word\": 1, \"time\": 31.20, \"text\": \"me\", \"effect\": \"pulse\", \"reason\": \"duplicate word\", \"hue\": 0},\n" +
                       "    {\"line\": 2, \"word\": 0, \"time\": 60.00, \"text\": \"wrong\", \"effect\": \"glow\", \"reason\": \"text mismatch\", \"hue\": 0},\n" +
                       "    {\"line\": 3, \"word\": 1, \"time\": 91.20, \"text\": \"a\", \"effect\": \"Glow\", \"reason\": \"upper case effect\", \"hue\": 0},\n" +
                       "    {\"line\": 4, \"word\": 2, \"time\": 122.40, \"text\": \"just\", \"effect\": \"bright tube\", \"reason\": \"space in effect\", \"hue\": 0},\n" +
                       "    {\"line\": 5, \"word\": 0, \"time\": 150.00, \"text\": \"On\", \"effect\": \"glow\", \"reason\": \"hue text\", \"hue\": \"red\"},\n" +
                       "    {\"line\": 6, \"word\": 1, \"time\": 181.20, \"text\": \"distant\", \"effect\": \"colour\", \"reason\": \"hue clamp\", \"hue\": 360},\n" +
                       "    {\"line\": 7, \"word\": 2, \"time\": 212.40, \"text\": \"frown\", \"effect\": \"colour\", \"reason\": \"real hue\", \"hue\": 210}\n" +
                       "  ]\n}\n";
            File.WriteAllText(EmphasisFile.JsonPathFor(lyricPath), json);
            var read = EmphasisFile.LoadForTrack(track, lyricPath);
            var plan = track.Emphasis;
            Program.Check(read.Found && read.Valid && read.Rejected == 5 && read.Entries.Count == 4 &&
                          plan.At(0, 2).Fx == EmphasisFx.Glow && plan.At(1, 1).Fx == EmphasisFx.Glow &&
                          plan.At(1, 1).Fx != EmphasisFx.Pulse &&
                          SameMark(plan.At(2, 0), rules.At(2, 0)) &&
                          SameMark(plan.At(3, 1), rules.At(3, 1)) &&
                          SameMark(plan.At(4, 2), rules.At(4, 2)) &&
                          SameMark(plan.At(5, 0), rules.At(5, 0)) &&
                          plan.At(6, 1).Fx == EmphasisFx.Colour && plan.At(6, 1).Hue == 0 &&
                          plan.At(7, 2).Fx == EmphasisFx.Colour && plan.At(7, 2).Hue == 210,
                "duplicate word, text mismatch, effect case/space, hue text and out-of-range entries are skipped with rule fallback; hue 360 clamps to 0");

            // An empty file falls back to rules and keeps the song alive.
            var emptyPath = Path.Combine(root, "Empty - File.lrc");
            var emptyTrack = SampleTrack(emptyPath);
            File.WriteAllText(EmphasisFile.JsonPathFor(emptyPath), string.Empty);
            var emptyRead = EmphasisFile.LoadForTrack(emptyTrack, emptyPath);
            Program.Check(emptyRead.Found && !emptyRead.Valid &&
                          emptyRead.Message.Contains("could not be read") &&
                          emptyTrack.Emphasis != null && emptyTrack.Emphasis.Source == "rules" &&
                          SameMark(emptyTrack.Emphasis.At(0, 2), rules.At(0, 2)),
                "an empty emphasis file falls back to the rule-based plan and the song still loads");

            // Wrong JSON types and a null track or path must never throw or stall.
            var weirdPath = Path.Combine(root, "Weird - Types.lrc");
            var weirdTrack = SampleTrack(weirdPath);
            File.WriteAllText(EmphasisFile.JsonPathFor(weirdPath),
                "{\"version\":1,\"effects\":[{\"line\":\"0\",\"word\":0,\"text\":\"Golden\",\"effect\":\"glow\",\"reason\":\"x\",\"hue\":0},null,5,[]]}");
            var weird = EmphasisFile.LoadForTrack(weirdTrack, weirdPath);
            var nullTrack = EmphasisFile.LoadForTrack(null, weirdPath);
            var nullPath = EmphasisFile.LoadForTrack(weirdTrack, null);
            Program.Check(weird.Found && !weird.Valid && weird.Rejected == 4 &&
                          weirdTrack.Emphasis.Source == "rules" && nullTrack != null && nullPath != null &&
                          nullPath.Found == false,
                "wrong entry types, a null track and a null path never throw; the track falls back to rules");
        }

        private static bool SameMark(EmphasisMark a, EmphasisMark b)
        {
            return a.Tier == b.Tier && a.Kind == b.Kind && a.Fx == b.Fx && a.Hue == b.Hue &&
                   a.Score == b.Score;
        }

        private static void CheckWordTargeting(string root)
        {
            var lyricPath = Path.Combine(root, "Target - Word.lrc");
            var track = SampleTrack(lyricPath);
            var entries = new List<EmphasisEntry>
            {
                Entry(track, 0, 2, EmphasisFx.Glow, "line zero word two", 0),
                Entry(track, 1, 4, EmphasisFx.Colour, "line one word four", 120),
                Entry(track, 5, 1, EmphasisFx.Dim, "line five word one", 0),
                Entry(track, 9, 19, EmphasisFx.Pulse, "last word", 0)
            };
            string error;
            EmphasisFile.WriteFiles(lyricPath, "Target - Word", "Target", "Word", "test", "", entries, out error);
            var read = EmphasisFile.LoadForTrack(track, lyricPath);
            var plan = track.Emphasis;
            Program.Check(read.Valid &&
                          plan.At(0, 2).Fx == EmphasisFx.Glow && !plan.At(0, 1).IsEmphasised && !plan.At(0, 3).IsEmphasised &&
                          plan.At(1, 4).Fx == EmphasisFx.Colour && plan.At(1, 4).Hue == 120 && !plan.At(1, 3).IsEmphasised &&
                          plan.At(5, 1).Fx == EmphasisFx.Dim && !plan.At(5, 2).IsEmphasised &&
                          plan.At(9, 19).Fx == EmphasisFx.Pulse && !plan.At(9, 18).IsEmphasised &&
                          track.Lines[0].Words[2] == "texture" && track.Lines[9].Words[19] == "echo",
                "line and word indexes point at the intended word on word-timed lyrics and no neighbour word is marked");

            // Line-timed lyrics: the app spreads word times by syllable share, the mod uses
            // the line start. A valid mark for the intended word must still be accepted.
            var linePath = Path.Combine(root, "Target - Line.lrc");
            var lrc = "[00:10.00]Golden brown texture night echo\n" +
                      "[00:30.00]Lays me down here now\n" +
                      "[00:50.00]Golden brown again echo\n" +
                      "[01:10.00]Never a frown echo\n" +
                      "[01:30.00]Golden brown texture echo\n" +
                      "[01:50.00]Every time just echo\n" +
                      "[02:10.00]On her ship echo\n" +
                      "[02:30.00]Golden brown down echo\n" +
                      "[02:50.00]Through the ages echo\n" +
                      "[03:10.00]Golden brown end echo\n";
            File.WriteAllText(linePath, lrc);
            var lineTrack = LyricFormat.Parse(lrc, linePath, 3.0).Finish();
            var source = EmphasisAi.ParseSource(linePath, lrc);
            var mapsOk = source.Lines.Count == lineTrack.Lines.Count && source.Lines.Count == 10;
            for (var l = 0; l < source.Lines.Count && mapsOk; l++)
            {
                var words = source.Lines[l].Words;
                mapsOk &= words.Length == lineTrack.Lines[l].Words.Length;
                for (var w = 0; w < words.Length && mapsOk; w++)
                {
                    mapsOk &= words[w] == lineTrack.Lines[l].Words[w];
                }
            }

            var content = "{\"marks\":[" +
                          "{\"line\":0,\"word\":3,\"time\":" + source.Lines[0].Times[3].ToString("0.###", CultureInfo.InvariantCulture) + ",\"effect\":\"colour\",\"reason\":\"line timed hook\",\"hue\":200}," +
                          "{\"line\":1,\"word\":2,\"time\":" + source.Lines[1].Times[2].ToString("0.###", CultureInfo.InvariantCulture) + ",\"effect\":\"glow\",\"reason\":\"line timed word\",\"hue\":0}" +
                          "]}";
            List<EmphasisEntry> lineEntries;
            int rejected;
            string problem;
            var validated = EmphasisAi.ValidateMarks(source, content, out lineEntries, out rejected, out problem);
            EmphasisFile.WriteFiles(linePath, "Target - Line", "Target", "Line", "ai", "", lineEntries, out error);
            var fresh = LyricFormat.Parse(lrc, linePath, 3.0).Finish();
            var lineRead = EmphasisFile.LoadForTrack(fresh, linePath);
            var linePlan = fresh.Emphasis;
            Program.Check(mapsOk && validated && lineRead.Valid &&
                          linePlan.At(0, 3).Fx == EmphasisFx.Colour && linePlan.At(0, 3).Hue == 200 &&
                          linePlan.At(1, 2).Fx == EmphasisFx.Glow &&
                          !linePlan.At(0, 2).IsEmphasised && !linePlan.At(1, 1).IsEmphasised &&
                          fresh.Lines[0].Words[3] == "night" && fresh.Lines[1].Words[2] == "down",
                "line-timed lyrics keep the same line and word indexes in the app and the mod; copied word times are accepted and land on the intended word");

            // Multi-timestamp lines, offset metadata, marker groups and word tags align.
            var multiPath = Path.Combine(root, "Target - Multi.lrc");
            var multiLrc = "[offset:+500]\n" +
                           "[00:10.00][00:30.00]Golden <00:10.20>brown <00:10.40>texture\n" +
                           "[00:20.00](Chorus)\n" +
                           "[00:40.00]Never <00:40.30>a <00:40.50>frown\n";
            var multiTrack = LyricFormat.Parse(multiLrc, multiPath, 3.0).Finish();
            var multiSource = EmphasisAi.ParseSource(multiPath, multiLrc);
            var align = multiTrack.Lines.Count == 3 && multiSource.Lines.Count == multiTrack.Lines.Count;
            for (var l = 0; l < multiSource.Lines.Count && align; l++)
            {
                align &= Math.Abs(multiSource.Lines[l].Start - multiTrack.Lines[l].Start) < 1e-6;
                align &= multiSource.Lines[l].Words.Length == multiTrack.Lines[l].Words.Length;
                for (var w = 0; w < multiSource.Lines[l].Words.Length && align; w++)
                {
                    align &= multiSource.Lines[l].Words[w] == multiTrack.Lines[l].Words[w];
                    var mt = multiTrack.Lines[l].WordTimes;
                    if (mt != null && w < mt.Length)
                    {
                        align &= Math.Abs(multiSource.Lines[l].Times[w] - mt[w]) < 1e-6;
                    }
                }
            }

            Program.Check(align,
                "the app source matches the mod line and word indexes for multi-timestamp lines, offset, marker groups and word tags");
        }

        private static void CheckNoMovementAndSizeSwell()
        {
            var paint = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var neon = Read("src", "LiftoffLyrics", "NeonSign.cs");
            var update = Between(paint, "public void UpdateEmphasis(", "/// <summary>Make the word flat");
            var noMove = update.Length > 0 &&
                         !update.Contains("Position") && !update.Contains("Rotation") &&
                         !update.Contains("position") && !update.Contains("rotation") &&
                         !update.Contains("localScale") && !update.Contains("localPosition") &&
                         !update.Contains("transform") && !update.Contains("SetPose") &&
                         !update.Contains("CapHeight") && !update.Contains("Rebuild") &&
                         !update.Contains("new Mesh") && !update.Contains("new Material") &&
                         !update.Contains("RootScale =") &&
                         update.Contains("SetEmphasisFx(") &&
                         update.Contains("_sign.SetEmphasisGhost(_emphasisGhostShown);") &&
                         update.Contains("_sign.SetEmphasisPose(bulge);") &&
                         update.Contains("_brightSign.SetEmphasisPose(bulge);");
            Program.Check(noMove,
                "the per-frame effect path changes colour, alpha, ghost visibility and only the small centred 1.161.16 bulge on the existing signs; it never moves the word anchor, changes its placed size or rebuilds a mesh");

            Program.Check(paint.Contains("_textCentre = anchor;") &&
                          paint.Contains("_fullSignMinY = 0f;") &&
                          paint.Contains("_fullSignMaxY = CapHeight;") &&
                          paint.Contains("return _textCentre + _rotation * new Vector3(-_fullSignWidth * 0.5f + offsetX,") &&
                          paint.Contains("-(_fullSignMinY + _fullSignMaxY) * 0.5f, 0f);"),
                "SignOrigin centres the glyph on the word's own spot, so a taller size_swell glyph scales around that centre and does not shift the spot");

            var wholeStart = painter.IndexOf("private bool TryPlaceWholeWord", StringComparison.Ordinal);
            var wholeEnd = painter.IndexOf("private bool TryPlaceSplitWord", wholeStart, StringComparison.Ordinal);
            var whole = wholeStart >= 0 && wholeEnd > wholeStart
                ? painter.Substring(wholeStart, wholeEnd - wholeStart)
                : string.Empty;
            var heightAt = whole.IndexOf("var heightScale = (float)emphasis.HeightScale", StringComparison.Ordinal);
            var rowAt = whole.IndexOf("LetterRow.Place(layoutText", StringComparison.Ordinal);
            var updatePath = Between(paint, "public void UpdateEmphasis(", "/// <summary>Make the word flat");
            Program.Check(heightAt >= 0 && rowAt > heightAt &&
                          whole.Contains("cap *= heightScale") &&
                          !updatePath.Contains("localScale") && !updatePath.Contains("CapHeight") &&
                          !Between(neon, "public void SetEmphasisFx(", "public void SetViewDistance(").Contains("localScale"),
                "size_swell height is chosen before placement and measured in the fit box; nothing scales the word after placement");

            var track = SampleTrack(Path.Combine(Path.GetTempPath(), "LiftoffLyricsTests", "size-swell.lrc"));
            var entry = Entry(track, 0, 2, EmphasisFx.SizeSwell, "big word", 0);
            var mark = new EmphasisMark { Tier = EmphasisTier.Accent, Fx = EmphasisFx.SizeSwell, Hue = 0, Score = 1 };
            Program.Check(entry.Fx == EmphasisFx.SizeSwell &&
                          Math.Abs(mark.HeightScale - EmphasisEffect.SizeSwellScale) < 1e-9 &&
                          Math.Abs(EmphasisEffect.FxGain(EmphasisFx.SizeSwell, 1.0) - 0.12) < 1e-9 &&
                          EmphasisEffect.FxGlow(EmphasisFx.SizeSwell, 1.0) == 0.0,
                "size_swell uses the pre-placement height scale and has no per-frame size or glow change");

            var setFx = Between(neon, "public void SetEmphasisFx(", "public void SetViewDistance(");
            Program.Check(setFx.Contains("ApplyColours();") &&
                          !setFx.Contains("new Material") && !setFx.Contains("new Texture") &&
                          !setFx.Contains("Instantiate") && !setFx.Contains("Rebuild") &&
                          !setFx.Contains("transform"),
                "SetEmphasisFx reuses the existing materials and textures and changes no transform");
        }

        private static void CheckFrameCostNoAllocations(string root)
        {
            var paint = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var neon = Read("src", "LiftoffLyrics", "NeonSign.cs");
            var workshop = Read("src", "LiftoffLyrics", "NeonWorkshop.cs");
            var update = Between(paint, "public void UpdateEmphasis(", "/// <summary>Make the word flat");
            var guardAt = update.IndexOf("if (!Active || !_emphasis.IsEmphasised || FadingGhost)", StringComparison.Ordinal);
            var fxAt = update.IndexOf("if (_emphasis.Fx != EmphasisFx.None)", StringComparison.Ordinal);
            Program.Check(guardAt >= 0 && fxAt > guardAt &&
                          !update.Contains("ParseColour") && !update.Contains("ColourHex") &&
                          !update.Contains("new ") && !update.Contains("ToString") &&
                          !update.Contains("StringBuilder") && update.Contains("_emphasisFxColour"),
                "an unmarked word returns at the first guard; a marked word parses no colour and allocates no string or object per frame");
            Program.Check(workshop.Contains("MakeSlotsCallback =") &&
                          workshop.Contains("Slots.GetValue(material, MakeSlotsCallback)") &&
                          !workshop.Contains("Slots.GetValue(material, MakeSlots)") &&
                          !neon.Contains("new Material(") && !neon.Contains("new Texture2D("),
                "the material colour path caches its callback and creates no material, texture or delegate per frame");

            // Measure pure effect math on this thread: after JIT warm-up it must allocate 0 bytes.
            var effectsList = (EmphasisFx[])Enum.GetValues(typeof(EmphasisFx));
            for (var warm = 0; warm < 200; warm++)
            {
                for (var i = 0; i < effectsList.Length; i++)
                {
                    var fx = effectsList[i];
                    EmphasisEffect.FxLevel(fx, warm * 0.01, warm);
                    EmphasisEffect.FxGain(fx, 0.5);
                    EmphasisEffect.FxGlow(fx, 0.5);
                    EmphasisEffect.FxDim(fx, 0.5);
                    EmphasisEffect.FxOutline(fx, 0.5);
                    EmphasisEffect.FxColourMix(fx, 0.5);
                }
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 5000; i++)
            {
                for (var k = 0; k < effectsList.Length; k++)
                {
                    var fx = effectsList[k];
                    EmphasisEffect.FxLevel(fx, i * 0.01, i);
                    EmphasisEffect.FxGain(fx, 0.5);
                    EmphasisEffect.FxGlow(fx, 0.5);
                    EmphasisEffect.FxDim(fx, 0.5);
                    EmphasisEffect.FxOutline(fx, 0.5);
                    EmphasisEffect.FxColourMix(fx, 0.5);
                }
            }

            var delta = GC.GetAllocatedBytesForCurrentThread() - before;
            Program.Check(delta == 0,
                "5000 frames of all 10 effect calculations allocate 0 bytes  (got " + delta.ToString(CultureInfo.InvariantCulture) + ")");

            var empty = EmphasisPlan.Empty;
            for (var warm = 0; warm < 200; warm++)
            {
                var m = empty.At(0, 0);
                var used = m.IsEmphasised;
            }

            var beforeAt = GC.GetAllocatedBytesForCurrentThread();
            var sum = 0;
            for (var i = 0; i < 5000; i++)
            {
                var m = empty.At(i & 3, i & 7);
                if (m.IsEmphasised)
                {
                    sum++;
                }
            }

            var deltaAt = GC.GetAllocatedBytesForCurrentThread() - beforeAt;
            Program.Check(deltaAt == 0 && sum == 0,
                "5000 unmarked word lookups allocate 0 bytes and do no emphasis work  (got " + deltaAt.ToString(CultureInfo.InvariantCulture) + ")");
        }

        private static void CheckExportParityAndZeroMarks(string root)
        {
            var lyricPath = Path.Combine(root, "Parity - Song.lrc");
            var track = SampleTrack(lyricPath);
            var entries = new List<EmphasisEntry>
            {
                Entry(track, 0, 2, EmphasisFx.Glow, "main hook word", 0),
                Entry(track, 1, 4, EmphasisFx.Colour, "bright colour hook", 210),
                Entry(track, 2, 0, EmphasisFx.BrightTube, "loud bright tube", 0),
                Entry(track, 3, 1, EmphasisFx.SizeSwell, "sung long and big", 0),
                Entry(track, 4, 2, EmphasisFx.Pulse, "beat pulse", 0),
                Entry(track, 5, 1, EmphasisFx.Flicker, "nervous flicker", 0),
                Entry(track, 6, 2, EmphasisFx.Outline, "dark outline", 0),
                Entry(track, 7, 1, EmphasisFx.Dim, "quiet answer", 0),
                Entry(track, 8, 2, EmphasisFx.Strong, "strong shout", 0),
                Entry(track, 9, 3, EmphasisFx.Accent, "accent word", 0)
            };
            string error;
            var wrote = EmphasisFile.WriteFiles(lyricPath, "Parity - Song", "Parity", "Song",
                "test", "", entries, out error);
            object rootObj;
            string jsonError;
            var parsed = SimpleJson.TryParse(File.ReadAllText(EmphasisExport.JsonPathFor(lyricPath)), out rootObj, out jsonError);
            var map = rootObj as Dictionary<string, object>;
            object effectsValue;
            var list = map != null && map.TryGetValue("effects", out effectsValue) ? effectsValue as List<object> : null;
            var jsonOk = parsed && list != null && list.Count == entries.Count;
            for (var i = 0; i < entries.Count && jsonOk; i++)
            {
                var item = list[i] as Dictionary<string, object>;
                if (item == null)
                {
                    jsonOk = false;
                    break;
                }

                jsonOk &= GetInt(item, "line") == entries[i].Line &&
                          GetInt(item, "word") == entries[i].Word &&
                          GetString(item, "effect") == entries[i].Effect &&
                          GetInt(item, "hue") == entries[i].Hue &&
                          GetString(item, "text") == entries[i].Text &&
                          GetString(item, "reason") == entries[i].Reason &&
                          Math.Abs(GetDouble(item, "time") - entries[i].Time) < 0.001;
            }

            var txtLines = File.ReadAllLines(EmphasisExport.TxtPathFor(lyricPath));
            var txtOk = wrote && txtLines.Length == 3 + entries.Count;
            for (var i = 0; i < entries.Count && txtOk; i++)
            {
                var row = txtLines[3 + i];
                var tokens = row.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length < 6)
                {
                    txtOk = false;
                    break;
                }

                var reason = string.Join(" ", tokens, 6, tokens.Length - 6);
                txtOk &= tokens[0] == entries[i].Line.ToString(CultureInfo.InvariantCulture) &&
                         tokens[1] == entries[i].Word.ToString(CultureInfo.InvariantCulture) &&
                         tokens[3] == entries[i].Effect &&
                         tokens[4] == entries[i].Hue.ToString(CultureInfo.InvariantCulture) &&
                         tokens[5] == entries[i].Text && reason == entries[i].Reason &&
                         Math.Abs(double.Parse(tokens[2], CultureInfo.InvariantCulture) - entries[i].Time) <= 0.006;
            }

            Program.Check(jsonOk && txtOk,
                "the .emph.txt export matches the .emph.json exactly: same entries, order, effect, hue, word and reason");

            var zeroPath = Path.Combine(root, "Zero - Song.lrc");
            var zeroTrack = SampleTrack(zeroPath);
            var zeroWrote = EmphasisFile.WriteFiles(zeroPath, "Zero - Song", "Zero", "Song", "test", "",
                new List<EmphasisEntry>(), out error);
            object zeroRoot;
            var zeroParsed = SimpleJson.TryParse(File.ReadAllText(EmphasisExport.JsonPathFor(zeroPath)), out zeroRoot, out jsonError);
            var zeroMap = zeroRoot as Dictionary<string, object>;
            object zeroEffects;
            var zeroList = zeroMap != null && zeroMap.TryGetValue("effects", out zeroEffects)
                ? zeroEffects as List<object>
                : null;
            var zeroTxt = File.ReadAllLines(EmphasisExport.TxtPathFor(zeroPath));
            var zeroRead = EmphasisFile.LoadForTrack(zeroTrack, zeroPath);
            Program.Check(zeroWrote && zeroParsed && zeroList != null && zeroList.Count == 0 &&
                          zeroTxt.Length == 3 && zeroTxt[0].Contains("Zero - Song") &&
                          zeroRead.Found && !zeroRead.Valid && zeroRead.Message.Contains("no entries") &&
                          zeroTrack.Emphasis.Source == "rules",
                "a song with zero marks writes valid empty JSON and a header-only text file, and loads back with rule-based emphasis");

            var ai = Read("src", "LiftoffLyrics.Core", "EmphasisAi.cs");
            var export = Read("src", "LiftoffLyrics.Core", "EmphasisExport.cs");
            var file = Read("src", "LiftoffLyrics.Core", "EmphasisFile.cs");
            var appProject = Read("app", "LiftoffLyricsControl", "LiftoffLyricsControl.csproj");
            Program.Check(ai.Contains("EmphasisExport.BuildJson") &&
                          ai.Contains("EmphasisExport.BuildText") &&
                          !ai.Contains("Liftoff Lyrics emphasis marks - ") &&
                          file.Contains("EmphasisExport.BuildJson") &&
                          export.Contains("Liftoff Lyrics emphasis marks - ") &&
                          appProject.Contains("EmphasisExport.cs"),
                "the mod and the app share one JSON/text writer, so the two exports cannot drift apart");
        }

        private static void CheckKeyAndAiDoublePress(string root)
        {
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var oldPost = EmphasisAi.Post;
            var emptyDir = Path.Combine(root, "appdata-empty");
            var keyDir = Path.Combine(root, "appdata-key");
            Directory.CreateDirectory(emptyDir);
            Directory.CreateDirectory(Path.Combine(keyDir, "LiftoffLyrics"));
            try
            {
                Environment.SetEnvironmentVariable("APPDATA", emptyDir);
                var noKey = EmphasisAi.ResolveKey();
                File.WriteAllText(Path.Combine(keyDir, "LiftoffLyrics", "groq.key"), "  test-key-123  \n");
                Environment.SetEnvironmentVariable("APPDATA", keyDir);
                var withKey = EmphasisAi.ResolveKey();
                Program.Check(noKey.Length == 0 && withKey == "test-key-123",
                    "ResolveKey reads only %APPDATA%\\LiftoffLyrics\\groq.key: no key file gives empty, even when another variable is set");

                // The companion app saves the key to the same AppData file, and an empty
                // save removes it. Nothing is written under the game or repo folders.
                Environment.SetEnvironmentVariable("APPDATA", emptyDir);
                string keyError;
                var savedKey = EmphasisAi.SaveKey("  test-saved-key  ", out keyError);
                Environment.SetEnvironmentVariable("APPDATA", emptyDir);
                var savedPath = Path.Combine(emptyDir, "LiftoffLyrics", "groq.key");
                var savedRead = EmphasisAi.ResolveKey();
                var savedExists = File.Exists(savedPath);
                var savedText = savedExists ? File.ReadAllText(savedPath) : string.Empty;
                var clearedKey = EmphasisAi.SaveKey(string.Empty, out keyError);
                Program.Check(savedKey && keyError == null && savedExists &&
                              savedRead == "test-saved-key" &&
                              savedText == "test-saved-key\n" &&
                              clearedKey && !File.Exists(savedPath) && EmphasisAi.ResolveKey().Length == 0,
                    "SaveKey writes the trimmed key only to %APPDATA%\\LiftoffLyrics\\groq.key and an empty save removes it");

                Environment.SetEnvironmentVariable("APPDATA", emptyDir);
                var missingPath = Path.Combine(root, "AiNoKey - Song.lrc");
                File.WriteAllText(missingPath, SampleLrc());
                string message;
                var missingOk = EmphasisAi.MakeMarksFromFile(missingPath, out message);
                Program.Check(!missingOk && message.Contains("No Groq key") &&
                              message.Contains("%APPDATA%\\LiftoffLyrics") &&
                              message.IndexOf("test-key-123", StringComparison.Ordinal) < 0 &&
                              !File.Exists(EmphasisExport.JsonPathFor(missingPath)),
                    "a missing key gives one clear plain message and no crash, and writes no file");

                // A failed network call leaves an existing marks file untouched byte for byte.
                var failPath = Path.Combine(root, "AiFail - Song.lrc");
                File.WriteAllText(failPath, SampleLrc());
                var failJson = EmphasisExport.JsonPathFor(failPath);
                var failTxt = EmphasisExport.TxtPathFor(failPath);
                const string oldJson = "{\n  \"version\": 1,\n  \"source\": \"test\",\n  \"effects\": []\n}\n";
                const string oldTxt = "keep me\n";
                File.WriteAllText(failJson, oldJson);
                File.WriteAllText(failTxt, oldTxt);
                Environment.SetEnvironmentVariable("APPDATA", keyDir);
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    response = string.Empty;
                    error = "HTTP 503";
                    return false;
                };
                var failed = EmphasisAi.MakeMarksFromFile(failPath, out message);
                Program.Check(!failed && message.Contains("Make AI marks failed") &&
                              message.Contains("rule-based") &&
                              message.IndexOf("test-key-123", StringComparison.Ordinal) < 0 &&
                              File.ReadAllText(failJson) == oldJson && File.ReadAllText(failTxt) == oldTxt,
                    "a failed network call leaves the existing marks file untouched and the message never names the key");

                // One real save, then the same press again: one call, same valid files.
                var okPath = Path.Combine(root, "AiOk - Song.lrc");
                File.WriteAllText(okPath, SampleLrc());
                var calls = 0;
                var markJson = "{\"marks\":[{\"line\":0,\"word\":2,\"time\":2.4,\"effect\":\"glow\",\"reason\":\"hook\",\"hue\":0}]}";
                var responseBody = "{\"choices\":[{\"message\":{\"content\":" + SimpleJson.Escape(markJson) + "}}]}";
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    calls++;
                    response = responseBody;
                    error = string.Empty;
                    return true;
                };
                string firstMessage;
                string secondMessage;
                var first = EmphasisAi.MakeMarksFromFile(okPath, out firstMessage);
                var okJson = EmphasisExport.JsonPathFor(okPath);
                var okTxt = EmphasisExport.TxtPathFor(okPath);
                var jsonAfter = File.Exists(okJson) ? File.ReadAllText(okJson) : string.Empty;
                var txtAfter = File.Exists(okTxt) ? File.ReadAllText(okTxt) : string.Empty;
                var second = EmphasisAi.MakeMarksFromFile(okPath, out secondMessage);
                var reloadTrack = LyricFormat.Parse(SampleLrc(), okPath, 3.0).Finish();
                var reload = EmphasisFile.LoadForTrack(reloadTrack, okPath);
                Program.Check(first && second && calls == 1 &&
                              secondMessage.Contains("already saved") &&
                              reload.Valid && reload.Source == "ai" &&
                              reloadTrack.Emphasis.At(0, 2).Fx == EmphasisFx.Glow &&
                              File.ReadAllText(okJson) == jsonAfter && File.ReadAllText(okTxt) == txtAfter &&
                              jsonAfter.Length > 0 && !jsonAfter.Contains("test-key-123") &&
                              !txtAfter.Contains("test-key-123") &&
                              firstMessage.IndexOf("test-key-123", StringComparison.Ordinal) < 0 &&
                              secondMessage.IndexOf("test-key-123", StringComparison.Ordinal) < 0,
                    "pressing Make AI marks twice makes one call, does not touch or corrupt the saved file, and never writes the key into the files");

                var gitignore = Read(".gitignore");
                var release = Read("RELEASE-FILES.txt");
                Program.Check(gitignore.Contains("*.key") && gitignore.Contains("groq.key") &&
                              !release.Contains(".key") && !release.Contains("groq.key"),
                    "*.key and groq.key stay out of git and out of RELEASE-FILES");
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
                try
                {
                    if (Directory.Exists(keyDir))
                    {
                        Directory.Delete(keyDir, true);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var stop = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return stop > at ? text.Substring(at, stop - at) : text.Substring(at);
        }

        private static string GetString(Dictionary<string, object> map, string key)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) ? value as string ?? string.Empty : string.Empty;
        }

        private static int GetInt(Dictionary<string, object> map, string key)
        {
            object value;
            if (map == null || !map.TryGetValue(key, out value) || !(value is double))
            {
                return int.MinValue;
            }

            return (int)Math.Round((double)value);
        }

        private static void CheckLongSongAndLargeLine(string root)
        {
            // 1.156.45: the app's mark cap must match the cap used when the .emph.json loads.
            var capsMatch = true;
            for (var words = 1; words <= 400; words++)
            {
                capsMatch &= EmphasisEffects.SongCapFor(words) == Math.Max(1, Emphasis.SongCapFor(words));
            }

            var lrc = "[00:00.00]w0x0 w0x1 w0x2 w0x3 w0x4\n" +
                      "[00:01.00]w1x0 w1x1 w1x2 w1x3 w1x4\n" +
                      "[00:02.00]w2x0 w2x1 w2x2 w2x3 w2x4\n" +
                      "[00:03.00]w3x0 w3x1 w3x2 w3x3 w3x4\n" +
                      "[00:04.00]w4x0 w4x1 w4x2 w4x3 w4x4\n" +
                      "[00:05.00]w5x0 w5x1 w5x2 w5x3 w5x4\n";
            var capPath = Path.Combine(root, "Long - Cap.lrc");
            var capTrack = LyricFormat.Parse(lrc, capPath, 3.0).Finish();
            var capSource = EmphasisAi.ParseSource(capPath, lrc);
            var capContent = "{\"marks\":[" +
                             "{\"line\":0,\"word\":0,\"time\":0,\"effect\":\"glow\",\"reason\":\"first hook\",\"hue\":0}," +
                             "{\"line\":1,\"word\":0,\"time\":1,\"effect\":\"pulse\",\"reason\":\"second hook\",\"hue\":0}" +
                             "]}";
            List<EmphasisEntry> capEntries;
            int capRejected;
            string capProblem;
            var capValid = EmphasisAi.ValidateMarks(capSource, capContent, out capEntries, out capRejected,
                out capProblem);
            string capError;
            var capWrote = capValid && EmphasisFile.WriteFiles(capPath, "Long - Cap", "Artist", "Title", "ai",
                EmphasisAi.Model, capEntries, out capError);
            var capReload = LyricFormat.Parse(lrc, capPath, 3.0).Finish();
            var capRead = EmphasisFile.LoadForTrack(capReload, capPath);
            Program.Check(capsMatch && EmphasisEffects.SongCapFor(30) == 1 &&
                          EmphasisEffects.SongCapFor(50) == 2 && EmphasisEffects.SongCapFor(90) == 4 &&
                          capValid && capWrote && capEntries.Count == 1 && capRejected == 1 &&
                          capRead.Valid && capRead.Rejected == 0 &&
                          capRead.Entries.Count == capEntries.Count &&
                          capReload.Emphasis.At(0, 0).Fx == EmphasisFx.Glow &&
                          capReload.Emphasis.At(1, 0).Fx != EmphasisFx.Pulse,
                "1.156.45: the AI mark cap matches the loaded-file cap for every word count, so a 30-word song accepts one mark in the app and loads it with no mark rejected");

            // A huge line and entity text must number the same words in the app and in the mod.
            var longLine = "[00:01.00]" +
                           string.Join(" ", MakeWords(600)) + "\n" +
                           "[00:03.00]rock &amp; roll &#39;night&#39;\n" +
                           "[00:05.00]short line here\n";
            var longPath = Path.Combine(root, "Long - Line.lrc");
            var longTrack = LyricFormat.Parse(longLine, longPath, 3.0).Finish();
            var longSource = EmphasisAi.ParseSource(longPath, longLine);
            var same = longTrack.Lines.Count == 3 && longSource.Lines.Count == 3 &&
                       EmphasisAi.MaxLineCharacters == LyricTrack.MaxLineCharacters &&
                       EmphasisAi.MaxWordCharacters == LyricTrack.MaxWordCharacters &&
                       longTrack.Lines[0].Words.Length < 600 &&
                       longSource.Lines[0].Words.Length == longTrack.Lines[0].Words.Length;
            for (var l = 0; l < longTrack.Lines.Count && same; l++)
            {
                same &= longTrack.Lines[l].Words.Length == longSource.Lines[l].Words.Length;
                for (var w = 0; w < longTrack.Lines[l].Words.Length && same; w++)
                {
                    same &= longTrack.Lines[l].Words[w] == longSource.Lines[l].Words[w];
                }
            }

            var last = longTrack.Lines[0].Words.Length - 1;
            var longContent = "{\"marks\":[{\"line\":0,\"word\":" + last + ",\"time\":" +
                              longSource.Lines[0].Times[last].ToString("0.###", CultureInfo.InvariantCulture) +
                              ",\"effect\":\"glow\",\"reason\":\"long line hook\",\"hue\":0}]}";
            List<EmphasisEntry> longEntries;
            int longRejected;
            string longProblem;
            var longValid = EmphasisAi.ValidateMarks(longSource, longContent, out longEntries,
                out longRejected, out longProblem);
            string longError;
            var longWrote = longValid && EmphasisFile.WriteFiles(longPath, "Long - Line", "Artist", "Title",
                "ai", EmphasisAi.Model, longEntries, out longError);
            var longReload = LyricFormat.Parse(longLine, longPath, 3.0).Finish();
            var longRead = EmphasisFile.LoadForTrack(longReload, longPath);
            Program.Check(same && longTrack.Lines[1].Text == "rock & roll 'night'" &&
                          longValid && longWrote && longRead.Valid && longRead.Rejected == 0 &&
                          longReload.Emphasis.At(0, last).Fx == EmphasisFx.Glow &&
                          !longReload.Emphasis.At(0, 0).IsEmphasised &&
                          longReload.Emphasis.At(0, last).Fx == longRead.Entries[0].Fx,
                "1.156.45: a 600-word line and HTML entities number the same words in the app and in the mod, and the mark on the last kept word loads on that word");
        }

        private static void CheckSpecialNamesAndReload(string root)
        {
            // 1.156.45: a slash in a one-letter title part must not replace the real artist
            // in the cache name or the song key. 1.156.45: the slash stays literal on screen;
            // the cache name replaces it and adds a short stable hash.
            var ioSafe = LyricCache.FileName("Artist", "I/O") == "Artist - I_O_b790b99adb75.lrc" &&
                         TitleClean.Key("Artist", "I/O") == "artist|i o";

            // Special characters and spaces: cache names stay safe on Windows and keep
            // accented or non-ASCII letters, and the .emph files load beside the lyric.
            var names = new[]
            {
                new[] { "A/B", "C:D" }, new[] { "Café", "  \"Night\" / Day: 日本  " },
                new[] { "  Band  ", "  Lead Trailing  " }, new[] { "Quote\"Band", "Song?*<>|." }
            };
            var safe = true;
            var invalid = "<>:\"/\\|?*\u0000";
            for (var i = 0; i < names.Length; i++)
            {
                var file = LyricCache.FileName(names[i][0], names[i][1]);
                safe &= file.Length > 4 && file.EndsWith(".lrc", StringComparison.Ordinal) &&
                        file.IndexOfAny(invalid.ToCharArray()) < 0 &&
                        !file.StartsWith(" ", StringComparison.Ordinal) &&
                        !file.StartsWith(".", StringComparison.Ordinal) &&
                        file.IndexOf("  ", StringComparison.Ordinal) < 0;
            }

            safe &= LyricCache.FileName("Café", "  日本  ") == "Café - 日本.lrc";

            var lyricPath = Path.Combine(root, "Café - 日本 Song.lrc");
            var lyric = "[00:01.00]hello bright world\n[00:03.00]second line here\n";
            File.WriteAllText(lyricPath, lyric);
            var track = LyricFormat.Parse(lyric, lyricPath, 3.0).Finish();
            var entries = new List<EmphasisEntry>
            {
                Entry(track, 0, 1, EmphasisFx.Glow, "hook", 0)
            };
            string error;
            var wrote = EmphasisFile.WriteFiles(lyricPath, "Café - 日本 Song", "Café", "日本 Song", "ai",
                EmphasisAi.Model, entries, out error);
            var reloadPath = EmphasisFile.JsonPathFor(lyricPath);
            var reloadTxt = EmphasisFile.TxtPathFor(lyricPath);
            var json = File.Exists(reloadPath) ? File.ReadAllText(reloadPath) : string.Empty;
            var reload = EmphasisFile.LoadForTrack(track, lyricPath);
            var reloaded = reload.Valid && reload.Entries.Count == 1 &&
                           track.Emphasis.At(0, 1).Fx == EmphasisFx.Glow &&
                           json.Contains("Café") && json.Contains("日本") &&
                           File.Exists(reloadTxt);

            // A truncated .emph.json falls back to rule-based emphasis, not a crash.
            var bytes = File.ReadAllBytes(reloadPath);
            var truncatedOk = true;
            for (var cut = 0; cut < bytes.Length; cut += 7)
            {
                var piece = new byte[cut];
                Array.Copy(bytes, piece, cut);
                File.WriteAllBytes(reloadPath, piece);
                var again = LyricFormat.Parse(lyric, lyricPath, 3.0).Finish();
                var read = EmphasisFile.LoadForTrack(again, lyricPath);
                truncatedOk &= !read.Valid && again.Emphasis != null && again.Emphasis.Source == "rules";
            }

            File.WriteAllBytes(reloadPath, bytes);
            var restored = EmphasisFile.LoadForTrack(LyricFormat.Parse(lyric, lyricPath, 3.0).Finish(),
                lyricPath);
            Program.Check(ioSafe && safe && wrote && reloaded && truncatedOk && restored.Valid,
                "1.156.45: a slash title keeps its artist in the cache name and key, names with slashes, colons, quotes, non-ASCII and spaces make safe file names, and a truncated .emph.json falls back cleanly");
        }

        private static void CheckCacheAndTitleSafety(string root)
        {
            var folder = Path.Combine(root, "safety38");
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }

            Directory.CreateDirectory(folder);

            // 1) Windows reserved names, trailing dots and trailing spaces get a safe name,
            // stay unique, and the same cache file is found again on the next load.
            var reserved = new[]
            {
                "CON", "con", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5",
                "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5",
                "LPT6", "LPT7", "LPT8", "LPT9", "CON.foo", "CON.lrc", "Trail.", "Trail ",
                "...", "   "
            };
            var reservedSafe = true;
            var reservedRoundTrip = true;
            var reservedStable = true;
            var reservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reserved.Length; i++)
            {
                var file = LyricCache.FileName(string.Empty, reserved[i]);
                var stem = file.EndsWith(".lrc", StringComparison.Ordinal)
                    ? file.Substring(0, file.Length - 4)
                    : file;
                reservedSafe &= stem.Length > 0 && !stem.StartsWith(".", StringComparison.Ordinal) &&
                                !TitleClean.IsReservedDeviceName(stem) &&
                                !stem.EndsWith(".", StringComparison.Ordinal) &&
                                !stem.EndsWith(" ", StringComparison.Ordinal);
                reservedNames.Add(file);
                reservedStable &= LyricCache.FileName(string.Empty, reserved[i]) == file;
                var lyric = "[00:01.00]line for " + i.ToString(CultureInfo.InvariantCulture) + "\n";
                reservedRoundTrip &= LyricCache.Write(folder, string.Empty, reserved[i], lyric);
            }

            reservedSafe &= reservedNames.Count == reserved.Length;
            for (var i = 0; i < reserved.Length; i++)
            {
                var lyric = "[00:01.00]line for " + i.ToString(CultureInfo.InvariantCulture) + "\n";
                reservedRoundTrip &= LyricCache.Read(folder, string.Empty, reserved[i]) == lyric;
            }

            Program.Check(reservedSafe && reservedRoundTrip && reservedStable,
                "1.156.45: Windows reserved cache names and names ending in a dot or space get a safe unique name, and the same file is read again");

            // 2) An empty or whitespace-only artist or title never makes ".lrc" or ".emph.json"
            // and never overwrites another song's cache.
            var emptyCases = new[]
            {
                new[] { "Band", "" }, new[] { "", "Band" }, new[] { "   ", "Band" },
                new[] { "Band", "   " }, new[] { "", "" }, new[] { "...", "Band" },
                new[] { "Band", "..." }
            };
            var emptySafe = true;
            var emptyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < emptyCases.Length; i++)
            {
                var file = LyricCache.FileName(emptyCases[i][0], emptyCases[i][1]);
                var stem = file.EndsWith(".lrc", StringComparison.Ordinal)
                    ? file.Substring(0, file.Length - 4)
                    : file;
                emptySafe &= stem.Length > 0 && !stem.StartsWith(".", StringComparison.Ordinal) &&
                             !TitleClean.IsReservedDeviceName(stem);
                emptyNames.Add(file);
            }

            // "Band" with no title and no artist with title "Band" are two different songs.
            emptySafe &= emptyNames.Count >= 5 &&
                         LyricCache.FileName("Band", "") != LyricCache.FileName("", "Band");
            var emptyRoundTrip = LyricCache.Write(folder, "Band", "", "[00:01.00]artist only song\n") &&
                                 LyricCache.Write(folder, "", "Band", "[00:01.00]title only song\n") &&
                                 LyricCache.Read(folder, "Band", "") == "[00:01.00]artist only song\n" &&
                                 LyricCache.Read(folder, "", "Band") == "[00:01.00]title only song\n";
            var dotLrc = Path.Combine(folder, ".lrc");
            var emptyJson = EmphasisFile.JsonPathFor(dotLrc);
            var emptyTxt = EmphasisFile.TxtPathFor(dotLrc);
            var emptyEmphSafe = !string.Equals(Path.GetFileName(emptyJson), ".emph.json",
                                   StringComparison.OrdinalIgnoreCase) &&
                               !Path.GetFileName(emptyJson).StartsWith(".", StringComparison.Ordinal) &&
                               !Path.GetFileName(emptyTxt).StartsWith(".", StringComparison.Ordinal) &&
                               emptyJson.EndsWith(".emph.json", StringComparison.Ordinal) &&
                               emptyJson == EmphasisExport.JsonPathFor(dotLrc);
            Program.Check(emptySafe && emptyRoundTrip && emptyEmphSafe,
                "1.156.45: an empty or whitespace-only title or artist never makes .lrc or .emph.json and never overwrites another song's cache");

            // 3) A slash or underscore inside a name stays literal on screen and in the app.
            string rawArtist;
            string rawTitle;
            TitleClean.ArtistAndTitle("AC/DC", "Back in Black", out rawArtist, out rawTitle);
            string underArtist;
            string underTitle;
            TitleClean.ArtistAndTitle("Band", "Hello_World", out underArtist, out underTitle);
            string slashArtist;
            string slashTitle;
            TitleClean.ArtistAndTitle("Band", "Hello/World", out slashArtist, out slashTitle);
            var slashOk = rawArtist == "AC/DC" && rawTitle == "Back in Black" &&
                          underArtist == "Band" && underTitle == "Hello_World" &&
                          slashArtist == "Band" && slashTitle == "Hello/World" &&
                          TitleClean.Clean("Hello_World") == "Hello_World" &&
                          TitleClean.Clean("Hello/World") == "Hello/World" &&
                          TitleClean.CleanArtist("AC/DC") == "AC/DC" &&
                          TitleClean.Clean("Hello|World") == "Hello - World" &&
                          TitleClean.Clean("Hello \u2013 World") == "Hello - World" &&
                          TitleClean.Key("AC/DC", "Back in Black") == "ac dc|back in black" &&
                          TitleClean.Key("Band", "Hello_World") == TitleClean.Key("Band", "Hello - World");

            Program.Check(slashOk,
                "1.156.45: a slash or underscore in a title or artist stays literal on screen while other separators still clean");

            // 4) Two titles by the same artist that clean to the same key do not share one
            // cache file or one .emph file, and neither write overwrites the other.
            var collisionPairs = new[]
            {
                new[] { "Hello!", "Hello?" }, new[] { "Hello", "Hello." },
                new[] { "Hello?", "Hello*" }, new[] { "Hello_World", "Hello - World" },
                new[] { "Hello/World", "Hello - World" }, new[] { "Song (Live)", "Song [Live]" }
            };
            var collisionOk = true;
            var collisionCount = 0;
            for (var p = 0; p < collisionPairs.Length; p++)
            {
                var a = collisionPairs[p][0];
                var b = collisionPairs[p][1];
                var keyA = TitleClean.Key("Band", a);
                var keyB = TitleClean.Key("Band", b);
                var fileA = LyricCache.FileName("Band", a);
                var fileB = LyricCache.FileName("Band", b);
                collisionOk &= keyA == keyB && fileA != fileB &&
                               EmphasisFile.JsonPathFor(Path.Combine(folder, fileA)) !=
                               EmphasisFile.JsonPathFor(Path.Combine(folder, fileB));
                var sub = Path.Combine(folder, "pair" + p.ToString(CultureInfo.InvariantCulture));
                Directory.CreateDirectory(sub);
                var textA = "[00:01.00]first song words\n";
                var textB = "[00:01.00]second song words\n";
                var writeOk = LyricCache.Write(sub, "Band", a, textA) &&
                              LyricCache.Write(sub, "Band", b, textB);
                collisionOk &= writeOk &&
                               LyricCache.Read(sub, "Band", a) == textA &&
                               LyricCache.Read(sub, "Band", b) == textB &&
                               LyricCache.ReadAll(sub, "Band", a).Count == 1 &&
                               LyricCache.ReadAll(sub, "Band", b).Count == 1;
                collisionCount++;
            }

            // The .emph files of a colliding pair also stay separate and load on their own path.
            var lyricA = Path.Combine(folder, "pairEmph", LyricCache.FileName("Band", "Hello!"));
            var lyricB = Path.Combine(folder, "pairEmph", LyricCache.FileName("Band", "Hello?"));
            Directory.CreateDirectory(Path.Combine(folder, "pairEmph"));
            var emphText = "[00:01.00]hello bright world\n[00:03.00]second line here\n";
            var trackA = LyricFormat.Parse(emphText, lyricA, 3.0).Finish();
            var trackB = LyricFormat.Parse(emphText, lyricB, 3.0).Finish();
            var entriesA = new List<EmphasisEntry> { Entry(trackA, 0, 1, EmphasisFx.Glow, "hook", 0) };
            var entriesB = new List<EmphasisEntry> { Entry(trackB, 0, 0, EmphasisFx.Pulse, "beat", 0) };
            string emphError;
            var emphWrote = EmphasisFile.WriteFiles(lyricA, "Hello!", "Band", "Hello!", "ai",
                                EmphasisAi.Model, entriesA, out emphError) &&
                            EmphasisFile.WriteFiles(lyricB, "Hello?", "Band", "Hello?", "ai",
                                EmphasisAi.Model, entriesB, out emphError);
            var jsonA = EmphasisFile.JsonPathFor(lyricA);
            var jsonB = EmphasisFile.JsonPathFor(lyricB);
            var reloadA = EmphasisFile.LoadForTrack(trackA, lyricA);
            var reloadB = EmphasisFile.LoadForTrack(trackB, lyricB);
            collisionOk &= emphWrote && jsonA != jsonB && File.Exists(jsonA) && File.Exists(jsonB) &&
                           reloadA.Valid && reloadB.Valid && reloadA.Entries.Count == 1 &&
                           reloadB.Entries.Count == 1 &&
                           reloadA.Entries[0].Effect == "glow" && reloadB.Entries[0].Effect == "pulse";
            Program.Check(collisionOk && collisionCount == collisionPairs.Length,
                "1.156.45: titles that clean to the same key get separate cache and .emph files and writes do not overwrite each other");

            // 5) A Windows reserved or empty lyric name gets a safe .emph path, stays stable,
            // and writes and loads through the same fallback path.
            var conLyric = Path.Combine(folder, "CON.lrc");
            var conJson = EmphasisFile.JsonPathFor(conLyric);
            var conName = Path.GetFileName(conJson);
            var conStem = conName.EndsWith(".emph.json", StringComparison.Ordinal)
                ? conName.Substring(0, conName.Length - ".emph.json".Length)
                : conName;
            var conTrack = LyricFormat.Parse(emphText, conLyric, 3.0).Finish();
            var conEntries = new List<EmphasisEntry> { Entry(conTrack, 0, 1, EmphasisFx.Glow, "hook", 0) };
            string conError;
            var conWrote = EmphasisFile.WriteFiles(conLyric, "CON", "", "CON", "ai",
                EmphasisAi.Model, conEntries, out conError);
            var conReload = EmphasisFile.LoadForTrack(conTrack, conLyric);
            var conOk = conJson == EmphasisExport.JsonPathFor(conLyric) &&
                        EmphasisFile.JsonPathFor(conLyric) == conJson &&
                        EmphasisFile.TxtPathFor(conLyric) == EmphasisExport.TxtPathFor(conLyric) &&
                        !Path.GetFileName(conJson).StartsWith(".", StringComparison.Ordinal) &&
                        !TitleClean.IsReservedDeviceName(conStem) && conWrote &&
                        File.Exists(conJson) && conReload.Valid && conReload.Entries.Count == 1;
            Program.Check(conOk,
                "1.156.45: a reserved or empty .emph path gets a safe stable name and loads again from the same path");

            // 6) A truncated UTF-8 lyric cache is rejected and fetched again, never read as
            // Latin-1 with wrong letters or a wrong line; a complete UTF-8 cache still loads.
            var truncFolder = Path.Combine(folder, "trunc");
            Directory.CreateDirectory(truncFolder);
            var lyricText = "[ti:Caf\u00e9]\n[ar:Band]\n[length:12.0]\n[ll-source:test]\n" +
                            "[00:01.00]caf\u00e9 line\n[00:02.50]second line\n";
            var wroteCache = LyricCache.Write(truncFolder, "Band", "Caf\u00e9", lyricText);
            var cachePath = LyricCache.PathFor(truncFolder, "Band", "Caf\u00e9");
            var cacheBytes = File.ReadAllBytes(cachePath);
            var textBytes = Encoding.UTF8.GetBytes(lyricText);
            var cutAt = -1;
            for (var i = 0; i < textBytes.Length - 1; i++)
            {
                // Cut inside the first "\u00e9" (two bytes) of "caf\u00e9 line".
                if (textBytes[i] == 0xC3 && textBytes[i + 1] == 0xA9 && i > 60)
                {
                    cutAt = i + 1;
                    break;
                }
            }

            var truncated = new byte[cutAt > 0 ? cutAt : cacheBytes.Length / 2];
            Array.Copy(cacheBytes, truncated, truncated.Length);
            File.WriteAllBytes(cachePath, truncated);
            var rawTrunc = FileResilience.ReadTextWithLatin1Fallback(cachePath);
            var truncRejected = wroteCache && cutAt > 0 &&
                                rawTrunc.Message != null &&
                                rawTrunc.Message.IndexOf("Latin-1", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                LyricCache.Read(truncFolder, "Band", "Caf\u00e9") == null &&
                                LyricCache.ReadAll(truncFolder, "Band", "Caf\u00e9").Count == 0;
            File.WriteAllBytes(cachePath, cacheBytes);
            var validAgain = LyricCache.Read(truncFolder, "Band", "Caf\u00e9") == lyricText &&
                             LyricCache.ReadAll(truncFolder, "Band", "Caf\u00e9").Count == 1;

            // An early truncated cache (a valid UTF-8 prefix with no lyric line) is replaced
            // by a fresh good set instead of being protected as a hand-made lyric file.
            File.WriteAllBytes(cachePath, new[] { cacheBytes[0] });
            var candidate = new LyricCandidate
            {
                Id = "good", Artist = "Band", Title = "Caf\u00e9", Duration = 180.0,
                Timed = true, Lines = 1, Source = "test", Text = "[00:01.00]good line\n"
            };
            var replaced = LyricCache.WriteSet(truncFolder, "Band", "Caf\u00e9", candidate, 180.0, true);
            var afterReplace = LyricCache.Read(truncFolder, "Band", "Caf\u00e9");
            var replaceOk = replaced && afterReplace != null && afterReplace.IndexOf("good line", StringComparison.Ordinal) >= 0 &&
                            afterReplace.IndexOf("caf\u00c3", StringComparison.Ordinal) < 0 &&
                            LyricCache.ReadAll(truncFolder, "Band", "Caf\u00e9").Count == 1;
            Program.Check(truncRejected && validAgain && replaceOk,
                "1.156.45: a truncated UTF-8 lyric cache is rejected, valid UTF-8 loads, and an early truncated cache is replaced by a fresh set");
        }

        private static string[] MakeWords(int count)
        {
            var words = new string[count];
            for (var i = 0; i < count; i++)
            {
                words[i] = "w" + i.ToString(CultureInfo.InvariantCulture);
            }

            return words;
        }

        private static double GetDouble(Dictionary<string, object> map, string key)
        {
            object value;
            if (map == null || !map.TryGetValue(key, out value) || !(value is double))
            {
                return double.NaN;
            }

            return (double)value;
        }

        private static void RunReal(StringBuilder report)
        {
            var key = Environment.GetEnvironmentVariable("Groq_Key");
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var tempApp = Path.Combine(Path.GetTempPath(), "LiftoffLyricsTests", "appdata-" + Guid.NewGuid().ToString("N"));
            if (!string.IsNullOrWhiteSpace(key))
            {
                Directory.CreateDirectory(Path.Combine(tempApp, "LiftoffLyrics"));
                File.WriteAllText(Path.Combine(tempApp, "LiftoffLyrics", "groq.key"), key.Trim());
                Environment.SetEnvironmentVariable("APPDATA", tempApp);
            }

            try
            {
                RunRealSongs(report, key);
            }
            finally
            {
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
                try
                {
                    if (Directory.Exists(tempApp))
                    {
                        Directory.Delete(tempApp, true);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static void RunRealSongs(StringBuilder report, string key)
        {
            var root = Path.Combine("testout", "real-1.156.45");
            report.AppendLine();
            report.AppendLine("Real Groq run (LiftoffLyricsRealEmphasis=1)");
            if (!Directory.Exists(root))
            {
                Program.Check(false, "real emphasis test folder exists: " + root);
                return;
            }

            var files = new List<string>(Directory.GetFiles(root, "*.lrc"));
            files.Sort(StringComparer.OrdinalIgnoreCase);
            Program.Check(files.Count == 3, "real emphasis test finds the three word-timed lyric files");
            for (var i = 0; i < files.Count; i++)
            {
                var path = files[i];
                var name = Path.GetFileNameWithoutExtension(path);
                var jsonPath = Path.ChangeExtension(path, ".emph.json");
                var txtPath = Path.ChangeExtension(path, ".emph.txt");
                if (File.Exists(jsonPath)) File.Delete(jsonPath);
                if (File.Exists(txtPath)) File.Delete(txtPath);
                var read = FileResilience.ReadTextWithLatin1Fallback(path);
                var track = LyricFormat.Parse(read.Text, path, 3.0).Finish();
                var rules = Emphasis.Analyse(track);
                var cap = EmphasisEffects.SongCapFor(EmphasisFile.TotalWords(track));
                string message;
                var ok = EmphasisAi.MakeMarksForTrack(track, path, out message);
                report.AppendLine();
                report.AppendLine(name + ": " + message);
                Program.Note(name + ": " + message);
                var file = EmphasisFile.LoadForTrack(track, path);
                var plan = file.Valid ? track.Emphasis : rules;
                var entries = file.Entries;
                var effectsOk = entries.Count > 0 && entries.Count <= cap;
                var seenLines = new HashSet<int>();
                for (var e = 0; e < entries.Count; e++)
                {
                    var entry = entries[e];
                    effectsOk &= EmphasisEffects.TryParse(entry.Effect, out entry.Fx);
                    effectsOk &= seenLines.Add(entry.Line);
                    effectsOk &= !EmphasisEffects.IsGlueWord(entry.Text);
                    effectsOk &= entry.Line >= 0 && entry.Line < track.Lines.Count &&
                                 entry.Word >= 0 && entry.Word < track.Lines[entry.Line].Words.Length;
                    effectsOk &= !string.IsNullOrEmpty(entry.Reason) && entry.Reason.Length <= 80;
                }

                Program.Check(ok && file.Valid && file.Source == "ai" && effectsOk &&
                              File.Exists(jsonPath) && File.Exists(txtPath),
                    name + ": Groq marks saved, valid and inside the " + cap + "-mark cap (" +
                    entries.Count + " marks)");
                var noKey = string.IsNullOrEmpty(key) ||
                            (!File.ReadAllText(jsonPath).Contains(key) &&
                             !File.ReadAllText(txtPath).Contains(key) && !message.Contains(key));
                Program.Check(noKey, name + ": the key is not in the exported files or status message");

                var table = new StringBuilder();
                table.AppendLine("Song: " + name + "  words=" + EmphasisFile.TotalWords(track) +
                                 " lines=" + track.Lines.Count + " cap=" + cap);
                table.AppendLine("Exported AI effect per word (from " + Path.GetFileName(jsonPath) + "):");
                table.Append(ExportedTable(entries));
                table.AppendLine("Rule-based pass effect per word:");
                table.Append(EmphasisFile.DescribePlan(track, rules));
                report.Append(table);
                foreach (var line in table.ToString().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    Console.WriteLine("  real  " + line);
                }

                Directory.CreateDirectory("testout");
                File.WriteAllText(Path.Combine("testout", "real-" + SafeName(name) + ".txt"), table.ToString());
                if (i + 1 < files.Count)
                {
                    // Groq's free tier allows 8000 tokens per minute; keep each song call
                    // in its own minute so the real proof does not trip the rate limit.
                    System.Threading.Thread.Sleep(62000);
                }
            }
        }

        private static string ExportedTable(List<EmphasisEntry> entries)
        {
            var sb = new StringBuilder();
            sb.AppendLine("line word  time    effect       hue  word            reason");
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                sb.Append(e.Line.ToString("0", CultureInfo.InvariantCulture)).Append(' ');
                sb.Append(e.Word.ToString("0", CultureInfo.InvariantCulture)).Append("     ");
                sb.Append(e.Time.ToString("0.00", CultureInfo.InvariantCulture)).Append("  ");
                sb.Append((e.Effect ?? string.Empty).PadRight(12)).Append(' ');
                sb.Append(e.Hue.ToString("0", CultureInfo.InvariantCulture).PadLeft(3)).Append("  ");
                sb.Append((e.Text ?? string.Empty).PadRight(15)).Append(' ');
                sb.AppendLine(e.Reason ?? string.Empty);
            }

            return sb.ToString();
        }

        private static string SafeName(string name)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < name.Length; i++)
            {
                var c = name[i];
                sb.Append(char.IsLetterOrDigit(c) ? c : '-');
            }

            return sb.ToString();
        }

        private static EmphasisEntry Entry(LyricTrack track, int line, int word, EmphasisFx fx, string reason, int hue)
        {
            return new EmphasisEntry
            {
                Line = line,
                Word = word,
                Time = EmphasisFile.WordTime(track, line, word),
                Text = track.Lines[line].Words[word],
                Effect = EmphasisEffects.Name(fx),
                Fx = fx,
                Reason = reason,
                Hue = hue
            };
        }

        private static LyricTrack SampleTrack(string path)
        {
            var track = LyricFormat.Parse(SampleLrc(), path, 3.0).Finish();
            track.SourcePath = path;
            track.Artist = "Example";
            track.Title = "Song";
            return track;
        }

        private static string SampleLrc()
        {
            // 10 lines, 20 words each, 200 words, so the 5% cap is 10 marks. The first
            // three words of every line are the real test words; the rest are filler.
            var opening = new[]
            {
                new[] { "Golden", "brown", "texture" },
                new[] { "Lays", "me", "down" },
                new[] { "Throughout", "the", "night" },
                new[] { "Never", "a", "frown" },
                new[] { "Every", "time", "just" },
                new[] { "On", "her", "ship" },
                new[] { "To", "distant", "lands" },
                new[] { "Never", "a", "frown" },
                new[] { "Golden", "brown", "finer" },
                new[] { "Through", "the", "ages" }
            };
            var sb = new StringBuilder();
            for (var l = 0; l < opening.Length; l++)
            {
                var start = l * 30.0;
                sb.Append('[').Append(TimeTag(start)).Append(']');
                for (var w = 0; w < 20; w++)
                {
                    var word = w < 3 ? opening[l][w] : "echo";
                    sb.Append('<').Append(TimeTag(start + w * 1.20)).Append('>');
                    sb.Append(word).Append(' ');
                }

                sb.Append('\n');
            }

            return sb.ToString();
        }

        private static string TimeTag(double seconds)
        {
            var minutes = (int)(seconds / 60.0);
            var rest = seconds - minutes * 60.0;
            return minutes.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   rest.ToString("00.00", CultureInfo.InvariantCulture);
        }

        private static string TempFolder(string name)
        {
            var folder = Path.Combine(Path.GetTempPath(), "LiftoffLyricsTests", name + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
