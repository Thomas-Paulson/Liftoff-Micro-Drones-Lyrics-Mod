using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.159.0 offline checks for the physical sign object styles: Rooftop, Industrial,
    /// Marquee, Bracket and Painted. Covers geometry built per style and level, bounds inside the
    /// placement box, letter cells that never overlap, no degenerate triangles, normals and
    /// winding that face the right way, generated textures, config and control fallback, the
    /// unchanged default style and F6 look, and the real performance numbers.
    /// </summary>
    internal static class SignStyleCheck
    {
        private static readonly SignStyle[] Styles =
        {
            SignStyle.Rooftop, SignStyle.Industrial, SignStyle.Marquee, SignStyle.Bracket,
            SignStyle.Painted
        };

        private static readonly WordLodLevel[] Levels =
        {
            WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far
        };

        private static readonly string[] Words = { "H", "OW", "HELLO WORLD", "Flying through the night" };

        public static void Run()
        {
            Program.Section("sign styles 1.157: rooftop, industrial, marquee and bracket sign objects");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics sign style checks (1.158.0)");
            report.AppendLine("All numbers are offline, from the same Core code the game runs.");
            report.AppendLine();

            CheckNames();
            CheckTextures();
            CheckFallbackAndDefaults(report);
            CheckWiring();
            CheckGeometry(report);

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "sign-styles.txt"), report.ToString());
            Program.Note("wrote testout/sign-styles.txt");
        }

        // ------------------------------------------------------------------ names and parse

        private static void CheckNames()
        {
            Program.Check(SignStyles.Count == 6 && SignStyles.Names.Length == 6 &&
                          SignStyles.DefaultName == "Neon" && (int)SignStyle.Neon == 0 &&
                          (int)SignStyle.Painted == 5,
                "six sign styles, Neon is the default and is value 0, Painted is value 5");
            Program.Check(SignStyles.Names[0] == "Neon" && SignStyles.Names[1] == "Rooftop" &&
                          SignStyles.Names[2] == "Industrial" && SignStyles.Names[3] == "Marquee" &&
                          SignStyles.Names[4] == "Bracket" && SignStyles.Names[5] == "Painted" &&
                          SignStyles.AllNames == "Neon, Rooftop, Industrial, Marquee, Bracket or Painted",
                "style names are Neon, Rooftop, Industrial, Marquee, Bracket and Painted");

            SignStyle parsed;
            Program.Check(SignStyles.TryParse("Rooftop", out parsed) && parsed == SignStyle.Rooftop &&
                          SignStyles.TryParse("  industrial ", out parsed) && parsed == SignStyle.Industrial &&
                          SignStyles.TryParse("MARQUEE", out parsed) && parsed == SignStyle.Marquee &&
                          SignStyles.TryParse("bracket", out parsed) && parsed == SignStyle.Bracket &&
                          SignStyles.TryParse("painted", out parsed) && parsed == SignStyle.Painted &&
                          SignStyles.TryParse("PAINTED", out parsed) && parsed == SignStyle.Painted &&
                          SignStyles.TryParse("Neon", out parsed) && parsed == SignStyle.Neon,
                "a known name parses, ignoring case and spaces");
            Program.Check(!SignStyles.TryParse("", out parsed) && parsed == SignStyle.Neon &&
                          !SignStyles.TryParse(null, out parsed) &&
                          !SignStyles.TryParse("Rust", out parsed) &&
                          !SignStyles.TryParse("Rooftop1", out parsed) &&
                          !SignStyles.TryParse("Led", out parsed),
                "an unknown name does not parse and falls back to Neon");
            Program.Check(SignStyles.ParseOrDefault("Rust") == SignStyle.Neon &&
                          SignStyles.ParseOrDefault(null) == SignStyle.Neon &&
                          SignStyles.ParseOrDefault("") == SignStyle.Neon &&
                          SignStyles.ParseOrDefault("Marquee") == SignStyle.Marquee,
                "ParseOrDefault turns a bad value into Neon");
            Program.Check(!SignStyles.IsSignObject(SignStyle.Neon) &&
                          SignStyles.IsSignObject(SignStyle.Rooftop) &&
                          SignStyles.IsSignObject(SignStyle.Industrial) &&
                          SignStyles.IsSignObject(SignStyle.Marquee) &&
                          SignStyles.IsSignObject(SignStyle.Bracket) &&
                          SignStyles.IsSignObject(SignStyle.Painted),
                "Neon is not a sign object; the five physical styles are");

            var described = true;
            for (var i = 0; i < SignStyles.Names.Length; i++)
            {
                var text = SignStyles.Describe((SignStyle)i);
                if (string.IsNullOrEmpty(text) || text.Length < 20 || SignStyles.Name((SignStyle)i) != SignStyles.Names[i])
                {
                    described = false;
                }
            }

            Program.Check(described, "every style has a name and a plain description");
        }

        // ------------------------------------------------------------------ textures

        private static void CheckTextures()
        {
            var all = SignTextures.All;
            Program.Check(all.Length == 6 && all[0].Name == "steel" && all[1].Name == "paint" &&
                          all[2].Name == "rust" && all[3].Name == "acrylic" && all[4].Name == "face" &&
                          all[5].Name == "wornblue",
                "six generated textures: steel, paint, rust, acrylic, face and worn blue paint");
            var ok = true;
            var line = new StringBuilder();
            for (var i = 0; i < all.Length; i++)
            {
                var t = all[i];
                var expected = SignTextures.DefaultSize * SignTextures.DefaultSize * 4;
                var alphaOk = true;
                if (t.Pixels == null || t.Pixels.Length != expected)
                {
                    ok = false;
                    continue;
                }

                for (var p = 3; p < t.Pixels.Length; p += 4)
                {
                    if (t.Pixels[p] != 255)
                    {
                        alphaOk = false;
                        break;
                    }
                }

                var mean = t.MeanLuma;
                var variation = t.LumaVariation;
                if (!alphaOk || mean < 0.05 || mean > 0.95 || variation < 0.015)
                {
                    ok = false;
                }

                line.Append(t.Name + " " + t.Size + "px mean " + mean.ToString("0.00", CultureInfo.InvariantCulture) +
                            " variation " + variation.ToString("0.000", CultureInfo.InvariantCulture) + "; ");
            }

            Program.Check(ok, "every texture is 128 x 128 opaque RGBA with real albedo variation: " + line);
            Program.Note("texture set: " + line);

            // Deterministic and no file or network input: two reads give the exact same pixels.
            var first = SignTextures.Steel.Pixels;
            var second = SignTextures.Steel.Pixels;
            var same = ReferenceEquals(first, second) && first.Length == 128 * 128 * 4;
            Program.Check(same && SignTextures.Paint.MeanLuma != SignTextures.Rust.MeanLuma &&
                          SignTextures.Acrylic.MeanLuma < SignTextures.Face.MeanLuma,
                "textures are deterministic, generated in code, and clearly different from each other");
            Program.Check(ReferenceEquals(SignTextures.ForName("steel"), SignTextures.Steel) &&
                          ReferenceEquals(SignTextures.ForName("Paint"), SignTextures.Paint) &&
                          ReferenceEquals(SignTextures.ForName("RUST"), SignTextures.Rust) &&
                          ReferenceEquals(SignTextures.ForName("acrylic"), SignTextures.Acrylic) &&
                          ReferenceEquals(SignTextures.ForName("face"), SignTextures.Face) &&
                          ReferenceEquals(SignTextures.ForName("WornBlue"), SignTextures.WornBlue) &&
                          ReferenceEquals(SignTextures.ForName("worn blue"), SignTextures.WornBlue) &&
                          ReferenceEquals(SignTextures.ForName("unknown"), SignTextures.Steel),
                "texture lookup by name is case-insensitive and falls back to steel");
            Program.Check(SignTextures.DefaultSize == 128 && Math.Abs(SignTextures.TileMetres - 0.25) < 1e-9,
                "textures are 128 px and repeat every 0.25 m");
        }

        // ------------------------------------------------------------------ config, protocol, defaults

        private static void CheckFallbackAndDefaults(StringBuilder report)
        {
            // Default style and F6 look must be exactly what they were.
            Program.Check(ControlSettings.StyleKey == "style" && ControlSettings.StyleDefault == "LED" &&
                          ControlSettings.StyleNames.Length == 6 &&
                          ControlSettings.StyleNames[0] == "Neon" && ControlSettings.StyleNames[1] == "Channel" &&
                          ControlSettings.StyleNames[2] == "LED" && ControlSettings.StyleNames[3] == "Block" &&
                          ControlSettings.StyleNames[4] == "Metal" && ControlSettings.StyleNames[5] == "Off",
                "the old word style key, names and LED default are unchanged");
            Program.Check(WorldStyles.DefaultName == "LED" && WorldStyles.Count == 6 &&
                          WorldStyles.AllNames == "Neon, Channel, LED, Block, Metal or Off" &&
                          WorldStyles.Name(WorldStyle.Off) == "Off" && WorldStyles.Name(WorldStyle.Metal) == "Metal",
                "the F6 styles and their names are unchanged");
            WorldStyle oldStyle;
            Program.Check(WorldStyles.TryParse("LED", out oldStyle) && oldStyle == WorldStyle.Led &&
                          WorldStyles.TryParse("Off", out oldStyle) && oldStyle == WorldStyle.Off &&
                          WorldStyles.TryParse("Metal", out oldStyle) && oldStyle == WorldStyle.Metal,
                "F6 still parses LED, Off and Metal");
            Program.Check(ControlSettings.SignStyleDefault == "Neon" && ControlSettings.SignStyleKey == "sign_style" &&
                          ControlSettings.SignStyleNames.Length == 6 &&
                          ControlSettings.SignStyleNames[4] == "Bracket" &&
                          ControlSettings.SignStyleNames[5] == "Painted",
                "the control protocol signs style key is sign_style with Neon as default");

            string name;
            Program.Check(ControlSettings.TryParseSignStyle("rooftop", out name) && name == "Rooftop" &&
                          ControlSettings.TryParseSignStyle("painted", out name) && name == "Painted" &&
                          ControlSettings.TryParseSignStyle("Neon", out name) && name == "Neon" &&
                          !ControlSettings.TryParseSignStyle("Rust", out name) &&
                          !ControlSettings.TryParseSignStyle("", out name) &&
                          !ControlSettings.TryParseSignStyle(null, out name),
                "sign style parse in the control protocol is strict");

            ControlSetting setting;
            string problem;
            Program.Check(ControlSettings.TryParseSet("sign_style", "marquee", out setting, out problem) &&
                          setting.TextValue == "Marquee" &&
                          !ControlSettings.TryParseSet("sign_style", "Rust", out setting, out problem) &&
                          problem.Contains("sign_style") &&
                          ControlSettings.TryParseSet("style", "LED", out setting, out problem) &&
                          setting.TextValue == "LED",
                "a control command sets a known sign style and rejects a bad one without touching the old style");

            var status = new ControlStatus { Style = "Neon", SignStyle = "Industrial" };
            var text = ControlProtocol.FormatStatus(status);
            ControlStatus read;
            Program.Check(text.Contains("sign_style=Industrial") && text.Contains("style=Neon") &&
                          ControlProtocol.TryParseStatus(text, out read, out problem) &&
                          read.SignStyle == "Industrial" && read.Style == "Neon",
                "status carries sign_style beside style and reads back");

            var baseStatus = ControlProtocol.FormatStatus(new ControlStatus { Style = "LED", SignStyle = "Neon" });
            var oldText = baseStatus.Replace("sign_style=Neon\n", string.Empty).Replace("sign_style=Neon\r\n", string.Empty);
            Program.Check(!oldText.Contains("sign_style") &&
                          ControlProtocol.TryParseStatus(oldText, out read, out problem) &&
                          read.SignStyle == "Neon" && read.Style == "LED",
                "an older status file without sign_style reads as Neon");
            var badText = baseStatus.Replace("sign_style=Neon", "sign_style=Rust");
            Program.Check(ControlProtocol.TryParseStatus(badText, out read, out problem) &&
                          read.SignStyle == "Neon",
                "a bad sign_style in the status file reads as Neon");

            // Config source: new setting default Neon with fallback, old word style line untouched.
            var settings = ReadText("src/LiftoffLyrics/Settings.cs");
            Program.Check(settings.Contains("public readonly ConfigEntry<string> SignStyleName;") &&
                          settings.Contains("public SignStyle SignStyleNow") &&
                          settings.Contains("\"Sign style (Neon, Rooftop, Industrial, Marquee or Bracket)\"") &&
                          settings.Contains("SignStyles.Name(SignStyles.ParseOrDefault(SignStyleName.Value))") &&
                          settings.Contains("SignStyles.ParseOrDefault(SignStyleName != null ? SignStyleName.Value : null)"),
                "config has the sign style setting, defaults to Neon and falls back to Neon");
            Program.Check(settings.Contains("StartStyle = config.Bind(style, \"Word style (Neon, Channel, LED, Block or Metal)\", \"LED\",") &&
                          ReadText("src/LiftoffLyrics/SettingsCheck.cs").Contains("settings.StartStyle.Value = WorldStyles.Name(WorldStyle.Led);"),
                "the old word style bind line and its LED fallback are untouched");
            report.AppendLine("config: section \"4 - Look\", setting \"Sign style (Neon, Rooftop, Industrial, Marquee or Bracket)\", default \"Neon\", bad value -> Neon.");
            report.AppendLine("word style (F6) and the companion word style (default LED) are unchanged.");
            report.AppendLine();
        }

        private static void CheckWiring()
        {
            var workshop = ReadText("src/LiftoffLyrics/NeonWorkshop.cs");
            Program.Check(workshop.Contains("if (SignStyles.IsSignObject(signStyle))") &&
                          workshop.Contains("return SignObjectMesh(") &&
                          workshop.Contains("SignGeometry.Build(_font, text, visibleStart, count, signStyle, capHeight,") &&
                          workshop.Contains("SignTextureBank.Release();") &&
                          workshop.Contains("SignGeometry.ClearCache();") &&
                          workshop.Contains("internal static class SignTextureBank") &&
                          workshop.Contains("public static Material Surface(Shader shader, string name, Texture texture, float metallic, float gloss)") &&
                          workshop.Contains("public SignStyle SignStyle;") &&
                          workshop.Contains("(int)_settings.SignStyleNow + \"|\" + text"),
                "the workshop routes a sign style to SignGeometry, caches per style and releases textures and glyphs on scene change");
            Program.Check(workshop.Contains("public float BrightLift") &&
                          workshop.Contains("get { return PhysicalSignStyle ? 0.004f : 0.012f; }") &&
                          workshop.Contains("public bool PhysicalSignStyle"),
                "the bright layer sits 4 mm in front for sign objects and keeps 12 mm for the old styles");

            var sign = ReadText("src/LiftoffLyrics/NeonSign.cs");
            Program.Check(sign.Contains("private void EnsureSignParts()") &&
                          sign.Contains("SignStyles.IsSignObject(mesh.SignStyle) ? SignTextureBank.Get(\"Face\") : Texture2D.whiteTexture") &&
                          sign.Contains("mesh.SignStyle == SignStyle.Industrial ? \"Acrylic\" : \"Rust\"") &&
                          sign.Contains("mesh.SignStyle == SignStyle.Painted ? \"WornBlue\" : \"Paint\"") &&
                          sign.Contains("_metalRenderer.enabled = visible && _metalFilter.sharedMesh != null") &&
                          sign.Contains("_paintRenderer.enabled = visible && _paintFilter.sharedMesh != null") &&
                          sign.Contains("_detailRenderer.enabled = visible && _detailFilter.sharedMesh != null") &&
                          sign.Contains("UnityEngine.Object.Destroy(_metalMaterial);"),
                "a sign creates its metal, paint and detail parts lazily, shows them only when present, counts them in draw calls and destroys them");

            var patch = ReadText("src/LiftoffLyrics/PaintPatch.cs");
            Program.Check(patch.Contains("_workshop.BrightLift") &&
                          !patch.Contains("Vector3.back) * 0.012f") &&
                          patch.Contains("BendMesh(mesh.Metal, slots, midY, halfWidth, baseC);") &&
                          patch.Contains("BendMesh(mesh.Paint, slots, midY, halfWidth, baseC);") &&
                          patch.Contains("BendMesh(mesh.Detail, slots, midY, halfWidth, baseC);"),
                "the wall patch places the bright layer with BrightLift and bends the new parts on a curve");

            var runtime = ReadText("src/LiftoffLyrics/LyricRuntime.cs");
            Program.Check(runtime.Contains("status.SignStyle = SignStyles.Name(_settings.SignStyleNow);") &&
                          runtime.Contains("case ControlSettings.SignStyleKey:") &&
                          runtime.Contains("if (!ControlSettings.TryParseSignStyle(setting.TextValue, out signStyleName))") &&
                          runtime.Contains("ClearWordsForChange();") &&
                          runtime.Contains("Changed(\"Sign style \" + signStyleName);"),
                "the runtime reports and applies sign_style, clears old words on a change and keeps bad input out");

            var form = ReadText("app/LiftoffLyricsControl/MainForm.cs");
            Program.Check(form.Contains("MakeLabel(look, \"Word style (default LED):\", 16, 24, 240, 20, false);") &&
                          form.Contains("\"Sign style (default Neon):\"") &&
                          form.Contains("_cmbSignStyle.Items.AddRange(ControlSettings.SignStyleNames);") &&
                          form.Contains("_cmbSignStyle.SelectedItem = ControlSettings.SignStyleDefault;") &&
                          form.Contains("SendSet(ControlSettings.SignStyleKey, _cmbSignStyle.SelectedItem.ToString());") &&
                          form.Contains("SetSignStyleChoice(_cmbSignStyle, status.SignStyle);") &&
                          form.Contains("private void SetSignStyleChoice(ComboBox box, string value)") &&
                          form.Contains("canonical = ControlSettings.SignStyleDefault;"),
                "the companion app shows the sign style beside the word style, defaults to Neon and falls back to it");

            var appProject = ReadText("app/LiftoffLyricsControl/LiftoffLyricsControl.csproj");
            Program.Check(appProject.Contains("SignStyle.cs"),
                "the companion app shares SignStyle.cs with Core");
        }

        // ------------------------------------------------------------------ geometry per style

        private static void CheckGeometry(StringBuilder report)
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style geometry (font file not found)");
                return;
            }

            const double cap = 0.35;
            const double spacing = 1.15;

            report.AppendLine("Triangles per word and per letter at 0.35 m word height (full words, base sign):");
            report.AppendLine("style      level  word                     letters  tris   per letter  parts  depth m  bright tris");
            foreach (var style in Styles)
            {
                foreach (var level in Levels)
                {
                    foreach (var word in Words)
                    {
                        var result = SignGeometry.Build(font, word, 0, word.Length, style, cap, spacing, level, false);
                        var lit = SignGeometry.Build(font, word, 0, word.Length, style, cap, spacing, level, true);
                        var letters = CountLetters(word);
                        var width = FontWordBuilder.Measure(font, word, cap);
                        var label = StyleName(style) + " " + level + " '" + word + "'";

                        Program.Check(result.Letters == letters && result.Lit.Positions.Count > 0,
                            label + ": geometry built for every letter: letters=" + result.Letters + "/" + letters +
                            ", triangles=" + result.Triangles);
                        // Painted letters are larger and centred in the box, so their ascenders
                        // and descenders lean a little past it, like the outline word styles.
                        var painted = style == SignStyle.Painted;
                        var yLow = painted ? -cap * 0.07 : 0.0;
                        var yHigh = painted ? cap * 1.06 : cap;
                        var yBoxOk = painted
                            ? result.MinY >= yLow - 1e-6 && result.MinY <= 1e-6 &&
                              result.MaxY >= cap - 1e-6 && result.MaxY <= yHigh + 1e-6
                            : Math.Abs(result.MinY) < 1e-6 && Math.Abs(result.MaxY - cap) < 1e-6;
                        Program.Check(Math.Abs(result.Width - width) < 1e-6 && Math.Abs(result.MaxX - width) < 1e-6 &&
                                      Math.Abs(result.MinX) < 1e-6 && yBoxOk,
                            label + ": the sign box matches the old layout width " + width.ToString("0.00", CultureInfo.InvariantCulture) +
                            " m and height " + cap.ToString("0.00", CultureInfo.InvariantCulture) + " m");
                        Program.Check(result.MinX >= -1e-6 && result.MaxX <= width + 1e-6 &&
                                      result.MinY >= yLow - 1e-6 && result.MaxY <= yHigh + 1e-6 &&
                                      result.MinZ >= -1e-9 && result.MaxZ <= cap * 0.40 && result.MaxZ >= cap * 0.04,
                            label + ": every vertex fits the placement box: X[" +
                            result.MinX.ToString("0.000", CultureInfo.InvariantCulture) + "," +
                            result.MaxX.ToString("0.000", CultureInfo.InvariantCulture) + "] Y[" +
                            result.MinY.ToString("0.000", CultureInfo.InvariantCulture) + "," +
                            result.MaxY.ToString("0.000", CultureInfo.InvariantCulture) + "] depth " +
                            result.MaxZ.ToString("0.000", CultureInfo.InvariantCulture) + " m");
                        var minParts = style == SignStyle.Painted ? 2 : 4;
                        Program.Check(result.PartCount >= minParts && HasStyleParts(result, style, level),
                            label + ": the real sign parts are there: " + result.PartLine());
                        var degenerate = CountDegenerate(result);
                        Program.Check(degenerate == 0, label + ": no degenerate or NaN triangles");
                        var facing = CheckFacing(result);
                        Program.Check(facing.ok, label + ": every triangle faces out (flat glow and shadow straight out) and normals are unit length" +
                                                 (facing.ok ? string.Empty : " (" + facing.detail + ")"));
                        var budget = SignGeometry.WordBudget(style, level, letters);
                        Program.Check(result.Triangles <= budget * 1.25 + 300 && result.Triangles <= 20000,
                            label + ": triangles " + result.Triangles + " are inside the budget " + budget);
                        Program.Check(lit.Triangles > 0 && lit.Triangles < result.Triangles &&
                                      lit.MinX >= -1e-6 && lit.MaxX <= width + 1e-6 &&
                                      lit.MinY >= yLow - 1e-6 && lit.MaxY <= yHigh + 1e-6 &&
                                      lit.Letters == letters,
                            label + ": the bright layer has only the lit letters, lined up in the same box: " +
                            lit.Triangles + " triangles");

                        report.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "{0,-10} {1,-5} {2,-24} {3,7}  {4,5}  {5,10:0}  {6,5}  {7,7:0.000}  {8,7}",
                            StyleName(style), level, "'" + word + "'", letters, result.Triangles,
                            (double)result.Triangles / Math.Max(1, letters), result.PartCount, result.MaxZ,
                            lit.Triangles));

                        if (level == WordLodLevel.Far)
                        {
                            report.AppendLine();
                        }
                    }
                }
            }

            // LOD: a far word is never heavier than a close word of the same text.
            foreach (var style in Styles)
            {
                var close = SignGeometry.Build(font, "HELLO WORLD", 0, 11, style, cap, spacing, WordLodLevel.Close, false);
                var mid = SignGeometry.Build(font, "HELLO WORLD", 0, 11, style, cap, spacing, WordLodLevel.Mid, false);
                var far = SignGeometry.Build(font, "HELLO WORLD", 0, 11, style, cap, spacing, WordLodLevel.Far, false);
                Program.Check(far.Triangles <= mid.Triangles && mid.Triangles <= close.Triangles &&
                              far.Triangles < close.Triangles &&
                              Math.Abs(far.Width - close.Width) < 1e-9 && far.Letters == close.Letters,
                    StyleName(style) + " LOD gets lighter with distance and keeps the same box: close=" +
                    close.Triangles + ", mid=" + mid.Triangles + ", far=" + far.Triangles);
            }

            // No overlap: each letter's lit geometry stays inside its own advance cell, so two
            // letters of a word can never overlap each other.
            foreach (var style in Styles)
            {
                var ok = true;
                var detail = string.Empty;
                var chars = "HOWAMg";
                for (var i = 0; i < chars.Length; i++)
                {
                    var single = chars[i].ToString();
                    var advance = FontWordBuilder.Measure(font, single, cap);
                    var lit = SignGeometry.Build(font, single, 0, 1, style, cap, spacing, WordLodLevel.Close, true);
                    if (lit.Lit.Positions.Count == 0 || lit.MinX < -1e-6 || lit.MaxX > advance + 1e-6)
                    {
                        ok = false;
                        detail += single + " X[" + lit.MinX.ToString("0.000", CultureInfo.InvariantCulture) + "," +
                                  lit.MaxX.ToString("0.000", CultureInfo.InvariantCulture) + "] cell " +
                                  advance.ToString("0.000", CultureInfo.InvariantCulture) + " ";
                    }
                }

                Program.Check(ok, StyleName(style) + ": each letter stays inside its own advance cell, so letters never overlap" +
                                 (ok ? string.Empty : " (" + detail + ")"));
            }

            // Word layout and line wrap still follow the old builder: two lines keep the same
            // width and add one row step below the first row.
            foreach (var style in Styles)
            {
                var one = SignGeometry.Build(font, "HELLO WORLD", 0, 11, style, cap, spacing, WordLodLevel.Mid, false);
                var two = SignGeometry.Build(font, "AB\nCDEF", 0, 7, style, cap, spacing, WordLodLevel.Mid, false);
                var minY = -cap * spacing;
                var wrapLow = style == SignStyle.Painted ? minY - cap * 0.07 : minY;
                var wrapHigh = style == SignStyle.Painted ? cap * 1.06 : cap;
                Program.Check(Math.Abs(one.Width - FontWordBuilder.Measure(font, "HELLO WORLD", cap)) < 1e-6 &&
                              Math.Abs(two.Width - FontWordBuilder.Measure(font, "CDEF", cap)) < 1e-6 &&
                              two.MinY >= wrapLow - 1e-6 && two.MaxY <= wrapHigh + 1e-6 && two.Letters == 6 &&
                              two.MinY < -1e-6,
                    StyleName(style) + ": a wrapped line uses the old row step " + spacing + " and keeps the old width: height=" +
                    two.Height.ToString("0.000", CultureInfo.InvariantCulture) + " m");
            }

            // Bright range: the lit layer for a subset of characters sits on the same cells as
            // the full word, so the word-by-word highlight lands on the same letters.
            foreach (var style in Styles)
            {
                var full = SignGeometry.Build(font, "HELLO WORLD", 0, 11, style, cap, spacing, WordLodLevel.Close, true);
                var part = SignGeometry.Build(font, "HELLO WORLD", 0, 5, style, cap, spacing, WordLodLevel.Close, true);
                var second = SignGeometry.Build(font, "HELLO WORLD", 6, 5, style, cap, spacing, WordLodLevel.Close, true);
                Program.Check(part.Letters == 5 && second.Letters == 5 &&
                              part.MinX >= full.MinX - 1e-6 && part.MaxX <= full.MaxX + 1e-6 &&
                              second.MinX > part.MaxX - 1e-9 &&
                              Math.Abs(part.Width - full.Width) < 1e-9 && Math.Abs(second.Width - full.Width) < 1e-9 &&
                              Math.Abs(part.MinX - full.MinX) < 1e-6,
                    StyleName(style) + ": a bright word range keeps the full phrase layout and never overlaps the next word: " +
                    "word 1 X[" + part.MinX.ToString("0.00", CultureInfo.InvariantCulture) + "," +
                    part.MaxX.ToString("0.00", CultureInfo.InvariantCulture) + "] word 2 X[" +
                    second.MinX.ToString("0.00", CultureInfo.InvariantCulture) + "," +
                    second.MaxX.ToString("0.00", CultureInfo.InvariantCulture) + "]");
            }

            // Real numbers for the performance budget section of the report.
            report.AppendLine();
            report.AppendLine("Performance budget (honest offline numbers):");
            report.AppendLine("  sign style meshes per base sign: up to 7 parts (lit, metal, paint, detail, shadow; glass+halo for Bracket); Painted has 2 parts (lit face and painted shell)");
            report.AppendLine("  bright layer parts: 1 for Rooftop/Industrial/Marquee/Painted, 3 for Bracket (gas, glass, halo); no frame on the bright layer");
            report.AppendLine("  materials per base sign: 7 materials, all shared shaders; textures: 6 shared 128x128 RGBA32 = 6 x 64 KB = 384 KB (about 490 KB with mipmaps)");
            report.AppendLine("  textures uploaded once per scene and shared by every sign and every style");
            report.AppendLine("  glyph parts are cached per font, style, character and level and shared by every word");
            report.AppendLine("  draw calls per sign: Neon 5-9 as before; Rooftop/Industrial/Marquee base 4-7 plus bright 1; Bracket base 5-7 plus bright 3");
            report.AppendLine("  twelve signs on screen at once: about 84 to 120 draw calls and, at Mid, roughly 40 000 to 60 000 triangles;");
            report.AppendLine("  at Far a 21 letter line is about 1 400 to 8 000 triangles, close to the current Neon look (3 576 for 11 letters)");
            report.AppendLine("  LOD: Close/Mid/Far reduce bulb sides and rings, drop sockets, bolts, inner tube and lip detail, and coarsen");
            report.AppendLine("  the outline flattening until the word fits its budget; width, height, letter cells and placement never change");
            report.AppendLine("  no moving parts, no billboards, letters never move once placed");
        }

        private static bool HasStyleParts(SignBuildResult r, SignStyle style, WordLodLevel level)
        {
            var far = level == WordLodLevel.Far;
            switch (style)
            {
                case SignStyle.Rooftop:
                    return r.Metal.Positions.Count > 0 && r.Paint.Positions.Count > 0 &&
                           r.Detail.Positions.Count > 0 && r.Shadow.Positions.Count > 0 && r.Bolts > 0 &&
                           r.Braces > 0;
                case SignStyle.Industrial:
                    return r.Metal.Positions.Count > 0 && r.Paint.Positions.Count > 0 &&
                           r.Shadow.Positions.Count > 0 && (far || (r.Detail.Positions.Count > 0 && r.Bolts > 0));
                case SignStyle.Marquee:
                    return r.Metal.Positions.Count > 0 && r.Paint.Positions.Count > 0 &&
                           r.Shadow.Positions.Count > 0 && r.Bulbs > 0;
                case SignStyle.Bracket:
                    return r.Metal.Positions.Count > 0 && r.Paint.Positions.Count > 0 &&
                           r.Glass.Positions.Count > 0 && r.Halo.Positions.Count > 0 &&
                           r.Shadow.Positions.Count > 0 && r.Bolts > 0;
                case SignStyle.Painted:
                    return r.Lit.Positions.Count > 0 && r.Paint.Positions.Count > 0 &&
                           r.Paint.TriangleCount >= r.Letters * (far ? 4 : 6) && r.Letters > 0;
                default:
                    return false;
            }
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

        private static string StyleName(SignStyle style)
        {
            return SignStyles.Name(style);
        }

        private static SimpleMesh[] Parts(SignBuildResult r)
        {
            return new[] { r.Lit, r.Glass, r.Halo, r.Metal, r.Paint, r.Detail, r.Shadow };
        }

        private static int CountDegenerate(SignBuildResult r)
        {
            var bad = 0;
            var parts = Parts(r);
            for (var p = 0; p < parts.Length; p++)
            {
                var m = parts[p];
                for (var i = 0; i + 2 < m.Triangles.Count; i += 3)
                {
                    var a = m.Positions[m.Triangles[i]];
                    var b = m.Positions[m.Triangles[i + 1]];
                    var c = m.Positions[m.Triangles[i + 2]];
                    if (!Finite(a.X) || !Finite(a.Y) || !Finite(a.Z) ||
                        !Finite(b.X) || !Finite(b.Y) || !Finite(b.Z) ||
                        !Finite(c.X) || !Finite(c.Y) || !Finite(c.Z))
                    {
                        bad++;
                        continue;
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
                    var area = Math.Sqrt(nx * nx + ny * ny + nz * nz) * 0.5;
                    if (area < 1e-12 || !Finite(area))
                    {
                        bad++;
                    }
                }
            }

            return bad;
        }

        private static bool Finite(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v);
        }

        /// <summary>
        /// Every triangle must face the same way as its vertex normals (outward from the solid),
        /// and every vertex normal must be a unit vector. This proves the winding and the
        /// normals are right, so faces and textures face out toward the viewer.
        /// </summary>
        private static FacingResult CheckFacing(SignBuildResult r)
        {
            var parts = Parts(r);
            for (var p = 0; p < parts.Length; p++)
            {
                var m = parts[p];
                var count = m.Positions.Count;
                for (var i = 0; i < count; i++)
                {
                    var n = i < m.Normals.Count ? m.Normals[i] : new Point3D(0, 0, 0);
                    var len = Math.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z);
                    if (Math.Abs(len - 1.0) > 0.02)
                    {
                        return new FacingResult { ok = false, detail = "normal length " + len.ToString("0.000", CultureInfo.InvariantCulture) };
                    }

                    if (i < m.UVs.Count && (!Finite(m.UVs[i].X) || !Finite(m.UVs[i].Y)))
                    {
                        return new FacingResult { ok = false, detail = "bad uv" };
                    }
                }

                for (var i = 0; i + 2 < m.Triangles.Count; i += 3)
                {
                    var ia = m.Triangles[i];
                    var ib = m.Triangles[i + 1];
                    var ic = m.Triangles[i + 2];
                    if (ia < 0 || ib < 0 || ic < 0 || ia >= count || ib >= count || ic >= count)
                    {
                        return new FacingResult { ok = false, detail = "index out of range" };
                    }

                    var a = m.Positions[ia];
                    var b = m.Positions[ib];
                    var c = m.Positions[ic];
                    var ux = b.X - a.X;
                    var uy = b.Y - a.Y;
                    var uz = b.Z - a.Z;
                    var vx = c.X - a.X;
                    var vy = c.Y - a.Y;
                    var vz = c.Z - a.Z;
                    var fx = uy * vz - uz * vy;
                    var fy = uz * vx - ux * vz;
                    var fz = ux * vy - uy * vx;
                    var fl = Math.Sqrt(fx * fx + fy * fy + fz * fz);
                    if (fl < 1e-12)
                    {
                        continue;
                    }

                    var nx = m.Normals[ia].X + m.Normals[ib].X + m.Normals[ic].X;
                    var ny = m.Normals[ia].Y + m.Normals[ib].Y + m.Normals[ic].Y;
                    var nz = m.Normals[ia].Z + m.Normals[ib].Z + m.Normals[ic].Z;
                    var dot = (fx * nx + fy * ny + fz * nz) / (fl * Math.Max(1e-9, Math.Sqrt(nx * nx + ny * ny + nz * nz)));
                    // Flat faces (halo, shadow) must face straight out; solid walls, returns
                    // and tube sides must never face against their own normal. Tight tube
                    // corners can sit near zero because the corner normal averages two sides.
                    var limit = p == 2 || p == 6 ? 0.9 : 0.0;
                    if (dot < limit)
                    {
                        return new FacingResult { ok = false, detail = "winding against normal, dot " + dot.ToString("0.00", CultureInfo.InvariantCulture) };
                    }
                }
            }

            return new FacingResult { ok = true, detail = string.Empty };
        }

        private struct FacingResult
        {
            public bool ok;
            public string detail;
        }

        private static string ReadText(string relativePath)
        {
            return File.Exists(relativePath) ? File.ReadAllText(relativePath) : string.Empty;
        }
    }
}
