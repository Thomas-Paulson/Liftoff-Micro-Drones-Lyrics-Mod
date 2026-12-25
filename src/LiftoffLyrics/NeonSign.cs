using System;
using LiftoffLyrics.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiftoffLyrics
{
    /// <summary>
    /// One neon sign in the world: glass tubes, a wider halo around them, and the hardware
    /// that holds the sign up. The root is fixed to the wall or the gate, never to a camera.
    /// </summary>
    internal sealed class NeonSign
    {
        private readonly GameObject _root;
        private readonly GameObject _haloObject;
        private readonly MeshFilter _coreFilter;
        private readonly MeshFilter _glassFilter;
        private readonly MeshRenderer _glassRenderer;
        private readonly Material _glassMaterial;
        private readonly MeshFilter _haloFilter;
        private readonly MeshFilter _hardwareFilter;
        private readonly MeshRenderer _coreRenderer;
        private readonly MeshRenderer _haloRenderer;
        private readonly MeshRenderer _hardwareRenderer;
        private Material _coreMaterial;
        private readonly Material _haloMaterial;
        private readonly Material _plateMaterial;
        private readonly NeonShaders _shaders;
        private readonly float _tint;

        private readonly int _glowLayers;
        private readonly float _haloStrength;
        private readonly MeshFilter[] _extraGlowFilters;
        private readonly MeshRenderer[] _extraGlowRenderers;
        private readonly Material[] _extraGlowMaterials;
        private readonly bool _textureHalo;
        private readonly bool _realBloom;

        /// <summary>1.150.0: called once when this sign is disposed, so the workshop forgets it.</summary>
        public Action<NeonSign> Released;
        private readonly MeshFilter _textureFilter = null;
        private readonly MeshRenderer _textureRenderer = null;
        private readonly Material _textureMaterial = null;
        private readonly MeshFilter _shadowFilter = null;
        private readonly MeshRenderer _shadowRenderer = null;
        private readonly Material _shadowMaterial = null;
        private readonly MeshFilter _depthFilter = null;
        private readonly MeshRenderer _depthRenderer = null;
        private readonly Material _depthMaterial = null;
        // 1.157.0: the extra lit parts of a physical sign object. Created lazily on the first
        // sign-object word, so a Neon sign never pays for them.
        private MeshFilter _metalFilter;
        private MeshRenderer _metalRenderer;
        private Material _metalMaterial;
        private MeshFilter _paintFilter;
        private MeshRenderer _paintRenderer;
        private Material _paintMaterial;
        private MeshFilter _detailFilter;
        private MeshRenderer _detailRenderer;
        private Material _detailMaterial;
        private float _dim;

        private NeonReflection _reflection;
        private NeonSignMesh _shownMesh;
        private Color _colour = Color.white;
        private float _alpha = 1f;
        private NeonLight _light = NeonLight.Neutral;
        private double _nextLight;
        private double _nextReflection;
        private float _reflectionNight = -1f;
        private bool _shown;
        private bool _led;
        private bool _hasHardware;
        private readonly bool _layer;
        private readonly bool _fontMode;
        private readonly bool _plateEnabled;
        private readonly bool _shadowEnabled;
        private WorldStyle _shadowStyle;
        private bool _shadowWall;
        private bool _shadowApplied;
        private bool _metalActive;
        private readonly float _glowStrength;
        private float _distanceGrow = 1f;
        private float _emphasisWhite;
        private float _emphasisSwell;
        private float _emphasisGain;
        private float _emphasisDim;
        private float _emphasisGlow;
        private float _emphasisOutline;
        private float _emphasisColourMix;
        private Color _emphasisColour = Color.white;
        private float _emphasisGhost;
        private float _emphasisPose = 1f;
        private Vector3 _baseLocalPosition;
        private MeshFilter[] _ghostFilters;
        private MeshRenderer[] _ghostRenderers;
        private Material[] _ghostMaterials;
        private bool _disposed;
        private static int _refreshCounter;
        private readonly double _refreshPhase;

        public NeonSign(Transform parent, string name, NeonShaders shaders, float sceneLightTint,
            int glowLayers, float haloStrength, bool layer = false, bool textureHalo = false,
            Texture2D haloTexture = null, bool fontMode = false, NeonLookSettings look = default(NeonLookSettings),
            bool realBloom = false, Material gameNeon = null)
        {
            if (look.TubeThickness <= 0.0 && !look.Plate && !look.Shadow && look.GlowStrength <= 0.0)
            {
                look = NeonLookSettings.Default;
            }

            _shaders = shaders;
            _layer = layer;
            _fontMode = fontMode;
            _refreshPhase = NeonGlowPlan.RefreshPhase(_refreshCounter++);
            _plateEnabled = look.Plate;
            _shadowEnabled = look.Shadow;
            _glowStrength = (float)look.CleanGlow;
            _tint = Mathf.Clamp01(sceneLightTint);
            _glowLayers = glowLayers < 1 ? 1 : glowLayers;
            _haloStrength = Mathf.Clamp(haloStrength, 0.2f, 2f);
            _textureHalo = textureHalo && haloTexture != null && shaders != null &&
                           shaders.HaloTexture != null;

            _root = new GameObject(name);
            _root.transform.SetParent(parent, false);

            _coreMaterial = NeonMaterials.Glow(shaders.Core, name + ".glass");
            if (layer)
            {
                // The bright words are a separate object 12 mm in front of the base. A
                // higher queue makes them draw after it, even if a shader sorts by distance.
                _coreMaterial.renderQueue = 3001;
            }

            // 1.161.16: with a confirmed real bloom pass the gas tube uses an HDR
            // emissive material above white. The optional game neon material is cloned
            // first; if neither exists the old painted look stays.
            _realBloom = realBloom;
            if (_realBloom)
            {
                var bloomMaterial = gameNeon != null
                    ? NeonMaterials.FromGame(gameNeon, name + ".gameglass")
                    : null;
                if (bloomMaterial == null)
                {
                    bloomMaterial = NeonMaterials.Emissive(shaders != null ? shaders.Plate : null,
                        name + ".glass.emissive");
                }

                if (bloomMaterial != null)
                {
                    bloomMaterial.renderQueue = _coreMaterial.renderQueue;
                    UnityEngine.Object.Destroy(_coreMaterial);
                    _coreMaterial = bloomMaterial;
                }
                else
                {
                    _realBloom = false;
                }
            }

            _coreFilter = AddPart("gas", out _coreRenderer);
            _coreRenderer.sharedMaterial = _coreMaterial;
            _coreRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _coreRenderer.receiveShadows = false;

            // Outer glass tube: reflective Standard glass picks up scene light and sky with a
            // fresnel edge. The bright gas part sits inside it.
            var glassShader = shaders != null ? (shaders.Glass != null ? shaders.Glass : shaders.Core) : null;
            _glassMaterial = NeonMaterials.Glass(glassShader, name + ".tube");
            _glassFilter = AddPart("glassouter", out _glassRenderer);
            _glassRenderer.sharedMaterial = _glassMaterial;
            _glassRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _glassRenderer.receiveShadows = false;

            _haloMaterial = NeonMaterials.Glow(shaders.Halo, name + ".halo");
            _plateMaterial = NeonMaterials.Plate(shaders.Plate, name + ".plate");
            if (layer)
            {
                _haloMaterial.renderQueue = 3002;
            }

            var halo = AddPart("halo", out _haloRenderer);
            _haloRenderer.sharedMaterial = _haloMaterial;
            _haloRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _haloRenderer.receiveShadows = false;
            _haloObject = halo.gameObject;

            var hardware = AddPart("hardware", out _hardwareRenderer);
            _hardwareRenderer.sharedMaterial = _plateMaterial;
            _hardwareRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _hardwareRenderer.receiveShadows = true;
            _ = hardware;

            _haloFilter = _haloObject.GetComponent<MeshFilter>();
            _hardwareFilter = _hardwareRenderer.GetComponent<MeshFilter>();

            // Font mode bakes every glow layer into the halo mesh (LetterGlowMesh), so the
            // extra glow copies below are never given a mesh. Do not create their objects or
            // materials; on High quality that saved 7 GameObjects and 7 Materials per sign.
            if (_textureHalo || fontMode)
            {
                _textureMaterial = _textureHalo
                    ? NeonMaterials.TextureHalo(shaders.HaloTexture, name + ".halo.texture", haloTexture)
                    : null;
                if (_textureMaterial != null)
                {
                // The dim base's texture draws before the glass. The bright layer's texture
                // draws at the base glass queue, so distance sorting puts it over the dim glass
                // and before the bright glass. No texture is ever drawn over a glass layer.
                    _textureMaterial.renderQueue = layer ? 3000 : 2997;
                    _textureFilter = AddPart("haloTexture", out _textureRenderer);
                    _textureRenderer.sharedMaterial = _textureMaterial;
                    _textureRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    _textureRenderer.receiveShadows = false;
                }

                _extraGlowFilters = new MeshFilter[0];
                _extraGlowRenderers = new MeshRenderer[0];
                _extraGlowMaterials = new Material[0];
            }
            else
            {
                // Every quality level carries its own copies of the letters' halo. All the copies
                // are children of this root, so the piece moves and turns as one object.
                _extraGlowFilters = new MeshFilter[Mathf.Max(0, _glowLayers - 1)];
                _extraGlowRenderers = new MeshRenderer[_extraGlowFilters.Length];
                _extraGlowMaterials = new Material[_extraGlowFilters.Length];
                for (var i = 0; i < _extraGlowFilters.Length; i++)
                {
                    _extraGlowMaterials[i] = NeonMaterials.Glow(shaders.Halo, name + ".glow" + (i + 2));
                    if (layer)
                    {
                        _extraGlowMaterials[i].renderQueue = 3002;
                    }

                    _extraGlowFilters[i] = AddPart("glow" + (i + 2), out _extraGlowRenderers[i]);
                    _extraGlowRenderers[i].sharedMaterial = _extraGlowMaterials[i];
                    _extraGlowRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
                    _extraGlowRenderers[i].receiveShadows = false;
                }
            }

            if (!layer)
            {
                _shadowMaterial = NeonMaterials.Dark(shaders.Core, name + ".shadow", 0.34f);
                _shadowFilter = AddPart("shadow", out _shadowRenderer);
                _shadowRenderer.sharedMaterial = _shadowMaterial;
                _shadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _shadowRenderer.receiveShadows = false;

                _depthMaterial = NeonMaterials.Dark(shaders.Core, name + ".depth", 0.48f);
                _depthMaterial.renderQueue = 2999;
                _depthFilter = AddPart("depth", out _depthRenderer);
                _depthRenderer.sharedMaterial = _depthMaterial;
                _depthRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _depthRenderer.receiveShadows = false;
            }

            SetVisible(false);
        }

        public bool IsAlive
        {
            get { return _root != null; }
        }

        public GameObject RootObject
        {
            get { return _root; }
        }

        public bool IsShown
        {
            get { return _shown; }
        }

        /// <summary>Enabled renderers that submit a draw call this frame, for the profiler.</summary>
        public int DrawCalls
        {
            get
            {
                if (!_shown)
                {
                    return 0;
                }

                var count = 0;
                if (_coreRenderer != null && _coreRenderer.enabled)
                {
                    count++;
                }

                if (_glassRenderer != null && _glassRenderer.enabled)
                {
                    count++;
                }

                if (_haloRenderer != null && _haloRenderer.enabled)
                {
                    count++;
                }

                if (_hardwareRenderer != null && _hardwareRenderer.enabled)
                {
                    count++;
                }

                for (var i = 0; i < _extraGlowRenderers.Length; i++)
                {
                    if (_extraGlowRenderers[i] != null && _extraGlowRenderers[i].enabled)
                    {
                        count++;
                    }
                }

                if (_textureRenderer != null && _textureRenderer.enabled)
                {
                    count++;
                }

                if (_shadowRenderer != null && _shadowRenderer.enabled)
                {
                    count++;
                }

                if (_depthRenderer != null && _depthRenderer.enabled)
                {
                    count++;
                }

                if (_metalRenderer != null && _metalRenderer.enabled)
                {
                    count++;
                }

                if (_paintRenderer != null && _paintRenderer.enabled)
                {
                    count++;
                }

                if (_detailRenderer != null && _detailRenderer.enabled)
                {
                    count++;
                }

                if (_ghostRenderers != null)
                {
                    for (var i = 0; i < _ghostRenderers.Length; i++)
                    {
                        if (_ghostRenderers[i] != null && _ghostRenderers[i].enabled)
                        {
                            count++;
                        }
                    }
                }

                return count;
            }
        }

        private void EnsureSignParts()
        {
            if (_metalFilter != null)
            {
                return;
            }

            var shader = _shaders != null ? _shaders.Plate : null;
            _metalMaterial = NeonMaterials.Surface(shader, "sign.metal", SignTextureBank.Get("Steel"),
                0.55f, 0.42f);
            _metalFilter = AddPart("metal", out _metalRenderer);
            _metalRenderer.sharedMaterial = _metalMaterial;
            _metalRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _metalRenderer.receiveShadows = true;

            _paintMaterial = NeonMaterials.Surface(shader, "sign.paint", SignTextureBank.Get("Paint"),
                0.20f, 0.34f);
            _paintFilter = AddPart("paint", out _paintRenderer);
            _paintRenderer.sharedMaterial = _paintMaterial;
            _paintRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _paintRenderer.receiveShadows = true;

            _detailMaterial = NeonMaterials.Surface(shader, "sign.detail", SignTextureBank.Get("Rust"),
                0.15f, 0.22f);
            _detailFilter = AddPart("detail", out _detailRenderer);
            _detailRenderer.sharedMaterial = _detailMaterial;
            _detailRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _detailRenderer.receiveShadows = true;
        }

        private MeshFilter AddPart(string name, out MeshRenderer renderer)
        {
            return AddPart(_root.transform, name, out renderer);
        }

        private static MeshFilter AddPart(Transform parent, string name, out MeshRenderer renderer)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            var filter = part.AddComponent<MeshFilter>();
            renderer = part.AddComponent<MeshRenderer>();
            return filter;
        }

        /// <summary>Show this sign with the given glass mesh, colour and place.</summary>
        public void Show(NeonSignMesh mesh, Color colour, Vector3 position, Quaternion rotation,
            NeonWorkshop workshop, Vector3 normal, bool refreshReflection = true,
            WorldStyle style = WorldStyle.Neon, bool wallSign = false)
        {
            if (mesh == null || mesh.Core == null)
            {
                SetVisible(false);
                return;
            }

            // A sign-object style builds its own finished sign with its own paint, metal,
            // faces and glow. The word style only picks whether words show at all; it must
            // not change the sign object's materials, lighting or shadows, so every word
            // style works with every sign style and looks the same.
            if (SignStyles.IsSignObject(mesh.SignStyle))
            {
                style = WorldStyle.Neon;
            }

            ApplyShadowMode(style, wallSign);
            var firstShow = !_shown;
            if (firstShow)
            {
                // 1.156.17: a pooled sign starts every fresh show with no old emphasis, so a
                // style switch during a swell can never leave the new letters stuck large.
                _emphasisWhite = 0f;
                _emphasisSwell = 0f;
                _emphasisGain = 0f;
                _emphasisDim = 0f;
                _emphasisGlow = 0f;
                _emphasisOutline = 0f;
                _emphasisColourMix = 0f;
                _emphasisColour = Color.white;
                _emphasisGhost = 0f;
                _emphasisPose = 1f;
                _nextLight = 0.0;
                _nextReflection = 0.0;
                _reflectionNight = -1f;
            }

            _led = mesh.Led;
            var metal = style == WorldStyle.Metal && mesh.Glass == null;
            _shownMesh = mesh;
            // Metal uses the reflective Standard material on the glass slot so its face gets
            // the brushed texture, environment reflection and real scene lighting.
            _coreFilter.sharedMesh = metal ? null : mesh.Core;
            _glassFilter.sharedMesh = metal ? mesh.Core : mesh.Glass;
            _haloFilter.sharedMesh = mesh.Led ? null : mesh.Halo;
            for (var i = 0; i < _extraGlowFilters.Length; i++)
            {
                _extraGlowFilters[i].sharedMesh = mesh.Led || mesh.Glow == null || i >= mesh.Glow.Length
                    ? null
                    : mesh.Glow[i];
            }

            if (_textureFilter != null)
            {
                _textureFilter.sharedMesh = mesh.Led ? null : mesh.TextureHalo;
            }

            if (_shadowFilter != null)
            {
                _shadowFilter.sharedMesh = mesh.Led ? null : mesh.Shadow;
            }

            if (_depthFilter != null)
            {
                _depthFilter.sharedMesh = mesh.Led ? null : mesh.Depth;
            }

            _hardwareFilter.sharedMesh = mesh.Hardware;

            // 1.157.0: metal, paint and detail parts of a physical sign. The bright layer
            // never gets them: the base sign already carries the frame and the mounts.
            var signParts = !_layer && (mesh.Metal != null || mesh.Paint != null || mesh.Detail != null);
            if (signParts)
            {
                EnsureSignParts();
                _metalFilter.sharedMesh = mesh.Metal;
                _paintFilter.sharedMesh = mesh.Paint;
                _detailFilter.sharedMesh = mesh.Detail;
                if (_detailMaterial != null && _detailMaterial.HasProperty("_MainTex"))
                {
                    _detailMaterial.SetTexture("_MainTex",
                        SignTextureBank.Get(mesh.SignStyle == SignStyle.Industrial ? "Acrylic" : "Rust"));
                }

                // 1.159.0: the Painted letter shell uses the chipped blue paint texture.
                if (_paintMaterial != null && _paintMaterial.HasProperty("_MainTex"))
                {
                    _paintMaterial.SetTexture("_MainTex",
                        SignTextureBank.Get(mesh.SignStyle == SignStyle.Painted ? "WornBlue" : "Paint"));
                }
            }
            else if (_metalFilter != null)
            {
                _metalFilter.sharedMesh = null;
                _paintFilter.sharedMesh = null;
                _detailFilter.sharedMesh = null;
            }

            if (_coreMaterial != null && _coreMaterial.HasProperty("_MainTex"))
            {
                _coreMaterial.SetTexture("_MainTex",
                    SignStyles.IsSignObject(mesh.SignStyle) ? SignTextureBank.Get("Face") : Texture2D.whiteTexture);
            }

            // The backing plate and standoffs are the hardware mesh for a neon sign; a LED
            // board uses the same part for its panel and brackets. The bright layer never
            // gets a second plate or frame.
            _hasHardware = !_layer && mesh.Hardware != null;

            _root.transform.position = position;
            _root.transform.rotation = rotation;
            // 1.161.16: sign layers scale about the word centre from here, so the bright
            // layer stays exactly over the base letters.
            _baseLocalPosition = _root.transform.localPosition;
            ApplyEmphasisPose();
            if (_ghostFilters != null)
            {
                ApplyGhostMesh(mesh);
            }

            _colour = colour;
            _shown = true;
            SetVisible(true);
            // 1.156.10: the room light at one sign only needs a forced read when the sign is first shown.
            // A bright word change keeps the same spot and uses the slow light tick instead.
            RefreshLight(workshop, position, normal, Time.time, firstShow);
            if (!_layer && refreshReflection)
            {
                RefreshReflection(workshop, mesh, position, rotation, normal, Time.time, true);
            }
        }

        /// <summary>
        /// Dim the whole sign for the unsung state. The bright words are a separate sign on
        /// top, so no shader has to read a vertex colour for this to work.
        /// </summary>
        /// <summary>Move this sign to a new world pose without rebuilding its mesh.</summary>
        public void SetPose(Vector3 position, Quaternion rotation)
        {
            if (_root == null)
            {
                return;
            }

            _root.transform.position = position;
            _root.transform.rotation = rotation;
            _baseLocalPosition = _root.transform.localPosition;
            ApplyEmphasisPose();
        }

        public void SetDim(float dim)
        {
            var value = (float)WordHighlight.ClampDim(dim);
            if (Mathf.Abs(value - _dim) < 0.001f)
            {
                return;
            }

            _dim = value;
            ApplyColours();
        }

        /// <summary>Change the sign colour on the existing materials; no mesh is rebuilt.</summary>
        public void SetColour(Color colour)
        {
            _colour = colour;
            ApplyColours();
        }

        /// <summary>
        /// Emphasis look on the existing gas and halo materials. whiteMix blends the tube
        /// toward white, swell is 0..1 and gain is the swell brightness share.
        /// </summary>
        public void SetEmphasis(float whiteMix, float swell, float gain, float bloom = 0f)
        {
            SetEmphasisFx(whiteMix, swell, gain, 0f, bloom, 0f, 0f, Color.white, true);
        }

        /// <summary>
        /// Extended emphasis: the same materials, with dim, glow, outline and colour mix.
        /// The legacy three-value call resets the extended values to zero, so a word
        /// without an effect pays nothing and a pooled sign never keeps an old look.
        /// </summary>
        public void SetEmphasisFx(float whiteMix, float swell, float gain, float dim, float glow,
            float outline, float colourMix, Color colour, bool legacy = false)
        {
            whiteMix = Mathf.Clamp01(whiteMix);
            swell = Mathf.Clamp01(swell);
            gain = Mathf.Clamp01(gain);
            dim = Mathf.Clamp01(dim);
            glow = Mathf.Clamp01(glow);
            outline = Mathf.Clamp01(outline);
            colourMix = Mathf.Clamp01(colourMix);
            if (Mathf.Abs(whiteMix - _emphasisWhite) < 0.001f &&
                Mathf.Abs(swell - _emphasisSwell) < 0.001f &&
                Mathf.Abs(gain - _emphasisGain) < 0.001f &&
                Mathf.Abs(dim - _emphasisDim) < 0.001f &&
                Mathf.Abs(glow - _emphasisGlow) < 0.001f &&
                Mathf.Abs(outline - _emphasisOutline) < 0.001f &&
                Mathf.Abs(colourMix - _emphasisColourMix) < 0.001f &&
                Mathf.Abs(colour.r - _emphasisColour.r) + Mathf.Abs(colour.g - _emphasisColour.g) +
                Mathf.Abs(colour.b - _emphasisColour.b) < 0.002f)
            {
                return;
            }

            _emphasisWhite = whiteMix;
            _emphasisSwell = swell;
            _emphasisGain = gain;
            _emphasisDim = dim;
            _emphasisGlow = glow;
            _emphasisOutline = outline;
            _emphasisColourMix = colourMix;
            _emphasisColour = colour;
            ApplyColours();
        }

        /// <summary>The glow grows a little when the viewer comes closer to the sign.</summary>
        public void SetViewDistance(float metres)
        {
            var grow = (float)NeonGlowPlan.GrowScale(metres, _glowStrength);
            if (Mathf.Abs(grow - _distanceGrow) < 0.005f)
            {
                return;
            }

            _distanceGrow = grow;
            if (_shown && _haloObject != null && !_fontMode)
            {
                var values = SignLighting.For(Mathf.Clamp01(_light.Night));
                var layerScale = _layer && _shadowStyle == WorldStyle.Neon ? 1.10f : 1f;
                _haloObject.transform.localScale = Vector3.one *
                    ((float)values.HaloScale * _distanceGrow * layerScale);
            }
        }

        /// <summary>
        /// 1.161.16: ghost copies of an emphasised word above and below it, each smaller
        /// and fainter. Built once, on first use only, as children of this sign so they
        /// move, turn and fade with the main text. They share the word mesh: no mesh is
        /// copied and no per-frame work is added.
        /// </summary>
        public void SetEmphasisGhost(float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (Mathf.Abs(amount - _emphasisGhost) < 0.002f)
            {
                return;
            }

            _emphasisGhost = amount;
            if (amount <= 0.002f)
            {
                _emphasisGhost = 0f;
                if (_shown)
                {
                    ApplyColours();
                }
                else
                {
                    DisableGhosts();
                }

                return;
            }

            EnsureGhosts();
            if (_shown)
            {
                ApplyColours();
            }
        }

        /// <summary>
        /// 1.161.16: small centred scale for an emphasised word (1 is normal). The sign
        /// root scales about its parent origin, which is the word centre, so every letter
        /// stays in place relative to the word and the base and bright layers match.
        /// </summary>
        public void SetEmphasisPose(float scale)
        {
            scale = Mathf.Clamp(scale, 0.5f, 1.5f);
            if (Mathf.Abs(scale - _emphasisPose) < 0.0005f)
            {
                return;
            }

            _emphasisPose = scale;
            ApplyEmphasisPose();
        }

        private void ApplyEmphasisPose()
        {
            if (_root == null)
            {
                return;
            }

            _root.transform.localScale = Vector3.one * _emphasisPose;
            _root.transform.localPosition = _baseLocalPosition * _emphasisPose;
        }

        private void EnsureGhosts()
        {
            if (_ghostRenderers != null || _root == null)
            {
                return;
            }

            var shader = _shaders != null ? _shaders.Core : null;
            if (shader == null && _coreMaterial != null)
            {
                shader = _coreMaterial.shader;
            }

            if (shader == null)
            {
                return;
            }

            var count = EmphasisEffect.GhostCount;
            _ghostFilters = new MeshFilter[count];
            _ghostRenderers = new MeshRenderer[count];
            _ghostMaterials = new Material[count];
            for (var i = 0; i < count; i++)
            {
                var ghostMaterial = NeonMaterials.Glow(shader, _root.name + ".ghost" + i);
                if (_realBloom)
                {
                    var emissive = NeonMaterials.Emissive(_shaders != null ? _shaders.Plate : null,
                        _root.name + ".ghost" + i + ".hdr");
                    if (emissive != null)
                    {
                        if (ghostMaterial != null)
                        {
                            UnityEngine.Object.Destroy(ghostMaterial);
                        }

                        ghostMaterial = emissive;
                    }
                }

                _ghostMaterials[i] = ghostMaterial;
                _ghostFilters[i] = AddPart(_root.transform, "ghost" + i, out _ghostRenderers[i]);
                _ghostRenderers[i].sharedMaterial = _ghostMaterials[i];
                _ghostRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
                _ghostRenderers[i].receiveShadows = false;
                _ghostRenderers[i].enabled = false;
            }

            if (_shownMesh != null)
            {
                ApplyGhostMesh(_shownMesh);
            }
        }

        private void ApplyGhostMesh(NeonSignMesh mesh)
        {
            if (_ghostFilters == null)
            {
                return;
            }

            var core = mesh != null ? mesh.Core : null;
            if (core == null)
            {
                for (var i = 0; i < _ghostFilters.Length; i++)
                {
                    _ghostFilters[i].sharedMesh = null;
                }

                DisableGhosts();
                return;
            }

            var bounds = core.bounds;
            var height = Mathf.Max(0.05f, bounds.size.y);
            for (var i = 0; i < _ghostFilters.Length; i++)
            {
                _ghostFilters[i].sharedMesh = core;
                var step = (float)EmphasisEffect.GhostCopyOffset(i);
                var scale = (float)EmphasisEffect.GhostCopyScale(i);
                var mirrored = EmphasisEffect.GhostCopyMirrored(i);
                var slant = (float)EmphasisEffect.GhostCopySlant(i);
                // 1.161.16: the upper run stays upright and flat. The lower run is
                // mirrored top to bottom (negative Y scale) and pitched back about the
                // horizontal axis, so it reads as a flipped echo slanting away from the
                // viewer. Its depth is pulled forward by the furthest corner so no part
                // of the slanted copy sinks behind the word's wall plane.
                var depth = slant > 0f
                    ? 0.5f * height * scale * Mathf.Sin(slant * Mathf.Deg2Rad)
                    : 0f;
                var ghost = _ghostRenderers[i].transform;
                // The word mesh origin is its lower-left corner, not its centre. Offset the
                // copy by its own transformed centre so it lands centred on the main word.
                var local = EmphasisEffect.GhostLocalPosition(
                    new Vec3(bounds.center.x, bounds.center.y, bounds.center.z),
                    bounds.center.y + step * height, bounds.center.z + 0.002f - depth,
                    scale, mirrored, slant);
                ghost.localPosition = new Vector3((float)local.X, (float)local.Y, (float)local.Z);
                ghost.localRotation = slant > 0f
                    ? Quaternion.Euler(slant, 0f, 0f)
                    : Quaternion.identity;
                ghost.localScale = mirrored
                    ? new Vector3(scale, -scale, scale)
                    : Vector3.one * scale;
            }
        }

        private void DisableGhosts()
        {
            if (_ghostRenderers == null)
            {
                return;
            }

            for (var i = 0; i < _ghostRenderers.Length; i++)
            {
                if (_ghostRenderers[i] != null)
                {
                    _ghostRenderers[i].enabled = false;
                }
            }
        }

        public string CoreMaterialName
        {
            get { return _coreMaterial != null ? _coreMaterial.name : "none"; }
        }

        public string CoreShaderName
        {
            get
            {
                return _coreMaterial != null && _coreMaterial.shader != null
                    ? _coreMaterial.shader.name
                    : "none";
            }
        }

        /// <summary>
        /// Wall signs cast and receive shadows. Mid-air words do neither. The Off style keeps
        /// every shadow off.
        /// </summary>
        private void ApplyShadowMode(WorldStyle style, bool wallSign)
        {
            // 1.156.10: the shadow mode is fixed for a sign; do not write every renderer per word.
            if (_shadowApplied && _shadowStyle == style && _shadowWall == wallSign)
            {
                return;
            }

            _shadowApplied = true;
            _shadowStyle = style;
            _shadowWall = wallSign;
            var cast = SignShadow.Casts(style, wallSign) && _shadowEnabled;
            var receive = SignShadow.Receives(style, wallSign) && _shadowEnabled;
            ApplyShadow(_glassRenderer, cast, receive);
            ApplyShadow(_coreRenderer, cast, receive);
            ApplyShadow(_haloRenderer, cast, receive);
            ApplyShadow(_hardwareRenderer, cast, receive);
            ApplyShadow(_textureRenderer, cast, receive);
            ApplyShadow(_shadowRenderer, cast, receive);
            ApplyShadow(_depthRenderer, cast, receive);
            for (var i = 0; i < _extraGlowRenderers.Length; i++)
            {
                ApplyShadow(_extraGlowRenderers[i], cast, receive);
            }
        }

        private static void ApplyShadow(Renderer renderer, bool cast, bool receive)
        {
            if (renderer == null)
            {
                return;
            }

            renderer.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = receive;
        }

        /// <summary>
        /// The glow on the floor and the wall beside the sign. It is built when the sign lands
        /// and again only when the room's light has changed a lot, so the cost never lands on
        /// a frame that is showing words.
        /// </summary>
        private void RefreshReflection(NeonWorkshop workshop, NeonSignMesh mesh, Vector3 position,
            Quaternion rotation, Vector3 normal, double now, bool force)
        {
            if (_fontMode)
            {
                return;
            }

            if (!_shown || workshop == null || mesh == null || mesh.Led || mesh.Core == null)
            {
                if (_reflection != null)
                {
                    _reflection.Hide();
                }

                return;
            }

            var night = Mathf.Clamp01(_light.Night);
            if (!force)
            {
                if (now < _nextReflection || Mathf.Abs(night - _reflectionNight) < 0.25f)
                {
                    return;
                }
            }

            _nextReflection = now + 2.0;
            _reflectionNight = night;

            if (_reflection == null)
            {
                _reflection = new NeonReflection(_root.transform, "reflection", _shaders);
            }

            var values = SignLighting.For(night);
            var strength = 0.32f + 0.40f * (float)values.HaloAlpha;
            if (!_reflection.Build(mesh.Core, position, rotation, normal, _colour, strength,
                    workshop.ReflectionMask))
            {
                return;
            }

            _reflection.SetAlpha(_alpha);
        }

        /// <summary>Read the room's light now and then, not every frame.</summary>
        public void RefreshLight(NeonWorkshop workshop, Vector3 position, Vector3 normal, double now, bool force)
        {
            if (!_shown || workshop == null)
            {
                return;
            }

            if (!force && now < _nextLight)
            {
                return;
            }

            _nextLight = now + NeonGlowPlan.RefreshSeconds + _refreshPhase;
            _light = workshop.LightAt(position, normal);
            ApplyColours();
        }

        /// <summary>Called from the slow light tick, so the reflection follows a change of light.</summary>
        public void RefreshReflection(NeonWorkshop workshop, NeonSignMesh mesh, Vector3 position,
            Quaternion rotation, Vector3 normal, double now)
        {
            RefreshReflection(workshop, mesh, position, rotation, normal, now, false);
        }

        public void SetAlpha(float alpha)
        {
            var value = Mathf.Clamp01(alpha);
            if (Mathf.Abs(value - _alpha) < 0.004f)
            {
                return;
            }

            _alpha = value;
            ApplyColours();
            if (_reflection != null)
            {
                _reflection.SetAlpha(value);
            }
        }

        /// <summary>
        /// The glass and the halo. Brighter glass when the room is dark, a wider halo in the
        /// same dark room, a cooler glass in shade and a warmer one under a warm lamp. Values
        /// above one are given on purpose: the game's bloom then makes the tube glow.
        /// </summary>
        private void ApplyColours()
        {
            if (!_shown)
            {
                return;
            }

            var alpha = Mathf.Clamp01(_alpha);
            var night = Mathf.Clamp01(_light.Night);
            var luminance = Mathf.Clamp(_light.Luminance, 0.05f, 2f);
            var values = SignLighting.For(night);

            // A bright room lifts the tube above the room so it reads as a lit sign; the halo
            // stays tight there. A dark room lets the glass sit lower while the halo opens up.
            var neonStyle = _shadowStyle == WorldStyle.Neon && !_led;
            var channelStyle = _shadowStyle == WorldStyle.Channel;
            var ledStyle = _shadowStyle == WorldStyle.Led || _led;
            var metalStyle = _shadowStyle == WorldStyle.Metal;
            if (_metalActive != metalStyle)
            {
                _metalActive = metalStyle;
                NeonMaterials.MetalMode(_glassMaterial, metalStyle,
                    metalStyle ? BrushedTextures.Get(64) : null);
            }

            var solidStyle = _shadowStyle == WorldStyle.Block || metalStyle;
            var lightHue = Hue(_light.Colour);
            var room = Mathf.Clamp01(luminance);
            // 1.156.24: each style answers the room light by its own rule. Neon keeps its
            // exact 1.156.23 curve. LED and Channel stay bright in a dark level; Block and
            // Metal follow the room and go dark on their unlit sides instead of glowing.
            var sceneGain = neonStyle
                ? (float)NeonColour.SceneGain(luminance)
                : (channelStyle
                    ? 0.95f + 0.20f * night
                    : (ledStyle
                        ? 0.95f + 0.15f * night
                        : (solidStyle
                            ? 0.18f + 0.82f * room
                            : 0.85f + 0.35f * room)));
            var core = _colour * sceneGain;
            core = Color.Lerp(core, core * lightHue * 1.35f, 0.5f * _tint);
            if (!solidStyle)
            {
                core *= (float)(_led ? values.DotGain : values.GlassGain);
            }

            // 1.161.30: when real bloom is on, the bright layer is already boosted by the
            // HDR gain (LayerGain), so the extra core boost here double-counts and blows
            // the most-recent word out to pure white. Keep the boost only for the painted
            // (non-bloom) look, where there is no HDR gain to carry it.
            if (neonStyle && _layer && !_realBloom)
            {
                // 1.156.23: the current word reads brighter and fuller on the same mesh.
                core.r *= 1.15f;
                core.g *= 1.15f;
                core.b *= 1.15f;
            }
            else if (_layer && !_realBloom)
            {
                // 1.156.24: the other styles get the same material-only bright word step,
                // with no mesh or size change, so palette, accent and recent colour read.
                core.r *= 1.25f;
                core.g *= 1.25f;
                core.b *= 1.25f;
            }
            if (_emphasisColourMix > 0f)
            {
                core = Color.Lerp(core, new Color(_emphasisColour.r, _emphasisColour.g,
                    _emphasisColour.b, core.a), _emphasisColourMix);
            }

            if (_emphasisWhite > 0f)
            {
                core = Color.Lerp(core, new Color(1f, 1f, 1f, core.a), _emphasisWhite);
            }

            if (_emphasisSwell > 0f && _emphasisGain > 0f)
            {
                core *= 1f + _emphasisGain * _emphasisSwell;
            }

            if (_emphasisGlow > 0f)
            {
                // More tube light gives the game's bloom a stronger halo around the word.
                core *= 1f + (float)EmphasisEffect.BloomCoreLift * _emphasisGlow;
            }

            if (_emphasisDim > 0f)
            {
                core *= 1f - 0.45f * _emphasisDim;
            }

            if (_emphasisOutline > 0f)
            {
                // A darker tube centre with a fuller halo reads as an outline on the
                // existing materials; the word keeps its exact place and mesh.
                core *= 1f - 0.40f * _emphasisOutline;
            }

            core.a = alpha;

            Color halo;
            if (neonStyle)
            {
                // Keep the glow hue saturated: scale the strongest channel instead of
                // clipping every channel to white on a bright palette colour.
                var glowRgb = NeonColour.PreserveHue(
                    new ColorRGBA(core.r, core.g, core.b, alpha), NeonColour.GlowPeak);
                halo = new Color(glowRgb.R, glowRgb.G, glowRgb.B, alpha * (float)values.HaloAlpha);
            }
            else
            {
                halo = core * 0.6f;
                halo.a = alpha * (float)values.HaloAlpha;
            }

            // The dim base of the word highlight, and the bright layer that arrives with the
            // song. The base is one shade lower; the overlay keeps the full colour.
            var dim = (float)WordHighlight.ClampDim(_dim);
            var baseFactor = (float)(_led ? WordHighlight.LedBase(dim) : WordHighlight.NeonBaseCore(dim));
            var baseCore = core * baseFactor;
            var baseHalo = halo;
            baseHalo.a *= WordHighlight.NeonBaseHalo(dim) * _haloStrength;
            if (_realBloom)
            {
                // 1.161.16: HDR emissive above white so the game's own bloom makes the
                // glow. The material writes this as clamped emission with a dark albedo.
                baseCore = NeonMaterials.Hdr(baseCore, RealBloomPlan.Gain(night, _layer),
                    RealBloomPlan.MaxEmissive);
                baseCore.a = alpha;
            }

            NeonMaterials.ApplyColour(_coreMaterial, baseCore);
            // 1.155.0: glow strength applies once (it is already baked into the old glow
            // layer alpha). Distance only changes the halo size; multiplying alpha too made
            // far words 28% dimmer and near words 69% brighter than the mid-range value.
            baseHalo.a *= _glowStrength;
            if (neonStyle && _layer)
            {
                baseHalo.a = Mathf.Min(1f, baseHalo.a * 1.30f);
            }

            if (_emphasisGlow > 0f)
            {
                baseHalo.a = Mathf.Min(1f, baseHalo.a * (1f + 1.35f * _emphasisGlow));
            }

            if (_emphasisOutline > 0f)
            {
                baseHalo.a = Mathf.Min(1f, baseHalo.a * (1f + 1.20f * _emphasisOutline));
            }

            if (_emphasisDim > 0f)
            {
                baseHalo.a *= 1f - 0.50f * _emphasisDim;
            }

            NeonMaterials.ApplyColour(_haloMaterial, baseHalo);

            // Outer glass: cool sky reflection tint mixed with the room's light. In Neon
            // the song colour leads the glass too, so palette, accent and recent colour
            // reach the tube and the gloss.
            var sky = new Color(0.32f, 0.42f, 0.58f, 1f);
            Color glassTint;
            if (neonStyle)
            {
                var glassRgb = NeonColour.Glass(
                    new ColorRGBA(_colour.r, _colour.g, _colour.b, 1f),
                    new ColorRGBA(sky.r, sky.g, sky.b, 1f),
                    new ColorRGBA(_light.Colour.r, _light.Colour.g, _light.Colour.b, 1f),
                    _tint, alpha * 0.46);
                glassTint = new Color(glassRgb.R, glassRgb.G, glassRgb.B, glassRgb.A);

                NeonMaterials.ApplyColour(_glassMaterial, glassTint);
            }
            else if (metalStyle)
            {
                // Solid metal: song colour, accent and recent colour tint the opaque brushed
                // face; the Standard material supplies the environment reflection and shading.
                var metalTint = baseCore;
                metalTint.a = alpha;
                NeonMaterials.ApplyColour(_glassMaterial, metalTint);
            }
            else
            {
                glassTint = Color.Lerp(sky, _light.Colour, 0.45f * _tint);
                glassTint.a = alpha * 0.58f;
                NeonMaterials.ApplyColour(_glassMaterial, glassTint);
            }

            // Thin dark backing plate, lit slightly by the room.
            var shade = new Color(0.045f, 0.052f, 0.065f);
            var warm = new Color(0.075f, 0.062f, 0.050f);
            var glass = Color.Lerp(shade, warm, Mathf.Clamp01(_light.Warmth * 0.5f + 0.5f));
            glass *= Mathf.Clamp(0.55f + luminance * 0.45f, 0.45f, 1.25f);
            glass.a = alpha;
            NeonMaterials.ApplyColour(_plateMaterial, glass);

            var layerScale = neonStyle && _layer ? 1.10f : 1f;
            // Font mode bakes each letter's glow around that letter. Scaling the whole halo
            // object about the word centre would slide a second, bigger copy of the word in
            // front of the tubes; keep the baked glow exactly on the letters instead.
            var bloomScale = _fontMode
                ? 1f
                : 1f + (float)EmphasisEffect.BloomHaloSize * _emphasisGlow;
            _haloObject.transform.localScale = _fontMode
                ? Vector3.one
                : Vector3.one * ((float)values.HaloScale * _distanceGrow * layerScale * bloomScale);

            if (_textureMaterial != null)
            {
                var texture = baseHalo;
                texture.a *= 0.92f;
                NeonMaterials.ApplyColour(_textureMaterial, texture);
            }

            if (_shadowMaterial != null)
            {
                var shadow = new Color(0.018f, 0.022f, 0.030f, alpha * 0.34f * (_shadowEnabled ? 1f : 0f));
                NeonMaterials.ApplyColour(_shadowMaterial, shadow);
            }

            if (_depthMaterial != null)
            {
                var depthTint = new Color(0.018f, 0.022f, 0.030f, alpha * 0.48f);
                NeonMaterials.ApplyColour(_depthMaterial, depthTint);
            }

            // Physical sign surfaces follow the room light so steel and paint sit in the world.
            if (_metalMaterial != null)
            {
                var surfaceGain = Mathf.Clamp(0.70f + luminance * 0.30f, 0.55f, 1.20f);
                var surface = new Color(surfaceGain, surfaceGain, surfaceGain, alpha);
                NeonMaterials.ApplyColour(_metalMaterial, surface);
                NeonMaterials.ApplyColour(_paintMaterial, surface);
                NeonMaterials.ApplyColour(_detailMaterial, surface);
            }

            // Each copied layer is fainter by the reference curve. The mesh was already grown
            // about each letter's own middle when it was built.
            for (var i = 0; i < _extraGlowRenderers.Length; i++)
            {
                var tint = baseHalo;
                var glowAlpha = _shownMesh != null && _shownMesh.GlowAlpha != null &&
                                i + 1 < _shownMesh.GlowAlpha.Length
                    ? _shownMesh.GlowAlpha[i + 1]
                    : 0.0;
                tint.a = baseHalo.a * (float)glowAlpha;
                NeonMaterials.ApplyColour(_extraGlowMaterials[i], tint);
            }

            // 1.161.16: ghost copies copy the emphasis colour, each fainter than the one
            // before, and follow the main sign alpha so they fade out with the word.
            if (_ghostMaterials != null)
            {
                for (var i = 0; i < _ghostMaterials.Length; i++)
                {
                    if (_ghostRenderers[i] == null || _ghostFilters[i].sharedMesh == null)
                    {
                        continue;
                    }

                    var ghost = core;
                    ghost.a = alpha * _emphasisGhost * (float)EmphasisEffect.GhostCopyOpacity(i);
                    if (_realBloom)
                    {
                        ghost = NeonMaterials.Hdr(ghost, RealBloomPlan.Ghost(night),
                            RealBloomPlan.GhostMaxEmissive);
                        ghost.a = alpha * _emphasisGhost * (float)EmphasisEffect.GhostCopyOpacity(i);
                    }

                    NeonMaterials.ApplyColour(_ghostMaterials[i], ghost);
                }
            }

            UpdateVisibility(alpha > 0.01f);
        }

        /// <summary>
        /// The one place that decides which parts are drawn. The dim base and the bright
        /// overlay both call it, so their rules cannot drift apart.
        /// </summary>
        private void UpdateVisibility(bool visible)
        {
            _coreRenderer.enabled = visible && _coreFilter.sharedMesh != null;
            _glassRenderer.enabled = visible && _glassFilter.sharedMesh != null;
            _haloRenderer.enabled = visible && !_led && _glowStrength > 0f && _haloFilter.sharedMesh != null;
            _hardwareRenderer.enabled = visible && _hasHardware && _plateEnabled;
            for (var i = 0; i < _extraGlowRenderers.Length; i++)
            {
                _extraGlowRenderers[i].enabled = visible && !_led && _extraGlowFilters[i].sharedMesh != null;
            }

            if (_ghostRenderers != null)
            {
                for (var i = 0; i < _ghostRenderers.Length; i++)
                {
                    _ghostRenderers[i].enabled = visible && _emphasisGhost > 0.002f &&
                                                 _ghostFilters[i].sharedMesh != null;
                }
            }

            if (_textureRenderer != null)
            {
                _textureRenderer.enabled = visible && !_led && _textureFilter.sharedMesh != null;
            }

            if (_shadowRenderer != null)
            {
                _shadowRenderer.enabled = visible && !_led && _shadowEnabled &&
                    _shadowFilter.sharedMesh != null;
            }

            if (_depthRenderer != null)
            {
                _depthRenderer.enabled = visible && !_led && _depthFilter.sharedMesh != null;
            }

            if (_metalRenderer != null)
            {
                _metalRenderer.enabled = visible && _metalFilter.sharedMesh != null;
                _paintRenderer.enabled = visible && _paintFilter.sharedMesh != null;
                _detailRenderer.enabled = visible && _detailFilter.sharedMesh != null;
            }

            if (_realBloom)
            {
                // 1.161.16: the real bloom replaces the painted halo, so the halo layers
                // are never drawn together with it. Ghost copies stay as they are.
                _haloRenderer.enabled = false;
                for (var i = 0; i < _extraGlowRenderers.Length; i++)
                {
                    _extraGlowRenderers[i].enabled = false;
                }

                if (_textureRenderer != null)
                {
                    _textureRenderer.enabled = false;
                }
            }
        }

        private static Color Hue(Color colour)
        {
            var luminance = Mathf.Max(0.001f, colour.grayscale);
            return new Color(colour.r / luminance, colour.g / luminance, colour.b / luminance);
        }

        public void Hide()
        {
            _shown = false;
            // 1.156.17: clear the cached emphasis on hide. A hidden pooled sign must not keep
            // a swell or white mix for the next phrase or style. Do not call ApplyColours here:
            // the renderers are off and the next Show sets the new colour and light.
            _emphasisWhite = 0f;
            _emphasisSwell = 0f;
            _emphasisGain = 0f;
            _emphasisDim = 0f;
            _emphasisGlow = 0f;
            _emphasisOutline = 0f;
            _emphasisColourMix = 0f;
            _emphasisColour = Color.white;
            _emphasisGhost = 0f;
            _emphasisPose = 1f;
            SetVisible(false);
            if (_reflection != null)
            {
                _reflection.Hide();
            }
        }

        private void SetVisible(bool visible)
        {
            UpdateVisibility(visible);
        }

        public bool IsLed
        {
            get { return _led; }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_reflection != null)
            {
                _reflection.Dispose();
                _reflection = null;
            }

            if (_coreMaterial != null)
            {
                UnityEngine.Object.Destroy(_coreMaterial);
            }

            if (_haloMaterial != null)
            {
                UnityEngine.Object.Destroy(_haloMaterial);
            }

            if (_plateMaterial != null)
            {
                UnityEngine.Object.Destroy(_plateMaterial);
            }

            for (var i = 0; i < _extraGlowMaterials.Length; i++)
            {
                if (_extraGlowMaterials[i] != null)
                {
                    UnityEngine.Object.Destroy(_extraGlowMaterials[i]);
                }
            }

            if (_ghostMaterials != null)
            {
                for (var i = 0; i < _ghostMaterials.Length; i++)
                {
                    if (_ghostMaterials[i] != null)
                    {
                        UnityEngine.Object.Destroy(_ghostMaterials[i]);
                    }
                }

                _ghostMaterials = null;
            }

            if (_textureMaterial != null)
            {
                UnityEngine.Object.Destroy(_textureMaterial);
            }

            if (_shadowMaterial != null)
            {
                UnityEngine.Object.Destroy(_shadowMaterial);
            }

            if (_depthMaterial != null)
            {
                UnityEngine.Object.Destroy(_depthMaterial);
            }

            if (_metalMaterial != null)
            {
                UnityEngine.Object.Destroy(_metalMaterial);
            }

            if (_paintMaterial != null)
            {
                UnityEngine.Object.Destroy(_paintMaterial);
            }

            if (_detailMaterial != null)
            {
                UnityEngine.Object.Destroy(_detailMaterial);
            }

            if (_glassMaterial != null)
            {
                UnityEngine.Object.Destroy(_glassMaterial);
            }

            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
            }

            var released = Released;
            Released = null;
            if (released != null)
            {
                released(this);
            }
        }
    }
}
