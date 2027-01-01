using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using LiftoffLyrics.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiftoffLyrics
{
    /// <summary>
    /// The shaders the neon style uses, found in the game itself. A plugin cannot compile a
    /// shader at run time and this mod may not add a package, so it uses what the game ships:
    /// tools/check-neon-shaders.py reads the game's own files and confirms the names below.
    /// </summary>
    internal sealed class NeonShaders
    {
        private static readonly string[] CoreNames =
        {
            "Sprites/Default",
            "Particles/Standard Unlit",
            "Unlit/Transparent",
            "Legacy Shaders/Particles/Alpha Blended"
        };

        private static readonly string[] HaloNames =
        {
            "Legacy Shaders/Particles/Additive",
            "Mobile/Particles/Additive",
            "Particles/Additive",
            "Sprites/Default"
        };

        private static readonly string[] PlateNames =
        {
            "Standard",
            "Legacy Shaders/Diffuse",
            "Sprites/Default"
        };

        // Alpha blended first: the halo texture stores its falloff in alpha, and an additive
        // shader would throw that alpha away. These names are in Unity 2022's built-in set.
        private static readonly string[] HaloTextureNames =
        {
            "Sprites/Default",
            "Legacy Shaders/Particles/Alpha Blended",
            "Unlit/Transparent",
            "Legacy Shaders/Particles/Additive",
            "Mobile/Particles/Additive"
        };

        public Shader Core;
        public Shader Halo;
        public Shader Plate;
        public Shader HaloTexture;

        /// <summary>The reflective glass shader (Standard), so the tube picks up sky and scene light.</summary>
        public Shader Glass;

        public bool Ready
        {
            get { return Core != null && Halo != null && Plate != null; }
        }

        /// <summary>The font path needs only the glass shader; the halo is vertex coloured.</summary>
        public bool CoreReady
        {
            get { return Core != null; }
        }

        public string Describe()
        {
            return "glass " + Name(Core) + ", halo " + Name(Halo) + ", texture " +
                   Name(HaloTexture) + ", plate " + Name(Plate);
        }

        private static string Name(Shader shader)
        {
            return shader != null ? shader.name : "none";
        }

        public static NeonShaders Find()
        {
            var shaders = new NeonShaders();
            shaders.Core = FirstOf(CoreNames);
            shaders.Halo = FirstOf(HaloNames);
            shaders.Plate = FirstOf(PlateNames);
            shaders.HaloTexture = FirstOf(HaloTextureNames);
            shaders.Glass = FirstOf(new string[] { "Standard", "Legacy Shaders/Transparent/Specular", "Sprites/Default" });
            return shaders;
        }

        private static Shader FirstOf(string[] names)
        {
            for (var i = 0; i < names.Length; i++)
            {
                var shader = Shader.Find(names[i]);
                if (shader != null)
                {
                    return shader;
                }
            }

            return null;
        }
    }

    /// <summary>The material side of a neon sign: the glass, its halo, and the plate.</summary>
    internal static class NeonMaterials
    {
        public static Material Glow(Shader shader, string name)
        {
            var material = new Material(shader) { name = name };
            material.hideFlags = HideFlags.HideAndDontSave;
            material.renderQueue = 3000;
            UseWhiteTexture(material);
            return material;
        }

        /// <summary>
        /// Outer glass tube material: reflective Standard glass picks up the scene light and
        /// the sky, with its own fresnel edge at grazing angles, plus the sign tint.
        /// </summary>
        public static Material Glass(Shader shader, string name)
        {
            var material = new Material(shader) { name = name };
            material.hideFlags = HideFlags.HideAndDontSave;
            UseWhiteTexture(material);
            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0.85f);
            }

            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", 0.82f);
            }

            if (material.HasProperty("_Mode"))
            {
                material.SetFloat("_Mode", 3f);
            }

            if (material.HasProperty("_SrcBlend"))
            {
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            }

            if (material.HasProperty("_DstBlend"))
            {
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }

            if (material.HasProperty("_ZWrite"))
            {
                material.SetFloat("_ZWrite", 0f);
            }

            material.EnableKeyword("_ALPHABLEND_ON");
            material.renderQueue = 2998;
            return material;
        }

        /// <summary>A texture halo: one quad per letter, alpha from the generated texture.</summary>
        public static Material TextureHalo(Shader shader, string name, Texture texture)
        {
            var material = new Material(shader) { name = name };
            material.hideFlags = HideFlags.HideAndDontSave;
            // Before the glass and its soft shadow. The texture is alpha blended and the
            // built-in sprite shaders do not write depth, so drawing it first is what keeps
            // the letter and its bright layer crisp instead of washing them with halo.
            material.renderQueue = 2997;
            UseWhiteTexture(material);
            if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", texture);
            }

            ApplyColour(material, Color.white);
            return material;
        }

        /// <summary>A dark copy of the glass for the soft shadow and the depth layer.</summary>
        public static Material Dark(Shader shader, string name, float alpha)
        {
            var material = new Material(shader) { name = name };
            material.hideFlags = HideFlags.HideAndDontSave;
            material.renderQueue = 2998;
            UseWhiteTexture(material);
            ApplyColour(material, new Color(0.018f, 0.022f, 0.030f, alpha));
            return material;
        }

        /// <summary>1.157.0: a lit surface material with a generated albedo texture (steel, paint, rust, acrylic).</summary>
        public static Material Surface(Shader shader, string name, Texture texture, float metallic, float gloss)
        {
            var material = new Material(shader != null ? shader : Shader.Find("Standard")) { name = name };
            material.hideFlags = HideFlags.HideAndDontSave;
            material.renderQueue = 2000;
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", Color.white);
            }

            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", metallic);
            }

            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", gloss);
            }

            if (texture != null && material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", texture);
            }

            return material;
        }

        public static Material Plate(Shader shader, string name)
        {
            var material = new Material(shader) { name = name };
            material.hideFlags = HideFlags.HideAndDontSave;
            material.renderQueue = 2000;
            ApplyColour(material, new Color(0.07f, 0.075f, 0.085f, 1f));
            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", 0.22f);
            }

            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0.35f);
            }

            UseWhiteTexture(material);
            return material;
        }

        /// <summary>
        /// 1.156.24: switch the reflective Standard glass material between the Neon outer glass
        /// and the solid Metal surface. Metal is opaque, brush textured, metallic and glossier,
        /// so it picks up environment reflection and stays dark on unlit sides. Switching back
        /// restores the exact Neon glass settings.
        /// </summary>
        public static void MetalMode(Material material, bool metal, Texture brushed)
        {
            if (material == null)
            {
                return;
            }

            if (metal)
            {
                material.SetOverrideTag("RenderType", "Opaque");
                material.renderQueue = 2000;
                if (material.HasProperty("_Mode"))
                {
                    material.SetFloat("_Mode", 0f);
                }

                if (material.HasProperty("_SrcBlend"))
                {
                    material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                }

                if (material.HasProperty("_DstBlend"))
                {
                    material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                }

                if (material.HasProperty("_ZWrite"))
                {
                    material.SetFloat("_ZWrite", 1f);
                }

                material.DisableKeyword("_ALPHABLEND_ON");
                if (material.HasProperty("_Metallic"))
                {
                    material.SetFloat("_Metallic", 0.86f);
                }

                if (material.HasProperty("_Glossiness"))
                {
                    material.SetFloat("_Glossiness", 0.78f);
                }

                if (brushed != null)
                {
                    if (material.HasProperty("_MainTex"))
                    {
                        material.SetTexture("_MainTex", brushed);
                    }

                    if (material.HasProperty("_BaseMap"))
                    {
                        material.SetTexture("_BaseMap", brushed);
                    }

                    if (material.HasProperty("_MainTex_ST"))
                    {
                        material.SetTextureScale("_MainTex", new Vector2(0.02f, 0.015f));
                    }

                    if (material.HasProperty("_BaseMap_ST"))
                    {
                        material.SetTextureScale("_BaseMap", new Vector2(0.02f, 0.015f));
                    }
                }
            }
            else
            {
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = 2998;
                if (material.HasProperty("_Mode"))
                {
                    material.SetFloat("_Mode", 3f);
                }

                if (material.HasProperty("_SrcBlend"))
                {
                    material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                }

                if (material.HasProperty("_DstBlend"))
                {
                    material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                }

                if (material.HasProperty("_ZWrite"))
                {
                    material.SetFloat("_ZWrite", 0f);
                }

                material.EnableKeyword("_ALPHABLEND_ON");
                if (material.HasProperty("_Metallic"))
                {
                    material.SetFloat("_Metallic", 0.85f);
                }

                if (material.HasProperty("_Glossiness"))
                {
                    material.SetFloat("_Glossiness", 0.82f);
                }

                UseWhiteTexture(material);
            }
        }

        /// <summary>
        /// Set a colour on whatever colour slot the shader has. Values above one are allowed:
        /// the game ships the Unity post-processing stack and Amplify Bloom, so glass brighter
        /// than white is picked up by the bloom pass instead of looking like a flat sticker.
        /// 1.161.16: Emissive marks a real-bloom material; its albedo stays dark and its
        /// emission is written as a clamped HDR colour above white.
        /// </summary>
        private sealed class ColourSlots
        {
            public bool Tint;
            public bool Colour;
            public bool Base;
            public bool Emission;
            public bool EmissionAlt;
            public bool Emissive;
        }

        // 1.156.38: each sign material asks for its shader colour slots once, not on every
        // colour update. A weak table drops the entry with the material itself.
        private static readonly ConditionalWeakTable<Material, ColourSlots> Slots =
            new ConditionalWeakTable<Material, ColourSlots>();

        // 1.156.38: one cached callback, so the per-frame colour update allocates no delegate.
        private static readonly ConditionalWeakTable<Material, ColourSlots>.CreateValueCallback MakeSlotsCallback =
            MakeSlots;

        private static ColourSlots MakeSlots(Material material)
        {
            return new ColourSlots
            {
                Tint = material.HasProperty("_TintColor"),
                Colour = material.HasProperty("_Color"),
                Base = material.HasProperty("_BaseColor"),
                Emission = material.HasProperty("_EmissionColor"),
                EmissionAlt = material.HasProperty("_EmissiveColor")
            };
        }

        /// <summary>
        /// 1.161.16: an HDR emissive material for the game's real bloom. The albedo is dark
        /// and the emission colour is above white; the Standard shader supplies the emission
        /// slot. Returns null when no shader with an emission slot is available, so the
        /// caller keeps the old painted look.
        /// </summary>
        public static Material Emissive(Shader standard, string name)
        {
            var material = CreateEmissive(Shader.Find("Standard"), name);
            if (material == null && standard != null)
            {
                material = CreateEmissive(standard, name);
            }

            return material;
        }

        private static Material CreateEmissive(Shader shader, string name)
        {
            if (shader == null)
            {
                return null;
            }

            Material material;
            try
            {
                if (!shader.isSupported)
                {
                    return null;
                }

                material = new Material(shader) { name = name };
            }
            catch
            {
                return null;
            }

            material.hideFlags = HideFlags.HideAndDontSave;
            if (!material.HasProperty("_EmissionColor"))
            {
                UnityEngine.Object.Destroy(material);
                return null;
            }

            UseWhiteTexture(material);
            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0f);
            }

            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", 0f);
            }

            if (material.HasProperty("_Mode"))
            {
                material.SetFloat("_Mode", 3f);
            }

            if (material.HasProperty("_SrcBlend"))
            {
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            }

            if (material.HasProperty("_DstBlend"))
            {
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }

            if (material.HasProperty("_ZWrite"))
            {
                material.SetFloat("_ZWrite", 0f);
            }

            material.EnableKeyword("_ALPHABLEND_ON");
            material.EnableKeyword("_EMISSION");
            material.renderQueue = 3000;
            material.SetColor("_Color", new Color(0f, 0f, 0f, 1f));
            material.SetColor("_EmissionColor", Color.white);
            Slots.GetValue(material, MakeSlotsCallback).Emissive = true;
            return material;
        }

        /// <summary>
        /// 1.161.16: clone a usable game neon material for the lyric signs. The clone keeps
        /// the game shader and textures; the mod only drives its colour and emission slots.
        /// Returns null when the source has no emission slot.
        /// </summary>
        public static Material FromGame(Material source, string name)
        {
            if (source == null || source.shader == null)
            {
                return null;
            }

            Material copy;
            try
            {
                copy = new Material(source) { name = name };
            }
            catch
            {
                return null;
            }

            copy.hideFlags = HideFlags.HideAndDontSave;
            if (!copy.HasProperty("_EmissionColor") && !copy.HasProperty("_EmissiveColor"))
            {
                UnityEngine.Object.Destroy(copy);
                return null;
            }

            copy.renderQueue = 3000;
            if (copy.HasProperty("_EmissionColor"))
            {
                copy.EnableKeyword("_EMISSION");
            }

            Slots.GetValue(copy, MakeSlotsCallback).Emissive = true;
            return copy;
        }

        /// <summary>1.161.16: HDR emissive colour above white, clamped to the plan ceiling.</summary>
        public static Color Hdr(Color colour, double gain, double max)
        {
            return new Color(
                RealBloomPlan.Emissive(colour.r, gain, max),
                RealBloomPlan.Emissive(colour.g, gain, max),
                RealBloomPlan.Emissive(colour.b, gain, max),
                Mathf.Clamp01(colour.a));
        }

        public static void ApplyColour(Material material, Color colour)
        {
            if (material == null)
            {
                return;
            }

            var slots = Slots.GetValue(material, MakeSlotsCallback);
            if (slots.Emissive)
            {
                ApplyEmissiveColour(material, slots, colour);
                return;
            }

            if (slots.Tint)
            {
                material.SetColor("_TintColor", colour);
            }

            if (slots.Colour)
            {
                material.SetColor("_Color", colour);
            }

            if (slots.Base)
            {
                material.SetColor("_BaseColor", colour);
            }

            if (slots.Emission)
            {
                material.SetColor("_EmissionColor", colour);
                material.EnableKeyword("_EMISSION");
            }
        }

        /// <summary>
        /// 1.161.16: real-bloom material update. The albedo is a very dark copy of the
        /// colour and the emission is the HDR colour above white, clamped to the ceiling.
        /// </summary>
        private static void ApplyEmissiveColour(Material material, ColourSlots slots, Color colour)
        {
            var alpha = Mathf.Clamp01(colour.a);
            var albedo = new Color(
                RealBloomPlan.Albedo(colour.r, 1.0),
                RealBloomPlan.Albedo(colour.g, 1.0),
                RealBloomPlan.Albedo(colour.b, 1.0),
                alpha);
            var hdr = new Color(
                RealBloomPlan.ClampEmissive(colour.r, RealBloomPlan.MaxEmissive),
                RealBloomPlan.ClampEmissive(colour.g, RealBloomPlan.MaxEmissive),
                RealBloomPlan.ClampEmissive(colour.b, RealBloomPlan.MaxEmissive),
                alpha);
            if (slots.Colour)
            {
                material.SetColor("_Color", albedo);
            }

            if (slots.Base)
            {
                material.SetColor("_BaseColor", albedo);
            }

            if (slots.Emission)
            {
                material.SetColor("_EmissionColor", hdr);
                material.EnableKeyword("_EMISSION");
            }

            if (slots.EmissionAlt)
            {
                material.SetColor("_EmissiveColor", hdr);
                material.EnableKeyword("_EMISSION");
            }
        }

        private static void UseWhiteTexture(Material material)
        {
            if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", Texture2D.whiteTexture);
            }

            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            }
        }
    }

    /// <summary>
    /// The one small halo texture shared by every sign. Its alpha is generated from the exact
    /// Lyrical curve at load; no shader compile and no image file are needed.
    /// </summary>
    internal static class HaloTextures
    {
        private static Texture2D _texture;
        private static int _size;

        public static Texture2D Get(int size)
        {
            if (_texture != null && _size == size)
            {
                return _texture;
            }

            Release();
            var alpha = HaloTexturePlan.Alpha(size);
            var colors = new Color[alpha.Length];
            for (var i = 0; i < alpha.Length; i++)
            {
                colors[i] = new Color(1f, 1f, 1f, alpha[i]);
            }

            // RGBA32 is the format SetPixels always accepts. Eight bits of alpha with a
            // bilinear filter has no visible steps at 128 or 256 texels.
            _texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "LiftoffLyrics.Halo." + size,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0,
                hideFlags = HideFlags.HideAndDontSave
            };
            _texture.SetPixels(colors);
            _texture.Apply(false, true);
            _size = size;
            return _texture;
        }

        public static void Release()
        {
            if (_texture != null)
            {
                UnityEngine.Object.Destroy(_texture);
                _texture = null;
                _size = 0;
            }
        }
    }

    /// <summary>
    /// 1.156.24: the one small brushed-metal texture shared by every Metal sign. Horizontal
    /// bright and dark grain lines modulate the albedo of the reflective Standard material.
    /// </summary>
    internal static class BrushedTextures
    {
        private static Texture2D _texture;
        private static int _size;

        public static Texture2D Get(int size)
        {
            if (_texture != null && _size == size)
            {
                return _texture;
            }

            Release();
            var colors = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                // Deterministic fine horizontal grain: some lines catch light, some sit darker.
                float grain = 0.80f + 0.16f * Mathf.Abs(Mathf.Sin(y * 1.37f + 0.4f)) +
                              0.04f * Mathf.Sin(y * 9.11f);
                for (var x = 0; x < size; x++)
                {
                    float streak = 0.95f + 0.05f * Mathf.Sin(x * 0.21f + y * 0.07f);
                    float v = Mathf.Clamp01(grain * streak);
                    colors[y * size + x] = new Color(v, v, v, 1f);
                }
            }

            _texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "LiftoffLyrics.Brushed." + size,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 2,
                hideFlags = HideFlags.HideAndDontSave
            };
            _texture.SetPixels(colors);
            _texture.Apply(true, true);
            _size = size;
            return _texture;
        }

        public static void Release()
        {
            if (_texture != null)
            {
                UnityEngine.Object.Destroy(_texture);
                _texture = null;
                _size = 0;
            }
        }
    }

    /// <summary>
    /// 1.157.0: uploads the generated sign textures once per scene and shares them across every
    /// sign and every style. Six 128 x 128 RGBA32 textures, about 490 KB together with mipmaps.
    /// </summary>
    internal static class SignTextureBank
    {
        private static readonly Dictionary<string, Texture2D> Textures =
            new Dictionary<string, Texture2D>(8, StringComparer.OrdinalIgnoreCase);

        public static int Count
        {
            get { return Textures.Count; }
        }

        public static Texture2D Get(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            var key = name.Trim();
            Texture2D hit;
            if (Textures.TryGetValue(key, out hit) && hit != null)
            {
                return hit;
            }

            var source = SignTextures.ForName(key);
            if (source == null || source.Pixels == null || source.Size <= 0)
            {
                return null;
            }

            var texture = new Texture2D(source.Size, source.Size, TextureFormat.RGBA32, true)
            {
                name = "LiftoffLyrics.Sign." + source.Name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
                hideFlags = HideFlags.HideAndDontSave
            };
            var count = source.Pixels.Length / 4;
            var colours = new Color32[count];
            for (var i = 0; i < count; i++)
            {
                colours[i] = new Color32(source.Pixels[i * 4], source.Pixels[i * 4 + 1],
                    source.Pixels[i * 4 + 2], source.Pixels[i * 4 + 3]);
            }

            texture.SetPixels32(colours);
            texture.Apply(true, true);
            Textures[key] = texture;
            return texture;
        }

        public static void Release()
        {
            foreach (var texture in Textures.Values)
            {
                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }
            }

            Textures.Clear();
        }
    }

    /// <summary>The three meshes of one sign, as Unity meshes, plus its size in metres.</summary>
    internal sealed class NeonSignMesh
    {
        public Mesh Core;
        public Mesh Glass;
        public Mesh Halo;
        public Mesh Hardware;
        public Mesh TextureHalo;
        public Mesh Shadow;
        public Mesh Depth;
        // 1.157.0: the extra lit parts of a physical sign object. Null for the old styles.
        public Mesh Metal;
        public Mesh Paint;
        public Mesh Detail;
        public SignStyle SignStyle;
        public Mesh[] Glow = new Mesh[0];
        public double[] GlowAlpha = new double[0];
        public double Width;
        public double Height;
        public double MinY;
        public double MaxY;
        public int Triangles;

        /// <summary>Word index of each glass vertex, for the word-by-word highlight.</summary>
        public int[] CoreWords = new int[0];

        /// <summary>Word index of each halo vertex.</summary>
        public int[] HaloWords = new int[0];

        /// <summary>True when this is a LED board: dots on a panel, no glass tubes and no halo.</summary>
        public bool Led;

        /// <summary>True when this mesh is not in the cache and the caller must dispose it.</summary>
        public bool Owned;

        /// <summary>Lit dots of a LED board, 0 for a neon sign.</summary>
        public int Lit;
    }

    /// <summary>
    /// Builds and keeps the sign meshes. A sign is one mesh for the glass, one for the halo and
    /// one for the hardware, whatever the line says: the letters are combined at build time,
    /// and the glyph tubes are cached across every sign and every preset.
    /// </summary>
    internal sealed class NeonMeshCache
    {
        private const int MaxEntries = 48;

        private readonly NeonGlyphMeshCache _glyphs = new NeonGlyphMeshCache();
        private readonly Dictionary<string, NeonSignMesh> _meshes = new Dictionary<string, NeonSignMesh>(64);
        private readonly Dictionary<string, NeonSignMesh> _boards = new Dictionary<string, NeonSignMesh>(32);

        public int SignsBuilt;
        public int SignsReused;
        public int BoardsBuilt;
        public int BoardsReused;
        public int DotsTotal;

        /// <summary>True when the next new sign would throw the old meshes away.</summary>
        public bool IsFull
        {
            get { return _meshes.Count + _boards.Count >= MaxEntries; }
        }

        public int Count
        {
            get { return _meshes.Count + _boards.Count; }
        }

        public int GlyphMeshes
        {
            get { return _glyphs.Built; }
        }

        public int GlyphReuse
        {
            get { return _glyphs.Reused; }
        }

        /// <summary>The glyph cache, so an overlay sign reuses the same glass.</summary>
        public NeonGlyphMeshCache Glyphs
        {
            get { return _glyphs; }
        }

        public void Clear()
        {
            ReleaseAll();
        }

        /// <summary>The cache key: the text plus everything that changes the geometry.</summary>
        private static string Key(string text, double capHeight, double tubeRatio, bool hang, int glowLayers,
            bool textureHalo)
        {
            var size = Math.Round(capHeight * 100.0) / 100.0;
            var ratio = Math.Round(tubeRatio * 1000.0) / 1000.0;
            return (hang ? "G|" : "W|") + size.ToString("0.00") + "|" + ratio.ToString("0.000") +
                   "|g" + GlowStack.Count(glowLayers) + (textureHalo ? "|t1" : "|t0") + "|" + text;
        }

        /// <summary>True when this sign is built already.</summary>
        public bool Has(string text, double capHeight, double tubeRatio, bool hang, bool led,
            int glowLayers = 1, bool textureHalo = false)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            return led
                ? _boards.ContainsKey(LedKey(text, capHeight, hang))
                : _meshes.ContainsKey(Key(text, capHeight, tubeRatio, hang, glowLayers, textureHalo));
        }

        /// <summary>The cache key of a LED board: the text, its size, and whether it hangs.</summary>
        public static string LedKey(string text, double capHeight, bool hang)
        {
            var size = Math.Round(capHeight * 100.0) / 100.0;
            return (hang ? "LB|" : "LW|") + size.ToString("0.00") + "|" + text;
        }

        /// <summary>Build or reuse one LED board: the lit dots and the panel they sit in.</summary>
        public NeonSignMesh GetLed(string text, NeonGlyphSet set, double capHeight, double lineSpacing, bool hang)
        {
            if (set == null || string.IsNullOrEmpty(text))
            {
                return null;
            }

            var key = LedKey(text, capHeight, hang);
            NeonSignMesh mesh;
            if (_boards.TryGetValue(key, out mesh))
            {
                BoardsReused++;
                return mesh;
            }

            if (_boards.Count >= MaxEntries)
            {
                ReleaseAll();
            }

            var plan = LedBoards.Plan(set, text, capHeight, lineSpacing);
            var built = LedBoards.Build(plan, LedMounting.For(capHeight, hang), hang);
            if (built.IsEmpty)
            {
                return null;
            }

            mesh = new NeonSignMesh
            {
                Core = ToMesh(built.Dots, "LiftoffLyrics.Led.Dots"),
                Halo = null,
                Hardware = ToMesh(built.Board, "LiftoffLyrics.Led.Board"),
                Width = built.Width,
                Height = built.Height,
                Triangles = built.Dots.TriangleCount + built.Board.TriangleCount,
                Led = true,
                Lit = built.Lit,
                CoreWords = plan.DotWord.ToArray()
            };

            _boards[key] = mesh;
            BoardsBuilt++;
            DotsTotal += built.Lit;
            return mesh;
        }

        /// <summary>
        /// Build every letter at both tube sizes. Pure geometry, no Unity objects, so the warm-up
        /// can run on a worker thread and the game frame never pays for it.
        /// </summary>
        public int WarmGlyphs(NeonGlyphSet set, double capHeight, double tubeRatio)
        {
            if (set == null)
            {
                return 0;
            }

            var mounting = NeonMounting.For(capHeight, tubeRatio, false);
            var height = Math.Max(0.02, capHeight);
            var radiusUnits = mounting.TubeRadius / height;
            var haloUnits = mounting.TubeRadius * mounting.HaloScale / height;
            var depthUnits = mounting.Standoff / height;
            var haloSegments = Math.Max(4, mounting.Segments - 2);
            var before = _glyphs.Built;

            var codes = set.Codes;
            for (var i = 0; i < codes.Count; i++)
            {
                NeonGlyph glyph;
                if (!set.TryGet(codes[i], out glyph))
                {
                    continue;
                }

                _glyphs.Get(glyph, radiusUnits, depthUnits, mounting.Segments);
                _glyphs.Get(glyph, haloUnits, depthUnits, haloSegments);
            }

            return _glyphs.Built - before;
        }

        public NeonSignMesh Get(string text, NeonGlyphSet set, double capHeight, double lineSpacing, double tubeRatio,
            bool hang, int glowLayers = 1, double haloStrength = 1.0, bool textureHalo = false)
        {
            if (set == null || string.IsNullOrEmpty(text))
            {
                return null;
            }

            var key = Key(text, capHeight, tubeRatio, hang, glowLayers, textureHalo);

            NeonSignMesh mesh;
            if (_meshes.TryGetValue(key, out mesh))
            {
                SignsReused++;
                return mesh;
            }

            if (_meshes.Count >= MaxEntries)
            {
                ReleaseAll();
            }

            var mounting = NeonMounting.For(capHeight, tubeRatio, hang);
            var plan = NeonTypesetter.Plan(text, set, capHeight, lineSpacing, mounting.TubeRadius);
            var built = NeonSignGeometry.Build(plan, set, _glyphs, mounting, int.MaxValue, int.MaxValue,
                glowLayers, haloStrength, textureHalo, true);

            mesh = new NeonSignMesh
            {
                Core = ToMesh(built.Tubes, "LiftoffLyrics.Neon.Glass"),
                Halo = ToMesh(built.Halo, "LiftoffLyrics.Neon.Halo"),
                Hardware = ToMesh(built.Hardware, "LiftoffLyrics.Neon.Hardware"),
                TextureHalo = ToMesh(built.TextureHalo, "LiftoffLyrics.Neon.HaloTexture"),
                Shadow = ToMesh(built.Shadow, "LiftoffLyrics.Neon.Shadow"),
                Depth = ToMesh(built.Depth, "LiftoffLyrics.Neon.Depth"),
                Glow = ToGlow(built.Glow),
                GlowAlpha = built.GlowAlpha,
                Width = built.Width,
                Height = built.Height,
                Triangles = built.TriangleCount,
                CoreWords = built.TubesWord,
                HaloWords = built.HaloWord
            };

            _meshes[key] = mesh;
            SignsBuilt++;
            return mesh;
        }

        public static Mesh[] ToGlow(NeonMeshData[] layers)
        {
            if (layers == null || layers.Length == 0)
            {
                return new Mesh[0];
            }

            var meshes = new Mesh[layers.Length];
            for (var i = 0; i < layers.Length; i++)
            {
                meshes[i] = ToMesh(layers[i], "LiftoffLyrics.Neon.Glow" + i);
            }

            return meshes;
        }

        public static Mesh ToMesh(NeonMeshData data, string name)
        {
            // A sign with no backing plate has no hardware mesh: that is not an error.
            if (data == null)
            {
                return null;
            }

            var mesh = new Mesh { name = name };
            if (data.VertexCount > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            var vertices = new Vector3[data.VertexCount];
            var normals = new Vector3[data.VertexCount];
            for (var i = 0; i < vertices.Length; i++)
            {
                vertices[i] = new Vector3(data.Vertices[i * 3], data.Vertices[i * 3 + 1], data.Vertices[i * 3 + 2]);
                normals[i] = new Vector3(data.Normals[i * 3], data.Normals[i * 3 + 1], data.Normals[i * 3 + 2]);
            }

            var uvs = new Vector2[data.VertexCount];
            for (var i = 0; i < uvs.Length; i++)
            {
                uvs[i] = new Vector2(data.Uvs[i * 2], data.Uvs[i * 2 + 1]);
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = data.Triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        public void ReleaseAll()
        {
            foreach (var entry in _meshes.Values)
            {
                Destroy(entry);
            }

            _meshes.Clear();
            foreach (var entry in _boards.Values)
            {
                Destroy(entry);
            }

            _boards.Clear();
        }

        public static void DisposeMesh(NeonSignMesh mesh)
        {
            Destroy(mesh);
        }

        private static void Destroy(NeonSignMesh mesh)
        {
            if (mesh == null)
            {
                return;
            }

            if (mesh.Core != null)
            {
                UnityEngine.Object.Destroy(mesh.Core);
            }

            if (mesh.Glass != null)
            {
                UnityEngine.Object.Destroy(mesh.Glass);
            }

            if (mesh.Halo != null)
            {
                UnityEngine.Object.Destroy(mesh.Halo);
            }

            if (mesh.Glow != null)
            {
                for (var i = 0; i < mesh.Glow.Length; i++)
                {
                    if (mesh.Glow[i] != null)
                    {
                        UnityEngine.Object.Destroy(mesh.Glow[i]);
                    }
                }
            }

            if (mesh.Hardware != null)
            {
                UnityEngine.Object.Destroy(mesh.Hardware);
            }

            if (mesh.TextureHalo != null)
            {
                UnityEngine.Object.Destroy(mesh.TextureHalo);
            }

            if (mesh.Shadow != null)
            {
                UnityEngine.Object.Destroy(mesh.Shadow);
            }

            if (mesh.Depth != null)
            {
                UnityEngine.Object.Destroy(mesh.Depth);
            }

            if (mesh.Metal != null)
            {
                UnityEngine.Object.Destroy(mesh.Metal);
            }

            if (mesh.Paint != null)
            {
                UnityEngine.Object.Destroy(mesh.Paint);
            }

            if (mesh.Detail != null)
            {
                UnityEngine.Object.Destroy(mesh.Detail);
            }
        }
    }


    /// <summary>
    /// Everything the neon style needs, in one place: the stroke table, the mesh cache, the
    /// shaders the game ships, and the light of the room.
    /// </summary>
    internal sealed class NeonWorkshop
    {
        private readonly Settings _settings;
        private readonly ManualLogSource _log;
        private readonly NeonShaders _shaders;
        private readonly NeonGlyphSet _set;
        private readonly NeonMeshCache _meshes = new NeonMeshCache();
        private readonly NeonLightProbe _light = new NeonLightProbe();
        private readonly List<NeonSign> _signs = new List<NeonSign>(16);
        private readonly HashSet<string> _reported = new HashSet<string>();
        private readonly NeonMeasure _measure;
        private Texture2D _haloTexture;
        private bool _textureHalo;
        private int _haloTextureSize;
        private string _haloProblem;
        private TrueTypeFont _font;
        private string _fontPath;
        private string _fontProblem;
        private readonly Dictionary<string, NeonSignMesh> _fontMeshes =
            new Dictionary<string, NeonSignMesh>(64);
        private readonly HashSet<WorldStyle> _fontNeeded = new HashSet<WorldStyle>();
        private bool _sceneLightDirty = true;
        private bool _disposed;
        private int _fontBuilt;
        private int _fontReused;
        private bool _fontBuildWarned;
        private const int MaxFontEntries = 48;

        /// <summary>1.157.0: true while a physical sign object style is in use.</summary>
        public bool PhysicalSignStyle
        {
            get { return _settings != null && SignStyles.IsSignObject(_settings.SignStyleNow); }
        }

        /// <summary>Distance the bright layer sits in front of the base, in metres.</summary>
        public float BrightLift
        {
            get { return PhysicalSignStyle ? 0.004f : 0.012f; }
        }

        public NeonWorkshop(Settings settings, string pluginFolder, ManualLogSource log)
        {
            _settings = settings;
            _log = log;
            _shaders = NeonShaders.Find();

            // The outline font is the one source of every sign style. 1.143.0: an imported
            // font file wins. It is the config setting when set, else the first .ttf in the
            // Fonts folder beside the plugin; without those, the shipped names are tried.
            _fontPath = FindFontFile(pluginFolder, _settings.FontFile.Value);

            if (!string.IsNullOrEmpty(_fontPath))
            {
                try
                {
                    _font = TrueTypeFont.Load(_fontPath);
                }
                catch (Exception exception)
                {
                    _font = null;
                    _fontProblem = "font could not be read at " + _fontPath + ": " + exception.Message;
                }
            }

            if (_font == null)
            {
                if (string.IsNullOrEmpty(_fontProblem))
                {
                    _fontProblem = string.IsNullOrEmpty(_fontPath)
                        ? "no outline font in " + pluginFolder
                        : "font could not be read at " + _fontPath + "; bad or empty font file";
                }

                _log.Warn("Signs: " + _fontProblem +
                          ". Neon uses the old stroke table; Channel, Block and LED show nothing.");
            }
            else
            {
                _log.Info("Signs: font " + Path.GetFileName(_fontPath) + ", cap " +
                          _font.CapHeightUnits.ToString("0") + " units, " + _font.NumGlyphs + " glyphs.");
            }

            var file = _settings.NeonGlyphFile.Value;
            if (string.IsNullOrEmpty(file))
            {
                file = "NeonGlyphs.txt";
            }

            var path = Path.IsPathRooted(file) ? file : Path.Combine(pluginFolder, file);
            _set = NeonGlyphSet.Load(path);
            if (_set == null)
            {
                if (_font == null)
                {
                    _log.Error("Signs: no stroke table at " + path + " and no outline font; no sign can be built.");
                    return;
                }

                _log.Warn("Signs: no stroke table at " + path + "; the font styles still work.");
            }
            else if (_set.Problems.Count > 0)
            {
                _log.Warn("Neon: " + _set.Problems.Count + " line(s) of the stroke table were skipped, first: " +
                          _set.Problems[0]);
            }

            if (_font != null ? !_shaders.CoreReady : !_shaders.Ready)
            {
                _fontProblem = "no usable unlit shader";
                _log.Warn("Signs: the game has no usable unlit shader (" + _shaders.Describe() +
                          "); no sign can be drawn.");
                return;
            }

            _measure = _set != null ? new NeonMeasure(_set, 1.0) : null;

            // The font mesh carries its own halo as vertex colours, so the old texture halo is
            // only built for the stroke-table fallback.
            if (_font == null)
            {
                _textureHalo = _shaders.HaloTexture != null;
                _haloTextureSize = HaloTexturePlan.SizeFor(_settings.QualityNow.Kind);
                if (_textureHalo)
                {
                    try
                    {
                        _haloTexture = HaloTextures.Get(_haloTextureSize);
                    }
                    catch (Exception exception)
                    {
                        _textureHalo = false;
                        _haloTexture = null;
                        _haloProblem = "texture failed: " + exception.Message;
                    }
                }
                else
                {
                    _haloProblem = "no texture shader";
                }
            }
            else
            {
                _haloProblem = "vertex halo, one material per word";
            }

            _log.Info("Signs: " + _shaders.Describe() + ".");
        }

        /// <summary>True when the continuous texture halo is in use.</summary>
        public bool UseTextureHalo
        {
            get { return _textureHalo && _haloTexture != null; }
        }

        public int HaloTextureSize
        {
            get { return _haloTextureSize; }
        }

        /// <summary>Bytes of the shared halo texture this workshop holds, or zero if none.</summary>
        public long TextureBytes
        {
            get { return _haloTexture != null ? CostStats.TextureBytes(_haloTexture) : 0; }
        }

        /// <summary>How many halo textures this workshop holds: one or none.</summary>
        public int TextureCount
        {
            get { return _haloTexture != null ? 1 : 0; }
        }

        /// <summary>One report and panel line: the texture size and the shader name, or the fallback.</summary>
        public string HaloLine
        {
            get
            {
                if (_font != null)
                {
                    return "vertex halo, one material per word";
                }

                if (UseTextureHalo)
                {
                    return "texture " + _haloTextureSize + ", shader " + _shaders.HaloTexture.name;
                }

                return "copies " + _settings.QualityNow.GlowLayers + ", " +
                       (string.IsNullOrEmpty(_haloProblem) ? "no texture shader" : _haloProblem);
            }
        }

        /// <summary>True when the shaders and at least one glyph source are ready.</summary>
        public bool Ready
        {
            get
            {
                if (_shaders == null)
                {
                    return false;
                }

                return _font != null ? _shaders.CoreReady : _shaders.Ready && _set != null;
            }
        }

        public bool HasFont
        {
            get { return _font != null; }
        }

        public string FontPath
        {
            get { return _fontPath ?? string.Empty; }
        }

        public string FontProblem
        {
            get { return _fontProblem ?? string.Empty; }
        }

        public bool ChannelReady
        {
            get { return _font != null; }
        }

        public string ChannelProblem
        {
            get { return _font == null ? "outline font missing or unreadable" : string.Empty; }
        }

        /// <summary>The shaders in use, so the air plate builds with the same ones as a sign.</summary>
        public NeonShaders Shaders
        {
            get { return _shaders; }
        }

        /// <summary>The shaders the sign style asked for, by name, for the first-run report.</summary>
        public string ShaderLine
        {
            get { return _shaders != null ? _shaders.Describe() : "none found"; }
        }

        private void EnsureHaloTexture()
        {
            if (_font != null || !_textureHalo || _haloTexture != null)
            {
                return;
            }

            try
            {
                _haloTexture = HaloTextures.Get(_haloTextureSize);
            }
            catch (Exception exception)
            {
                _textureHalo = false;
                _haloTexture = null;
                _haloProblem = "texture failed: " + exception.Message;
            }
        }

        public string Describe()
        {
            if (!Ready)
            {
                return "Signs are not ready: " + (string.IsNullOrEmpty(_fontProblem) ? "no font" : _fontProblem);
            }

            if (_font != null)
            {
                return "Signs: font " + Path.GetFileName(_fontPath) + ", " +
                       FontWordBuilder.CachedGlyphs + " glyph(s) cached, " + _fontMeshes.Count +
                       " word(s) cached, " + _fontBuilt + " built, " + _fontReused + " reused";
            }

            return "Signs: " + _set.Count + " shapes, " + _meshes.GlyphMeshes + " glyph mesh(es) built, " +
                   _meshes.GlyphReuse + " reused, " + _meshes.SignsBuilt + " sign(s) built, " +
                   _meshes.SignsReused + " reused, " + _meshes.BoardsBuilt + " LED board(s) built, " +
                   _meshes.BoardsReused + " reused, " + _meshes.DotsTotal + " lit dots";
        }

        public double TubeRatio
        {
            // 1.161.89: the tube thickness key the F2 menu, the companion app and the status
            // line use, not the old radius key that no control writes.
            get
            {
                return Mathf.Clamp(_settings.NeonTubeThickness.Value,
                    (float)ConfigRules.NeonTubeThickness.Min, (float)ConfigRules.NeonTubeThickness.Max);
            }
        }

        /// <summary>Word width in metres as tubes see it, so the fitter leaves room for real glass.</summary>
        public IWordMeasure MeasureFor(double capHeight)
        {
            if (!Ready)
            {
                return null;
            }

            if (_font != null)
            {
                return new FontWordMeasure(_font, capHeight);
            }

            return _set != null ? new NeonMeasure(_set, capHeight) : null;
        }

        private sealed class PrefetchItem
        {
            public string Text;
            public double CapHeight;
            public bool Hang;
            public WorldStyle Style;
        }

        private readonly Queue<PrefetchItem> _prefetch = new Queue<PrefetchItem>(8);
        private int _warm;
        private double _warmMs;
        private bool _warmLogged;

        /// <summary>Signs built ahead of time, off the frame that shows them.</summary>
        public int Prefetched { get; private set; }

        public int PrefetchQueued
        {
            get { return _prefetch.Count; }
        }

        /// <summary>
        /// Build every glyph tube on a worker thread during the first seconds of a session, so
        /// the 2,321 us cold build never lands on a frame of a song.
        /// </summary>
        public void StartWarm()
        {
            if (!Ready || System.Threading.Interlocked.CompareExchange(ref _warm, 1, 0) != 0)
            {
                return;
            }

            var font = _font;
            var set = _set;
            var capHeight = (double)_settings.WordHeight.Value;
            var ratio = TubeRatio;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (font != null)
                    {
                        FontWordBuilder.Warm(font, WorldStyle.Neon);
                        FontWordBuilder.Warm(font, WorldStyle.Channel);
                        FontWordBuilder.Warm(font, WorldStyle.Block);
                        FontWordBuilder.Warm(font, WorldStyle.Metal);
                        // 1.143.0: LED warms only the default outline quality, so the worker
                        // does not stall the game on startup.
                        FontWordBuilder.Warm(font, WorldStyle.Led);
                    }
                    else if (set != null)
                    {
                        _meshes.WarmGlyphs(set, capHeight, ratio);
                    }
                }
                catch (Exception)
                {
                    // A warm-up that fails costs nothing: the glyphs are built on demand.
                }

                _warmMs = watch.Elapsed.TotalMilliseconds;
                System.Threading.Interlocked.Exchange(ref _warm, 2);
            });
        }

        /// <summary>The layer mask a reflection may land on: everything but the ignored raycast layer.</summary>
        public int ReflectionMask
        {
            get { return ~(1 << TextModes.CollisionLayer); }
        }

        /// <summary>Queue a sign for the line ahead. Bursts are capped, so a song cannot flood it.</summary>
        public void Prefetch(string text, double capHeight, bool hang, WorldStyle style)
        {
            if (!Ready || string.IsNullOrEmpty(text) || _prefetch.Count >= 8)
            {
                return;
            }

            if (_font != null)
            {
                if (_fontMeshes.ContainsKey(FontKey(text, capHeight, hang, style, 0, int.MaxValue,
                        WordLodLevel.Close)))
                {
                    return;
                }
            }
            else if (_meshes.Has(text, capHeight, TubeRatio, hang, style == WorldStyle.Led,
                         _settings.QualityNow.GlowLayers, UseTextureHalo))
            {
                return;
            }

            _prefetch.Enqueue(new PrefetchItem
            {
                Text = text,
                CapHeight = capHeight,
                Hang = hang,
                Style = style
            });
        }

        /// <summary>Shared stage meter for prefetched mesh builds.</summary>
        public StageCostProfiler StageCosts;

        /// <summary>
        /// Keep the warm-up log line, but build no sign on the main thread. Building queued
        /// word meshes here ran every frame and caused a large stutter; the word is now built
        /// once when it is actually placed.
        /// </summary>
        public void TickPrefetch(double now, WordMeshBuildBudget budget = null)
        {
            if (_warm == 2 && !_warmLogged)
            {
                _warmLogged = true;
                var warmed = _font != null ? FontWordBuilder.CachedGlyphs : _meshes.GlyphMeshes;
                _log.Info("Signs: " + warmed + " glyph(s) warmed on a worker thread in " +
                          _warmMs.ToString("0.0") + " ms, so no frame paid for them.");
            }

            if (_prefetch.Count > 0)
            {
                _prefetch.Clear();
            }
        }

        public static Mesh ToMesh(SimpleMesh data, string name)
        {
            if (data == null || data.Positions.Count == 0)
            {
                return null;
            }

            var mesh = new Mesh { name = name };
            if (data.Positions.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            var vertices = new Vector3[data.Positions.Count];
            var normals = new Vector3[data.Positions.Count];
            var uvs = new Vector2[data.Positions.Count];
            var colours = new Color[data.Positions.Count];
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = new Vector3((float)data.Positions[i].X, (float)data.Positions[i].Y,
                    (float)data.Positions[i].Z);
                normals[i] = i < data.Normals.Count
                    ? new Vector3((float)data.Normals[i].X, (float)data.Normals[i].Y, (float)data.Normals[i].Z)
                    : Vector3.zero;
                uvs[i] = i < data.UVs.Count
                    ? new Vector2((float)data.UVs[i].X, (float)data.UVs[i].Y)
                    : Vector2.zero;
                colours[i] = i < data.Colours.Count
                    ? new Color(data.Colours[i].R, data.Colours[i].G, data.Colours[i].B, data.Colours[i].A)
                    : Color.white;
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.colors = colours;
            mesh.triangles = data.Triangles.ToArray();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 1.142.0: build the font mesh already mirrored into the sign's local frame, in one
        /// pass. The old path wrote every array to Unity, read it back, changed it and wrote
        /// it again. Same vertices, normals, colours and winding as the old two-pass path.
        /// </summary>
        public static Mesh ToOrientedMesh(SimpleMesh data, string name, float zOffset)
        {
            if (data == null || data.Positions.Count == 0)
            {
                return null;
            }

            var mesh = new Mesh { name = name };
            if (data.Positions.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            var count = data.Positions.Count;
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var uvs = new Vector2[count];
            var colours = new Color[count];
            for (int i = 0; i < count; i++)
            {
                var p = data.Positions[i];
                vertices[i] = new Vector3((float)p.X, (float)p.Y, zOffset - (float)p.Z);
                if (i < data.Normals.Count)
                {
                    var n = data.Normals[i];
                    normals[i] = new Vector3((float)n.X, (float)n.Y, -(float)n.Z);
                }
                else
                {
                    normals[i] = Vector3.zero;
                }

                uvs[i] = i < data.UVs.Count
                    ? new Vector2((float)data.UVs[i].X, (float)data.UVs[i].Y)
                    : Vector2.zero;
                colours[i] = i < data.Colours.Count
                    ? new Color(data.Colours[i].R, data.Colours[i].G, data.Colours[i].B, data.Colours[i].A)
                    : Color.white;
            }

            var source = data.Triangles;
            var triangles = new int[source.Count];
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                triangles[i] = source[i];
                triangles[i + 1] = source[i + 2];
                triangles[i + 2] = source[i + 1];
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.colors = colours;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// A word mesh owned by one wall piece. It is not cached, so the piece can dispose it
        /// when the word fades out. The glyph meshes inside it are still cached per character.
        /// </summary>
        public NeonSignMesh MeshOwned(string text, double capHeight, bool hang, WorldStyle style)
        {
            return MeshOwned(text, capHeight, hang, style, WordLodLevel.Close);
        }

        public NeonSignMesh MeshOwned(string text, double capHeight, bool hang, WorldStyle style,
            WordLodLevel level)
        {
            if (_font != null)
            {
                return FontMesh(text, capHeight, hang, style, 0, int.MaxValue, false, level);
            }

            return Mesh(text, capHeight, hang, style);
        }

        /// <summary>
        /// 1.143.0: one shared, cached word mesh for flat wall pieces. Repeat words and repeat
        /// lines reuse the same mesh instead of building a new one on the frame.
        /// </summary>
        public NeonSignMesh MeshShared(string text, double capHeight, bool hang, WorldStyle style,
            WordLodLevel level)
        {
            if (_font != null)
            {
                return FontMesh(text, capHeight, hang, style, 0, int.MaxValue, true, level);
            }

            return Mesh(text, capHeight, hang, style);
        }

        private static string FindFontFile(string pluginFolder, string configured)
        {
            if (!string.IsNullOrEmpty(configured))
            {
                var name = configured.Trim();
                string[] tries = Path.IsPathRooted(name)
                    ? new string[] { name }
                    : new string[]
                    {
                        Path.Combine(pluginFolder, name),
                        Path.Combine(Path.Combine(pluginFolder, "Fonts"), name)
                    };
                for (int i = 0; i < tries.Length; i++)
                {
                    if (File.Exists(tries[i]))
                    {
                        return tries[i];
                    }
                }
            }

            var fontsFolder = Path.Combine(pluginFolder, "Fonts");
            try
            {
                if (Directory.Exists(fontsFolder))
                {
                    var files = Directory.GetFiles(fontsFolder, "*.ttf");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    if (files.Length > 0)
                    {
                        return files[0];
                    }
                }
            }
            catch (Exception)
            {
                // A bad Fonts folder falls through to the shipped font names.
            }

            string[] fontNames = new string[] { "ArchivoBlack-Regular.ttf", "ChannelFont.ttf", "Font.ttf" };
            for (int i = 0; i < fontNames.Length; i++)
            {
                var candidate = Path.Combine(pluginFolder, fontNames[i]);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        /// <summary>Dispose a word mesh only when this workshop owns it.</summary>
        public void ReleaseWordMesh(NeonSignMesh mesh)
        {
            if (mesh != null && mesh.Owned)
            {
                NeonMeshCache.DisposeMesh(mesh);
            }
        }

        public NeonSignMesh Mesh(string text, double capHeight, bool hang, WorldStyle style)
        {
            if (!Ready || style == WorldStyle.Off || string.IsNullOrEmpty(text))
            {
                return null;
            }

            if (_font != null)
            {
                return FontMesh(text, capHeight, hang, style, 0, int.MaxValue, true, WordLodLevel.Close);
            }

            if (style == WorldStyle.Neon && _set != null)
            {
                // The cache throws every mesh away when it is full, so no sign may keep an old one.
                if (_meshes.IsFull)
                {
                    HideAllSigns();
                }

                var missing = _set.MissingCharacters(text);
                for (var i = 0; i < missing.Length; i++)
                {
                    var length = NeonGlyphSet.CharacterLength(missing, i);
                    var symbol = missing.Substring(i, length);
                    if (_reported.Add(symbol))
                    {
                        _log.Info("Neon: no tube shape for '" + symbol + "', so it is left as a gap.");
                    }

                    i += length - 1;
                }

                return _meshes.Get(text, _set, capHeight, _settings.LineSpacing.Value, TubeRatio, hang,
                    _settings.QualityNow.GlowLayers, (float)_settings.QualityNow.HaloStrength, UseTextureHalo);
            }

            if (style == WorldStyle.Led && _set != null)
            {
                if (_meshes.IsFull)
                {
                    HideAllSigns();
                }

                var missingLed = _set.MissingCharacters(text);
                for (var i = 0; i < missingLed.Length; i++)
                {
                    var length = NeonGlyphSet.CharacterLength(missingLed, i);
                    var symbol = missingLed.Substring(i, length);
                    if (_reported.Add(symbol))
                    {
                        _log.Info("Signs: no shape for '" + symbol + "', so it is left as a gap.");
                    }

                    i += length - 1;
                }

                return _meshes.GetLed(text, _set, capHeight, _settings.LineSpacing.Value, hang);
            }

            if (_fontNeeded.Add(style))
            {
                _log.Warn("Signs: " + style + " needs the outline font; " + _fontProblem);
            }

            return null;
        }

        /// <summary>
        /// The bright layer of one phrase: the same glass, halo or dots, built for the words
        /// that are sung. It has no panel and no frame, because the base already has those.
        /// A DIY mesh is freed by <see cref="NeonMeshCache.DisposeMesh"/> when the text changes.
        /// The plan is always the full phrase; <paramref name="words"/> only leaves out the
        /// glyphs of words not sung yet, so the bright words keep the base's own layout.
        /// </summary>
        public NeonSignMesh Bright(string text, int words, double capHeight, bool hang, WorldStyle style)
        {
            if (_font != null)
            {
                return FontMesh(text, capHeight, hang, style, 0, PhrasePlan.VisibleCharsForWords(text, words),
                    false, WordLodLevel.Close);
            }

            return BrightAt(text, words, int.MaxValue, capHeight, hang, style);
        }

        /// <summary>The bright layer up to a character count, for per-letter highlight.</summary>
        public NeonSignMesh BrightChars(string text, int chars, double capHeight, bool hang, WorldStyle style)
        {
            return BrightChars(text, chars, capHeight, hang, style, WordLodLevel.Close);
        }

        public NeonSignMesh BrightChars(string text, int chars, double capHeight, bool hang, WorldStyle style,
            WordLodLevel level)
        {
            if (_font != null)
            {
                return FontMesh(text, capHeight, hang, style, 0, chars, false, level);
            }

            return BrightAt(text, int.MaxValue, chars, capHeight, hang, style);
        }

        /// <summary>
        /// 1.60.0: the bright layer for one word inside the full phrase. Only characters in
        /// [startChar, startChar + count) are drawn; the rest keep their layout positions.
        /// A curved word owns this mesh and frees it when the next word is sung.
        /// </summary>
        public NeonSignMesh BrightRange(string text, int startChar, int count, double capHeight, bool hang,
            WorldStyle style, WordLodLevel level)
        {
            if (_font != null)
            {
                var end = startChar + Math.Max(0, count);
                return FontMesh(text, capHeight, hang, style, Math.Max(0, startChar), end, false, level);
            }

            return startChar <= 0
                ? BrightAt(text, int.MaxValue, Math.Max(0, count), capHeight, hang, style)
                : null;
        }

        /// <summary>
        /// 1.156.38: flat words reuse one cached bright mesh for the same phrase range instead
        /// of building a fresh mesh for every sung word. The cache stays bounded like the base
        /// word cache; an over-limit build is owned by the caller and freed as before.
        /// </summary>
        public NeonSignMesh BrightRangeShared(string text, int startChar, int count, double capHeight, bool hang,
            WorldStyle style, WordLodLevel level)
        {
            if (_font != null)
            {
                var end = startChar + Math.Max(0, count);
                return FontMesh(text, capHeight, hang, style, Math.Max(0, startChar), end, true, level);
            }

            return BrightRange(text, startChar, count, capHeight, hang, style, level);
        }

        /// <summary>
        /// Build one word from the outline font. The base word is cached; the bright layer is
        /// not, because the caller frees it when the next word is sung.
        /// </summary>
        private NeonSignMesh FontMesh(string text, double capHeight, bool hang, WorldStyle style,
            int visibleStart, int visibleChars, bool cache, WordLodLevel level)
        {
            if (_font == null || string.IsNullOrEmpty(text) || style == WorldStyle.Off || capHeight <= 0.0)
            {
                return null;
            }

            // 1.156.10: a bright layer is never cached, so it must not build a cache key.
            // The old path concatenated and formatted the full key for every sung word.
            var key = string.Empty;
            var signStyle = _settings.SignStyleNow;
            if (SignStyles.IsSignObject(signStyle))
            {
                if (cache)
                {
                    key = FontKey(text, capHeight, hang, style, visibleStart, visibleChars, level);
                }

                return SignObjectMesh(text, capHeight, style, visibleStart, visibleChars, cache, level,
                    signStyle, key);
            }

            if (cache)
            {
                key = FontKey(text, capHeight, hang, style, visibleStart, visibleChars, level);
                NeonSignMesh hit;
                if (_fontMeshes.TryGetValue(key, out hit))
                {
                    _fontReused++;
                    return hit;
                }

                if (_fontMeshes.Count >= MaxFontEntries)
                {
                    // 1.143.0: live wall pieces now share cached meshes, so never clear the
                    // cache on overflow. Build this word without caching; the caller owns and
                    // frees it with ReleaseWordMesh.
                    cache = false;
                }
            }

            var look = _settings.LookNow;
            WordBuildResult built;
            try
            {
                built = visibleStart == 0
                    ? FontWordBuilder.BuildVisible(_font, text, visibleChars, style, capHeight,
                        _settings.LineSpacing.Value, level, look)
                    : FontWordBuilder.BuildRange(_font, text, visibleStart, visibleChars, style, capHeight,
                        _settings.LineSpacing.Value, level, look);
            }
            catch (Exception exception)
            {
                // A broken font or a bad letter never throws into the frame and never shows
                // a broken word: log one clear line per process and show nothing for it.
                if (!_fontBuildWarned)
                {
                    _fontBuildWarned = true;
                    _log.Warn("Signs: the font could not build a word: " + exception.Message +
                              "; no broken word is shown and other signs keep running.");
                }

                return null;
            }

            if (built.Mesh.Positions.Count == 0)
            {
                return null;
            }

            var name = "LiftoffLyrics." + style + (visibleChars == int.MaxValue ? ".Word" : ".Lit");
            // The font builder lays letters out with +Z toward the viewer. A world sign has
            // local +Z into the wall, so every font mesh is mirrored in Z here. The neon sign
            // also shifts so its standoffs touch the wall plane the sign root is lifted off.
            var zOffset = style == WorldStyle.Neon
                ? (float)WallFit.Standoff(WorldStyle.Neon, capHeight)
                : 0f;
            Mesh coreUnity;
            Mesh glassUnity = null;
            if (style == WorldStyle.Neon && built.GasMesh.Positions.Count > 0 &&
                built.GlassMesh.Positions.Count > 0)
            {
                coreUnity = ToOrientedMesh(built.GasMesh, name + ".Gas", zOffset);
                glassUnity = ToOrientedMesh(built.GlassMesh, name + ".Glass", zOffset);
            }
            else
            {
                coreUnity = ToOrientedMesh(built.Mesh, name, zOffset);
            }

            if (coreUnity == null)
            {
                return null;
            }

            var plateUnity = built.PlateMesh.Positions.Count > 0
                ? ToOrientedMesh(built.PlateMesh, name + ".Plate", zOffset)
                : null;
            var shadowSource = built.LetterShadowMesh != null && built.LetterShadowMesh.Positions.Count > 0
                ? built.LetterShadowMesh
                : built.ShadowMesh;
            var shadowUnity = shadowSource != null && shadowSource.Positions.Count > 0
                ? ToOrientedMesh(shadowSource, name + ".Shadow", zOffset)
                : null;
            var glowSource = built.LetterGlowMesh != null && built.LetterGlowMesh.Positions.Count > 0
                ? built.LetterGlowMesh
                : built.GlowMesh;
            var glowUnity = glowSource != null && glowSource.Positions.Count > 0
                ? ToOrientedMesh(glowSource, name + ".Glow", zOffset)
                : null;
            var sign = new NeonSignMesh
            {
                Core = coreUnity,
                Glass = glassUnity,
                Halo = glowUnity,
                Hardware = plateUnity,
                Shadow = shadowUnity,
                Width = built.Width,
                Height = built.Height,
                MinY = built.MinY,
                MaxY = built.MaxY,
                Triangles = built.Triangles + (plateUnity != null ? plateUnity.triangles.Length / 3 : 0) +
                            (shadowUnity != null ? shadowUnity.triangles.Length / 3 : 0),
                Led = style == WorldStyle.Led,
                Owned = !cache
            };
            _fontBuilt++;
            if (cache)
            {
                _fontMeshes[key] = sign;
            }

            return sign;
        }

        /// <summary>
        /// 1.157.0: build one word as a physical sign object (rooftop scaffold, channel letters,
        /// marquee can or bracket neon). The base word is cached; the bright layer asks for
        /// the lit part only and is freed by the caller like every other bright mesh.
        /// </summary>
        private NeonSignMesh SignObjectMesh(string text, double capHeight, WorldStyle style,
            int visibleStart, int visibleChars, bool cache, WordLodLevel level, SignStyle signStyle, string key)
        {
            var litOnly = !cache && visibleChars != int.MaxValue;
            if (litOnly)
            {
                cache = false;
            }
            else if (cache)
            {
                NeonSignMesh hit;
                if (_fontMeshes.TryGetValue(key, out hit))
                {
                    _fontReused++;
                    return hit;
                }

                if (_fontMeshes.Count >= MaxFontEntries)
                {
                    cache = false;
                }
            }

            // 1.158.0: the bright layer calls pass an end index (like BuildRange does), so
            // the count must be measured from visibleStart. Before this, the highlight lit
            // the wrong letters in every word after the first of a sign-object style.
            var count = visibleChars == int.MaxValue ? text.Length : visibleChars;
            if (litOnly)
            {
                count = Math.Max(0, Math.Min(text.Length - visibleStart, visibleChars - visibleStart));
            }

            SignBuildResult built;
            try
            {
                built = SignGeometry.Build(_font, text, visibleStart, count, signStyle, capHeight,
                    _settings.LineSpacing.Value, level, litOnly);
            }
            catch (Exception exception)
            {
                if (!_fontBuildWarned)
                {
                    _fontBuildWarned = true;
                    _log.Warn("Signs: the sign style could not build a word: " + exception.Message +
                              "; no broken word is shown and other signs keep running.");
                }

                return null;
            }

            if (built == null || built.Lit.Positions.Count == 0)
            {
                return null;
            }

            var name = "LiftoffLyrics." + signStyle + (litOnly ? ".Lit" : ".Word");
            // The builder puts z = 0 at the wall plane, so the sign root is lifted off the
            // wall by the same standoff the old styles use and the back stays on the wall.
            var zOffset = (float)WallFit.Standoff(style, capHeight);
            var core = ToOrientedMesh(built.Lit, name + ".Lit", zOffset);
            if (core == null)
            {
                return null;
            }

            var sign = new NeonSignMesh
            {
                Core = core,
                Glass = ToOrientedMesh(built.Glass, name + ".Glass", zOffset),
                Halo = ToOrientedMesh(built.Halo, name + ".Halo", zOffset),
                Hardware = null,
                Metal = ToOrientedMesh(built.Metal, name + ".Metal", zOffset),
                Paint = ToOrientedMesh(built.Paint, name + ".Paint", zOffset),
                Detail = ToOrientedMesh(built.Detail, name + ".Detail", zOffset),
                Shadow = ToOrientedMesh(built.Shadow, name + ".Shadow", zOffset),
                Width = built.Width,
                Height = built.Height,
                MinY = built.MinY,
                MaxY = built.MaxY,
                Triangles = built.Triangles,
                SignStyle = signStyle,
                Owned = !cache
            };
            _fontBuilt++;
            if (cache)
            {
                _fontMeshes[key] = sign;
            }

            return sign;
        }

        private string FontKey(string text, double capHeight, bool hang, WorldStyle style, int visibleStart,
            int visibleChars, WordLodLevel level)
        {
            var size = Math.Round(capHeight * 100.0) / 100.0;
            var spacing = Math.Round(_settings.LineSpacing.Value * 100.0) / 100.0;
            return (hang ? "H|" : "W|") + size.ToString("0.00") + "|" + spacing.ToString("0.00") +
                   "|" + (int)style + "|" + visibleStart + "-" + visibleChars + "|" + (int)level + "|" +
                   (style == WorldStyle.Neon ? _settings.LookNow.Key : "old") + "|" +
                   (int)_settings.SignStyleNow + "|" + text;
        }

        private void ReleaseFontMeshes()
        {
            foreach (var entry in _fontMeshes.Values)
            {
                NeonMeshCache.DisposeMesh(entry);
            }

            _fontMeshes.Clear();
        }

        /// <summary>
        /// 1.158.0: called when the sign style changes mid song. Every live sign stops
        /// drawing, cached word meshes of the other styles are destroyed, and the glyph
        /// caches are cleared, so no old-style mesh or glyph stays in memory. The shared
        /// sign textures stay in the bank: every style reuses them, and Show resets the
        /// texture slot of each material on the next word.
        /// </summary>
        public void OnSignStyleChanged()
        {
            var current = _settings != null ? _settings.SignStyleNow : SignStyle.Neon;
            HideAllSigns();
            List<string> drop = null;
            foreach (var entry in _fontMeshes)
            {
                if (entry.Value != null && entry.Value.SignStyle == current)
                {
                    continue;
                }

                if (drop == null)
                {
                    drop = new List<string>();
                }

                drop.Add(entry.Key);
                NeonMeshCache.DisposeMesh(entry.Value);
            }

            if (drop != null)
            {
                for (var i = 0; i < drop.Count; i++)
                {
                    _fontMeshes.Remove(drop[i]);
                }
            }

            _meshes.ReleaseAll();
            _meshes.Glyphs.Clear();
            SignGeometry.ClearCache();
            FontWordBuilder.ClearCache();
            _fontNeeded.Clear();
            _reported.Clear();
            _prefetch.Clear();
        }

        private NeonSignMesh BrightAt(string text, int words, int chars, double capHeight, bool hang,
            WorldStyle style)
        {
            if (!Ready || _set == null || string.IsNullOrEmpty(text) || chars <= 0 || style == WorldStyle.Off)
            {
                return null;
            }

            if (style == WorldStyle.Led)
            {
                var plan = LedBoards.Plan(_set, text, capHeight, _settings.LineSpacing.Value, true);
                var built = LedBoards.Build(plan, LedMounting.For(capHeight, hang), hang, words, chars);
                if (built.IsEmpty)
                {
                    return null;
                }

                return new NeonSignMesh
                {
                    Core = NeonMeshCache.ToMesh(built.Dots, "LiftoffLyrics.Led.Lit"),
                    Halo = null,
                    Hardware = null,
                    Width = built.Width,
                    Height = built.Height,
                    Triangles = built.Dots.TriangleCount,
                    Led = true,
                    Lit = built.Lit,
                    Owned = true,
                    CoreWords = plan.DotWord.ToArray()
                };
            }

            var mounting = NeonMounting.For(capHeight, TubeRatio, hang);
            var sign = NeonTypesetter.Plan(text, _set, capHeight, _settings.LineSpacing.Value, mounting.TubeRadius);
            var geometry = NeonSignGeometry.Build(sign, _set, _meshes.Glyphs, mounting, words, chars,
                _settings.QualityNow.GlowLayers, (float)_settings.QualityNow.HaloStrength, UseTextureHalo, false);
            if (geometry.IsEmpty)
            {
                return null;
            }

            return new NeonSignMesh
            {
                Core = NeonMeshCache.ToMesh(geometry.Tubes, "LiftoffLyrics.Neon.LitGlass"),
                Halo = NeonMeshCache.ToMesh(geometry.Halo, "LiftoffLyrics.Neon.LitHalo"),
                TextureHalo = NeonMeshCache.ToMesh(geometry.TextureHalo, "LiftoffLyrics.Neon.LitHaloTexture"),
                Glow = NeonMeshCache.ToGlow(geometry.Glow),
                GlowAlpha = geometry.GlowAlpha,
                Hardware = null,
                Width = geometry.Width,
                Height = geometry.Height,
                Triangles = geometry.TriangleCount,
                Owned = true,
                CoreWords = geometry.TubesWord,
                HaloWords = geometry.HaloWord
            };
        }

        public void Tick(double now, bool force)
        {
            // 1.156.38: the room lights belong to the level, so they are read on start and
            // after a level change, not on a timed poll during a song.
            if (force || _sceneLightDirty)
            {
                _sceneLightDirty = false;
                _light.Refresh(now, true);
            }
        }

        public NeonLight LightAt(Vector3 point, Vector3 normal)
        {
            return _light.At(point, normal);
        }

        private void HideAllSigns()
        {
            for (var i = 0; i < _signs.Count; i++)
            {
                _signs[i].Hide();
            }
        }

        /// <summary>1.161.16: true when the option is on and a real bloom pass is confirmed.</summary>
        public bool RealBloomActive
        {
            get { return _settings != null && _settings.RealBloom.Value && RealBloomProbe.Active; }
        }

        /// <summary>1.161.16: the usable game neon material when its option is on, else null.</summary>
        public Material GameNeonSource
        {
            get
            {
                return _settings != null && _settings.UseGameNeonMaterial.Value
                    ? GameNeonProbe.BestMaterial
                    : null;
            }
        }

        /// <summary>
        /// 1.161.16: run the one-time game material and bloom probes, only for switches
        /// that are on. Called on the first sign, by the report and after a switch is
        /// turned on; each probe caches its answer and does nothing on later calls, so
        /// no game frame pays for it and an off switch starts no worker and no scan.
        /// </summary>
        public void ProbeOnce()
        {
            if (_settings != null && _settings.UseGameNeonMaterial.Value)
            {
                try
                {
                    GameNeonProbe.ScanMain();
                }
                catch
                {
                    // The report line names the failure.
                }

                try
                {
                    GameNeonProbe.StartOffline();
                }
                catch
                {
                    // The report line names the failure.
                }
            }

            if (_settings != null && _settings.RealBloom.Value)
            {
                try
                {
                    RealBloomProbe.ScanMainOnce();
                }
                catch
                {
                    // The report line names the failure.
                }
            }

        }

        public string GameNeonReportLine
        {
            get
            {
                if (_settings == null || !_settings.UseGameNeonMaterial.Value)
                {
                    return "option off: not checked; keeping our own material";
                }

                var line = GameNeonProbe.Line;
                if (!GameNeonProbe.Usable)
                {
                    return line + "; keeping our own material";
                }

                return line + "; option on: using " +
                       GameNeonPlan.Clip(GameNeonProbe.BestMaterial.name, 48);
            }
        }

        public string RealBloomReportLine
        {
            get
            {
                if (_settings == null || !_settings.RealBloom.Value)
                {
                    return "option off: not checked; old look kept";
                }

                var line = RealBloomProbe.Detail;
                if (!RealBloomProbe.Active)
                {
                    return line + "; old painted halo kept";
                }

                return line + "; " + RealBloomPlan.Describe();
            }
        }

        public NeonSign Create(Transform parent, string name, bool layer = false)
        {
            EnsureHaloTexture();
            ProbeOnce();
            var sign = new NeonSign(parent, name, _shaders, _settings.SceneLightTint.Value,
                _settings.QualityNow.GlowLayers, (float)_settings.QualityNow.HaloStrength, layer,
                UseTextureHalo, _haloTexture, _font != null, _settings.LookNow,
                RealBloomActive, GameNeonSource);
            sign.Released = ForgetSign;
            _signs.Add(sign);
            return sign;
        }

        /// <summary>1.150.0: drop a disposed sign from the live list so it does not pile up.</summary>
        private void ForgetSign(NeonSign sign)
        {
            _signs.Remove(sign);
        }

        /// <summary>
        /// 1.156.38: destroy only the scene signs and their materials. Glyph, word and
        /// texture caches stay alive for the next level, and the glyphs are warmed again
        /// on the worker so the first line of the new level does not build them on a frame.
        /// </summary>
        public void ResetForSceneChange()
        {
            // Dispose removes each sign from _signs through ForgetSign, so walk backwards.
            for (var i = _signs.Count - 1; i >= 0; i--)
            {
                _signs[i].Dispose();
            }

            _signs.Clear();
            _reported.Clear();
            _prefetch.Clear();
            _sceneLightDirty = true;
            // 1.161.16: a new map has new scene materials and a new camera; check again once.
            GameNeonProbe.ResetScene();
            RealBloomProbe.Reset();
            if (!_disposed && (_font != null || _set != null))
            {
                System.Threading.Interlocked.Exchange(ref _warm, 0);
                StartWarm();
            }
        }

        public void Dispose()
        {
            _disposed = true;
            ResetForSceneChange();
            _meshes.ReleaseAll();
            _meshes.Glyphs.Clear();
            ReleaseFontMeshes();
            HaloTextures.Release();
            BrushedTextures.Release();
            _haloTexture = null;
            SignTextureBank.Release();
            SignGeometry.ClearCache();
            FontWordBuilder.ClearCache();
            _font = null;
        }
    }
}
