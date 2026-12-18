using System;
using LiftoffLyrics.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiftoffLyrics
{
    /// <summary>
    /// The on-screen half of the one-key proof: twelve fixed words from DemoTimeline in a
    /// four-by-three grid one and a half metres ahead of the camera. It uses exactly the
    /// word path that passed the load self-test: the mesh/TMP path or the world-space Canvas
    /// path. Every call is guarded by the caller.
    /// </summary>
    internal sealed class DemoView
    {
        private const float DistanceMetres = 1.6f;
        private const float RowHeightMetres = 0.14f;
        private const int CanvasFontSize = 44;

        private readonly string _path;
        private readonly TextRig _rig;
        private GameObject _root;
        private readonly TextVisual[] _mesh = new TextVisual[DemoTimeline.WordCount];
        private readonly Text[] _canvas = new Text[DemoTimeline.WordCount];
        private readonly bool[] _shown = new bool[DemoTimeline.WordCount];
        private Canvas _canvasComponent;
        private bool _placed;

        public DemoView(TextRig rig, Transform holder, string wordPath)
        {
            _path = DrawPaths.NormalizeWordPath(wordPath);
            if (_path == DrawPaths.None)
            {
                throw new InvalidOperationException("no draw path passed the self-test");
            }

            if (_path == DrawPaths.Mesh)
            {
                _rig = rig;
                if (rig == null || rig.Unavailable)
                {
                    throw new InvalidOperationException(rig != null && !string.IsNullOrEmpty(rig.Fault)
                        ? "mesh path unavailable: " + rig.Fault
                        : "mesh path unavailable: no text library");
                }

                _root = new GameObject("LiftoffLyrics.DemoMesh");
                if (holder != null)
                {
                    _root.transform.SetParent(holder, false);
                }

                var scale = rig.ScaleForMetres(RowHeightMetres);
                for (var i = 0; i < DemoTimeline.WordCount; i++)
                {
                    var word = DemoTimeline.WordAt(i);
                    var visual = rig.Create("demo-word-" + i, _root.transform);
                    if (visual == null)
                    {
                        Destroy();
                        throw new InvalidOperationException("mesh path made no text object for word " + (i + 1));
                    }

                    visual.SetText(word.Text);
                    visual.SetColor(Color.white);
                    visual.SetScale(scale);
                    visual.SetLocalPosition(GridPosition(word.Index));
                    visual.SetVisible(false);
                    if (visual.Renderer == null)
                    {
                        Destroy();
                        throw new InvalidOperationException("mesh path made no renderer for word " + (i + 1));
                    }

                    _mesh[i] = visual;
                }
            }
            else
            {
                var font = CanvasTextPath.ResolveFont(CanvasFontSize);
                if (font == null)
                {
                    throw new InvalidOperationException("canvas path has no built-in font");
                }

                _root = CanvasTextPath.CreateCanvas("LiftoffLyrics.DemoCanvas", holder, 1300f, 900f, 0.002f);
                _canvasComponent = _root.GetComponent<Canvas>();
                if (_canvasComponent == null)
                {
                    Destroy();
                    throw new InvalidOperationException("canvas path made no Canvas");
                }

                for (var i = 0; i < DemoTimeline.WordCount; i++)
                {
                    var word = DemoTimeline.WordAt(i);
                    var text = CanvasTextPath.CreateText(_root, "demo-word-" + i, font, CanvasFontSize,
                        Color.white, TextAnchor.MiddleCenter);
                    if (text == null)
                    {
                        Destroy();
                        throw new InvalidOperationException("canvas path made no text for word " + (i + 1));
                    }

                    var rect = text.GetComponent<RectTransform>();
                    if (rect != null)
                    {
                        var slot = GridPosition(word.Index);
                        rect.anchorMin = new Vector2(0.5f, 0.5f);
                        rect.anchorMax = new Vector2(0.5f, 0.5f);
                        rect.pivot = new Vector2(0.5f, 0.5f);
                        rect.sizeDelta = new Vector2(380f, 90f);
                        rect.anchoredPosition = new Vector2(slot.x * 700f, slot.y * 700f);
                    }

                    text.text = word.Text;
                    text.enabled = false;
                    _canvas[i] = text;
                }
            }

            if (_root != null)
            {
                _root.SetActive(false);
            }
        }

        public string Path
        {
            get { return _path; }
        }

        public int DrawnCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _shown.Length; i++)
                {
                    if (_shown[i])
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        private static Vector3 GridPosition(int index)
        {
            var row = index / 3;
            var col = index % 3;
            var x = (col - 1) * 0.56f;
            var y = 0.32f - row * 0.21f;
            return new Vector3(x, y, 0f);
        }

        /// <summary>Place the grid in front of the camera. False means there is no camera.</summary>
        public bool Place(Camera cam)
        {
            if (_root == null || cam == null)
            {
                _placed = false;
                if (_root != null && _root.activeSelf)
                {
                    _root.SetActive(false);
                }

                return false;
            }

            var transform = cam.transform;
            _root.transform.position = transform.position + transform.forward * DistanceMetres;
            _root.transform.rotation = transform.rotation;
            if (!_root.activeSelf)
            {
                _root.SetActive(true);
            }

            if (_canvasComponent != null)
            {
                _canvasComponent.enabled = true;
            }

            _placed = true;
            return true;
        }

        /// <summary>Show one word of the demo and say whether it is drawable right now.</summary>
        public bool ShowWord(int index)
        {
            if (index < 0 || index >= DemoTimeline.WordCount || !_placed || _root == null ||
                !_root.activeInHierarchy)
            {
                return false;
            }

            var word = DemoTimeline.WordAt(index);
            if (_path == DrawPaths.Mesh)
            {
                var visual = _mesh[index];
                if (visual == null || visual.GameObject == null)
                {
                    return false;
                }

                visual.SetVisible(true);
                var ok = visual.IsDrawable &&
                         string.Equals(visual.Text, word.Text, StringComparison.Ordinal);
                if (ok)
                {
                    _shown[index] = true;
                }

                return ok;
            }

            var text = _canvas[index];
            if (text == null)
            {
                return false;
            }

            text.enabled = true;
            var shown = _root.activeInHierarchy && _canvasComponent != null && _canvasComponent.enabled &&
                        text.enabled && text.font != null &&
                        string.Equals(text.text, word.Text, StringComparison.Ordinal);
            if (shown)
            {
                _shown[index] = true;
            }

            return shown;
        }

        public void Hide()
        {
            _placed = false;
            try
            {
                if (_root != null && _root.activeSelf)
                {
                    _root.SetActive(false);
                }
            }
            catch (Exception)
            {
                // Hiding the proof demo must never stop the game loop.
            }
        }

        public void Destroy()
        {
            Hide();
            try
            {
                for (var i = 0; i < _mesh.Length; i++)
                {
                    if (_mesh[i] != null)
                    {
                        if (_rig != null)
                        {
                            _rig.Release(_mesh[i]);
                        }

                        _mesh[i].Destroy();
                        _mesh[i] = null;
                    }
                }

                if (_root != null)
                {
                    UnityEngine.Object.Destroy(_root);
                }
            }
            catch (Exception)
            {
                // A failed demo object must never stop shutdown or the other draw path.
            }

            _root = null;
            _canvasComponent = null;
        }
    }
}
