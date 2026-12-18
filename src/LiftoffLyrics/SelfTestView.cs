using System;
using LiftoffLyrics.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiftoffLyrics
{
    /// <summary>
    /// Draws the word TEST for two seconds one metre in front of the camera at start.
    /// It tries the main mesh/TMP path first; if that path cannot create, show or pass its
    /// drawability check, it tries the independent world-space Canvas path through the same
    /// WordDrawRouter the headless proof uses. The result is one of selftest: drawn: mesh,
    /// selftest: drawn: canvas or selftest: failed: reason. Every fault is caught: a failure
    /// is written to the log and report only.
    /// </summary>
    internal sealed class SelfTestView : IDisposable
    {
        private readonly TextRig _rig;
        private readonly Transform _holder;
        private readonly Action<string> _log;
        private readonly LoadSelfTest _state = new LoadSelfTest();
        private readonly WordDrawRouter _router = new WordDrawRouter();

        private TextVisual _meshVisual;
        private GameObject _canvasRoot;
        private Canvas _canvas;
        private Text _canvasText;
        private string _meshFailure = string.Empty;
        private string _canvasFailure = string.Empty;
        private bool _started;
        private bool _finished;
        private bool _logged;

        public SelfTestView(TextRig rig, Transform holder, Action<string> log)
        {
            _rig = rig;
            _holder = holder;
            _log = log;
        }

        public string ReportLine
        {
            get { return _state.ReportLine; }
        }

        public bool Drawn
        {
            get { return _state.Drawn; }
        }

        public bool Failed
        {
            get { return _state.Failed; }
        }

        public string Failure
        {
            get { return _state.Failure; }
        }

        public string Path
        {
            get { return _state.Path; }
        }

        /// <summary>Why the mesh path failed in the self-test, or empty when it was not tried.</summary>
        public string MeshFailure
        {
            get { return _meshFailure; }
        }

        /// <summary>Why the Canvas path failed in the self-test, or empty when it was not tried.</summary>
        public string CanvasFailure
        {
            get { return _canvasFailure; }
        }

        /// <summary>True while the TEST object is on screen.</summary>
        public bool Visible { get; private set; }

        public void Begin(double now)
        {
            if (_started)
            {
                return;
            }

            _started = true;
            _state.Start(now);
            if (_holder == null)
            {
                _state.Fail(DrawPaths.BothFailed("no world holder", "no world holder"));
                Finish();
            }
        }

        /// <summary>One frame. Never throws into the game loop.</summary>
        public void Update(double now, Camera cam)
        {
            if (!_started || _finished)
            {
                return;
            }

            try
            {
                if (_state.Failed)
                {
                    Finish();
                    return;
                }

                if (_state.Drawn)
                {
                    // The two seconds run on the game clock, camera or no camera.
                    if (_state.DrawnFor(now))
                    {
                        Finish();
                        return;
                    }

                    if (cam != null)
                    {
                        Place(cam);
                    }

                    return;
                }

                if (cam == null)
                {
                    _state.Observe(now, false, false);
                    if (_state.Failed)
                    {
                        Finish();
                    }

                    return;
                }

                var drew = _router.Draw(LoadSelfTest.Word, true,
                    delegate { return TryDrawMesh(cam); },
                    true,
                    delegate { return TryDrawCanvas(cam); });
                if (!drew)
                {
                    var meshReason = _meshFailure.Length > 0 ? _meshFailure : "did not draw";
                    var canvasReason = _canvasFailure.Length > 0 ? _canvasFailure : "did not draw";
                    _state.Fail(DrawPaths.BothFailed(meshReason, canvasReason));
                    Finish();
                    return;
                }

                Visible = true;
                _state.Observe(now, true, true, _router.ActivePath);
                LogOnce();
                if (_state.Drawn && _state.DrawnFor(now))
                {
                    Finish();
                }
            }
            catch (Exception exception)
            {
                _state.Fail(DrawPaths.BothFailed(
                    _meshFailure.Length > 0 ? _meshFailure : "view threw: " + exception.Message,
                    _canvasFailure.Length > 0 ? _canvasFailure : "not tried"));
                Finish();
            }
        }

        private bool TryDrawMesh(Camera cam)
        {
            if (_meshVisual == null && !TryCreateMesh())
            {
                return false;
            }

            try
            {
                PlaceMesh(cam);
                _meshVisual.SetVisible(true);
                var drew = _meshVisual.IsDrawable &&
                           string.Equals(_meshVisual.Text, LoadSelfTest.Word, StringComparison.Ordinal);
                if (!drew)
                {
                    _meshFailure = "mesh is not drawable (renderer, material shader or font)";
                    DestroyMesh();
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                _meshFailure = "mesh threw: " + exception.Message;
                DestroyMesh();
                return false;
            }
        }

        private bool TryDrawCanvas(Camera cam)
        {
            if (_canvasRoot == null && !TryCreateCanvas())
            {
                return false;
            }

            try
            {
                PlaceCanvas(cam);
                if (!_canvasRoot.activeSelf)
                {
                    _canvasRoot.SetActive(true);
                }

                if (_canvas != null)
                {
                    _canvas.enabled = true;
                }

                if (_canvasText != null)
                {
                    _canvasText.enabled = true;
                }

                var drew = _canvasRoot.activeInHierarchy && _canvas != null && _canvas.enabled &&
                           _canvasText != null && _canvasText.enabled && _canvasText.font != null &&
                           string.Equals(_canvasText.text, LoadSelfTest.Word, StringComparison.Ordinal);
                if (!drew)
                {
                    _canvasFailure = "canvas did not show";
                    DestroyCanvas();
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                _canvasFailure = "canvas threw: " + exception.Message;
                DestroyCanvas();
                return false;
            }
        }

        private bool TryCreateMesh()
        {
            if (_rig == null || _rig.Unavailable)
            {
                _meshFailure = _rig != null && !string.IsNullOrEmpty(_rig.Fault)
                    ? "no text library: " + _rig.Fault
                    : "no text shader";
                return false;
            }

            try
            {
                _meshVisual = _rig.Create("selftest", _holder);
                if (_meshVisual == null)
                {
                    _meshFailure = "no text object";
                    return false;
                }

                _meshVisual.SetText(LoadSelfTest.Word);
                _meshVisual.SetColor(Color.white);
                _meshVisual.SetScale(_rig.ScaleForMetres(0.25f));
                _meshVisual.SetVisible(false);
                if (_meshVisual.Renderer == null)
                {
                    DestroyMesh();
                    _meshFailure = "no renderer";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                DestroyMesh();
                _meshFailure = "mesh threw: " + exception.Message;
                return false;
            }
        }

        private bool TryCreateCanvas()
        {
            try
            {
                var font = CanvasTextPath.ResolveFont(96);
                if (font == null)
                {
                    _canvasFailure = "no built-in font";
                    return false;
                }

                _canvasRoot = CanvasTextPath.CreateCanvas("LiftoffLyrics.SelfTestCanvas", _holder,
                    600f, 220f, 0.0035f);
                _canvas = _canvasRoot.GetComponent<Canvas>();
                _canvasText = CanvasTextPath.CreateText(_canvasRoot, "TEST", font, 96, Color.white,
                    TextAnchor.MiddleCenter);
                if (_canvas == null || _canvasText == null)
                {
                    DestroyCanvas();
                    _canvasFailure = "no canvas text object";
                    return false;
                }

                _canvasText.text = LoadSelfTest.Word;
                _canvasRoot.SetActive(false);
                return true;
            }
            catch (Exception exception)
            {
                DestroyCanvas();
                _canvasFailure = "canvas threw: " + exception.Message;
                return false;
            }
        }

        private void Place(Camera cam)
        {
            if (_meshVisual != null)
            {
                PlaceMesh(cam);
            }

            if (_canvasRoot != null)
            {
                PlaceCanvas(cam);
            }
        }

        private void PlaceMesh(Camera cam)
        {
            if (_meshVisual == null || _meshVisual.GameObject == null)
            {
                return;
            }

            var transform = cam.transform;
            var position = transform.position + transform.forward * (float)LoadSelfTest.DistanceMetres;
            _meshVisual.GameObject.transform.position = position;
            _meshVisual.GameObject.transform.rotation = transform.rotation;
        }

        private void PlaceCanvas(Camera cam)
        {
            if (_canvasRoot == null)
            {
                return;
            }

            var transform = cam.transform;
            _canvasRoot.transform.position =
                transform.position + transform.forward * (float)LoadSelfTest.DistanceMetres;
            _canvasRoot.transform.rotation = transform.rotation;
        }

        private void DestroyMesh()
        {
            try
            {
                if (_meshVisual != null)
                {
                    _meshVisual.SetVisible(false);
                    if (_rig != null)
                    {
                        _rig.Release(_meshVisual);
                    }

                    _meshVisual.Destroy();
                }
            }
            catch (Exception)
            {
                // A failed path must never stop the other path or the game.
            }

            _meshVisual = null;
        }

        private void DestroyCanvas()
        {
            try
            {
                if (_canvasRoot != null)
                {
                    _canvasRoot.SetActive(false);
                    UnityEngine.Object.Destroy(_canvasRoot);
                }
            }
            catch (Exception)
            {
                // A failed path must never stop the game.
            }

            _canvasRoot = null;
            _canvas = null;
            _canvasText = null;
        }

        private void LogOnce()
        {
            if (_logged)
            {
                return;
            }

            _logged = true;
            if (_log != null)
            {
                _log("Selftest: " + _state.ReportLine.Substring("selftest: ".Length) + ".");
            }
        }

        /// <summary>Hide the word but keep the result in the report.</summary>
        public void Finish()
        {
            Visible = false;
            _finished = true;
            try
            {
                if (_meshVisual != null)
                {
                    _meshVisual.SetVisible(false);
                }

                if (_canvasRoot != null && _canvasRoot.activeSelf)
                {
                    _canvasRoot.SetActive(false);
                }
            }
            catch (Exception)
            {
                // Hiding a test word must never stop shutdown or the game.
            }

            LogOnce();
        }

        /// <summary>At quit, a test that never ran is a failure with a plain reason.</summary>
        public void CloseForShutdown()
        {
            if (!_state.Drawn && !_state.Failed)
            {
                _state.Fail("game closed before the test ran");
            }

            Finish();
        }

        public void Dispose()
        {
            Finish();
            DestroyMesh();
            DestroyCanvas();
        }
    }
}
