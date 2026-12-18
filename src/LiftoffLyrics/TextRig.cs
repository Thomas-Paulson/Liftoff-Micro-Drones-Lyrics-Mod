using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;
using UnityEngine;
#if !NO_TMP
using TMPro;
#endif

namespace LiftoffLyrics
{
    /// <summary>
    /// Owns the font, the shared material and the word measuring, so every text object in
    /// the mod looks the same and costs almost nothing per draw.
    /// </summary>
    internal sealed class TextRig
    {
        private readonly Settings _settings;
        private readonly Transform _holder;
        private readonly Action<string> _log;
        private readonly string _pluginFolder;
        private readonly TextChain _chain = new TextChain();
        private readonly Dictionary<string, double> _widthCache = new Dictionary<string, double>(256);
        private readonly List<Material> _materials = new List<Material>();
        private readonly List<TextVisual> _baseVisuals = new List<TextVisual>(64);
        private readonly List<TextVisual> _brightVisuals = new List<TextVisual>(16);
        private readonly List<TextVisual> _glowVisuals = new List<TextVisual>(128);

        private TextVisual _probe;
        private Material _fontSourceMaterial;
        private Material _glowMaterial;
        private Shader _customShader;
        private AssetBundle _shaderBundle;
        private string _shaderLoadDetail = string.Empty;
        private bool _customActive;
        private string _lastLoggedPath;
        private Font _font;
        private float _lineHeightUnits = 1f;
        private float _spaceUnits;
        private ScaledMeasure _measure;
        private ScaledMeasure _osdMeasure;
        private float _osdScale = 1f;
        private bool _ownsFontAsset;
        private bool _brokenTmp;

#if !NO_TMP
        private TMP_FontAsset _fontAsset;
#endif

        public TextRig(Settings settings, Transform holder, Action<string> log, string pluginFolder)
        {
            _settings = settings;
            _holder = holder;
            _log = log;
            _pluginFolder = pluginFolder;

            try
            {
                TryLoadCustomShader();
            }
            catch (Exception exception)
            {
                ShaderDetail = "custom shader could not load: " + exception.Message +
                               "; built-in eight-layer halo stays";
            }

            try
            {
                if (!TryBuild())
                {
                    Unavailable = true;
                    Fault = "no usable font was found";
                }
            }
            catch (Exception exception)
            {
                // The full exception, with the stack and the line, said once.
                Unavailable = true;
                Fault = exception.Message;
                if (_log != null)
                {
                    _log("Text: building the words failed: " + exception);
                }
            }

            if (Unavailable)
            {
                GlowDetail = "no text library; Neon keeps its ring";
                ShaderDetail = "no text library; custom shader not used";
                if (_log != null)
                {
                    _log("Text: no text library, so the words are neon letters. Reason: " + Fault);
                }
            }

            if (_log != null && UsingTmp)
            {
                _lastLoggedPath = ShaderPath;
                _log("Shader: " + ShaderPath + " (" + ShaderDetail + ")");
            }
        }

        /// <summary>True when no text library could be made: the neon letters are used.</summary>
        public bool Unavailable { get; private set; }

        /// <summary>Why the text library could not be made.</summary>
        public string Fault { get; private set; } = string.Empty;

        /// <summary>Which route the words come from, for the log and the report.</summary>
        public string Route
        {
            get { return Unavailable ? TextChain.Neon : _chain.Summary(); }
        }

        public bool UsingTmp { get; private set; }

        /// <summary>Bytes of the font atlas texture this rig made, or zero if it owns none.</summary>
        public long OwnedTextureBytes()
        {
#if !NO_TMP
            if (_ownsFontAsset && _fontAsset != null && _fontAsset.atlasTexture != null)
            {
                return CostStats.TextureBytes(_fontAsset.atlasTexture);
            }
#endif
            return 0;
        }

        /// <summary>How many textures this rig owns: one when it made its own font atlas.</summary>
        public int OwnedTextureCount()
        {
#if !NO_TMP
            if (_ownsFontAsset && _fontAsset != null && _fontAsset.atlasTexture != null)
            {
                return 1;
            }
#endif
            return 0;
        }

        /// <summary>What the text material says about glow, for report.txt.</summary>
        public string GlowDetail { get; private set; } = "no text material checked yet";

        /// <summary>
        /// Which shader path is active: the custom TMP SDF shader from the bundle, or the
        /// game's TMP glow. It always says why, so report.txt and the panel can show it.
        /// </summary>
        public string ShaderDetail { get; private set; } = "built-in TextMeshPro plus eight-layer halo";

        /// <summary>
        /// The live path in two words: "bundle" when the custom TMP shader is making the
        /// material, "built-in" when TextMeshPro and the eight halo layers are carrying it.
        /// </summary>
        public string ShaderPath
        {
            get { return _customActive ? "bundle" : "built-in"; }
        }

        /// <summary>The built-in halo stack is live: TMP, no custom shader and glow on.</summary>
        public bool BuiltInGlowActive
        {
            get
            {
                return UsingTmp && !Unavailable && !_customActive && _settings != null &&
                       _settings.LetterGlow.Value;
            }
        }

        public Material GlowMaterial
        {
            get { return _glowMaterial; }
        }

        /// <summary>The setting asks for the custom shader; it may still have failed to load.</summary>
        public bool CustomShaderWanted
        {
            get { return _settings != null && _settings.UseCustomShader.Value; }
        }

        /// <summary>True only when the custom shader made the material in use.</summary>
        public bool CustomShaderActive
        {
            get { return _customActive; }
        }

        /// <summary>Wanted and not active: the built-in eight-layer halo is carrying the words.</summary>
        public bool CustomShaderFailed
        {
            get { return CustomShaderWanted && !_customActive; }
        }

        /// <summary>The text library in use, its name and its size, for the first-run report.</summary>
        public string Describe()
        {
            if (Unavailable)
            {
                return "neon letters (no text library: " + Fault + ")";
            }

#if !NO_TMP
            if (_fontAsset != null)
            {
                return "TextMeshPro, " + _fontAsset.name + ", atlas " + _fontAsset.atlasWidth + "x" +
                       _fontAsset.atlasHeight;
            }
#endif
            if (_font != null)
            {
                return "TextMesh (legacy), " + _font.name;
            }

            return "none";
        }

        /// <summary>Text units to metres for the painted words.</summary>
        public float Scale { get; private set; }

        /// <summary>Text units to metres for the on-screen overlay.</summary>
        public float OsdScale
        {
            get { return _osdScale; }
        }

        public IWordMeasure Measure
        {
            get { return _measure; }
        }

        public IWordMeasure OsdMeasure
        {
            get { return _osdMeasure; }
        }

        /// <summary>
        /// Re-read the word size after a preset change. The font metrics stay the same; only
        /// the metres per text unit changes.
        /// </summary>
        public void RebuildScale()
        {
            if (_probe == null)
            {
                return;
            }

            Scale = Mathf.Max(0.0001f, _settings.RowHeight) / Mathf.Max(0.0001f, _lineHeightUnits);
            _osdScale = Mathf.Max(0.001f, _settings.OsdHeight.Value) / Mathf.Max(0.0001f, _probe.MeasureHeightUnits("Hg"));
            _measure = new ScaledMeasure(this, Scale);
            _osdMeasure = new ScaledMeasure(this, _osdScale);
        }

        /// <summary>Text units to metres for a row of a given height, used by the midair gates.</summary>
        public float ScaleForMetres(float rowHeightMetres)
        {
            return Mathf.Max(0.0001f, rowHeightMetres) / Mathf.Max(0.0001f, _lineHeightUnits);
        }

        /// <summary>Word measure for a scale from <see cref="ScaleForMetres"/>.</summary>
        public IWordMeasure MeasureForScale(float scale)
        {
            return new ScaledMeasure(this, scale);
        }

        public float LineHeightMetres
        {
            get { return _settings.RowHeight; }
        }

        private bool TryBuild()
        {
            if (!ResolveFont())
            {
                return false;
            }

            _probe = CreateInternal("measure", _holder, null);
            _lineHeightUnits = Mathf.Max(0.0001f, _probe.MeasureHeightUnits("Hg"));
            if (_probe.Broken)
            {
                // A library that cannot measure a word cannot lay out a phrase either.
                throw new InvalidOperationException(
                    "TextMeshPro could not measure a word on this game, so the words are neon letters.");
            }
            var spaceGuess = _probe.MeasureWidthUnits("a a") - _probe.MeasureWidthUnits("aa");
            _spaceUnits = spaceGuess > 0.0001f ? spaceGuess : 0.3f * TextVisual.TmpFontSize;

            Scale = _settings.RowHeight / _lineHeightUnits;
            _osdScale = Mathf.Max(0.001f, _settings.OsdHeight.Value) / Mathf.Max(0.0001f, _probe.MeasureHeightUnits("Hg"));
            _measure = new ScaledMeasure(this, Scale);
            _osdMeasure = new ScaledMeasure(this, _osdScale);
            return true;
        }

        /// <summary>
        /// In game order: the game's TMP settings font, then any TMP font already in memory,
        /// then the game's own font file, then a system font, then neon letters. Every attempt
        /// is logged, so the log says exactly which one gave the words.
        /// </summary>
        private bool ResolveFont()
        {
            _chain.Run(AttemptFont, _log);
            return !_chain.UsingNeon;
        }

        private bool AttemptFont(string route)
        {
            switch (route)
            {
                case TextChain.TmpSettings:
#if !NO_TMP
                    if (!_settings.UseGameFont.Value)
                    {
                        return false;
                    }

                    TMP_FontAsset settingsFont = null;
                    try
                    {
                        settingsFont = TMP_Settings.defaultFontAsset;
                    }
                    catch (Exception)
                    {
                        settingsFont = null;
                    }

                    return UseTmp(settingsFont);
#else
                    return false;
#endif

                case TextChain.TmpLoaded:
#if !NO_TMP
                    try
                    {
                        var loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                        for (var i = 0; i < loaded.Length; i++)
                        {
                            if (loaded[i] != null && UseTmp(loaded[i]))
                            {
                                return true;
                            }
                        }
                    }
                    catch (Exception)
                    {
                        // A font list that cannot be read is just another failed route.
                    }
#endif
                    return false;

                case TextChain.GameFont:
                    return UseFont(LoadFont());

                case TextChain.SystemFont:
                    try
                    {
                        return UseFont(Font.CreateDynamicFontFromOSFont("Arial", 48));
                    }
                    catch (Exception)
                    {
                        return false;
                    }

                default:
                    return true;
            }
        }

        private bool UseFont(Font font)
        {
            if (font == null)
            {
                return false;
            }

            _font = font;
#if !NO_TMP
            if (TryBuildTmpFont(font))
            {
                UsingTmp = true;
                return true;
            }
#endif
            UsingTmp = false;
            GlowDetail = "no TextMeshPro font; Neon keeps its ring";
            ShaderDetail = "no TextMeshPro text; custom shader not used";
            return true;
        }

#if !NO_TMP
        private bool UseTmp(TMP_FontAsset asset)
        {
            if (!IsUsable(asset))
            {
                return false;
            }

            _fontAsset = asset;
            UsingTmp = true;
            _fontSourceMaterial = asset.material;
            BuildMaterials(asset.material);
            return true;
        }
#endif

#if !NO_TMP
        private bool TryBuildTmpFont(Font font)
        {
            try
            {
                var asset = TMP_FontAsset.CreateFontAsset(font, 48, 4,
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                    512, 512, AtlasPopulationMode.Dynamic, false);
                if (!IsUsable(asset))
                {
                    return false;
                }

                _fontAsset = asset;
                _ownsFontAsset = true;
                _fontSourceMaterial = asset.material;
                BuildMaterials(asset.material);
                return true;
            }
            catch (Exception)
            {
                _fontAsset = null;
                return false;
            }
        }

        private static bool IsUsable(TMP_FontAsset asset)
        {
            if (asset == null || asset.material == null)
            {
                return false;
            }

            var shader = asset.material.shader;
            return shader != null && shader.name.IndexOf("InternalError", StringComparison.Ordinal) < 0;
        }
#endif

        private Font LoadFont()
        {
            var builtin = TryBuiltinFont();
            if (builtin != null)
            {
                return builtin;
            }

            try
            {
                // Bold and wide: nearest to the painted words in the reference video.
                var names = new List<string>();
                if (!string.IsNullOrEmpty(_settings.FontName.Value))
                {
                    names.Add(_settings.FontName.Value);
                }

                names.Add("Arial Black");
                names.Add("Segoe UI Black");
                names.Add("Arial Bold");
                names.Add("Segoe UI Bold");
                names.Add("Segoe UI");
                names.Add("Arial");
                for (var i = 0; i < names.Count; i++)
                {
                    var os = Font.CreateDynamicFontFromOSFont(names[i], (int)TextVisual.LegacyFontSize);
                    if (os != null)
                    {
                        return os;
                    }
                }
            }
            catch (Exception)
            {
                // ignored
            }

            return TryBuiltinFont();
        }

        private static Font TryBuiltinFont()
        {
            try
            {
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font != null)
                {
                    return font;
                }
            }
            catch (Exception)
            {
                // older Unity name below
            }

            try
            {
                return Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            catch (Exception)
            {
                return null;
            }
        }

        public Material SharedMaterial { get; private set; }

        /// <summary>The material name in use, for liftofflyrics-state.json.</summary>
        public string SharedMaterialName
        {
            get
            {
                try
                {
                    return SharedMaterial != null ? SharedMaterial.name : "none";
                }
                catch (Exception)
                {
                    return "none";
                }
            }
        }

        /// <summary>The shader name in use, for liftofflyrics-state.json.</summary>
        public string SharedShaderName
        {
            get
            {
                try
                {
                    return SharedMaterial != null && SharedMaterial.shader != null
                        ? SharedMaterial.shader.name
                        : "none";
                }
                catch (Exception)
                {
                    return "none";
                }
            }
        }

        /// <summary>
        /// The same material with the glow off. The bright highlight layer uses this one, so
        /// the sung words never get a second halo or a smear from the letter glow.
        /// </summary>
        public Material BrightMaterial { get; private set; }

        /// <summary>
        /// Make the base and bright materials from the font's own material. When the custom
        /// shader is on and loaded, the base uses it; otherwise the base is plain TMP text and
        /// the eight-layer stack carries the glow. This is the only place the custom path can
        /// change a word.
        /// </summary>
        private void BuildMaterials(Material source)
        {
            _fontSourceMaterial = source;
            var previous = new List<Material>(_materials);
            _materials.Clear();

            var plain = new Material(source) { name = "LiftoffLyrics_TMP" };
            ApplyOutline(plain);
            // The built-in path draws its own eight-layer halo. Leave TMP's material glow
            // off on the base text, or the game's glow and the eight layers both show.
            DisableTmpGlow(plain);
            _materials.Add(plain);

            // The halo layers are ordinary TMP text copies. Their material has no second
            // shader glow and no outline, so the eight layers are the whole outer falloff.
            var glow = new Material(source) { name = "LiftoffLyrics_TMP_Glow" };
            DisableTmpGlow(glow);
            if (glow.HasProperty("_OutlineWidth")) { glow.SetFloat("_OutlineWidth", 0f); }
            glow.renderQueue = 2999;
            _glowMaterial = glow;
            _materials.Add(glow);

            Material custom = null;
            if (_customShader != null && _settings.UseCustomShader.Value)
            {
                try
                {
                    custom = new Material(_customShader) { name = "LiftoffLyrics_TMP_Custom" };
                    custom.CopyPropertiesFromMaterial(source);
                    ApplyLook(custom);
                    ApplyCustomSettings(custom);
                    _materials.Add(custom);
                }
                catch (Exception exception)
                {
                    // A shader that loads but cannot make a material must not take the words
                    // down. Keep the game's TMP material and say why.
                    if (custom != null)
                    {
                        UnityEngine.Object.Destroy(custom);
                    }

                    custom = null;
                    ShaderDetail = "custom shader material failed: " + exception.Message +
                                   "; built-in eight-layer halo stays";
                    _shaderLoadDetail = ShaderDetail;
                }
            }

            _customActive = _settings.UseCustomShader.Value && custom != null;
            SharedMaterial = _customActive ? custom : plain;
            if (_customActive && !string.IsNullOrEmpty(_shaderLoadDetail))
            {
                ShaderDetail = _shaderLoadDetail;
            }
            else if (!_settings.UseCustomShader.Value)
            {
                ShaderDetail = ShaderBundlePlan.OffDetail();
            }

            if (_customActive)
            {
                GlowDetail = "custom shader glow: reach " + TextGlowPlan.Reach.ToString("0.00") +
                             ", p " + TextGlowPlan.Power.ToString("0.00") +
                             ", curve in one pass";
            }
            else
            {
                GlowDetail = _settings.LetterGlow.Value
                    ? "built-in eight-layer halo: 8 TMP layers; reach " + TextGlowPlan.Reach.ToString("0.00") +
                      ", p " + TextGlowPlan.Power.ToString("0.00")
                    : "letter glow off by setting; built-in eight-layer halo hidden";
            }

            BrightMaterial = MakeBright(SharedMaterial);
            AssignMaterials();
            for (var i = 0; i < previous.Count; i++)
            {
                if (previous[i] != null && previous[i] != _fontSourceMaterial)
                {
                    UnityEngine.Object.Destroy(previous[i]);
                }
            }
        }

        /// <summary>Turn off the game's own material glow on a TMP material.</summary>
        private static void DisableTmpGlow(Material material)
        {
            if (material == null)
            {
                return;
            }

            material.DisableKeyword("GLOW_ON");
            if (material.HasProperty("_GlowColor"))
            {
                var clear = material.GetColor("_GlowColor");
                clear.a = 0f;
                material.SetColor("_GlowColor", clear);
            }

            if (material.HasProperty("_UseCustom")) { material.SetFloat("_UseCustom", 0f); }
        }

        private Material MakeBright(Material source)
        {
            var bright = new Material(source) { name = "LiftoffLyrics_TMP_Bright" };
            bright.DisableKeyword("GLOW_ON");
            if (bright.HasProperty("_GlowColor"))
            {
                var tint = bright.GetColor("_GlowColor");
                tint.a = 0f;
                bright.SetColor("_GlowColor", tint);
            }

            if (bright.HasProperty("_UseCustom"))
            {
                bright.SetFloat("_UseCustom", 0f);
            }

            _materials.Add(bright);
            return bright;
        }

        private void AssignMaterials()
        {
            if (_probe != null && _probe.GameObject != null)
            {
                _probe.SetMaterial(SharedMaterial);
            }

            for (var i = 0; i < _baseVisuals.Count; i++)
            {
                var visual = _baseVisuals[i];
                if (visual != null && visual.GameObject != null)
                {
                    visual.SetMaterial(SharedMaterial);
                }
            }

            for (var i = 0; i < _brightVisuals.Count; i++)
            {
                var visual = _brightVisuals[i];
                if (visual != null && visual.GameObject != null)
                {
                    visual.SetMaterial(BrightMaterial);
                }
            }

            for (var i = 0; i < _glowVisuals.Count; i++)
            {
                var visual = _glowVisuals[i];
                if (visual != null && visual.GameObject != null && _glowMaterial != null)
                {
                    visual.SetMaterial(_glowMaterial);
                }
            }
        }

        private void ApplyLook(Material material)
        {
            ApplyOutline(material);
            ApplyGlow(material);
        }

        /// <summary>
        /// Load the shader bundle once. Every failure is kept as a sentence for the report;
        /// none of them is allowed to leave this method as an exception.
        /// </summary>
        private void TryLoadCustomShader()
        {
            if (!_settings.UseCustomShader.Value)
            {
                ShaderDetail = ShaderBundlePlan.OffDetail();
                return;
            }

            if (_customShader != null)
            {
                return;
            }

            try
            {
                AssetBundle bundle;
                string detail;
                var shader = UnityShaderBundleHost.Load(_pluginFolder, out bundle, out detail);
                ShaderDetail = detail;
                _shaderLoadDetail = detail;
                if (shader != null)
                {
                    _customShader = shader;
                    _shaderBundle = bundle;
                }
            }
            catch (Exception exception)
            {
                ShaderDetail = "custom shader could not load: " + exception.Message +
                               "; built-in eight-layer halo stays";
                _shaderLoadDetail = ShaderDetail;
            }
        }

        /// <summary>
        /// Rebuild the materials when the custom shader is switched, and re-apply the numbers
        /// when only a colour, speed, glow or bevel setting changed. The text objects are
        /// pointed at the new materials; nothing about the font or the lyrics changes.
        /// </summary>
        public void RefreshLook()
        {
            if (!UsingTmp || _fontSourceMaterial == null || _settings == null)
            {
                return;
            }

            var oldPath = ShaderPath;
            var want = _settings.UseCustomShader.Value;
            if (want && _customShader == null)
            {
                TryLoadCustomShader();
            }

            var shouldCustom = want && _customShader != null;
            if (shouldCustom != _customActive || SharedMaterial == null || BrightMaterial == null)
            {
                BuildMaterials(_fontSourceMaterial);
            }
            else
            {
                if (shouldCustom)
                {
                    ApplyLook(SharedMaterial);
                    ApplyCustomSettings(SharedMaterial);
                    GlowDetail = "custom shader glow: reach " + TextGlowPlan.Reach.ToString("0.00") +
                                 ", p " + TextGlowPlan.Power.ToString("0.00") +
                                 ", curve in one pass";
                }
                else
                {
                    ApplyOutline(SharedMaterial);
                    DisableTmpGlow(SharedMaterial);
                    GlowDetail = _settings.LetterGlow.Value
                        ? "built-in eight-layer halo: 8 TMP layers; reach " + TextGlowPlan.Reach.ToString("0.00") +
                          ", p " + TextGlowPlan.Power.ToString("0.00")
                        : "letter glow off by setting; built-in eight-layer halo hidden";
                }

                if (BrightMaterial != null)
                {
                    ApplyOutline(BrightMaterial);
                    BrightMaterial.DisableKeyword("GLOW_ON");
                    if (BrightMaterial.HasProperty("_UseCustom"))
                    {
                        BrightMaterial.SetFloat("_UseCustom", 0f);
                    }

                    if (BrightMaterial.HasProperty("_GlowColor"))
                    {
                        var glow = BrightMaterial.GetColor("_GlowColor");
                        glow.a = 0f;
                        BrightMaterial.SetColor("_GlowColor", glow);
                    }
                }
            }

            if (_log != null && oldPath != ShaderPath && _lastLoggedPath != ShaderPath)
            {
                _lastLoggedPath = ShaderPath;
                _log("Shader: " + ShaderPath + " (" + ShaderDetail + ")");
            }
        }

        /// <summary>
        /// The custom shader's own numbers, from the settings menu and config. The defaults
        /// are the reference files' values; the whole path is off until the master setting is on.
        /// </summary>
        private void ApplyCustomSettings(Material material)
        {
            if (material == null || _customShader == null)
            {
                return;
            }

            material.SetFloat("_UseCustom", 1f);
            material.SetFloat("_GradStops", Mathf.Clamp(_settings.ShaderGradientStops.Value, 2, 4));
            var colours = ShaderColours();
            material.SetColor("_GradColor0", colours[0]);
            material.SetColor("_GradColor1", colours[1]);
            material.SetColor("_GradColor2", colours[2]);
            material.SetColor("_GradColor3", colours[3]);
            material.SetFloat("_GradAngle", 90f);
            material.SetFloat("_GradScale", 0.04f);
            material.SetFloat("_GradScrollSpeed", Mathf.Clamp(_settings.ShaderScrollSpeed.Value, 0f, 1f));
            material.SetFloat("_GlowPower", Mathf.Clamp(_settings.ShaderGlowPower.Value, 1f, 12f));
            material.SetFloat("_GlowOuter", (float)TextGlowPlan.Reach);
            material.SetFloat("_GlowInner", 0f);
            if (material.HasProperty("_GlowOffset")) { material.SetFloat("_GlowOffset", 0f); }
            material.SetFloat("_BevelDepth", Mathf.Clamp(_settings.ShaderBevelDepth.Value, 0f, 0.5f));

            if (material.HasProperty("_GlowColor"))
            {
                var glow = material.GetColor("_GlowColor");
                glow.a = _settings.LetterGlow.Value ? 1f : 0f;
                material.SetColor("_GlowColor", glow);
            }
        }

        private Color[] ShaderColours()
        {
            var colours = new[]
            {
                Color.white,
                Color.white,
                Color.white,
                Color.white
            };

            ReadColours(CustomShaderDefaults.Colours, colours);
            ReadColours(_settings.ShaderGradientColours.Value, colours);
            return colours;
        }

        private static void ReadColours(string raw, Color[] colours)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return;
            }

            var parts = raw.Split(',');
            for (var i = 0; i < colours.Length && i < parts.Length; i++)
            {
                Color parsed;
                if (ColorUtility.TryParseHtmlString(parts[i].Trim(), out parsed))
                {
                    colours[i] = parsed;
                }
            }
        }

        /// <summary>
        /// The game's TMP shader decides whether a glow exists. This reads the properties
        /// first, because a material keyword alone proves nothing: a shader without the glow
        /// reads it and does nothing. The result is kept for report.txt.
        /// </summary>
        private void ApplyGlow(Material material)
        {
            if (material == null)
            {
                GlowDetail = "no text material; Neon keeps its ring";
                return;
            }

            var shader = material.shader != null ? material.shader.name : "none";
            var colour = material.HasProperty("_GlowColor");
            var outer = material.HasProperty("_GlowOuter");
            var power = material.HasProperty("_GlowPower");
            var inner = material.HasProperty("_GlowInner");
            var offset = material.HasProperty("_GlowOffset");
            var supported = colour && outer && power;
            var keyword = material.IsKeywordEnabled("GLOW_ON");

            if (!supported)
            {
                GlowDetail = "shader " + shader + ", GLOW_ON was " + (keyword ? "on" : "off") +
                             " at read, _GlowColor " + Yes(colour) + ", _GlowOuter " + Yes(outer) +
                             ", _GlowPower " + Yes(power) + "; no letter glow, Neon keeps its ring";
                return;
            }

            if (!_settings.LetterGlow.Value)
            {
                material.DisableKeyword("GLOW_ON");
                GlowDetail = "shader " + shader + ", GLOW_ON set off by setting, _GlowColor yes, " +
                             "_GlowOuter yes, _GlowPower yes; letter glow off, Neon keeps its ring";
                return;
            }

            material.EnableKeyword("GLOW_ON");
            var tint = Color.white;
            tint.a = (float)TextGlowPlan.Alpha;
            material.SetColor("_GlowColor", tint);
            material.SetFloat("_GlowOuter", (float)TextGlowPlan.Reach);
            material.SetFloat("_GlowPower", (float)TextGlowPlan.Power);
            if (inner)
            {
                material.SetFloat("_GlowInner", 0f);
            }

            if (offset)
            {
                material.SetFloat("_GlowOffset", 0f);
            }

            GlowDetail = "shader " + shader + ", GLOW_ON set on after read, _GlowColor yes, " +
                         "_GlowOuter yes, _GlowPower yes; " + TextGlowPlan.Describe() +
                         "; keyword existence is not listed by Unity, so this is the state";
        }

        private static string Yes(bool value)
        {
            return value ? "yes" : "no";
        }

        private void ApplyOutline(Material material)
        {
            var width = Mathf.Max(0f, _settings.OutlineWidth.Value);
            material.SetFloat("_OutlineWidth", width);            material.SetColor("_OutlineColor", Color.black);
            if (width > 0.001f)
            {
                material.EnableKeyword("OUTLINE_ON");
            }
            else
            {
                material.DisableKeyword("OUTLINE_ON");
            }
        }

        /// <summary>Create a text object. Parent it to a patch root, never to the camera.</summary>
        public TextVisual Create(string name, Transform parent)
        {
            var visual = CreateInternal(name, parent, SharedMaterial);
            if (visual != null)
            {
                _baseVisuals.Add(visual);
            }

            return visual;
        }

        /// <summary>Create the bright layer with the glow off, so the sung words stay flat.</summary>
        public TextVisual CreateBright(string name, Transform parent)
        {
            var visual = CreateInternal(name, parent,
                BrightMaterial != null ? BrightMaterial : SharedMaterial);
            if (visual != null)
            {
                _brightVisuals.Add(visual);
            }

            return visual;
        }

        /// <summary>
        /// One transparent text copy for the built-in halo. It uses the font and the rows of
        /// the base text, but no shader glow; the caller sets its glyph scale and alpha.
        /// </summary>
        public TextVisual CreateGlow(string name, Transform parent)
        {
            var visual = CreateInternal(name, parent,
                _glowMaterial != null ? _glowMaterial : SharedMaterial);
            if (visual != null)
            {
                _glowVisuals.Add(visual);
            }

            return visual;
        }

        /// <summary>
        /// Let a caller-owned visual go: remove it from the rig's lists before destroying it,
        /// so repeated short-lived views (the proof demo) do not grow the lists.
        /// </summary>
        public void Release(TextVisual visual)
        {
            if (visual == null)
            {
                return;
            }

            _baseVisuals.Remove(visual);
            _brightVisuals.Remove(visual);
            _glowVisuals.Remove(visual);
        }

        private TextVisual CreateInternal(string name, Transform parent, Material material)
        {
#if !NO_TMP
            if (_fontAsset != null)
            {
                return TextVisual.CreateTmp(name, parent, _fontAsset, material != null ? material : SharedMaterial);
            }
#endif
            return TextVisual.CreateLegacy(name, parent, _font);
        }

        /// <summary>Word width in text units, cached: words repeat and the atlas work is not free.</summary>
        public double WidthUnits(string word)
        {
            if (string.IsNullOrEmpty(word))
            {
                return 0.0;
            }

            double width;
            if (_widthCache.TryGetValue(word, out width))
            {
                return width;
            }

            width = _probe.MeasureWidthUnits(word);
            if (_widthCache.Count < 4096)
            {
                _widthCache[word] = width;
            }

            return width;
        }

        public double SpaceUnits
        {
            get { return _spaceUnits; }
        }

        public void Dispose()
        {
            for (var i = 0; i < _materials.Count; i++)
            {
                if (_materials[i] != null)
                {
                    UnityEngine.Object.Destroy(_materials[i]);
                }
            }

            _materials.Clear();
            _glowVisuals.Clear();
            _baseVisuals.Clear();
            _brightVisuals.Clear();
            _widthCache.Clear();
            SharedMaterial = null;
            BrightMaterial = null;
            _glowMaterial = null;
            _fontSourceMaterial = null;
            _customShader = null;

            if (_shaderBundle != null)
            {
                try
                {
                    _shaderBundle.Unload(true);
                }
                catch (Exception)
                {
                    // ignored: the bundle is going away with the rig either way.
                }

                _shaderBundle = null;
            }

            if (_probe != null)
            {
                _probe.Destroy();
                _probe = null;
            }

            if (_ownsFontAsset && _fontAsset != null)
            {
                UnityEngine.Object.Destroy(_fontAsset);
            }

            _fontAsset = null;
            _ownsFontAsset = false;
            _font = null;
        }

        /// <summary>Turns text units into metres with one scale factor.</summary>
        private sealed class ScaledMeasure : IWordMeasure
        {
            private readonly TextRig _rig;
            private readonly double _scale;

            public ScaledMeasure(TextRig rig, float scale)
            {
                _rig = rig;
                _scale = scale;
            }

            public double SpaceWidth
            {
                get { return _rig.SpaceUnits * _scale; }
            }

            public double Measure(string word)
            {
                return _rig.WidthUnits(word) * _scale;
            }
        }
    }
}
