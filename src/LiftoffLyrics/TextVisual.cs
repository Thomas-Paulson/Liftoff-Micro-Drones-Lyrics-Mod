using System;
using LiftoffLyrics.Core;
using UnityEngine;
#if !NO_TMP
using TMPro;
#endif

namespace LiftoffLyrics
{
    /// <summary>
    /// One text mesh in the world. Uses TextMeshPro when the game ships it, and falls back
    /// to a plain Unity TextMesh when TMP cannot make a font asset at runtime.
    /// The object is never parented to the camera, so words stay where they were painted.
    /// </summary>
    internal sealed class TextVisual
    {
        public const float TmpFontSize = 36f;
        public const float LegacyFontSize = 48f;

        private readonly GameObject _go;
        private readonly Transform _transform;
        private readonly Renderer _renderer;
        private readonly bool _isTmp;

#if !NO_TMP
        private readonly TMP_Text _tmp;
#endif

        private readonly TextMesh _mesh;
        private Color _colour = Color.white;
        private TextFxSettings _fx;
        private int _fxLine;
        private float _fxSeconds;
        private bool _rebuild = true;
        private MaterialPropertyBlock _glowBlock;
        private float _glyphScale = 1f;

        private TextVisual(GameObject go, Renderer renderer, bool isTmp, TextMesh mesh)
        {
            _go = go;
            _transform = go.transform;
            _renderer = renderer;
            _isTmp = isTmp;
            _mesh = mesh;
        }

#if !NO_TMP
        /// <summary>
        /// The TextMeshPro path. <c>_tmp</c> must be kept here: it used to be dropped, so every
        /// SetText on a TMP object threw, the words died and the mod fell back to neon letters
        /// for no reason the game could explain.
        /// </summary>
        private TextVisual(GameObject go, Renderer renderer, TMP_Text tmp) : this(go, renderer, true, null)
        {
            _tmp = tmp;
        }
#endif

#if !NO_TMP
        public static TextVisual CreateTmp(string name, Transform parent, TMP_FontAsset font, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = font;
            tmp.fontSize = TmpFontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.richText = true;
            tmp.enableAutoSizing = false;
            tmp.enableKerning = true;
            if (material != null)
            {
                tmp.fontSharedMaterial = material;
            }

            tmp.color = Color.white;
            tmp.text = string.Empty;
            tmp.ForceMeshUpdate(true, true);
            return new TextVisual(go, tmp.renderer, tmp);
        }
#endif

        public static TextVisual CreateLegacy(string name, Transform parent, Font font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = font;
            mesh.fontSize = (int)LegacyFontSize;
            mesh.characterSize = 1f;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = Color.white;
            mesh.richText = false;
            mesh.text = string.Empty;
            var renderer = go.GetComponent<Renderer>();
            return new TextVisual(go, renderer, false, mesh);
        }

        public GameObject GameObject
        {
            get { return _go; }
        }

        public Renderer Renderer
        {
            get { return _renderer; }
        }

        public bool IsTmp
        {
            get { return _isTmp; }
        }

        public string Text { get; private set; } = string.Empty;

        /// <summary>
        /// True only when this object can really draw: active object, enabled renderer, a
        /// real supported material shader, and a font behind the mesh. The load self-test
        /// uses this so a broken TMP/shader cannot report selftest: drawn: mesh and leave
        /// the Canvas fallback unused.
        /// </summary>
        public bool IsDrawable
        {
            get
            {
                if (_go == null || !_go.activeInHierarchy || _renderer == null || !_renderer.enabled)
                {
                    return false;
                }

                var material = Material;
                if (material == null || material.shader == null || !material.shader.isSupported)
                {
                    return false;
                }

                if (string.Equals(material.shader.name, "Hidden/InternalErrorShader", StringComparison.Ordinal))
                {
                    return false;
                }

#if !NO_TMP
                if (_isTmp)
                {
                    return _tmp != null && _tmp.font != null;
                }
#endif
                return _mesh != null && _mesh.font != null;
            }
        }

        public string MaterialName
        {
            get
            {
                var material = Material;
                return material != null ? material.name : "none";
            }
        }

        public string ShaderName
        {
            get
            {
                var material = Material;
                return material != null && material.shader != null ? material.shader.name : "none";
            }
        }

        public Material Material
        {
            get
            {
#if !NO_TMP
                if (_isTmp && _tmp != null && _tmp.fontSharedMaterial != null)
                {
                    return _tmp.fontSharedMaterial;
                }
#endif
                return _renderer != null ? _renderer.sharedMaterial : null;
            }
        }

        /// <summary>
        /// Point this text at a new shared material. The custom shader switch uses it; the
        /// meshes, positions and colours stay as they are.
        /// </summary>
        public void SetMaterial(Material material)
        {
#if !NO_TMP
            if (_isTmp && _tmp != null && material != null)
            {
                _tmp.fontSharedMaterial = material;
                RefreshGlowTint();
            }
#endif
        }

        public void SetText(string text)
        {
            var value = text ?? string.Empty;
            if (string.Equals(Text, value, StringComparison.Ordinal))
            {
                // Same word set: no mesh rebuild and no new string work.
                return;
            }

            Text = value;
#if !NO_TMP
            if (_isTmp)
            {
                _tmp.text = value;
                _rebuild = true;
                ApplyColour();
                if (Mathf.Abs(_glyphScale - 1f) > 0.0001f)
                {
                    ApplyGlyphScale();
                }

                return;
            }
#endif
            _mesh.text = value;
        }

        public void SetColor(Color colour)
        {
            _colour = colour;
            ApplyColour();
            SetGlowTint(colour);
        }

        /// <summary>
        /// The glow takes the line's colour, as the reference does, without cloning a material
        /// for every sign: a property block overrides the shared material's glow colour.
        /// </summary>
        /// <summary>Re-apply the glow colour after the setting changes.</summary>
        public void RefreshGlowTint()
        {
            SetGlowTint(_colour);
        }

        private void SetGlowTint(Color colour)
        {
#if !NO_TMP
            if (!_isTmp || _renderer == null)
            {
                return;
            }

            var material = Material;
            if (material == null || !material.HasProperty("_GlowColor"))
            {
                return;
            }

            if (_glowBlock == null)
            {
                _glowBlock = new MaterialPropertyBlock();
            }

            _renderer.GetPropertyBlock(_glowBlock);
            if (!material.IsKeywordEnabled("GLOW_ON"))
            {
                // A property block outlives a material swap. Clear the override when the glow
                // is off, or the custom shader would keep the last line's glow colour.
                _glowBlock.SetColor("_GlowColor", new Color(0f, 0f, 0f, 0f));
                _renderer.SetPropertyBlock(_glowBlock);
                return;
            }

            // The custom shader computes the reference gain itself, so its glow tint is
            // the line colour alpha. The game's TMP glow shader needs the reference's
            // peak alpha in _GlowColor instead.
            var custom = material.HasProperty("_UseCustom") && material.GetFloat("_UseCustom") > 0.5f;
            colour.a = Mathf.Clamp01(colour.a) * (custom ? 1f : (float)TextGlowPlan.Alpha);
            _glowBlock.SetColor("_GlowColor", colour);
            _renderer.SetPropertyBlock(_glowBlock);
#endif
        }

        /// <summary>
        /// Turn the optional top-down gradient, per-letter hue offset and colour cycle on for
        /// this object. The bright highlight layer never calls this, so it stays one colour.
        /// </summary>
        public void SetColourEffects(TextFxSettings effects, int line, float seconds)
        {
            _fx = effects;
            _fxLine = line;
            _fxSeconds = seconds;
            ApplyColour();
        }

        /// <summary>Move the slow cycle on, without rebuilding the text.</summary>
        public void SetFxSeconds(float seconds)
        {
            _fxSeconds = seconds;
            if (_fx.ColourCycle)
            {
                ApplyColour();
            }
        }

        private bool HasFx
        {
            get { return _isTmp && _fx.Any; }
        }

        private void ApplyColour()
        {
            if (!_isTmp)
            {
                _mesh.color = _colour;
                return;
            }

#if !NO_TMP
            if (!HasFx)
            {
                _tmp.color = _colour;
                return;
            }

            _tmp.color = Color.white;
            if (_rebuild || _tmp.textInfo == null)
            {
                // Only a new string needs a mesh build. A fade changes colours only, so it
                // writes the vertex colours without rebuilding the text every frame.
                _tmp.ForceMeshUpdate();
                _rebuild = false;
            }

            if (Mathf.Abs(_glyphScale - 1f) > 0.0001f)
            {
                ApplyGlyphScale();
            }

            var info = _tmp.textInfo;
            if (info == null || info.meshInfo == null)
            {
                return;
            }

            var baseColour = new Rgb(_colour.r, _colour.g, _colour.b);
            for (var c = 0; c < info.characterCount; c++)
            {
                var character = info.characterInfo[c];
                if (!character.isVisible)
                {
                    continue;
                }

                var mesh = info.meshInfo[character.materialReferenceIndex];
                if (mesh.colors32 == null)
                {
                    continue;
                }

                var first = character.vertexIndex;
                var low = float.MaxValue;
                var high = float.MinValue;
                for (var v = 0; v < 4; v++)
                {
                    var y = mesh.vertices[first + v].y;
                    if (y < low) low = y;
                    if (y > high) high = y;
                }

                var span = Math.Max(0.0001f, high - low);
                for (var v = 0; v < 4; v++)
                {
                    var vertical = (mesh.vertices[first + v].y - low) / span;
                    var tint = TextFx.At(baseColour, vertical,
                        c + _fxLine * TextFx.LinePhaseLetters, _fxSeconds, _fx);
                    var colour = new Color((float)tint.R, (float)tint.G, (float)tint.B, _colour.a);
                    mesh.colors32[first + v] = colour;
                }
            }

            _tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
#endif
        }

        /// <summary>
        /// Grow every glyph about its own middle. The glow stack uses this: the letters stay
        /// in their rows and keep their spacing, while each copy reaches a little further out.
        /// </summary>
        public void SetGlyphScale(float scale)
        {
            _glyphScale = Mathf.Clamp(scale, 1f, 6f);
            ApplyGlyphScale();
        }

#if !NO_TMP
        private void ApplyGlyphScale()
        {
            if (!_isTmp || _tmp == null)
            {
                return;
            }

            _tmp.ForceMeshUpdate();
            var info = _tmp.textInfo;
            if (info == null || info.meshInfo == null)
            {
                return;
            }

            for (var c = 0; c < info.characterCount; c++)
            {
                var character = info.characterInfo[c];
                if (!character.isVisible)
                {
                    continue;
                }

                var mesh = info.meshInfo[character.materialReferenceIndex];
                if (mesh.vertices == null)
                {
                    continue;
                }

                var first = character.vertexIndex;
                if (first < 0 || first + 3 >= mesh.vertices.Length)
                {
                    continue;
                }

                var centre = (mesh.vertices[first] + mesh.vertices[first + 1] +
                              mesh.vertices[first + 2] + mesh.vertices[first + 3]) * 0.25f;
                for (var v = 0; v < 4; v++)
                {
                    var point = mesh.vertices[first + v];
                    mesh.vertices[first + v] = centre + (point - centre) * _glyphScale;
                }
            }

            _tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }
#endif

        /// <summary>Draw this text before or after another transparent layer.</summary>
        public void SetSortingOrder(int order)
        {
            if (_renderer != null)
            {
                _renderer.sortingOrder = order;
            }
        }

        public void SetScale(float uniform)
        {
            _transform.localScale = new Vector3(uniform, uniform, uniform);
        }

        public void SetLocalPosition(Vector3 position)
        {
            _transform.localPosition = position;
        }

        public void SetVisible(bool visible)
        {
            if (_renderer != null)
            {
                _renderer.enabled = visible;
            }
        }

        /// <summary>Width of a word in unscaled text units.</summary>
        public float MeasureWidthUnits(string text)
        {
#if !NO_TMP
            if (_isTmp)
            {
                return TmpPreferred(text).x;
            }
#endif
            if (_mesh == null)
            {
                return 0f;
            }

            _mesh.text = text;
            return _renderer != null ? _renderer.bounds.size.x : 0f;
        }

        public float MeasureHeightUnits(string text)
        {
#if !NO_TMP
            if (_isTmp)
            {
                return TmpPreferred(text).y;
            }
#endif
            if (_mesh == null)
            {
                return 1f;
            }

            _mesh.text = text;
            return _renderer != null ? _renderer.bounds.size.y : 1f;
        }

#if !NO_TMP
        /// <summary>
        /// The game's own TMP font can be present and still fail to measure: GetPreferredValues
        /// throws a null reference inside TMP. That is caught here, said once, and the rig is
        /// told, so the words move to the neon letters instead of dying.
        /// </summary>
        private Vector2 TmpPreferred(string text)
        {
            if (Broken)
            {
                return new Vector2(1f, 1f);
            }

            if (_tmp != null)
            {
                try
                {
                    _tmp.ForceMeshUpdate();
                    var size = _tmp.GetPreferredValues(text);
                    if (size.y > 0.0001f)
                    {
                        return size;
                    }
                }
                catch (Exception)
                {
                    // Fall through to the broken mark.
                }
            }

            Broken = true;

            return new Vector2(1f, 1f);
        }
#endif

        /// <summary>True when this text library could not measure a word.</summary>
        public bool Broken { get; private set; }

        public void Destroy()
        {
            if (_go != null)
            {
                UnityEngine.Object.Destroy(_go);
            }
        }
    }
}
