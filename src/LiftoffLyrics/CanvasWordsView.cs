using System;
using LiftoffLyrics.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiftoffLyrics
{
    /// <summary>
    /// The in-game words when the Canvas path passed the load self-test. One world-space
    /// Canvas with Unity's built-in Text shows the current lyric line and the next two
    /// lines. It is placed in the world in front of the camera every frame; it uses no
    /// TextMeshPro mesh and no custom shader.
    /// </summary>
    internal sealed class CanvasWordsView
    {
        public const float DistanceMetres = 2.4f;
        private const float CanvasWidth = 1500f;
        private const float CanvasHeight = 480f;
        private const float CanvasScale = 0.0024f;
        private const int FontSize = 54;

        private readonly GameObject _root;
        private readonly Canvas _canvas;
        private readonly Text _text;
        private readonly WordStanza.Cache _stanza = new WordStanza.Cache();
        private string _lastText = string.Empty;
        private Color _lastColour = Color.white;
        private Vector3 _lastCamPosition;
        private Quaternion _lastCamRotation;
        private bool _hasCamPose;

        public CanvasWordsView(Transform parent)
        {
            _root = CanvasTextPath.CreateCanvas("LiftoffLyrics.CanvasWords", parent,
                CanvasWidth, CanvasHeight, CanvasScale);
            _canvas = _root.GetComponent<Canvas>();
            var font = CanvasTextPath.ResolveFont(FontSize);
            if (font == null)
            {
                UnityEngine.Object.Destroy(_root);
                throw new InvalidOperationException("no built-in font for Canvas text");
            }

            _text = CanvasTextPath.CreateText(_root, "words", font, FontSize, Color.white, TextAnchor.MiddleCenter);
            _root.SetActive(false);
        }

        public bool Showing { get; private set; }

        public string Text
        {
            get { return _text != null ? _text.text : string.Empty; }
        }

        public string ShaderName
        {
            get { return _text != null && _text.material != null && _text.material.shader != null ? _text.material.shader.name : "none"; }
        }

        public string MaterialName
        {
            get { return _text != null && _text.material != null ? _text.material.name : "none"; }
        }

        public void Update(Camera cam, LyricTrack track, int lineIndex, bool show, Color colour)
        {
            if (_root == null || _text == null || _canvas == null)
            {
                Showing = false;
                return;
            }

            if (!show || cam == null)
            {
                Hide();
                return;
            }

            // The cache builds the stanza once for this track and line; every later frame
            // returns the same string, so an unchanged word set causes zero string builds.
            var text = _stanza.Get(track, lineIndex, WordStanza.DefaultLines);
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }

            if (!string.Equals(text, _lastText, StringComparison.Ordinal))
            {
                _lastText = text;
                _text.text = text;
            }

            if (colour != _lastColour)
            {
                _lastColour = colour;
                _text.color = colour;
            }

            var transform = cam.transform;
            var position = transform.position;
            var rotation = transform.rotation;
            if (!_hasCamPose || position != _lastCamPosition || rotation != _lastCamRotation)
            {
                _lastCamPosition = position;
                _lastCamRotation = rotation;
                _hasCamPose = true;
                _root.transform.position = position + transform.forward * DistanceMetres;
                _root.transform.rotation = rotation;
            }

            if (!_root.activeSelf)
            {
                _root.SetActive(true);
            }

            if (!_canvas.enabled)
            {
                _canvas.enabled = true;
            }

            if (!_text.enabled)
            {
                _text.enabled = true;
            }

            Showing = true;
        }

        public void Hide()
        {
            _stanza.Reset();
            Showing = false;
            if (_root != null && _root.activeSelf)
            {
                _root.SetActive(false);
            }
        }

        public void Destroy()
        {
            Showing = false;
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
            }
        }
    }
}
