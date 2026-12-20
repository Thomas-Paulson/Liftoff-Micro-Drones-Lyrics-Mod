using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.35: offline checks for named effects, the per-song .emph.json/.emph.txt
    /// files, safe fallback, AI validation and the app/plugin wiring. No network is used.
    /// </summary>
    internal static class EmphasisFileCheck
    {
        public static void Run()
        {
            Program.Section("emphasis files (1.156.35): effects, export, validation and fallback");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics emphasis file checks 1.156.35");
            var root = TempFolder("emph35");

            CheckNames();
            CheckEffectsAndWiring();
            CheckFileRoundTrip(root, report);
            CheckBadEntriesFallBack(root, report);
            CheckWrongAndMissingFiles(root);
            CheckAiValidation(root, report);
            CheckAiPromptAndSafety(root);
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
            EmphasisFx parsed = EmphasisFx.None;
            for (var i = 0; i < EmphasisEffects.Names.Length; i++)
            {
                var expected = (EmphasisFx)(i + 1);
                EmphasisFx one;
                all &= EmphasisEffects.TryParse(EmphasisEffects.Names[i].ToUpperInvariant(), out one) && one == expected;
                all &= EmphasisEffects.Name(expected) == EmphasisEffects.Names[i];
            }

            EmphasisFx bad;
            all &= !EmphasisEffects.TryParse("shake", out bad) && bad == EmphasisFx.None;
            all &= !EmphasisEffects.TryParse("", out bad);
            all &= EmphasisEffects.TryParse("color", out parsed) && parsed == EmphasisFx.Colour;
            Program.Check(all, "every effect name parses in any case and writes back to the same name; unknown names are rejected");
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
                          paint.Contains("_sign.SetEmphasis(white, _emphasisShown, gain)"),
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
                       "    {\"line\": 0, \"word\": 2, \"time\": 1.20, \"effect\": \"glow\", \"reason\": \"good entry\", \"hue\": 0},\n" +
                       "    {\"line\": 99, \"word\": 0, \"time\": 0.0, \"effect\": \"glow\", \"reason\": \"bad line\", \"hue\": 0},\n" +
                       "    {\"line\": 1, \"word\": 999, \"time\": 0.0, \"effect\": \"glow\", \"reason\": \"bad word\", \"hue\": 0},\n" +
                       "    {\"line\": 2, \"word\": 0, \"time\": 0.0, \"effect\": \"shake\", \"reason\": \"bad effect\", \"hue\": 0},\n" +
                       "    {\"line\": 3, \"word\": 1, \"time\": 0.0, \"effect\": \"glow\", \"reason\": \"\", \"hue\": 0},\n" +
                       "    {\"line\": 4, \"word\": 0, \"time\": 999.0, \"effect\": \"glow\", \"reason\": \"bad time\", \"hue\": 0},\n" +
                       "    {\"line\": 5, \"word\": 1, \"time\": 0.0, \"effect\": \"glow\", \"reason\": \"bad hue\", \"hue\": 999},\n" +
                       "    {\"line\": 6, \"word\": 1, \"time\": 0.0, \"effect\": \"glow\", \"reason\": \"first on line 6\", \"hue\": 0},\n" +
                       "    {\"line\": 6, \"word\": 0, \"time\": 0.0, \"effect\": \"pulse\", \"reason\": \"second on same line\", \"hue\": 0}\n" +
                       "  ]\n}\n";
            File.WriteAllText(EmphasisFile.JsonPathFor(lyricPath), json);
            var read = EmphasisFile.LoadForTrack(track, lyricPath);
            var plan = track.Emphasis;
            Program.Check(read.Found && read.Valid && read.Rejected == 7 && read.Entries.Count == 2 &&
                          plan.At(0, 2).Fx == EmphasisFx.Glow && plan.At(6, 1).Fx == EmphasisFx.Glow &&
                          plan.At(6, 0).Fx == EmphasisFx.None &&
                          plan.At(2, 0).Fx == rules.At(2, 0).Fx &&
                          plan.At(2, 0).Tier == rules.At(2, 0).Tier &&
                          read.Message.Contains("bad entries skipped"),
                "a file with 6 bad entries skips them, keeps the valid entries and leaves rule-based marks at the bad words");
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
            Program.Check(ai.Contains("Environment.GetEnvironmentVariable(EnvironmentKeyName)") &&
                          ai.Contains("KeyFolderName = \"LiftoffLyrics\"") &&
                          ai.Contains("KeyFileName = \"groq.key\"") &&
                          !ai.Contains("ApiKey =") && !ai.Contains("File.WriteAllText") &&
                          !ai.Contains("Log(") &&
                          form.Contains("EmphasisAi.MakeMarksFromFile(_lastStatus.LyricPath, out message)"),
                "key lookup checks Groq_Key then %APPDATA%\\LiftoffLyrics\\groq.key, and no key is written or logged");
            // No cache file may hold a key; cache is the per-song .emph.json itself.
            Program.Check(ai.Contains("IsCachedAiFile(jsonPath)") && ai.Contains("no new call") &&
                          ai.Contains("source\\\": \\\"ai"),
                "one Groq call is made per new song and an existing AI file is reused from cache");
        }

        /// <summary>
        /// Optional real run: three word-timed lyric files in testout/real-1.156.35 call
        /// Groq through the same client the companion app uses. Enabled only when
        /// LiftoffLyricsRealEmphasis=1, so the normal offline suite never touches the network.
        /// </summary>
        private static void RunReal(StringBuilder report)
        {
            var root = Path.Combine("testout", "real-1.156.35");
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
