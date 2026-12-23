using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.158.0 offline checks for round 1 "styles in use": every sign style uses the same
    /// placement box, letter cells, wrap, bright word range, emphasis and colour paths as
    /// the old look, and a live style switch clears the old words and frees the old-style
    /// meshes and glyphs, so nothing of the old style stays behind.
    /// </summary>
    internal static class SignStyleUseCheck
    {
        private static readonly SignStyle[] AllStyles =
        {
            SignStyle.Neon, SignStyle.Rooftop, SignStyle.Industrial, SignStyle.Marquee, SignStyle.Bracket,
            SignStyle.Painted
        };

        private static readonly SignStyle[] Objects =
        {
            SignStyle.Rooftop, SignStyle.Industrial, SignStyle.Marquee, SignStyle.Bracket,
            SignStyle.Painted
        };

        public static void Run()
        {
            Program.Section("sign styles in use 1.158.0: switching, placement, wrap, highlight and colour");
            CheckBrightWordRanges();
            CheckSameBoxEveryStyle();
            CheckPerLetterFitEveryStyle();
            CheckCacheHasNoStaleStyle();
            CheckSwitchProtocol();
            CheckRuntimeSwitchWiring();
            CheckSharedBehaviourWiring();
        }

        // ------------------------------------------------------------------ bright word ranges

        private static void CheckBrightWordRanges()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style bright word ranges (font file not found)");
                return;
            }

            const double cap = 0.35;
            const double spacing = 1.15;
            string[] lines = { "HELLO WORLD", "Flying through the night", "one two three four" };
            foreach (var text in lines)
            {
                var ranges = WordRanges(text);
                foreach (var style in Objects)
                {
                    var full = SignGeometry.Build(font, text, 0, text.Length, style, cap, spacing,
                        WordLodLevel.Close, true);
                    var ok = full.Letters > 0;
                    var detail = new StringBuilder();
                    var lastMax = full.MinX - 1e-9;
                    var total = 0;
                    for (var w = 0; w < ranges.Count; w++)
                    {
                        var start = ranges[w][0];
                        var end = ranges[w][1];
                        var count = end - start;
                        var lit = SignGeometry.Build(font, text, start, count, style, cap, spacing,
                            WordLodLevel.Close, true);
                        var letters = CountLetters(text, start, end);
                        total += lit.Letters;
                        // The bright layer for one word must hold exactly the letters of that
                        // word, sit on the same cells as the full phrase and never reach the
                        // next word. The call uses the same (start, end) pair the runtime
                        // passes, so a workshop that treats the end index as a count fails here.
                        if (lit.Letters != letters || lit.MinX < full.MinX - 1e-6 ||
                            lit.MaxX > full.MaxX + 1e-6 || lit.MinX < lastMax ||
                            Math.Abs(lit.Width - full.Width) > 1e-9)
                        {
                            ok = false;
                            detail.Append("word " + w + " [" + start + "," + end + ") letters " +
                                          lit.Letters + "/" + letters + " X[" +
                                          lit.MinX.ToString("0.00", CultureInfo.InvariantCulture) + "," +
                                          lit.MaxX.ToString("0.00", CultureInfo.InvariantCulture) + "] ");
                        }

                        if (lit.Letters > 0)
                        {
                            lastMax = lit.MaxX;
                        }
                    }

                    Program.Check(ok && total == full.Letters,
                        SignStyles.Name(style) + " '" + text + "': each word highlight range lights only that word's " +
                        total + " letters on the full phrase layout, in order, with no overlap" +
                        (ok ? string.Empty : " (" + detail + ")"));
                }
            }

            // The workshop must turn the end index into a count for a sign object.
            var workshop = ReadText("src/LiftoffLyrics/NeonWorkshop.cs");
            Program.Check(workshop.Contains("count = Math.Max(0, Math.Min(text.Length - visibleStart, visibleChars - visibleStart));") &&
                          workshop.Contains("if (litOnly)"),
                "the workshop measures the sign-object bright count from visibleStart, so BrightRange lights the right word");
        }

        private static List<int[]> WordRanges(string text)
        {
            var list = new List<int[]>();
            var start = -1;
            for (var i = 0; i <= text.Length; i++)
            {
                var isLetter = i < text.Length && text[i] != ' ' && text[i] != '\n' && text[i] != '\r';
                if (isLetter && start < 0)
                {
                    start = i;
                }
                else if (!isLetter && start >= 0)
                {
                    list.Add(new[] { start, i });
                    start = -1;
                }
            }

            return list;
        }

        private static int CountLetters(string text, int start, int end)
        {
            var n = 0;
            for (var i = start; i < end && i < text.Length; i++)
            {
                if (text[i] != ' ' && text[i] != '\n' && text[i] != '\r')
                {
                    n++;
                }
            }

            return n;
        }

        // ------------------------------------------------------------------ same box every style

        private static void CheckSameBoxEveryStyle()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style shared box (font file not found)");
                return;
            }

            const double cap = 0.35;
            const double spacing = 1.15;
            string[] words = { "HELLO WORLD", "Flying through the night", "i l l . , ' !", "AB\nCDEF", "WWWW", "MMMM" };
            foreach (var word in words)
            {
                var refBox = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Rooftop, cap, spacing,
                    WordLodLevel.Close, false);
                var ok = true;
                var detail = string.Empty;
                SignBuildResult paintedFirst = null;
                for (var s = 0; s < AllStyles.Length; s++)
                {
                    var style = AllStyles[s];
                    if (style == SignStyle.Neon)
                    {
                        continue;
                    }

                    foreach (var level in new[] { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far })
                    {
                        var b = SignGeometry.Build(font, word, 0, word.Length, style, cap, spacing, level, false);
                        bool boundsOk;
                        if (style == SignStyle.Painted)
                        {
                            // Painted letters are bigger and centred in the box; the ascenders
                            // and descenders lean a little past it, like the outline word styles.
                            // The width and the shared placement box stay the same.
                            boundsOk = Math.Abs(b.Width - refBox.Width) <= 1e-9 &&
                                       Math.Abs(b.Height - refBox.Height) <= 1e-9 &&
                                       Math.Abs(b.MinX - refBox.MinX) <= 1e-9 &&
                                       Math.Abs(b.MaxX - refBox.MaxX) <= 1e-9 &&
                                       b.MinY >= refBox.MinY - cap * 0.18 - 1e-6 &&
                                       b.MinY <= refBox.MinY + 1e-6 &&
                                       b.MaxY <= refBox.MaxY + cap * 0.20 + 1e-6 &&
                                       b.MaxY >= refBox.MaxY - 1e-9 &&
                                       (paintedFirst == null ||
                                        (Math.Abs(b.MinY - paintedFirst.MinY) <= 5e-4 &&
                                         Math.Abs(b.MaxY - paintedFirst.MaxY) <= 5e-4)) &&
                                       b.Letters == refBox.Letters;
                            if (paintedFirst == null)
                            {
                                paintedFirst = b;
                            }
                        }
                        else
                        {
                            boundsOk = Math.Abs(b.Width - refBox.Width) <= 1e-9 &&
                                       Math.Abs(b.Height - refBox.Height) <= 1e-9 &&
                                       Math.Abs(b.MinX - refBox.MinX) <= 1e-9 &&
                                       Math.Abs(b.MaxX - refBox.MaxX) <= 1e-9 &&
                                       Math.Abs(b.MinY - refBox.MinY) <= 1e-9 &&
                                       Math.Abs(b.MaxY - refBox.MaxY) <= 1e-9 &&
                                       b.Letters == refBox.Letters;
                        }

                        if (!boundsOk)
                        {
                            ok = false;
                            detail += SignStyles.Name(style) + "/" + level + " ";
                        }
                    }
                }

                var lastLine = word.IndexOf('\n') < 0 ? word : word.Substring(word.IndexOf('\n') + 1);
                var oldWidth = FontWordBuilder.Measure(font, lastLine, cap);
                var wrapOk = Math.Abs(refBox.Width - oldWidth) < 1e-6 &&
                             (word.IndexOf('\n') < 0 || refBox.Height > cap * 0.99);
                Program.Check(ok && wrapOk,
                    "'" + word.Replace("\n", "\\n") + "': all six styles and all three LOD levels give the same placement box " +
                    refBox.Width.ToString("0.000", CultureInfo.InvariantCulture) + " x " +
                    refBox.Height.ToString("0.000", CultureInfo.InvariantCulture) + " m, so fit, wrap and floor rules match" +
                    (ok ? string.Empty : " (" + detail + ")"));
            }
        }

        // ------------------------------------------------------------------ per-letter fit every style

        private static void CheckPerLetterFitEveryStyle()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style per-letter fit (font file not found)");
                return;
            }

            const double cap = 0.35;
            const double spacing = 1.15;
            string chars = "MWmil.,'!Hg";
            foreach (var style in Objects)
            {
                var ok = true;
                var detail = string.Empty;
                foreach (var level in new[] { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far })
                {
                    for (var i = 0; i < chars.Length; i++)
                    {
                        var single = chars[i].ToString();
                        var cell = FontWordBuilder.Measure(font, single, cap);
                        var lit = SignGeometry.Build(font, single, 0, 1, style, cap, spacing, level, true);
                        if (cell <= 0.0)
                        {
                            continue;
                        }

                        if (lit.Letters == 1 && (lit.MinX < -1e-6 || lit.MaxX > cell + 1e-6))
                        {
                            ok = false;
                            detail += single + "/" + level + " X[" + lit.MinX.ToString("0.000", CultureInfo.InvariantCulture) +
                                      "," + lit.MaxX.ToString("0.000", CultureInfo.InvariantCulture) + "] cell " +
                                      cell.ToString("0.000", CultureInfo.InvariantCulture) + " ";
                        }
                    }
                }

                Program.Check(ok, SignStyles.Name(style) +
                    ": narrow and wide letters stay inside the same advance cell at Close, Mid and Far, so per-letter fit is unchanged" +
                    (ok ? string.Empty : " (" + detail + ")"));
            }
        }

        // ------------------------------------------------------------------ cache has no stale style

        private static void CheckCacheHasNoStaleStyle()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style cache isolation (font file not found)");
                return;
            }

            const double cap = 0.35;
            const double spacing = 1.15;
            var fresh = new Dictionary<SignStyle, int>();
            SignGeometry.ClearCache();
            foreach (var style in Objects)
            {
                fresh[style] = SignGeometry.Build(font, "HELLO WORLD", 0, 11, style, cap, spacing,
                    WordLodLevel.Close, false).Triangles;
            }

            // Switch styles round and round on a warm cache: every build must match a fresh
            // one, so no mesh or glyph of another style can be handed out.
            var ok = true;
            var detail = string.Empty;
            for (var round = 0; round < 3; round++)
            {
                for (var i = 0; i < Objects.Length; i++)
                {
                    for (var j = 0; j < Objects.Length; j++)
                    {
                        var style = Objects[(i + j) % Objects.Length];
                        var b = SignGeometry.Build(font, "HELLO WORLD", 0, 11, style, cap, spacing,
                            WordLodLevel.Close, false);
                        if (b.Triangles != fresh[style])
                        {
                            ok = false;
                            detail += SignStyles.Name(style) + "=" + b.Triangles + "/" + fresh[style] + " ";
                        }
                    }

                    SignGeometry.ClearCache();
                }
            }

            SignGeometry.ClearCache();
            Program.Check(ok, "switching sign styles twelve times never hands out a mesh or glyph of another style" +
                             (ok ? string.Empty : " (" + detail + ")"));
        }

        // ------------------------------------------------------------------ protocol switch sequence

        private static void CheckSwitchProtocol()
        {
            var ok = true;
            var detail = string.Empty;
            foreach (var name in SignStyles.Names)
            {
                ControlSetting setting;
                string problem;
                if (!ControlSettings.TryParseSet("sign_style", name.ToLowerInvariant(), out setting, out problem) ||
                    setting.Key != "sign_style" || setting.TextValue != name)
                {
                    ok = false;
                    detail += name + " set ";
                }

                var status = new ControlStatus { Style = "LED", SignStyle = name };
                var text = ControlProtocol.FormatStatus(status);
                ControlStatus read;
                if (!ControlProtocol.TryParseStatus(text, out read, out problem) || read.SignStyle != name)
                {
                    ok = false;
                    detail += name + " status ";
                }

                string canonical;
                if (!ControlSettings.TryParseSignStyle(name.ToUpperInvariant(), out canonical) || canonical != name)
                {
                    ok = false;
                    detail += name + " parse ";
                }
            }

            Program.Check(ok, "every sign style sets, reports and reads back through the control protocol" +
                             (ok ? string.Empty : " (" + detail + ")"));
        }

        // ------------------------------------------------------------------ runtime switch wiring

        private static void CheckRuntimeSwitchWiring()
        {
            var workshop = ReadText("src/LiftoffLyrics/NeonWorkshop.cs");
            var start = workshop.IndexOf("public void OnSignStyleChanged()", StringComparison.Ordinal);
            var body = string.Empty;
            if (start >= 0)
            {
                body = workshop.Substring(start, Math.Min(1900, workshop.Length - start));
            }

            Program.Check(body.Length > 0 &&
                          body.Contains("HideAllSigns();") &&
                          body.Contains("entry.Value.SignStyle == current") &&
                          body.Contains("NeonMeshCache.DisposeMesh(entry.Value)") &&
                          body.Contains("_fontMeshes.Remove(drop[i])") &&
                          body.Contains("_meshes.ReleaseAll();") &&
                          body.Contains("SignGeometry.ClearCache();") &&
                          body.Contains("FontWordBuilder.ClearCache();") &&
                          !body.Contains("SignTextureBank.Release()"),
                "a style change stops every live sign, destroys the cached word meshes of every other style and clears the glyph caches, while the shared textures stay");

            var runtime = ReadText("src/LiftoffLyrics/LyricRuntime.cs");
            var apply = runtime.IndexOf("private bool ApplySignStyleNow()", StringComparison.Ordinal);
            var applyBody = apply >= 0 ? runtime.Substring(apply, Math.Min(1400, runtime.Length - apply)) : string.Empty;
            Program.Check(applyBody.Contains("ClearWordsForChange();") &&
                          applyBody.Contains("_workshop.OnSignStyleChanged();") &&
                          applyBody.Contains("_appliedSignStyle = name;") &&
                          runtime.Contains("_settings.SignStyleName.SettingChanged += OnSignStyleSettingChanged;") &&
                          runtime.Contains("_settings.SignStyleName.SettingChanged -= OnSignStyleSettingChanged;") &&
                          runtime.Contains("private void OnSignStyleSettingChanged(object sender, EventArgs e)") &&
                          runtime.Contains("_appliedSignStyle = SignStyles.Name(_settings.SignStyleNow);"),
                "a sign style change from the config file, the config manager or sign_style clears the old words, frees the old meshes and is unsubscribed on shutdown");

            var handler = runtime.IndexOf("case ControlSettings.SignStyleKey:", StringComparison.Ordinal);
            var handlerBody = handler >= 0 ? runtime.Substring(handler, Math.Min(1100, runtime.Length - handler)) : string.Empty;
            Program.Check(handlerBody.Contains("ApplySignStyleNow();") &&
                          handlerBody.Contains("ControlSettings.TryParseSignStyle(setting.TextValue, out signStyleName)") &&
                          handlerBody.Contains("Changed(\"Sign style \" + signStyleName);"),
                "the sign_style control command rejects a bad value and applies a real change once");
        }

        // ------------------------------------------------------------------ shared behaviour paths

        private static void CheckSharedBehaviourWiring()
        {
            var painter = ReadText("src/LiftoffLyrics/SurfacePainter.cs");
            var patch = ReadText("src/LiftoffLyrics/PaintPatch.cs");
            var gate = ReadText("src/LiftoffLyrics/GatePanel.cs");
            var midair = ReadText("src/LiftoffLyrics/MidairView.cs");
            // 1.161.1: wall placement, wrap, gates and mid-air words still use the same rules
            // for every style. The one exception is the Rooftop floor-only placement rule,
            // which lives behind RooftopPlacement.IsFloorOnly and skips cues with no floor spot.
            var painterShared = painter.Replace("SignStyleNow", "")
                .Replace("SignStyle.Neon", "")
                .Replace("wordQuery.SignStyle", "wordQuery.StyleChoice");
            Program.Check(!painterShared.Contains("SignStyle") && !patch.Contains("SignStyle") &&
                          !gate.Contains("SignStyle") && !midair.Contains("SignStyle") &&
                          painter.Contains("RooftopPlacement.IsFloorOnly(_settings.SignStyleNow)") &&
                          painter.Contains("RooftopPlacement.IsValidMount(") &&
                          painter.Contains("RooftopPlacement.NoFloorLogLine"),
                "wall placement, wrap, gates and mid-air words have no per-style branch: every style uses the same rules, except the Rooftop floor-only rule through RooftopPlacement");
            Program.Check(painter.Contains("_workshop.MeasureFor(") &&
                          painter.Contains("patch.Style = _style;") &&
                          patch.Contains("_workshop.MeshShared(") &&
                          patch.Contains("_workshop.MeshOwned(") &&
                          patch.Contains("_workshop.BrightRange(") &&
                          patch.Contains("_sign.SetColour(") &&
                          patch.Contains("_sign.SetEmphasis(") &&
                          patch.Contains("_brightSign.SetEmphasis(") &&
                          patch.Contains("_sign.SetViewDistance("),
                "measure, wrap, bright range, most recent colour and emphasis go through the same wall-piece code for every style");

            var runtime = ReadText("src/LiftoffLyrics/LyricRuntime.cs");
            var next = runtime.IndexOf("private void NextStyle(double now)", StringComparison.Ordinal);
            var nextBody = next >= 0 ? runtime.Substring(next, 2600) : string.Empty;
            Program.Check(nextBody.Contains("WorldStyles.Next(_style)") && !nextBody.Contains("SignStyle"),
                "the F6 word style cycle never reads or writes the sign style");

            // Shared textures keep the same instance every time, so a style switch cannot
            // leave a second copy behind and every sign reuses the one upload.
            Program.Check(ReferenceEquals(SignTextures.Steel, SignTextures.Steel) &&
                          ReferenceEquals(SignTextures.Paint, SignTextures.Paint) &&
                          ReferenceEquals(SignTextures.Rust, SignTextures.Rust) &&
                          ReferenceEquals(SignTextures.Acrylic, SignTextures.Acrylic) &&
                          ReferenceEquals(SignTextures.Face, SignTextures.Face) &&
                          ReferenceEquals(SignTextures.WornBlue, SignTextures.WornBlue) &&
                          ReferenceEquals(SignTextures.ForName("Steel"), SignTextures.ForName("steel")) &&
                          ReferenceEquals(SignTextures.ForName("Bracket"), SignTextures.ForName("Rooftop")),
                "the six sign textures are shared singletons and an unknown texture name falls back to steel");

            var sign = ReadText("src/LiftoffLyrics/NeonSign.cs");
            var show = sign.IndexOf("public void Show(NeonSignMesh mesh", StringComparison.Ordinal);
            var showBody = show >= 0 ? sign.Substring(show, 4800) : string.Empty;
            Program.Check(showBody.Contains("SignTextureBank.Get(mesh.SignStyle == SignStyle.Industrial ? \"Acrylic\" : \"Rust\")") &&
                          showBody.Contains("SignStyles.IsSignObject(mesh.SignStyle) ? SignTextureBank.Get(\"Face\") : Texture2D.whiteTexture") &&
                          showBody.Contains("mesh.SignStyle == SignStyle.Painted ? \"WornBlue\" : \"Paint\"") &&
                          showBody.Contains("_metalFilter.sharedMesh = null;") &&
                          showBody.Contains("_coreMaterial.SetTexture(\"_MainTex\",") &&
                          sign.Contains("UnityEngine.Object.Destroy(_metalMaterial);") &&
                          sign.Contains("UnityEngine.Object.Destroy(_paintMaterial);") &&
                          sign.Contains("UnityEngine.Object.Destroy(_detailMaterial);"),
                "a sign resets every texture slot on Show, hides the metal, paint and detail parts for a style that has none and destroys all three materials on Dispose");

            var form = ReadText("app/LiftoffLyricsControl/MainForm.cs");
            Program.Check(form.Contains("SetSignStyleChoice(_cmbSignStyle, status.SignStyle);") &&
                          form.Contains("SendSet(ControlSettings.SignStyleKey, _cmbSignStyle.SelectedItem.ToString());") &&
                          form.Contains("if (box.Focused)") &&
                          form.Contains("canonical = ControlSettings.SignStyleDefault;"),
                "the companion sign style combo box sends sign_style, refreshes from the status line and falls back to Neon");
        }

        private static string ReadText(string relativePath)
        {
            return File.Exists(relativePath) ? File.ReadAllText(relativePath) : string.Empty;
        }
    }
}
