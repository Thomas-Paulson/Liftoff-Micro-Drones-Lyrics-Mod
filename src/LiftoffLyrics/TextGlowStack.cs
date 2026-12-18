using System.Collections.Generic;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// The built-in outer halo: eight TMP text copies, each grown about every glyph and
    /// faded by the reference curve. The base text is not part of this stack. Nothing is
    /// loaded and no texture is made, so a game without the optional bundle gets the same
    /// eight-layer falloff from TextMeshPro alone.
    /// </summary>
    internal sealed class TextGlowStack
    {
        private readonly TextRig _rig;
        private readonly Transform _parent;
        private readonly string _name;
        private readonly List<TextVisual> _layers = new List<TextVisual>(TextHaloPlan.Layers);
        private GlowLayer[] _plan;
        private bool _built;
        private bool _attempted;
        private string _text = string.Empty;
        private Color _colour = Color.white;
        private Vector3 _local;
        private float _scale = 1f;
        private float _alpha;
        private bool _wanted;

        public TextGlowStack(TextRig rig, Transform parent, string name)
        {
            _rig = rig;
            _parent = parent;
            _name = name;
        }

        public bool IsVisible
        {
            get { return _wanted; }
        }

        /// <summary>Set the halo for one base text object.</summary>
        public void Sync(string text, Color colour, float scale, Vector3 local, float alpha, bool visible)
        {
            _text = text ?? string.Empty;
            _colour = colour;
            _scale = scale > 0.0001f ? scale : 0.0001f;
            _local = local;
            _alpha = Mathf.Clamp01(alpha);
            _wanted = visible;

            if (!_wanted || _text.Length == 0 || !_rig.BuiltInGlowActive)
            {
                HideLayers();
                return;
            }

            EnsureBuilt();
            if (!_built)
            {
                return;
            }

            for (var i = 0; i < _layers.Count; i++)
            {
                var layer = _layers[i];
                if (layer == null)
                {
                    continue;
                }

                if (layer.Text != _text)
                {
                    layer.SetText(_text);
                }

                var colourAtLayer = _colour;
                colourAtLayer.a = Mathf.Clamp01(_colour.a * (float)_plan[i].Alpha);
                layer.SetColor(colourAtLayer);
                layer.SetScale(_scale);
                layer.SetLocalPosition(_local + new Vector3(0f, 0f, 0.003f));
                layer.SetVisible(colourAtLayer.a > 0.004f);
            }

        }

        /// <summary>Re-read the live shader path after the menu changes it.</summary>
        public void Refresh()
        {
            if (!_built)
            {
                _attempted = false;
            }

            Sync(_text, _colour, _scale, _local, _alpha, _wanted);
        }

        /// <summary>The owner says this halo must stay off until it calls Sync again.</summary>
        public void Hide()
        {
            _wanted = false;
            HideLayers();
        }

        /// <summary>Let the rig forget every layer before the parent object is destroyed.</summary>
        public void Release()
        {
            for (var i = 0; i < _layers.Count; i++)
            {
                if (_layers[i] != null)
                {
                    _rig.Release(_layers[i]);
                }
            }

            _layers.Clear();
            _plan = null;
            _built = false;
            _attempted = false;
        }

        private void HideLayers()
        {
            // Does not change _wanted: a shader switch may hide this stack for a moment,
            // then Refresh asks for the same words again when the built-in path returns.
            for (var i = 0; i < _layers.Count; i++)
            {
                if (_layers[i] != null)
                {
                    _layers[i].SetVisible(false);
                }
            }
        }

        private void EnsureBuilt()
        {
            if (_built || _attempted || !_rig.UsingTmp)
            {
                return;
            }

            _attempted = true;
            _plan = TextHaloPlan.Build();
            for (var i = 0; i < _plan.Length; i++)
            {
                var layer = _rig.CreateGlow(_name + "-" + i, _parent);
                if (layer == null)
                {
                    continue;
                }

                layer.SetGlyphScale((float)_plan[i].Scale);
                layer.SetSortingOrder(-1);
                layer.SetVisible(false);
                _layers.Add(layer);
            }

            _built = _layers.Count == _plan.Length;
            if (!_built)
            {
                for (var i = 0; i < _layers.Count; i++)
                {
                    if (_layers[i] != null)
                    {
                        _rig.Release(_layers[i]);
                        _layers[i].Destroy();
                    }
                }

                _layers.Clear();
            }
        }
    }
}
