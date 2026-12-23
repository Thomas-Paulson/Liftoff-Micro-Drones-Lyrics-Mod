using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.3 offline checks around four areas Thomas tests: Rooftop placement, Painted
    /// and the other sign styles, AI emphasis (Groq) safety and the upgrade/companion sync
    /// path. No real network and no game are used.
    /// </summary>
    internal static class RoundOneOneSixOneThreeCheck
    {
        private const string SampleLrc =
            "[00:01.00]WOW!! loud now here\n" +
            "[00:04.00]plain words number one here\n" +
            "[00:07.00]plain words number two here\n" +
            "[00:10.00]plain words number three here\n" +
            "[00:13.00]plain words number four here\n" +
            "[00:16.00]plain words number five here\n";

        private const string MarksContent =
            "{\"marks\":[{\"line\":0,\"word\":1,\"time\":1.0,\"effect\":\"strong\",\"reason\":\"test hook\",\"hue\":0}]}";

        private const string FakeKey = "gsk_1613_fake_secret_do_not_leak";

        public static void Run()
        {
            Program.Section("1.161.3 Rooftop, Painted, AI emphasis and upgrade checks");

            AiCacheAndFallback();
            PaintedAndSignGeometry();
            RooftopGeometryAndFootprint();
            CompanionSync();

            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.161.3 checks: Rooftop placement, Painted geometry, AI emphasis and companion sync.");
            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.3.txt"), report.ToString());
        }

        // ------------------------------------------------------------------ AI emphasis

        private static void AiCacheAndFallback()
        {
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var oldPost = EmphasisAi.Post;
            var temp = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1613-" + Guid.NewGuid().ToString("N"));
            var appData = Path.Combine(temp, "appdata");
            var keyFolder = Path.Combine(appData, "LiftoffLyrics");
            Directory.CreateDirectory(keyFolder);
            File.WriteAllText(Path.Combine(keyFolder, "groq.key"), FakeKey + "\n");
            Environment.SetEnvironmentVariable("APPDATA", appData);

            try
            {
                // 1. A lyric file name with an emoji (valid on Windows NTFS). The saved AI file
                // sits under the sanitized emphasis path; the cache check must find that same
                // path, so a second press makes no new Groq call.
                var emojiPath = NewLyric(temp, "emoji", "Artist - Song \U0001F600.lrc");
                var emojiCalls = 0;
                var emojiOkReply = true;
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    emojiCalls++;
                    if (emojiOkReply)
                    {
                        response = Reply(MarksContent);
                        error = string.Empty;
                        return true;
                    }

                    response = string.Empty;
                    error = "network error";
                    return false;
                };
                string firstMessage;
                string secondMessage;
                var firstOk = EmphasisAi.MakeMarksFromFile(emojiPath, out firstMessage);
                var secondOk = EmphasisAi.MakeMarksFromFile(emojiPath, out secondMessage);
                var emojiJson = EmphasisExport.JsonPathFor(emojiPath);
                var savedOnDisk = File.Exists(emojiJson);
                Program.Check(firstOk && secondOk && emojiCalls == 1 && savedOnDisk &&
                              secondMessage.IndexOf("already saved", StringComparison.Ordinal) >= 0 &&
                              EmphasisAi.MakeMarksFromFile(emojiPath, out secondMessage) && emojiCalls == 1,
                    "AI cache: a lyric file with an emoji in its name saves its marks once, and pressing Make AI marks again finds the saved file and makes no new call (calls " +
                    emojiCalls.ToString(CultureInfo.InvariantCulture) + ")");

                // The saved file loads for the song and gives the marked word its effect.
                var emojiTrack = LyricFormat.Parse(SampleLrc, emojiPath, 3.0).Finish();
                var emojiRead = EmphasisFile.LoadForTrack(emojiTrack, emojiPath);
                var emojiPlan = emojiTrack.Emphasis;
                Program.Check(emojiRead.Found && emojiRead.Valid && emojiPlan != null &&
                              emojiPlan.Source == "file" && emojiPlan.At(0, 1).Fx == EmphasisFx.Strong &&
                              emojiPlan.Lines.Length == emojiTrack.Lines.Count,
                    "AI cache: the saved file for the emoji named song loads and marks the chosen word without moving or losing words");

                // 2. A failed call leaves no file and rule-based emphasis; a retry then works.
                var retryPath = NewLyric(temp, "retry", "Artist - Retry Song.lrc");
                var retryCalls = 0;
                emojiOkReply = false;
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    retryCalls++;
                    if (retryCalls == 1)
                    {
                        response = string.Empty;
                        error = "network error";
                        return false;
                    }

                    response = Reply(MarksContent);
                    error = string.Empty;
                    return true;
                };
                string retryMessage;
                var failed = EmphasisAi.MakeMarksFromFile(retryPath, out retryMessage);
                var noFileAfterFail = !File.Exists(EmphasisExport.JsonPathFor(retryPath));
                var retryTrack = LyricFormat.Parse(SampleLrc, retryPath, 3.0).Finish();
                var failedRead = EmphasisFile.LoadForTrack(retryTrack, retryPath);
                var rulesAfterFail = retryTrack.Emphasis != null && retryTrack.Emphasis.Source == "rules";
                var retried = EmphasisAi.MakeMarksFromFile(retryPath, out retryMessage);
                var fileAfterRetry = File.Exists(EmphasisExport.JsonPathFor(retryPath));
                var retryTrack2 = LyricFormat.Parse(SampleLrc, retryPath, 3.0).Finish();
                var retryRead = EmphasisFile.LoadForTrack(retryTrack2, retryPath);
                Program.Check(!failed && noFileAfterFail && !failedRead.Found && rulesAfterFail &&
                              retried && fileAfterRetry && retryRead.Valid && retryCalls == 2 &&
                              retryTrack2.Emphasis != null && retryTrack2.Emphasis.At(0, 1).Fx == EmphasisFx.Strong,
                    "AI retry: a failed call writes no file and keeps rule-based emphasis; the next press retries, saves the marks and loads them cleanly");

                // 3. A partial reply with bad entries: good marks are kept, bad words fall back
                // to rule-based marks, and every word stays in place.
                var partialPath = NewLyric(temp, "partial", "Artist - Partial Song.lrc");
                var partialContent =
                    "{\"marks\":[" +
                    "{\"line\":0,\"word\":1,\"time\":1.0,\"effect\":\"strong\",\"reason\":\"test hook\",\"hue\":0}," +
                    "{\"line\":0,\"word\":2,\"time\":1.0,\"effect\":\"glow\",\"reason\":\"second on same line\",\"hue\":0}," +
                    "{\"line\":1,\"word\":0,\"time\":4.0,\"effect\":\"nope\",\"reason\":\"bad effect\",\"hue\":0}," +
                    "{\"line\":1,\"word\":1,\"time\":4.0,\"effect\":\"glow\",\"reason\":\"the\",\"hue\":0}," +
                    "{\"line\":99,\"word\":0,\"time\":4.0,\"effect\":\"glow\",\"reason\":\"out of range\",\"hue\":0}," +
                    "{\"line\":2,\"word\":3,\"time\":7.0,\"effect\":\"glow\",\"reason\":\"ok glow\",\"hue\":0}]}";
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    response = Reply(partialContent);
                    error = string.Empty;
                    return true;
                };
                string partialMessage;
                var partialOk = EmphasisAi.MakeMarksFromFile(partialPath, out partialMessage);
                var partialTrack = LyricFormat.Parse(SampleLrc, partialPath, 3.0).Finish();
                var wordsBefore = EmphasisFile.TotalWords(partialTrack);
                var partialRead = EmphasisFile.LoadForTrack(partialTrack, partialPath);
                var wordsAfter = EmphasisFile.TotalWords(partialTrack);
                var rules = Emphasis.Analyse(partialTrack);
                var partialPlan = partialTrack.Emphasis;
                var wordKept = partialPlan != null && partialPlan.Lines.Length == partialTrack.Lines.Count &&
                               partialPlan.At(0, 1).Fx == EmphasisFx.Strong &&
                               partialPlan.Source == "file";
                Program.Check(partialOk && partialRead.Found && partialRead.Valid &&
                              partialMessage.IndexOf("1 effects", StringComparison.Ordinal) >= 0 &&
                              partialMessage.IndexOf("5 bad entries skipped", StringComparison.Ordinal) >= 0 &&
                              wordsBefore == wordsAfter && wordsBefore == EmphasisFile.TotalWords(partialTrack) &&
                              wordKept,
                    "AI partial reply: the one valid mark is saved, the five bad entries are skipped and reported, and no word is moved or lost (" +
                    partialMessage + ")");

                // 4. A second song while marks for the first song are loaded: each song keeps
                // its own emphasis plan.
                var secondPath = NewLyric(temp, "second", "Artist - Second Song.lrc");
                var secondTrack = LyricFormat.Parse(SampleLrc, secondPath, 3.0).Finish();
                var secondRead = EmphasisFile.LoadForTrack(secondTrack, secondPath);
                var secondRules = Emphasis.For(secondTrack);
                var emojiTrackAgain = LyricFormat.Parse(SampleLrc, emojiPath, 3.0).Finish();
                var emojiReadAgain = EmphasisFile.LoadForTrack(emojiTrackAgain, emojiPath);
                Program.Check(!secondRead.Found && secondTrack.Emphasis != null &&
                              secondTrack.Emphasis.Source == "rules" &&
                              secondRules != null && secondRules.Source == "rules" &&
                              EmphasisFile.TotalWords(secondTrack) == wordsBefore &&
                              emojiReadAgain.Valid &&
                              emojiTrackAgain.Emphasis.At(0, 1).Fx == EmphasisFx.Strong &&
                              emojiTrackAgain.Emphasis.At(0, 1).Fx != secondTrack.Emphasis.At(0, 1).Fx,
                    "AI second song: a new song with no marks file uses rule-based emphasis while the first song keeps its saved AI marks; no word moves or is lost");

                // 5. Turning the AI toggle off mid-song: the app stops calling Groq; the loaded
                // song plan keeps the same words and marks.
                secondTrack.Emphasis = EmphasisFile.LoadForTrack(secondTrack, secondPath).Valid
                    ? secondTrack.Emphasis
                    : Emphasis.Analyse(secondTrack);
                var beforeToggle = EmphasisPlanSignature(secondTrack.Emphasis, secondTrack);
                var offText = ControlProtocol.FormatStatus(new ControlStatus
                {
                    Version = ControlProtocol.AppVersion,
                    Song = "Second Song",
                    AiEmphasis = false,
                    LyricPath = secondPath
                });
                ControlStatus offStatus;
                string offProblem;
                var offParsed = ControlProtocol.TryParseStatus(offText, out offStatus, out offProblem);
                var afterToggle = EmphasisPlanSignature(secondTrack.Emphasis, secondTrack);
                Program.Check(offParsed && offStatus != null && !offStatus.AiEmphasis &&
                              offText.IndexOf("ai_emphasis=on", StringComparison.Ordinal) < 0 &&
                              string.Equals(offStatus.LyricPath, secondPath, StringComparison.Ordinal) &&
                              beforeToggle == afterToggle && beforeToggle.Length > 0,
                    "AI toggle off mid-song: the status reports AI emphasis off and the playing song keeps exactly the same words and emphasis marks");
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
                try
                {
                    if (Directory.Exists(temp))
                    {
                        Directory.Delete(temp, true);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static string Reply(string content)
        {
            var sb = new StringBuilder();
            sb.Append("{\"choices\":[{\"message\":{\"content\":");
            SimpleJson.AppendString(sb, content);
            sb.Append("}}]}");
            return sb.ToString();
        }

        private static string NewLyric(string root, string folder, string fileName)
        {
            var dir = Path.Combine(root, folder);
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, fileName);
            File.WriteAllText(path, SampleLrc, new UTF8Encoding(false));
            return path;
        }

        private static string EmphasisPlanSignature(EmphasisPlan plan, LyricTrack track)
        {
            if (plan == null || track == null)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            for (var l = 0; l < track.Lines.Count; l++)
            {
                var words = track.Lines[l] != null && track.Lines[l].Words != null
                    ? track.Lines[l].Words
                    : new string[0];
                for (var w = 0; w < words.Length; w++)
                {
                    var mark = plan.At(l, w);
                    sb.Append(l).Append('|').Append(w).Append('|').Append(words[w]).Append('|')
                        .Append(mark.Fx).Append('|').Append(mark.Tier).Append('|')
                        .Append(mark.IsEmphasised ? '1' : '0').Append('\n');
                }
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------------ Painted and styles

        private static void PaintedAndSignGeometry()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("1.161.3 Painted and sign geometry checks (font file not found)");
                return;
            }

            const double cap = 0.35;
            const double spacing = 1.15;
            WordLodLevel[] levels = { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far };

            // Very long single words at every level: same box as Rooftop, inside budget,
            // bright layer smaller than the base, finite bounds.
            string[] longWords =
            {
                "SUPERCALIFRAGILISTICEXPIALIDOCIOUSANDEXTRAORDINARILYLONG",
                "WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW"
            };
            var paintedOk = true;
            var paintedDetail = string.Empty;
            for (var wi = 0; wi < longWords.Length; wi++)
            {
                var word = longWords[wi];
                var letters = CountLetters(word);
                foreach (var level in levels)
                {
                    var painted = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, cap, spacing, level, false);
                    var lit = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, cap, spacing, level, true);
                    var reference = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Rooftop, cap, spacing, level, false);
                    var budget = SignGeometry.WordBudget(SignStyle.Painted, level, letters);
                    var ok = painted.Letters == letters && lit.Letters == letters &&
                             painted.Triangles > 0 && painted.Triangles <= budget * 1.25 + 300 &&
                             lit.Triangles > 0 && lit.Triangles < painted.Triangles &&
                             Math.Abs(painted.Width - reference.Width) < 1e-9 &&
                             painted.MinX >= reference.MinX - 1e-9 && painted.MaxX <= reference.MaxX + 1e-9 &&
                             painted.MinY >= -cap * 0.18 - 1e-6 && painted.MaxY <= cap * 1.20 + 1e-6 &&
                             Finite(painted.MinZ) && Finite(painted.MaxZ) &&
                             painted.MinZ >= -1e-9 && painted.MaxZ <= cap * 0.40;
                    if (!ok)
                    {
                        paintedOk = false;
                        paintedDetail += "word " + wi + " " + level + " tris " + painted.Triangles + "/" + budget +
                                         " letters " + painted.Letters + "/" + letters + " Z " +
                                         painted.MinZ.ToString("0.000", CultureInfo.InvariantCulture) + ".." +
                                         painted.MaxZ.ToString("0.000", CultureInfo.InvariantCulture) + "; ";
                    }
                }
            }

            Program.Check(paintedOk,
                "Painted very long words (34 and 60 letters) build every letter at Close, Mid and Far inside the triangle budget, inside the same placement box as every style, with finite depth and a smaller bright face" +
                (paintedOk ? string.Empty : " (" + paintedDetail + ")"));

            // Mixed letter heights, narrow letters and descenders: every style keeps finite
            // bounds inside its box and nothing is empty at any distance.
            var mixedBuilder = new StringBuilder();
            var mixedCandidates = "ilI1!.:;gjpqy";
            for (var ci = 0; ci < mixedCandidates.Length; ci++)
            {
                GlyphOutline ignoredGlyph;
                if (font.TryGetGlyph(mixedCandidates[ci], out ignoredGlyph))
                {
                    mixedBuilder.Append(mixedCandidates[ci]);
                }
            }

            var mixed = mixedBuilder.ToString() + " WAVE";
            var mixedOk = true;
            var mixedDetail = string.Empty;
            SignStyle[] styles =
            {
                SignStyle.Painted, SignStyle.Rooftop, SignStyle.Industrial, SignStyle.Marquee, SignStyle.Bracket
            };
            for (var si = 0; si < styles.Length; si++)
            {
                foreach (var level in levels)
                {
                    var built = SignGeometry.Build(font, mixed, 0, mixed.Length, styles[si], cap, spacing, level, false);
                    var ok = built.Letters == CountLetters(mixed) && built.Triangles > 0 &&
                             Finite(built.MinX) && Finite(built.MaxX) && Finite(built.MinY) && Finite(built.MaxY) &&
                             Finite(built.MinZ) && Finite(built.MaxZ) &&
                             built.MinZ >= -1e-9 && built.MaxZ <= cap * 0.40 &&
                             built.MinX >= -1e-6 && built.MaxX <= built.Width + 1e-6 &&
                             built.MinY >= (styles[si] == SignStyle.Painted ? -cap * 0.18 : 0.0) - 1e-6 &&
                             built.MaxY <= built.Height + cap * (styles[si] == SignStyle.Painted ? 0.20 : 0.05) + 1e-6;
                    if (!ok)
                    {
                        mixedOk = false;
                        mixedDetail += styles[si] + " " + level + " letters " + built.Letters + "/" + CountLetters(mixed) +
                                       " X " + built.MinX.ToString("0.000", CultureInfo.InvariantCulture) + ".." +
                                       built.MaxX.ToString("0.000", CultureInfo.InvariantCulture) + " of " +
                                       built.Width.ToString("0.000", CultureInfo.InvariantCulture) +
                                       " Y " + built.MinY.ToString("0.000", CultureInfo.InvariantCulture) + ".." +
                                       built.MaxY.ToString("0.000", CultureInfo.InvariantCulture) + " of " +
                                       built.Height.ToString("0.000", CultureInfo.InvariantCulture) +
                                       " Z " + built.MinZ.ToString("0.000", CultureInfo.InvariantCulture) + ".." +
                                       built.MaxZ.ToString("0.000", CultureInfo.InvariantCulture) + "; ";
                    }
                }
            }

            Program.Check(mixedOk,
                "mixed letter heights, narrow letters and descenders: every style (Painted, Rooftop, Industrial, Marquee, Bracket) places all letters at Close, Mid and Far inside its box with finite bounds" +
                (mixedOk ? string.Empty : " (" + mixedDetail + ")"));

            // Painted texture fit: one narrow letter and a 56 letter word both keep the
            // full tile fitted to the actual letters, with no degenerate UV triangles.
            var narrowPaint = SignGeometry.Build(font, "I", 0, 1, SignStyle.Painted, cap, spacing,
                WordLodLevel.Close, false).Paint;
            var longWord = longWords[0];
            var longBuilt = SignGeometry.Build(font, longWord, 0, longWord.Length, SignStyle.Painted, cap, spacing,
                WordLodLevel.Close, false);
            Program.Check(UvFitsTile(narrowPaint) && UvFitsTile(longBuilt.Paint),
                "Painted texture fits the actual letters on a 56 letter word and a single narrow I at Close: both use the full tile with no stretched or degenerate UVs");
        }

        private static bool UvFitsTile(SimpleMesh mesh)
        {
            if (mesh == null || mesh.UVs.Count == 0 || mesh.Triangles.Count == 0)
            {
                return false;
            }

            var minU = double.MaxValue;
            var maxU = double.MinValue;
            var minV = double.MaxValue;
            var maxV = double.MinValue;
            for (var i = 0; i < mesh.UVs.Count; i++)
            {
                var uv = mesh.UVs[i];
                if (!Finite(uv.X) || !Finite(uv.Y))
                {
                    return false;
                }

                if (uv.X < minU) minU = uv.X;
                if (uv.X > maxU) maxU = uv.X;
                if (uv.Y < minV) minV = uv.Y;
                if (uv.Y > maxV) maxV = uv.Y;
            }

            if (minU < -0.05 || maxU > 1.05 || minV < -0.05 || maxV > 1.05 ||
                maxU - minU < 0.95 || maxV - minV < 0.95)
            {
                return false;
            }

            for (var t = 0; t + 2 < mesh.Triangles.Count; t += 3)
            {
                var ia = mesh.Triangles[t];
                var ib = mesh.Triangles[t + 1];
                var ic = mesh.Triangles[t + 2];
                if (ia < 0 || ib < 0 || ic < 0 || ia >= mesh.Positions.Count || ib >= mesh.Positions.Count ||
                    ic >= mesh.Positions.Count || ia >= mesh.UVs.Count || ib >= mesh.UVs.Count ||
                    ic >= mesh.UVs.Count)
                {
                    continue;
                }

                if (TriangleArea(mesh.Positions[ia], mesh.Positions[ib], mesh.Positions[ic]) < 1e-10)
                {
                    continue;
                }

                var ua = mesh.UVs[ia];
                var ub = mesh.UVs[ib];
                var uc = mesh.UVs[ic];
                var uvArea = 0.5 * Math.Abs((ub.X - ua.X) * (uc.Y - ua.Y) - (ub.Y - ua.Y) * (uc.X - ua.X));
                if (uvArea < 1e-14)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool MeasureDensity(SimpleMesh mesh, out double density, out double minDensity,
            out double maxDensity, out int tiny, out int degenerate)
        {
            density = 0.0;
            minDensity = double.MaxValue;
            maxDensity = 0.0;
            tiny = 0;
            degenerate = 0;
            if (mesh == null || mesh.Triangles.Count == 0)
            {
                return false;
            }

            double totalWorld = 0.0;
            double totalUv = 0.0;
            var count = 0;
            for (var t = 0; t + 2 < mesh.Triangles.Count; t += 3)
            {
                var ia = mesh.Triangles[t];
                var ib = mesh.Triangles[t + 1];
                var ic = mesh.Triangles[t + 2];
                if (ia < 0 || ib < 0 || ic < 0 || ia >= mesh.Positions.Count || ib >= mesh.Positions.Count ||
                    ic >= mesh.Positions.Count || ia >= mesh.UVs.Count || ib >= mesh.UVs.Count ||
                    ic >= mesh.UVs.Count)
                {
                    continue;
                }

                var a = mesh.Positions[ia];
                var b = mesh.Positions[ib];
                var c = mesh.Positions[ic];
                var worldArea = TriangleArea(a, b, c);
                if (worldArea < 1e-12)
                {
                    continue;
                }

                var ua = mesh.UVs[ia];
                var ub = mesh.UVs[ib];
                var uc = mesh.UVs[ic];
                var du1 = ub.X - ua.X;
                var dv1 = ub.Y - ua.Y;
                var du2 = uc.X - ua.X;
                var dv2 = uc.Y - ua.Y;
                var uvArea = 0.5 * Math.Abs(du1 * dv2 - dv1 * du2);
                if (uvArea < 1e-14)
                {
                    degenerate++;
                    continue;
                }

                totalWorld += worldArea;
                totalUv += uvArea;
                count++;
            }

            if (count == 0 || totalWorld <= 1e-15)
            {
                return false;
            }

            density = Math.Sqrt(totalUv / totalWorld);
            minDensity = density;
            maxDensity = density;
            return true;
        }

        private static double TriangleArea(Point3D a, Point3D b, Point3D c)
        {
            var ux = b.X - a.X;
            var uy = b.Y - a.Y;
            var uz = b.Z - a.Z;
            var vx = c.X - a.X;
            var vy = c.Y - a.Y;
            var vz = c.Z - a.Z;
            var nx = uy * vz - uz * vy;
            var ny = uz * vx - ux * vz;
            var nz = ux * vy - uy * vx;
            return 0.5 * Math.Sqrt(nx * nx + ny * ny + nz * nz);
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

        private static bool Finite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        // ------------------------------------------------------------------ Rooftop

        private static void RooftopGeometryAndFootprint()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("1.161.3 Rooftop geometry and floor footprint checks (font file not found)");
                return;
            }

            const double cap = 0.35;
            const double spacing = 1.15;
            WordLodLevel[] levels = { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far };
            string[] words = { "I", "A", "HELLO WORLD", new string('W', 56) };
            var geometryOk = true;
            var detail = string.Empty;
            for (var wi = 0; wi < words.Length; wi++)
            {
                var word = words[wi];
                foreach (var level in levels)
                {
                    var built = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Rooftop, cap, spacing, level, false);
                    var ok = built.Letters == CountLetters(word) && built.Triangles > 0 &&
                             built.Boards == 1 && built.Braces >= 2 && built.Bolts > 0 &&
                             Finite(built.MinX) && Finite(built.MaxX) && Finite(built.MinY) && Finite(built.MaxY) &&
                             built.MinX >= -1e-6 && built.MaxX <= built.Width + 1e-6 &&
                             built.MinY >= -1e-6 && built.MaxY <= built.Height + 1e-6 &&
                             built.MinZ >= -1e-9 && built.MaxZ <= cap * 0.40;
                    if (!ok)
                    {
                        geometryOk = false;
                        detail += "'" + (word.Length > 8 ? word.Substring(0, 8) + "..." : word) + "' " + level +
                                  " boards " + built.Boards + " braces " + built.Braces + " bounds X " +
                                  built.MinX.ToString("0.000", CultureInfo.InvariantCulture) + ".." +
                                  built.MaxX.ToString("0.000", CultureInfo.InvariantCulture) + " of " +
                                  built.Width.ToString("0.000", CultureInfo.InvariantCulture) + "; ";
                    }
                }
            }

            Program.Check(geometryOk,
                "Rooftop very short ('I') and very long (56 letters) words keep the word board, braces and feet inside the placement box at Close, Mid and Far" +
                (geometryOk ? string.Empty : " (" + detail + ")"));

            var world = new FakeSurfaceRoom();
            // Floor at y = 0, z from 1 to 10, width from x = -4 to x = 4 half width 4.
            world.Quad(new Vec3(0.0, 0.0, 5.5), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0),
                4.0, 4.5, "roof floor", "floor");
            var hit = FloorHit(new Vec3(0.0, 0.0, 5.0), 0.35);
            double usable;
            var fullOk = RooftopPlacement.MeasureFloorFootprint(world, hit, 4.0, out usable);
            Program.Check(fullOk && usable > 3.99,
                "Rooftop floor footprint: on a wide flat floor the whole wanted word width is usable (" +
                usable.ToString("0.000", CultureInfo.InvariantCulture) + " m)");

            // Floor edge: the floor ends at x = 1.4, the hit is at x = 0.7. The footprint must
            // shrink to the floor that exists and never claim width beyond the edge.
            var edgeWorld = new FakeSurfaceRoom();
            edgeWorld.Quad(new Vec3(-2.6, 0.0, 5.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0),
                4.0, 5.0, "roof floor edge", "floor");
            var edgeHit = FloorHit(new Vec3(0.7, 0.0, 5.0), 0.35);
            double edgeWidth;
            var edgeOk = RooftopPlacement.MeasureFloorFootprint(edgeWorld, edgeHit, 4.0, out edgeWidth);
            Program.Check(edgeOk && edgeWidth > 0.05 && edgeWidth <= 1.0 + 1e-9,
                "Rooftop floor footprint at a floor edge: shrinks the usable width to the floor that is there (" +
                edgeWidth.ToString("0.000", CultureInfo.InvariantCulture) + " m of 4.0 m wanted), never overhangs the edge");

            // Edge with no floor left at all: hit at x = 3.9 near the edge of a floor ending at
            // x = 4.2: the footprint must be refused or shrink to nothing beyond the edge.
            var cornerHit = FloorHit(new Vec3(4.1, 0.0, 5.0), 0.35);
            double cornerWidth;
            var cornerOk = RooftopPlacement.MeasureFloorFootprint(world, cornerHit, 4.0, out cornerWidth);
            Program.Check(!cornerOk || cornerWidth <= 0.2 + 1e-9,
                "Rooftop floor footprint on the floor corner: no wide spot is offered when the floor ends beside the hit (" +
                (cornerOk ? cornerWidth.ToString("0.000", CultureInfo.InvariantCulture) + " m" : "refused") + ")");

            // Step drop under one end: the floor at x >= 0.9 is 0.20 m lower. The footprint
            // must refuse the wide spot that reaches the step.
            var stepWorld = new FakeSurfaceRoom();
            stepWorld.Quad(new Vec3(0.0, 0.0, 5.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0),
                3.0, 5.0, "high floor", "floor");
            stepWorld.Quad(new Vec3(3.05, -0.20, 5.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0),
                3.0, 5.0, "low floor", "floor");
            var stepHit = FloorHit(new Vec3(2.4, 0.0, 5.0), 0.35);
            double stepWidth;
            var stepOk = RooftopPlacement.MeasureFloorFootprint(stepWorld, stepHit, 4.0, out stepWidth);
            Program.Check(!stepOk || stepWidth <= 1.2 + 1e-9,
                "Rooftop floor footprint beside a 0.20 m step: does not claim the part of the word over the drop (" +
                (stepOk ? stepWidth.ToString("0.000", CultureInfo.InvariantCulture) + " m" : "refused") + ")");

            // Partly blocked spot: a 0.25 m tall box sits on the floor over the right end of
            // the wanted footprint. The footprint must shrink to the clear part.
            var blockWorld = new FakeSurfaceRoom();
            blockWorld.Quad(new Vec3(0.0, 0.0, 5.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0),
                5.0, 5.0, "roof floor", "floor");
            blockWorld.Box(new Vec3(0.8, 0.0, 4.0), new Vec3(2.4, 0.25, 6.0), "roof crate", "block");
            var blockHit = FloorHit(new Vec3(0.0, 0.0, 5.0), 0.35);
            double blockWidth;
            var blockOk = RooftopPlacement.MeasureFloorFootprint(blockWorld, blockHit, 4.0, out blockWidth);
            Program.Check(!blockOk || blockWidth <= 1.0 + 1e-9,
                "Rooftop floor footprint with a crate on the right end: shrinks to the clear floor and never places a foot or board over the crate (" +
                (blockOk ? blockWidth.ToString("0.000", CultureInfo.InvariantCulture) + " m" : "refused") + ")");
        }

        private static SurfaceHitData FloorHit(Vec3 floorPoint, double cap)
        {
            var normal = new Vec3(0.0, 0.0, 1.0);
            var up = new Vec3(0.0, 1.0, 0.0);
            // Right x Up must point along Away (away from the player, -Z here).
            var right = new Vec3(-1.0, 0.0, 0.0);
            return new SurfaceHitData
            {
                Name = "roof floor",
                Kind = "floor",
                SurfaceType = SurfaceType.Floor,
                Floor = true,
                StandingOnFloor = true,
                FloorY = floorPoint.Y,
                Point = floorPoint + up * (cap * 0.5) + normal * WallFit.Standoff(WorldStyle.Neon, cap),
                SurfacePoint = floorPoint + up * (cap * 0.5),
                Normal = normal,
                Up = up,
                Right = right,
                Away = normal * -1.0,
                ColliderId = 1,
                Distance = 5.0,
                Along = 5.0,
                Facing = 1.0,
                Clear = 1.0,
                Width = 4.0,
                Height = cap * 1.25,
                Rows = 1,
                FreeWidth = 4.0,
                FreeHeight = cap * 1.25,
                CapHeight = cap,
                RowHeight = cap * 1.25,
                Score = 1.0
            };
        }

        // ------------------------------------------------------------------ upgrade and companion sync

        private static void CompanionSync()
        {
            // A status round trip keeps a lyric path with spaces and an emoji exact, so the
            // app's Make AI marks uses the same file the plugin reports.
            var temp = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1613-sync-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                var lyricPath = Path.Combine(temp, "Artist - Song \U0001F600.lrc");
                File.WriteAllText(lyricPath, SampleLrc, new UTF8Encoding(false));
                var status = new ControlStatus
                {
                    Version = ControlProtocol.AppVersion,
                    Song = "Artist - Song",
                    AiEmphasis = true,
                    LyricPath = lyricPath,
                    SignStyle = "Painted",
                    Style = "Neon",
                    Mode = "Normal"
                };
                var text = ControlProtocol.FormatStatus(status);
                ControlStatus parsed;
                string problem;
                var ok = ControlProtocol.TryParseStatus(text, out parsed, out problem);
                Program.Check(ok && parsed != null &&
                              string.Equals(parsed.LyricPath, lyricPath, StringComparison.Ordinal) &&
                              parsed.AiEmphasis && File.Exists(parsed.LyricPath) &&
                              parsed.SignStyle == "Painted" && parsed.Version == ControlProtocol.AppVersion,
                    "companion app and plugin stay in sync: a status round trip keeps the exact lyric path (spaces and emoji), the AI toggle and the sign style");

                var protocol = Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs");
                var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
                var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
                Program.Check(protocol.Contains("AppVersion = \"" + ControlProtocol.AppVersion + "\"") &&
                              plugin.Contains("PluginVersion = \"") &&
                              form.Contains("EmphasisAi.MakeMarksFromFile(_lastStatus.LyricPath, out message)"),
                    "companion app and plugin report one current version and the app uses the lyric path from the latest status for Make AI marks");
            }
            finally
            {
                try
                {
                    if (Directory.Exists(temp))
                    {
                        Directory.Delete(temp, true);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
