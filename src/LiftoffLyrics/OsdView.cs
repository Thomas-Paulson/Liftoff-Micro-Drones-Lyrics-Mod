using System.Text;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// The fallback mode: the same words, plain, in front of the eye like an OSD.
    /// Also shows the timing shift for a moment after a nudge, and nothing else.
    /// </summary>
    internal sealed class OsdView
    {
        private readonly Settings _settings;
        private readonly TextRig _rig;
        private GameObject _root;

        /// <summary>The parent object of the on-screen words, for the cost report.</summary>
        public GameObject Root
        {
            get { return _root; }
        }
        private TextVisual _line;
        private TextVisual _lit;
        private TextVisual _hint;
        private TextGlowStack _glow;
        private Color _lineColour = Color.white;
        private Camera _cam;
        private string _hintText = string.Empty;
        private double _hintUntil;
        private string _lineText = string.Empty;
        private int _builtLine = -2;
        private LyricTrack _builtTrack;
        private PhrasePlan _phrase;
        private int _litWords = -1;
        private float _fullWidth = 0.1f;
        private int _fullRows = 1;
        private float _rowHeight = 0.05f;
        private float _width = 0.35f;
        private float _fxSeconds;
        private double _nextFx;
        private readonly StringBuilder _builder = new StringBuilder(128);

        public OsdView(Settings settings, TextRig rig)
        {
            _settings = settings;
            _rig = rig;
        }

        public bool Enabled { get; set; }

        /// <summary>True while one lyric line is really drawn on screen.</summary>
        public bool Showing { get; private set; }

        public string ShaderName
        {
            get { return _line != null ? _line.ShaderName : "none"; }
        }

        public string MaterialName
        {
            get { return _line != null ? _line.MaterialName : "none"; }
        }

        public void SetHint(string text, double until)
        {
            _hintText = text ?? string.Empty;
            _hintUntil = until;
        }

        public void Update(double now, LyricTrack track, int lineIndex, double songTime, Camera cam)
        {
            if (cam != _cam)
            {
                Attach(cam);
            }

            if (_root == null || _line == null)
            {
                Showing = false;
                return;
            }

            var showHint = now < _hintUntil && _hintText.Length > 0;
            if (_hint != null)
            {
                _hint.SetVisible(showHint);
                if (showHint)
                {
                    _hint.SetText(_hintText);
                }
            }

            var showLine = Enabled && track != null && lineIndex >= 0 && lineIndex < track.Count &&
                           !track.IsGap(lineIndex, songTime);
            if (!showLine)
            {
                Showing = false;
                if (_lineText.Length > 0)
                {
                    _lineText = string.Empty;
                    _builtLine = -2;
                    _phrase = null;
                    _litWords = -1;
                    _line.SetText(string.Empty);
                    _line.SetVisible(false);
                    if (_glow != null) { _glow.Hide(); }
                    if (_lit != null)
                    {
                        _lit.SetText(string.Empty);
                        _lit.SetVisible(false);
                    }
                }

                return;
            }

            // Rebuild only when the line changes: no work per frame.
            if (_builtLine != lineIndex || !ReferenceEquals(_builtTrack, track))
            {
                _builtLine = lineIndex;
                _builtTrack = track;
                var text = BuildLine(track, lineIndex);
                if (text != _lineText)
                {
                    _lineText = text;
                    _line.SetText(text);
                    _line.SetVisible(text.Length > 0);
                }

                _fxSeconds = (float)songTime;
                _line.SetColourEffects(TextEffects, lineIndex, _fxSeconds);
                SetLit(0);
            }

            Showing = _lineText.Length > 0;

            if (TextEffects.ColourCycle && now >= _nextFx)
            {
                _nextFx = now + 0.1;
                _fxSeconds = (float)songTime;
                _line.SetFxSeconds(_fxSeconds);
            }

            // One extra object for the sung words, rebuilt only when a word is fully lit.
            SetLit(_phrase != null ? _phrase.FullyLitWordCount(songTime) : 0);
        }

        private string BuildLine(LyricTrack track, int lineIndex)
        {
            var line = track.Lines[lineIndex];
            _rowHeight = Mathf.Max(0.005f, _settings.OsdHeight.Value * 1.18f);
            var words = new System.Collections.Generic.List<WordToken>(line.Words.Length);
            for (var i = 0; i < line.Words.Length; i++)
            {
                words.Add(new WordToken(line.Words[i], line.Index));
            }

            var capacity = new SurfaceCapacity(_width, _rowHeight * 4f, _rowHeight, 4);
            var page = SurfaceFitter.Fit(words, 0, capacity, _rig.OsdMeasure);
            if (page.Rows.Count == 0)
            {
                _phrase = null;
                _fullWidth = 0.1f;
                _fullRows = 1;
                if (_glow != null) { _glow.Hide(); }
                return string.Empty;
            }

            _builder.Length = 0;
            for (var r = 0; r < page.Rows.Count; r++)
            {
                if (r > 0)
                {
                    _builder.Append('\n');
                }

                _builder.Append(page.Rows[r]);
            }

            var text = _builder.ToString();
            var rules = new CueRules
            {
                MaxWords = 1,
                MaxChars = Mathf.Max(1, _settings.CueChars.Value)
            };
            _phrase = PhrasePlan.Build(words, page, track, rules);
            _fullWidth = Mathf.Max(0.05f, (float)PhrasePlan.WidthOf(text, _rig.OsdMeasure));
            _fullRows = Mathf.Max(1, page.Rows.Count);
            _litWords = -1;

            var dim = Color.white;
            dim.a = WordHighlight.PaintedAlpha(0f, _settings.DimLevel);
            _lineColour = dim;
            _line.SetColor(dim);
            SyncGlow(text, dim);
            return text;
        }

        /// <summary>
        /// Show the first <paramref name="words"/> words on a second text object, centred
        /// over the dim line. The object is rebuilt only when a word is fully lit.
        /// </summary>
        private void SetLit(int words)
        {
            if (_lit == null)
            {
                return;
            }

            if (_phrase == null)
            {
                _lit.SetVisible(false);
                _litWords = -1;
                return;
            }

            words = words < 0 ? 0 : (words > _phrase.TotalWords ? _phrase.TotalWords : words);
            if (words == _litWords)
            {
                return;
            }

            _litWords = words;
            if (words <= 0)
            {
                _lit.SetText(string.Empty);
                _lit.SetVisible(false);
                return;
            }

            // TMP keeps the full line and makes unsung words transparent; the legacy mesh
            // uses spaces. Either way the line keeps its rows and widths.
            var text = _lit.IsTmp ? _phrase.BrightMarkup(words) : _phrase.MaskAt(words);
            _lit.SetText(text);
            _lit.SetColor(Color.white);
            // Keep the bright copy exactly on the dim base. A Z offset changed its
            // perspective scale and made every letter show a ghost copy behind it.
            _lit.SetLocalPosition(Vector3.zero);
            _lit.SetVisible(true);
        }

        private void Attach(Camera cam)
        {
            _cam = cam;
            ReleaseVisuals();
            if (_root != null)
            {
                Object.Destroy(_root);
                _root = null;
            }

            _lineColour = Color.white;
            _lineText = string.Empty;
            _phrase = null;
            _litWords = -1;
            _builtLine = -2;
            _builtTrack = null;
            Showing = false;

            if (cam == null)
            {
                return;
            }

            _width = Mathf.Max(0.15f, _settings.OsdDistance.Value * 0.75f);

            _root = new GameObject("LiftoffLyrics.Osd");
            _root.transform.SetParent(cam.transform, false);
            _root.transform.localPosition = new Vector3(0f, _settings.OsdOffsetY.Value, _settings.OsdDistance.Value);
            _root.transform.localRotation = Quaternion.identity;

            _line = _rig.Create("line", _root.transform);
            _glow = new TextGlowStack(_rig, _root.transform, "line-glow");
            _line.SetScale(_rig.OsdScale);
            _line.SetLocalPosition(Vector3.zero);
            _line.SetVisible(false);

            _lit = _rig.CreateBright("lit", _root.transform);
            if (_lit.Renderer != null)
            {
                _lit.Renderer.sortingOrder = 1;
            }

            _lit.SetScale(_rig.OsdScale);
            _lit.SetLocalPosition(Vector3.zero);
            _lit.SetVisible(false);

            _hint = _rig.Create("hint", _root.transform);
            _hint.SetScale(_rig.OsdScale * 0.55f);
            _hint.SetLocalPosition(new Vector3(0f, -0.045f, 0.001f));
            _hint.SetVisible(false);
        }

        private TextFxSettings TextEffects
        {
            get
            {
                var effects = new TextFxSettings();
                if (_settings != null)
                {
                    effects.TopDown = _settings.GradientTopDown.Value;
                    effects.LetterOffset = _settings.LetterColourOffset.Value;
                    effects.ColourCycle = _settings.ColourCycle.Value;
                }

                return effects;
            }
        }

        /// <summary>Apply a menu change to the line that is up.</summary>
        public void RefreshTextLook()
        {
            if (_line != null && _builtLine >= 0)
            {
                _line.SetColourEffects(TextEffects, _builtLine, _fxSeconds);
                _line.RefreshGlowTint();
                SyncGlow(_lineText, _lineColour);
            }
        }

        private void SyncGlow(string text, Color dimColour)
        {
            if (_glow == null)
            {
                return;
            }

            _glow.Sync(text, dimColour, _rig.OsdScale, Vector3.zero, dimColour.a,
                _line != null && _line.GameObject != null && text.Length > 0);
        }

        private void ReleaseVisuals()
        {
            if (_glow != null)
            {
                _glow.Release();
                _glow = null;
            }

            if (_line != null)
            {
                _rig.Release(_line);
                _line = null;
            }

            if (_lit != null)
            {
                _rig.Release(_lit);
                _lit = null;
            }

            if (_hint != null)
            {
                _rig.Release(_hint);
                _hint = null;
            }
        }

        public void Destroy()
        {
            ReleaseVisuals();
            if (_root != null)
            {
                Object.Destroy(_root);
                _root = null;
            }

            _cam = null;
            Showing = false;
        }
    }
}
