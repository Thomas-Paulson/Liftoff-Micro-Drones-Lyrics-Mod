using System.Text;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// The on-screen lyric line in front of the eye. 1.156.33: it shows the same current
    /// word and the same colour rules as the world text, stays inside the safe margin at
    /// every aspect ratio, and keeps clear of the centre HUD area.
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
        private bool _hintShown;
        private string _lineText = string.Empty;
        private int _builtLine = -2;
        private LyricTrack _builtTrack;
        private PhrasePlan _phrase;
        private int _litWord = -2;
        private Color _litColour = Color.white;
        private string _litText = string.Empty;
        private float _fullWidth = 0.1f;
        private int _fullRows = 1;
        private float _rowHeight = 0.05f;
        private float _width = 0.35f;
        private float _fitScale = 1f;
        private float _builtWidth = -1f;
        private float _builtRowHeight = -1f;
        private float _fitRowHeight = -1f;
        private double _fitAspect = -1.0;
        private double _fitFov = -1.0;
        private double _fitDistance = -1.0;
        private double _fitOffset = double.NaN;
        private double _fitWidth = -1.0;
        private int _fitRows = -1;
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

        /// <summary>One colour for every line, when the song has its own. Null uses the palette.</summary>
        public Color? SongColour { get; set; }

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

        public void Update(double now, LyricTrack track, int lineIndex, double songTime, Camera cam,
            bool holdFinishedLines = false)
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
                if (showHint || _hintShown)
                {
                    _hint.SetVisible(showHint);
                    if (showHint)
                    {
                        _hint.SetText(_hintText);
                        _hint.SetColor(Color.white);
                    }

                    _hintShown = showHint;
                }
            }

            var showLine = Enabled && track != null && lineIndex >= 0 && lineIndex < track.Count &&
                           (!track.IsGap(lineIndex, songTime) ||
                            LineHold.StillShowing(track, lineIndex, songTime, holdFinishedLines));
            if (!showLine)
            {
                Showing = false;
                if (_lineText.Length > 0)
                {
                    _lineText = string.Empty;
                    _builtLine = -2;
                    _phrase = null;
                    _litWord = -2;
                    _litText = string.Empty;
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

            // 1.161.50: the line box width and row height come from the on-screen distance,
            // the on-screen height and the camera. Re-read them here so a changed setting
            // re-wraps the line at once instead of keeping the values from Attach.
            var wantWidth = LineWidth(cam);
            var wantRowHeight = Mathf.Max(0.005f, _settings.OsdHeight.Value * 1.18f);
            if (_builtLine != lineIndex || !ReferenceEquals(_builtTrack, track) ||
                Mathf.Abs(_builtWidth - wantWidth) > 0.001f ||
                Mathf.Abs(_builtRowHeight - wantRowHeight) > 0.0001f)
            {
                _builtLine = lineIndex;
                _builtTrack = track;
                _width = wantWidth;
                _builtWidth = wantWidth;
                _builtRowHeight = wantRowHeight;
                _rowHeight = wantRowHeight;
                var text = BuildLine(track, lineIndex);
                if (text != _lineText)
                {
                    _lineText = text;
                    _line.SetText(text);
                    _line.SetVisible(text.Length > 0);
                }

                _fxSeconds = (float)songTime;
                _line.SetColourEffects(TextEffects, lineIndex, _fxSeconds);
                _litWord = -2;
                _litText = string.Empty;
                if (_lit != null)
                {
                    _lit.SetText(string.Empty);
                    _lit.SetVisible(false);
                }

                _fitAspect = -1.0;
                _fitRows = -1;
            }

            Showing = _lineText.Length > 0;
            if (_cam != null)
            {
                FitLine(_cam);
            }

            var normal = LineColour(lineIndex);
            UpdateBaseColour(normal);

            if (TextEffects.ColourCycle && now >= _nextFx)
            {
                _nextFx = now + 0.1;
                _fxSeconds = (float)songTime;
                _line.SetFxSeconds(_fxSeconds);
            }

            // The current word is the same word the world text lights. The recent-word
            // colour still marks the latest word when the bright layer is off.
            var word = _phrase != null ? _phrase.CurrentWordAt(songTime) : -1;
            var recentOn = _settings != null && _settings.ActiveRecent;
            if (!_settings.BrightCurrentWord.Value && !recentOn)
            {
                word = -1;
            }

            SetLitWord(word, normal, lineIndex);
        }

        private string BuildLine(LyricTrack track, int lineIndex)
        {
            var line = track.Lines[lineIndex];
            _rowHeight = Mathf.Max(0.005f, _settings.OsdHeight.Value * 1.18f);
            var words = new System.Collections.Generic.List<WordToken>(line.Words.Length);
            for (var i = 0; i < line.Words.Length; i++)
            {
                // 1.161.50: each word needs its own place in the line, so it gets its
                // own word time and only the newest word carries the most-recent colour.
                words.Add(new WordToken(line.Words[i], line.Index, i));
            }

            var capacity = new SurfaceCapacity(_width, _rowHeight * 8f, _rowHeight, 8);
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
            _litWord = -2;
            _litText = string.Empty;

            var normal = LineColour(lineIndex);
            normal.a = BaseAlpha;
            _lineColour = normal;
            _line.SetColor(normal);
            SyncGlow(text, normal);
            return text;
        }

        private Color LineColour(int lineIndex)
        {
            var palette = _settings.ActivePaletteColors;
            var colour = SongColour.HasValue
                ? SongColour.Value
                : EmphasisPalette.Pick(palette, lineIndex,
                    _settings != null && _settings.ActiveEmphasis,
                    _settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold);
            colour.a = 1f;
            return colour;
        }

        private float BaseAlpha
        {
            get
            {
                var bright = _settings == null || _settings.BrightCurrentWord.Value;
                return bright ? WordHighlight.PaintedAlpha(0f, _settings.DimLevel) : 1f;
            }
        }

        private void UpdateBaseColour(Color normal)
        {
            normal.a = BaseAlpha;
            if (Mathf.Abs(_lineColour.r - normal.r) < 0.001f &&
                Mathf.Abs(_lineColour.g - normal.g) < 0.001f &&
                Mathf.Abs(_lineColour.b - normal.b) < 0.001f &&
                Mathf.Abs(_lineColour.a - normal.a) < 0.001f)
            {
                return;
            }

            _lineColour = normal;
            if (_line != null)
            {
                _line.SetColor(normal);
            }

            SyncGlow(_lineText, normal);
        }

        /// <summary>Show only one word on the bright layer, in the same colour rules as the world.</summary>
        private void SetLitWord(int word, Color normal, int lineIndex)
        {
            if (_lit == null)
            {
                return;
            }

            if (_phrase == null || word < 0 || word >= _phrase.TotalWords)
            {
                if (_litWord != -2 || _litText.Length > 0)
                {
                    _litWord = -2;
                    _litText = string.Empty;
                    _lit.SetText(string.Empty);
                    _lit.SetVisible(false);
                }

                return;
            }

            var colour = normal;
            var emphasised = false;
            if (_settings != null && _settings.ActiveEmphasis && _phrase.Marks != null &&
                word < _phrase.Marks.Length && _phrase.Marks[word].IsEmphasised)
            {
                var accentHex = _settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold;
                colour = Settings.ParseColour(PaletteCheck.ResolveEmphasisColour(
                    _phrase.Marks[word].ColourHex, accentHex)) ?? normal;
                emphasised = true;
            }

            // 1.161.16: an emphasised word keeps the emphasis colour; the most-recent
            // colour never takes it over on the on-screen line either.
            if (!emphasised && _settings != null && _settings.ActiveRecent)
            {
                var recentHex = _settings != null
                    ? _settings.RecentColourHexNow
                    : PaletteCheck.MostRecentColour;
                colour = Settings.ParseColour(recentHex) ?? colour;
            }

            colour.a = 1f;
            if (word != _litWord)
            {
                _litWord = word;
                _litText = BuildLitText(word);
                _lit.SetText(_litText);
                _lit.SetLocalPosition(Vector3.zero);
                _lit.SetVisible(_litText.Length > 0);
            }

            if (Mathf.Abs(_litColour.r - colour.r) > 0.001f ||
                Mathf.Abs(_litColour.g - colour.g) > 0.001f ||
                Mathf.Abs(_litColour.b - colour.b) > 0.001f)
            {
                _litColour = colour;
                _lit.SetColor(colour);
            }
        }

        private string BuildLitText(int word)
        {
            var full = _phrase.TextAt(_phrase.TotalWords);
            if (string.IsNullOrEmpty(full))
            {
                return string.Empty;
            }

            int start, length;
            _phrase.WordCharRange(word, out start, out length);
            _builder.Length = 0;
            var tmp = _lit.IsTmp;
            for (var i = 0; i < full.Length; i++)
            {
                var c = full[i];
                if (c == '\n')
                {
                    _builder.Append('\n');
                    continue;
                }

                var lit = i >= start && i < start + length;
                if (lit)
                {
                    _builder.Append(c);
                }
                else if (tmp)
                {
                    _builder.Append("<alpha=#00>");
                    _builder.Append(c);
                    _builder.Append("<alpha=#FF>");
                }
                else
                {
                    _builder.Append(' ');
                }
            }

            return _builder.ToString();
        }

        /// <summary>1.161.50: the on-screen line box width at the current distance and camera.</summary>
        private float LineWidth(Camera cam)
        {
            var distance = Mathf.Max(0.15f, _settings.OsdDistance.Value);
            var fov = cam != null && cam.fieldOfView > 1f ? cam.fieldOfView : 60f;
            var aspect = cam != null && cam.aspect > 0.01f ? cam.aspect : 16f / 9f;
            var halfHeight = distance * Mathf.Tan(fov * Mathf.Deg2Rad * 0.5f);
            var safeWidth = 2f * halfHeight * aspect * (1f - 2f * (float)OsdLayout.SafeMarginX);
            return Mathf.Max(0.15f, Mathf.Min(distance * 0.75f, safeWidth));
        }

        private void FitLine(Camera cam)
        {
            if (cam == null || _root == null)
            {
                return;
            }

            var distance = Mathf.Max(0.15f, _settings.OsdDistance.Value);
            var fov = cam.fieldOfView > 1f ? cam.fieldOfView : 60f;
            var aspect = cam.aspect > 0.01f ? cam.aspect : 16f / 9f;
            var offset = _settings.OsdOffsetY.Value;
            if (Mathf.Abs((float)(_fitAspect - aspect)) < 0.001f &&
                Mathf.Abs((float)(_fitFov - fov)) < 0.001f &&
                Mathf.Abs((float)(_fitDistance - distance)) < 0.001f &&
                Mathf.Abs((float)(_fitOffset - offset)) < 0.001f &&
                Mathf.Abs((float)(_fitWidth - _fullWidth)) < 0.001f &&
                Mathf.Abs(_fitRowHeight - _rowHeight) < 0.0001f &&
                _fitRows == _fullRows)
            {
                return;
            }

            _fitAspect = aspect;
            _fitFov = fov;
            _fitDistance = distance;
            _fitOffset = offset;
            _fitWidth = _fullWidth;
            _fitRowHeight = _rowHeight;
            _fitRows = _fullRows;

            var halfHeight = distance * Mathf.Tan(fov * Mathf.Deg2Rad * 0.5f);
            var halfWidth = halfHeight * aspect;
            var preferred = 0.5f + offset / (2f * halfHeight);
            var fit = OsdLayout.Fit(_fullWidth, _rowHeight * _fullRows, distance, fov, aspect, preferred);
            _fitScale = (float)fit.Scale;
            _root.transform.localPosition = new Vector3(
                ((float)fit.CentreX - 0.5f) * 2f * halfWidth,
                ((float)fit.CentreY - 0.5f) * 2f * halfHeight,
                distance);
            ApplyScale();
        }

        private void ApplyScale()
        {
            var scale = Mathf.Max(0.000001f, _rig.OsdScale * _fitScale);
            if (_line != null)
            {
                _line.SetScale(scale);
            }

            if (_lit != null)
            {
                _lit.SetScale(scale);
            }

            if (_hint != null)
            {
                _hint.SetScale(scale * 0.55f);
                _hint.SetLocalPosition(new Vector3(0f, -0.045f * _fitScale, 0.001f));
            }

            SyncGlow(_lineText, _lineColour);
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
            _litWord = -2;
            _litText = string.Empty;
            _builtLine = -2;
            _builtTrack = null;
            _hintShown = false;
            _fitScale = 1f;
            _fitAspect = -1.0;
            _fitRows = -1;
            Showing = false;

            if (cam == null)
            {
                return;
            }

            _width = LineWidth(cam);
            _builtWidth = -1f;
            _builtRowHeight = -1f;
            _fitRowHeight = -1f;

            _root = new GameObject("LiftoffLyrics.Osd");
            _root.transform.SetParent(cam.transform, false);
            _root.transform.localPosition = new Vector3(0f, _settings.OsdOffsetY.Value,
                Mathf.Max(0.15f, _settings.OsdDistance.Value));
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

        private void SyncGlow(string text, Color lineColour)
        {
            if (_glow == null)
            {
                return;
            }

            var scale = Mathf.Max(0.000001f, _rig.OsdScale * _fitScale);
            _glow.Sync(text, lineColour, scale, Vector3.zero, lineColour.a,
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
            _lineText = string.Empty;
            _builtLine = -2;
            _builtTrack = null;
            _phrase = null;
            _litWord = -2;
            _litText = string.Empty;
        }
    }
}
