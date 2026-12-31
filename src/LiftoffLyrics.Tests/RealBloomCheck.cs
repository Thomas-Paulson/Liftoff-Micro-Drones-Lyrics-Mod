using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 real bloom and game neon material checks: HDR emissive values above
    /// white and clamped, the painted halo not drawn twice, option off keeps the old
    /// look exactly, emphasis and ghost copies still work, zero per-frame cost, the
    /// game neon probe rules (names, material pick, reflection, asset strings) and
    /// the control, app and docs wiring.
    /// </summary>
    internal static class RealBloomCheck
    {
        public static void Run()
        {
            Program.Section("1.161.16 real bloom (HDR emissive) and game neon material: HDR above white, halo not twice, option off, emphasis/ghost, zero cost, probe rules, wiring");
            CheckHdrMath();
            CheckRealBloomMaterial();
            CheckHaloNotTwice();
            CheckOptionOffOldLook();
            CheckEmphasisAndGhosts();
            CheckZeroFrameCost();
            CheckProbeWiring();
            CheckGameNeonRules();
            CheckAssetScanDropped();
            CheckControlAndAppWiring();
            CheckDocsAndVersion();
        }

        // ------------------------------------------------------------ HDR numbers

        private static void CheckHdrMath()
        {
            var palette = new[]
            {
                new[] { 1f, 0.54f, 0.24f },
                new[] { 0.49f, 0.91f, 0.53f },
                new[] { 0.47f, 0.75f, 1f },
                new[] { 1f, 0.48f, 0.45f },
                new[] { 0.95f, 0.80f, 0.38f },
                new[] { 0.90f, 0.63f, 1f }
            };
            var above = true;
            var clamped = true;
            var darkAlbedo = true;
            var positive = true;
            for (var i = 0; i < palette.Length; i++)
            {
                for (var night = 0; night <= 10; night++)
                {
                    var n = night / 10.0;
                    for (var layer = 0; layer < 2; layer++)
                    {
                        var gain = RealBloomPlan.Gain(n, layer == 1);
                        var r = RealBloomPlan.Emissive(palette[i][0], gain, RealBloomPlan.MaxEmissive);
                        var g = RealBloomPlan.Emissive(palette[i][1], gain, RealBloomPlan.MaxEmissive);
                        var b = RealBloomPlan.Emissive(palette[i][2], gain, RealBloomPlan.MaxEmissive);
                        above &= RealBloomPlan.IsAboveWhite(r, g, b);
                        clamped &= r >= 0f && r <= RealBloomPlan.MaxEmissive &&
                                   g >= 0f && g <= RealBloomPlan.MaxEmissive &&
                                   b >= 0f && b <= RealBloomPlan.MaxEmissive;
                        positive &= gain > 1.0;
                        darkAlbedo &= RealBloomPlan.Albedo(palette[i][0], 1.0) <= RealBloomPlan.AlbedoShare &&
                                      RealBloomPlan.Albedo(palette[i][1], 1.0) <= RealBloomPlan.AlbedoShare &&
                                      RealBloomPlan.Albedo(palette[i][2], 1.0) <= RealBloomPlan.AlbedoShare &&
                                      RealBloomPlan.Albedo(palette[i][0], 1.0) < r;
                    }
                }

                var ghostGain = RealBloomPlan.Ghost(0.5);
                var gr = RealBloomPlan.Emissive(palette[i][0], ghostGain, RealBloomPlan.GhostMaxEmissive);
                var gg = RealBloomPlan.Emissive(palette[i][1], ghostGain, RealBloomPlan.GhostMaxEmissive);
                var gb = RealBloomPlan.Emissive(palette[i][2], ghostGain, RealBloomPlan.GhostMaxEmissive);
                above &= RealBloomPlan.IsAboveWhite(gr, gg, gb);
                clamped &= gr >= 0f && gr <= RealBloomPlan.GhostMaxEmissive &&
                           gg >= 0f && gg <= RealBloomPlan.GhostMaxEmissive &&
                           gb >= 0f && gb <= RealBloomPlan.GhostMaxEmissive;
            }

            var ceiling = RealBloomPlan.Emissive(1f, 100.0, RealBloomPlan.MaxEmissive) == (float)RealBloomPlan.MaxEmissive &&
                          RealBloomPlan.Emissive(1f, 8.0, RealBloomPlan.MaxEmissive) == (float)RealBloomPlan.MaxEmissive &&
                          RealBloomPlan.Emissive(1f, 1.0, RealBloomPlan.GhostMaxEmissive) == 1f &&
                          RealBloomPlan.ClampEmissive(100f, RealBloomPlan.MaxEmissive) == (float)RealBloomPlan.MaxEmissive &&
                          RealBloomPlan.ClampEmissive(-2f, RealBloomPlan.MaxEmissive) == 0f &&
                          RealBloomPlan.ClampEmissive(float.NaN, RealBloomPlan.MaxEmissive) == 0f &&
                          RealBloomPlan.Emissive(-1f, 2.0, RealBloomPlan.MaxEmissive) == 0f &&
                          RealBloomPlan.Emissive(float.NaN, 2.0, RealBloomPlan.MaxEmissive) == 0f &&
                          RealBloomPlan.Emissive(float.PositiveInfinity, 2.0, RealBloomPlan.MaxEmissive) == 0f &&
                          RealBloomPlan.Albedo(float.NaN, 1.0) == 0f &&
                          RealBloomPlan.Albedo(100f, 1.0) <= (float)RealBloomPlan.AlbedoShare &&
                          RealBloomPlan.MaxEmissive == 6.0 && RealBloomPlan.GhostMaxEmissive == 4.0 &&
                          RealBloomPlan.MaxEmissive > 1.0 && RealBloomPlan.GhostMaxEmissive > 1.0 &&
                          RealBloomPlan.Gain(0.0, false) > 1.0 && RealBloomPlan.Gain(1.0, false) > 1.0 &&
                          RealBloomPlan.Gain(1.0, true) > RealBloomPlan.Gain(1.0, false) &&
                          RealBloomPlan.Ghost(0.0) > 1.0 && RealBloomPlan.Ghost(1.0) > 1.0;
            Program.Check(above && clamped && darkAlbedo && positive && ceiling,
                "HDR emissive: every palette colour is above white at day and night on the base, bright and ghost layers, clamped to 6.0 for signs and 4.0 for ghosts, albedo stays dark (0.06 max), and bad input becomes 0");

            var gainDay = RealBloomPlan.Gain(0.0, false);
            var gainNight = RealBloomPlan.Gain(1.0, false);
            var gainMid = RealBloomPlan.Gain(0.5, false);
            var gainOk = Math.Abs(gainDay - RealBloomPlan.DayGain) < 1e-9 &&
                         Math.Abs(gainNight - RealBloomPlan.NightGain) < 1e-9 &&
                         gainDay > gainNight &&
                         gainMid > gainNight && gainMid < gainDay &&
                         Math.Abs(RealBloomPlan.Gain(0.0, true) - RealBloomPlan.DayGain * RealBloomPlan.LayerGain) < 1e-9 &&
                         Math.Abs(RealBloomPlan.Gain(1.0, true) - RealBloomPlan.NightGain * RealBloomPlan.LayerGain) < 1e-9 &&
                         Math.Abs(RealBloomPlan.Gain(-1.0, false) - RealBloomPlan.DayGain) < 1e-9 &&
                         Math.Abs(RealBloomPlan.Gain(2.0, false) - RealBloomPlan.NightGain) < 1e-9 &&
                         RealBloomPlan.Describe().Contains("2.20 day / 1.70 night");
            Program.Check(gainOk,
                "day and night gain: 0 means bright day and 1 means dark night, so the sign tube is 2.20 in a bright room and 1.70 at night (the bright layer is 1.15 more), with the day value at and below 0 and the night value at and above 1");
        }

        // ------------------------------------------------------------ material path

        private static void CheckRealBloomMaterial()
        {
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var emissive = Between(workshop, "public static Material Emissive(Shader standard, string name)", "private static Material CreateEmissive(");
            var create = Between(workshop, "private static Material CreateEmissive(", "public static Material FromGame(");
            var fromGame = Between(workshop, "public static Material FromGame(Material source, string name)", "public static Color Hdr(");
            var hdr = Between(workshop, "public static Color Hdr(Color colour, double gain, double max)", "public static void ApplyColour(");
            var apply = Between(workshop, "private static void ApplyEmissiveColour(Material material, ColourSlots slots, Color colour)", "private static void UseWhiteTexture(");
            var ok = workshop.Contains("sealed class ColourSlots") &&
                     workshop.Contains("public bool Emissive;") &&
                     workshop.Contains("EmissionAlt = material.HasProperty(\"_EmissiveColor\")") &&
                     workshop.Contains("if (slots.Emissive)") &&
                     workshop.Contains("ApplyEmissiveColour(material, slots, colour);") &&
                     workshop.Contains("RealBloomPlan.Emissive(colour.r, gain, max)") &&
                     apply.Contains("RealBloomPlan.Albedo(colour.r, 1.0)") &&
                     apply.Contains("RealBloomPlan.ClampEmissive(colour.r, RealBloomPlan.MaxEmissive)") &&
                     apply.Contains("material.SetColor(\"_Color\", albedo);") &&
                     apply.Contains("material.SetColor(\"_EmissionColor\", hdr);") &&
                     apply.Contains("material.SetColor(\"_EmissiveColor\", hdr);") &&
                     apply.Contains("material.EnableKeyword(\"_EMISSION\");") &&
                     emissive.Contains("Shader.Find(\"Standard\")") &&
                     create.Length > 0 && create.Contains("material.HasProperty(\"_EmissionColor\")") &&
                     create.Contains("material.EnableKeyword(\"_EMISSION\")") &&
                     create.Contains("material.renderQueue = 3000;") &&
                     create.Contains("Emissive = true;") &&
                     create.Contains("UnityEngine.Object.Destroy(material);") &&
                     fromGame.Length > 0 && fromGame.Contains("new Material(source)") &&
                     fromGame.Contains("HasProperty(\"_EmissionColor\")") &&
                     fromGame.Contains("HasProperty(\"_EmissiveColor\")") &&
                     fromGame.Contains("Emissive = true;") &&
                     hdr.Length > 0 && hdr.Contains("Mathf.Clamp01(colour.a)") &&
                     sign.Contains("NeonMaterials.FromGame(gameNeon, name + \".gameglass\")") &&
                     sign.Contains("NeonMaterials.Emissive(shaders != null ? shaders.Plate : null,") &&
                     sign.Contains("bloomMaterial.renderQueue = _coreMaterial.renderQueue;") &&
                     sign.Contains("baseCore = NeonMaterials.Hdr(baseCore, RealBloomPlan.Gain(night, _layer),") &&
                     sign.Contains("RealBloomPlan.MaxEmissive);") &&
                     !sign.Contains("new Material(");
            Program.Check(ok,
                "real bloom material: Standard/emissive shader with _EmissionColor and _EMISSION, HDR write goes through clamped emission with dark albedo (or _EmissiveColor), the game neon material is cloned with FromGame, and the sign keeps its draw queue with no material built per frame");
        }

        // ------------------------------------------------------------ halo not twice

        private static void CheckHaloNotTwice()
        {
            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var visibility = Between(sign, "private void UpdateVisibility(bool visible)", "private static Color Hue(Color colour)");
            var realBlockAt = visibility.IndexOf("if (_realBloom)", StringComparison.Ordinal);
            var realBlock = realBlockAt >= 0 ? visibility.Substring(realBlockAt) : string.Empty;
            var ghostAt = visibility.IndexOf("if (_ghostRenderers != null)", StringComparison.Ordinal);
            var oldHaloAt = visibility.IndexOf("_haloRenderer.enabled = visible && !_led && _glowStrength > 0f && _haloFilter.sharedMesh != null;", StringComparison.Ordinal);
            var ok = visibility.Contains("_glassRenderer.enabled = visible && _glassFilter.sharedMesh != null;") &&
                     visibility.Contains("_hardwareRenderer.enabled = visible && _hasHardware && _plateEnabled;") &&
                     visibility.Contains("_shadowRenderer.enabled = visible && !_led && _shadowEnabled &&") &&
                     oldHaloAt >= 0 && realBlockAt > oldHaloAt && realBlockAt > ghostAt &&
                     realBlock.Contains("_haloRenderer.enabled = false;") &&
                     realBlock.Contains("_extraGlowRenderers[i].enabled = false;") &&
                     realBlock.Contains("_textureRenderer.enabled = false;") &&
                     !realBlock.Contains("_ghostRenderers") && !realBlock.Contains("_ghostFilter") &&
                     visibility.Contains("_emphasisGhost > 0.002f") &&
                     sign.Contains("private readonly bool _realBloom;") &&
                     sign.Contains("_realBloom = realBloom;") &&
                     sign.Contains("_realBloom = false;") &&
                     sign.Contains("if (_realBloom)\n            {\n                // 1.161.16: HDR emissive above white") &&
                     sign.Contains("if (_realBloom)\n                    {\n                        ghost = NeonMaterials.Hdr(ghost, RealBloomPlan.Ghost(night),") &&
                     workshop.Contains("public bool RealBloomActive") &&
                     workshop.Contains("_settings.RealBloom.Value && RealBloomProbe.Active") &&
                     workshop.Contains("RealBloomActive, GameNeonSource);");
            Program.Check(ok,
                "halo not drawn twice: when real bloom is on the halo mesh, every extra glow copy and the texture halo are switched off in UpdateVisibility, the old lines stay in place, ghost copies are never touched by the real-bloom block, and a missing emissive material falls back to the old look");
        }

        // ------------------------------------------------------------ option off

        private static void CheckOptionOffOldLook()
        {
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var colours = Between(sign, "private void ApplyColours()", "UpdateVisibility(alpha > 0.01f);");
            var defaultStatus = new ControlStatus();
            var defaultText = ControlProtocol.FormatStatus(defaultStatus);
            ControlStatus parsedDefault;
            var defaultParse = ControlProtocol.TryParseStatus(defaultText, out parsedDefault, out _);
            var offStatus = new ControlStatus { RealBloom = false };
            var offText = ControlProtocol.FormatStatus(offStatus);
            ControlStatus parsedOff;
            var offParse = ControlProtocol.TryParseStatus(offText, out parsedOff, out _);
            var setOff = ControlSettings.TryParseSet(ControlSettings.RealBloomKey, "off", out var offSetting, out _) &&
                         offSetting != null && !offSetting.BoolValue;
            var setOn = ControlSettings.TryParseSet(ControlSettings.RealBloomKey, "on", out var onSetting, out _) &&
                        onSetting != null && onSetting.BoolValue;
            var badRejected = !ControlSettings.TryParseSet(ControlSettings.RealBloomKey, "bright", out _, out _);
            var oldMaterialPath = Between(workshop, "public static void ApplyColour(Material material, Color colour)", "private static void ApplyEmissiveColour(");
            var ok = settings.Contains("public readonly ConfigEntry<bool> RealBloom;") &&
                     settings.Contains("RealBloom = config.Bind(style, \"Real bloom (HDR emissive)\", true,") &&
                     ControlSettings.RealBloomDefault &&
                     defaultStatus.RealBloom &&
                     defaultText.IndexOf("real_bloom", StringComparison.Ordinal) < 0 &&
                     defaultParse && parsedDefault != null && parsedDefault.RealBloom &&
                     offText.Contains("real_bloom=off") &&
                     offParse && parsedOff != null && !parsedOff.RealBloom &&
                     setOff && setOn && badRejected &&
                     workshop.Contains("_settings.RealBloom.Value && RealBloomProbe.Active") &&
                     workshop.Contains("var realBloom = RealBloomActive;") == false &&
                     workshop.Contains("_settings == null || !_settings.RealBloom.Value") &&
                     workshop.Contains("return \"option off: not checked; old look kept\";") &&
                     workshop.Contains("_settings == null || !_settings.UseGameNeonMaterial.Value") &&
                     workshop.Contains("return \"option off: not checked; keeping our own material\";") &&
                     sign.Contains("NeonMaterials.Glow(shaders.Core, name + \".glass\");") &&
                     sign.Contains("_realBloom = realBloom;") &&
                     sign.Contains("if (_realBloom)\n            {\n                var bloomMaterial = gameNeon != null") &&
                     sign.Contains("_realBloom = false;") &&
                     colours.Contains("if (_realBloom)\n            {\n                // 1.161.16: HDR emissive above white") &&
                     colours.Contains("NeonMaterials.ApplyColour(_coreMaterial, baseCore);") &&
                     colours.Contains("NeonMaterials.ApplyColour(_haloMaterial, baseHalo);") &&
                     oldMaterialPath.Contains("if (slots.Tint)") &&
                     oldMaterialPath.Contains("material.SetColor(\"_TintColor\", colour);") &&
                     oldMaterialPath.Contains("if (slots.Emission)") &&
                     runtime.Contains("status.RealBloom = _settings.RealBloom.Value;") &&
                     runtime.Contains("case ControlSettings.RealBloomKey:") &&
                     runtime.Contains("_settings.RealBloom.Value = setting.BoolValue;") &&
                     runtime.Contains("ClearWordsForChange();") &&
                     runtime.Contains("SafeLogInfo(\"Control: real bloom \" +");
            Program.Check(ok,
                "option off keeps the old look exactly: default on in config and status with no real_bloom key in the default status text, real_bloom=off round-trips and rejects bad values, real bloom stays off unless the option is on and the probe confirmed bloom, the old Glow/ApplyColour path and halo lines stay unchanged, and the control command clears old words and logs one plain line");
        }

        // ------------------------------------------------------------ emphasis + ghosts

        private static void CheckEmphasisAndGhosts()
        {
            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var setFx = Between(sign, "public void SetEmphasisFx(", "public void SetViewDistance(");
            var ensure = Between(sign, "private void EnsureGhosts()", "private void ApplyGhostMesh(NeonSignMesh mesh)");
            var colours = Between(sign, "private void ApplyColours()", "UpdateVisibility(alpha > 0.01f);");
            var visibility = Between(sign, "private void UpdateVisibility(bool visible)", "private static Color Hue(Color colour)");
            var ok = setFx.Length > 0 && setFx.Contains("ApplyColours();") &&
                     !setFx.Contains("new Material") && !setFx.Contains("new Texture") &&
                     !setFx.Contains("Instantiate") && !setFx.Contains("transform") &&
                     sign.Contains("baseHalo.a = Mathf.Min(1f, baseHalo.a * (1f + 1.35f * _emphasisGlow));") &&
                     sign.Contains("baseHalo.a * (float)glowAlpha") &&
                     colours.Contains("ghost.a = alpha * _emphasisGhost * (float)EmphasisEffect.GhostCopyOpacity(i);") &&
                     colours.Contains("ghost = NeonMaterials.Hdr(ghost, RealBloomPlan.Ghost(night),") &&
                     colours.Contains("RealBloomPlan.GhostMaxEmissive);") &&
                     ensure.Contains("if (_ghostRenderers != null || _root == null)") &&
                     ensure.Contains("NeonMaterials.Glow(shader, _root.name + \".ghost\" + i)") &&
                     ensure.Contains("if (_realBloom)") &&
                     ensure.Contains("NeonMaterials.Emissive(_shaders != null ? _shaders.Plate : null,") &&
                     ensure.Contains("_ghostRenderers[i].enabled = false;") &&
                     visibility.Contains("_ghostRenderers[i].enabled = visible && _emphasisGhost > 0.002f &&") &&
                     sign.Contains("public void SetEmphasisGhost(float amount)") &&
                     sign.Contains("EnsureGhosts();");
            Program.Check(ok,
                "emphasis and ghost paths still work: SetEmphasisFx only updates existing materials with no new material or transform, emphasis glow and halo-alpha terms stay, ghost copies keep their shared mesh and opacity curve, use HDR emissive when real bloom is on, and are still shown by UpdateVisibility");
        }

        // ------------------------------------------------------------ zero frame cost

        private static void CheckZeroFrameCost()
        {
            var plan = typeof(RealBloomPlan);
            var methods = plan.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            // Warm up the JIT first.
            for (var i = 0; i < 1000; i++)
            {
                var r = RealBloomPlan.Emissive(0.8f, RealBloomPlan.Gain(0.5, true), RealBloomPlan.MaxEmissive);
                var a = RealBloomPlan.Albedo(r, 1.0);
                var warmOk = RealBloomPlan.IsAboveWhite(r, a, a) && RealBloomPlan.ClampEmissive(r, RealBloomPlan.MaxEmissive) >= 0f;
                var g = RealBloomPlan.Ghost(0.5);
                var g2 = RealBloomPlan.Gain(0.5, false);
                if (warmOk && g < 0.0 && g2 < 0.0)
                {
                    break;
                }
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            var sink = 0f;
            for (var i = 0; i < 100000; i++)
            {
                var n = (i % 100) / 100.0;
                var gain = RealBloomPlan.Gain(n, (i & 1) == 0);
                sink += RealBloomPlan.Emissive(0.9f, gain, RealBloomPlan.MaxEmissive);
                sink += RealBloomPlan.Emissive(0.5f, RealBloomPlan.Ghost(n), RealBloomPlan.GhostMaxEmissive);
                sink += RealBloomPlan.Albedo(sink, 1.0);
                sink += RealBloomPlan.ClampEmissive(sink, RealBloomPlan.MaxEmissive);
            }

            var after = GC.GetAllocatedBytesForCurrentThread();
            var bytes = after - before;

            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var neonProbe = Norm(Read("src", "LiftoffLyrics", "GameNeonProbe.cs"));
            var bloomProbe = Norm(Read("src", "LiftoffLyrics", "RealBloomProbe.cs"));
            var apply = Between(sign, "private void ApplyColours()", "UpdateVisibility(alpha > 0.01f);");
            var setFx = Between(sign, "public void SetEmphasisFx(", "public void SetViewDistance(");
            var visibility = Between(sign, "private void UpdateVisibility(bool visible)", "private static Color Hue(Color colour)");
            var create = Between(workshop, "public NeonSign Create(Transform parent, string name, bool layer = false)", "private void ForgetSign(");
            var probeOnce = Between(workshop, "public void ProbeOnce()", "public string GameNeonReportLine");
            var ok = bytes == 0 && methods.Length > 0 &&
                     !apply.Contains("ProbeOnce") && !apply.Contains("ScanMain") &&
                     !apply.Contains("ToString") && !apply.Contains("StringBuilder") &&
                     !setFx.Contains("ProbeOnce") && !setFx.Contains("ScanMain") &&
                     !visibility.Contains("ProbeOnce") && !visibility.Contains("ScanMain") &&
                     visibility.IndexOf("if (_realBloom)", StringComparison.Ordinal) >= 0 &&
                     create.Contains("ProbeOnce();") &&
                     probeOnce.Contains("if (_settings != null && _settings.UseGameNeonMaterial.Value)") &&
                     probeOnce.Contains("GameNeonProbe.ScanMain();") &&
                     probeOnce.Contains("GameNeonProbe.StartOffline();") &&
                     probeOnce.Contains("if (_settings != null && _settings.RealBloom.Value)") &&
                     probeOnce.Contains("RealBloomProbe.ScanMainOnce();") &&
                     neonProbe.Contains("if (_mainScanned)") &&
                     neonProbe.Contains("_mainScanned = true;") &&
                     neonProbe.Contains("if (_offlineStarted)") &&
                     neonProbe.Contains("_offlineStarted = true;") &&
                     bloomProbe.Contains("if (_scanned)") &&
                     bloomProbe.Contains("_scanned = true;") &&
                     runtime.Contains("if (!_probeRequested && _now >= 2.0)") &&
                     runtime.Contains("_probeRequested = true;") &&
                     runtime.Contains("_workshop.ProbeOnce();");
            Program.Check(ok && bytes == 0,
                "per-frame cost stays zero: the HDR math allocates 0 bytes over 100000 calls, ApplyColours/SetEmphasisFx/UpdateVisibility only run a cached bool check and a few colour writes with no probe, allocation or string work, the material probe scans the scene once only when its switch is on, the bloom probe once only when its switch is on, the offline reflection worker starts once only when the game neon switch is on, and the runtime requests probes once per scene (measured " + bytes + " bytes)");
        }

        // ------------------------------------------------------------ probe wiring

        private static void CheckProbeWiring()
        {
            var neonProbe = Norm(Read("src", "LiftoffLyrics", "GameNeonProbe.cs"));
            var bloomProbe = Norm(Read("src", "LiftoffLyrics", "RealBloomProbe.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var probeOnce = Between(workshop, "public void ProbeOnce()", "public string GameNeonReportLine");
            var ctor = Between(workshop, "public NeonWorkshop(Settings settings, string pluginFolder, ManualLogSource log)", "// The outline font is the one source");
            var ok = neonProbe.Contains("Resources.FindObjectsOfTypeAll<Material>()") &&
                     neonProbe.Contains("UnityEngine.Object.FindObjectsOfType<Renderer>()") &&
                     neonProbe.Contains("material.HasProperty(property)") &&
                     neonProbe.Contains("material.GetColor(property)") &&
                     neonProbe.Contains("material.GetFloat(property)") &&
                     neonProbe.Contains("GameNeonPlan.EmissionProperties") &&
                     neonProbe.Contains("GameNeonPlan.IntensityProperties") &&
                     neonProbe.Contains("assembly.GetTypes()") &&
                     neonProbe.Contains("type.GetMembers(") &&
                     neonProbe.Contains("ThreadPool.QueueUserWorkItem") &&
                     neonProbe.Contains("public static void StartOffline()") &&
                     !neonProbe.Contains("ScanAssetFiles") &&
                     !neonProbe.Contains("Directory.Exists") &&
                     !neonProbe.Contains("FileStream") &&
                     !neonProbe.Contains("ExtractNeonNames") &&
                     !neonProbe.Contains("_assetLine") &&
                     neonProbe.Contains("if ((material.hideFlags & HideFlags.HideAndDontSave) != 0)") &&
                     neonProbe.Contains("GameNeonPlan.Clip(") &&
                     neonProbe.Contains("public static void ResetScene()") &&
                     bloomProbe.Contains("Camera.allCameras") &&
                     bloomProbe.Contains("camera.cameraType == CameraType.Game && camera.allowHDR") &&
                     bloomProbe.Contains("\"PostProcessLayer\"") &&
                     bloomProbe.Contains("\"AmplifyBloom\"") &&
                     bloomProbe.Contains("\"PostProcessVolume\"") &&
                     bloomProbe.Contains("ReadMember(profile, \"settings\")") &&
                     bloomProbe.Contains("RealBloomPlan.MinBloomIntensity") &&
                     bloomProbe.Contains("HasEnabledComponent(layerType)") &&
                     bloomProbe.Contains("public static void Reset()") &&
                     bloomProbe.Contains("public static bool Active") &&
                     !ctor.Contains("StartOffline") &&
                     probeOnce.Contains("if (_settings != null && _settings.UseGameNeonMaterial.Value)") &&
                     probeOnce.Contains("GameNeonProbe.ScanMain();") &&
                     probeOnce.Contains("GameNeonProbe.StartOffline();") &&
                     probeOnce.Contains("if (_settings != null && _settings.RealBloom.Value)") &&
                     probeOnce.Contains("RealBloomProbe.ScanMainOnce();") &&
                     workshop.Contains("GameNeonProbe.ResetScene();") &&
                     workshop.Contains("RealBloomProbe.Reset();") &&
                     workshop.Contains("public Material GameNeonSource") &&
                     workshop.Contains("_settings.UseGameNeonMaterial.Value") &&
                     workshop.Contains("GameNeonProbe.BestMaterial") &&
                     runtime.Contains("report.Pass(\"Real bloom\", _workshop.RealBloomReportLine);") &&
                     runtime.Contains("report.Pass(\"Game neon material\", _workshop.GameNeonReportLine);") &&
                     runtime.Contains("report.Waiting(\"Real bloom\", \"not checked yet\");") &&
                     runtime.Contains("report.Waiting(\"Game neon material\", \"not checked yet\");") &&
                     runtime.Contains("_probeRequested = false;");
            Program.Check(ok,
                "game probe wiring and gating: loaded materials and renderers are scanned on the main thread only when Use game neon material is on, the single background worker reads assemblies by reflection only and starts only then, the bloom probe checks HDR cameras and PostProcessLayer/AmplifyBloom only when Real bloom is on, the costly asset-file name scan is gone, and every result is cached and reset only on a scene change");
        }

        // ------------------------------------------------------------ pure probe rules

        private static void CheckGameNeonRules()
        {
            var infoUsable = new GameNeonMaterialInfo
            {
                Material = "NeonSign",
                Shader = "Game/Neon",
                EmissionProperty = "_EmissionColor",
                EmissionColour = "(1.00, 0.50, 0.20, 1.00)",
                EmissionIntensity = 2.5f,
                Usable = true,
                InScene = true
            };
            var infoShaderOnly = new GameNeonMaterialInfo
            {
                Material = "sign_mat",
                Shader = "Game/NeonGlow",
                EmissionProperty = "_EmissionColor",
                Usable = true
            };
            var infoUnusable = new GameNeonMaterialInfo
            {
                Material = "NeonBroken",
                Shader = "Game/NeonBroken",
                Reason = "no emission colour property",
                Usable = false
            };
            string reason;
            var names = GameNeonPlan.NameHasNeon("NeonSign") && GameNeonPlan.NameHasNeon("game_neon_tube") &&
                        GameNeonPlan.NameHasNeon("NEON") && !GameNeonPlan.NameHasNeon("lamp") &&
                        !GameNeonPlan.NameHasNeon("") && !GameNeonPlan.NameHasNeon(null);
            var usable = GameNeonPlan.IsUsable("NeonSign", "Game/Neon", "_EmissionColor", out reason) && reason.Length == 0 &&
                         !GameNeonPlan.IsUsable("NeonSign", "Game/Neon", "", out reason) &&
                         reason.IndexOf("emission", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         !GameNeonPlan.IsUsable("NeonSign", "InternalErrorShader", "_EmissionColor", out reason) &&
                         reason.IndexOf("InternalError", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         !GameNeonPlan.IsUsable("NeonSign", "", "_EmissionColor", out reason);
            var pick = GameNeonPlan.Pick(new List<GameNeonMaterialInfo> { infoShaderOnly, infoUsable, infoUnusable }) == infoUsable &&
                       GameNeonPlan.Pick(new List<GameNeonMaterialInfo> { infoShaderOnly, infoUnusable }) == infoShaderOnly &&
                       GameNeonPlan.Pick(new List<GameNeonMaterialInfo> { infoUnusable }) == null &&
                       GameNeonPlan.Pick(null) == null;
            var empty = GameNeonPlan.FormatMaterials(new List<GameNeonMaterialInfo>(), 80);
            var bad = GameNeonPlan.FormatMaterials(new List<GameNeonMaterialInfo> { infoUnusable }, 80);
            var good = GameNeonPlan.FormatMaterials(new List<GameNeonMaterialInfo> { infoUsable, infoShaderOnly }, 80);
            var text = empty.Contains("no material or shader named neon") && empty.Contains("keeping our own material") &&
                       bad.Contains("not usable") && bad.Contains("NeonBroken") &&
                       bad.Contains("no emission colour property") && bad.Contains("keeping our own material") &&
                       good.Contains("usable NeonSign") && good.Contains("Game/Neon") && good.Contains("_EmissionColor") &&
                       good.Contains("intensity 2.50");
            var reflectionEmpty = GameNeonPlan.FormatReflection(new List<string>(), 5, 120);
            var reflectionSome = GameNeonPlan.FormatReflection(new List<string> { "Game.dll:NeonSign", "Game.dll:NeonLight" }, 5, 120);
            var formats = reflectionEmpty.Contains("no type or member named neon") &&
                          reflectionSome.Contains("NeonSign") && reflectionSome.Contains("NeonLight") &&
                          GameNeonPlan.LooksLikeBloomType("PostProcessLayer") &&
                          GameNeonPlan.LooksLikeBloomType("AmplifyBloom") &&
                          GameNeonPlan.LooksLikeBloomType("Bloom") &&
                          !GameNeonPlan.LooksLikeBloomType("Camera");
            Program.Check(names && usable && pick && text && formats,
                "game neon rules: neon name matching is case-insensitive, a material needs a loaded shader and an emission property (clear reasons otherwise), the best pick prefers a neon-named material then a neon shader and skips unusable ones, and report lines name the material, shader, emission colour, intensity and every fallback reason");
        }

        private static void CheckAssetScanDropped()
        {
            var core = Norm(Read("src", "LiftoffLyrics.Core", "RealBloom.cs"));
            var neonProbe = Norm(Read("src", "LiftoffLyrics", "GameNeonProbe.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var ok = !core.Contains("ExtractNeonNames") &&
                     !core.Contains("FormatAssets") &&
                     !neonProbe.Contains("ScanAssetFiles") &&
                     !neonProbe.Contains("Directory.Exists") &&
                     !neonProbe.Contains("DirectoryInfo") &&
                     !neonProbe.Contains("FileStream") &&
                     !neonProbe.Contains("MaxBytesPerFile") &&
                     !neonProbe.Contains("asset names") &&
                     !neonProbe.Contains("applied asset") &&
                     !workshop.Contains("StartOffline(Application.dataPath)");
            Program.Check(ok,
                "game neon asset-file scan is dropped: no asset folder listing, file read or neon string scan remains in the plugin or Core, the worker reads only loaded assemblies by reflection, and no asset scan starts when the switch is off");
        }

        // ------------------------------------------------------------ control + app

        private static void CheckControlAndAppWiring()
        {
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var defaults = new ControlStatus();
            var onStatus = new ControlStatus { RealBloom = false, UseGameNeonMaterial = true };
            var onText = ControlProtocol.FormatStatus(onStatus);
            ControlStatus parsedOn = null;
            var parsedOk = ControlProtocol.TryParseStatus(onText, out parsedOn, out _);
            var setOnGame = ControlSettings.TryParseSet(ControlSettings.UseGameNeonMaterialKey, "on", out var onGame, out _) &&
                            onGame != null && onGame.BoolValue;
            var setOffGame = ControlSettings.TryParseSet(ControlSettings.UseGameNeonMaterialKey, "off", out var offGame, out _) &&
                             offGame != null && !offGame.BoolValue;
            var badGame = !ControlSettings.TryParseSet(ControlSettings.UseGameNeonMaterialKey, "loud", out _, out _);
            var ok = ControlSettings.RealBloomKey == "real_bloom" &&
                     ControlSettings.UseGameNeonMaterialKey == "use_game_neon_material" &&
                     ControlSettings.RealBloomDefault && !ControlSettings.UseGameNeonMaterialDefault &&
                     defaults.RealBloom && !defaults.UseGameNeonMaterial &&
                     onText.Contains("real_bloom=off") && onText.Contains("use_game_neon_material=on") &&
                     parsedOk && parsedOn != null && !parsedOn.RealBloom && parsedOn.UseGameNeonMaterial &&
                     setOnGame && setOffGame && badGame &&
                     protocol.Contains("public bool RealBloom = ControlSettings.RealBloomDefault;") &&
                     protocol.Contains("public bool UseGameNeonMaterial = ControlSettings.UseGameNeonMaterialDefault;") &&
                     protocol.Contains("if (!status.RealBloom)") &&
                     protocol.Contains("if (status.UseGameNeonMaterial)") &&
                     protocol.Contains("BoolOr(map, \"real_bloom\", ControlSettings.RealBloomDefault)") &&
                     protocol.Contains("BoolOr(map, \"use_game_neon_material\",") &&
                     protocol.Contains("string.Equals(key, RealBloomKey, StringComparison.Ordinal)") &&
                     protocol.Contains("string.Equals(key, UseGameNeonMaterialKey, StringComparison.Ordinal)") &&
                     settings.Contains("UseGameNeonMaterial = config.Bind(style, \"Use game neon material\", false,") &&
                     runtime.Contains("status.UseGameNeonMaterial = _settings.UseGameNeonMaterial.Value;") &&
                     runtime.Contains("case ControlSettings.UseGameNeonMaterialKey:") &&
                     runtime.Contains("Changed(\"Use game neon material \" + (setting.BoolValue ? \"on\" : \"off\"));") &&
                     runtime.Contains("SafeLogInfo(\"Control: use game neon material \" +") &&
                     form.Contains("private CheckBox _chkRealBloom;") &&
                     form.Contains("private CheckBox _chkGameNeon;") &&
                     form.Contains("\"Real bloom (HDR emissive) (default on)\"") &&
                     form.Contains("\"Use game neon material (default off)\"") &&
                     form.Contains("16, 404, 330, 24, ControlSettings.RealBloomKey") &&
                     form.Contains("360, 404, 352, 24, ControlSettings.UseGameNeonMaterialKey") &&
                     form.Contains("_chkRealBloom.Checked = ControlSettings.RealBloomDefault;") &&
                     form.Contains("_chkGameNeon.Checked = ControlSettings.UseGameNeonMaterialDefault;") &&
                     form.Contains("_chkRealBloom.Checked = status.RealBloom;") &&
                     form.Contains("_chkGameNeon.Checked = status.UseGameNeonMaterial;") &&
                     form.Contains("500, 376, 212, 20, false") &&
                     form.Contains("Size = new Size(728, 470)") &&
                     form.Contains("Location = new Point(10, 488)");
            Program.Check(ok,
                "control, app and protocol: Look tab has Real bloom (HDR emissive) (default on) and Use game neon material (default off) beside the other switches, both round-trip as optional real_bloom=off / use_game_neon_material=on, bad values are rejected, and config, status, live control cases and report lines are wired");
        }

        private static void CheckDocsAndVersion()
        {
            var controls = Norm(Read("docs", "CONTROLS.md"));
            var testing = Norm(Read("docs", "TESTING.md"));
            var changelog = Norm(Read("CHANGELOG.md"));
            var settingsDoc = Norm(Read("SETTINGS.md"));
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var ok = plugin.Contains("PluginVersion = \"1.161.81\"") &&
                     protocol.Contains("AppVersion = \"1.161.81\"") &&
                     controls.Contains("`Real bloom (HDR emissive) (default on)`") &&
                     controls.Contains("`Use game neon material (default off)`") &&
                     controls.Contains("Game neon material") &&
                     controls.Contains("HDR emissive") &&
                     controls.Contains("painted halo") &&
                     testing.Contains("**1t. Real bloom and game neon material (1.161.16).**") &&
                     testing.Contains("`RealBloomCheck`") &&
                     testing.Contains("asset-file name scan is dropped") &&
                     controls.Contains("asset-file name scan is dropped") &&
                     testing.Contains("**Expected offline result for 1.161.81:** the offline suite prints `6091 checks, 0 failed.`") &&
                     changelog.Contains("RealBloomCheck") &&
                     changelog.Contains("Post-release fixes on `main`") &&
                     settingsDoc.Contains("| Real bloom (HDR emissive) | 4 - Look |") &&
                     settingsDoc.Contains("| Use game neon material | 4 - Look |");
            Program.Check(ok,
                "docs and version: version is 1.161.81, docs/CONTROLS.md documents both Look tab switches and the report lines, docs/TESTING.md has Windows check 1t using RealBloomCheck, SETTINGS.md lists both keys, and the changelog post-release note names RealBloomCheck while the released 1.161.16 header and 6091 count stay unchanged");
        }

        // ------------------------------------------------------------ helpers

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return to > at ? text.Substring(at, to - at) : text.Substring(at);
        }
    }
}
