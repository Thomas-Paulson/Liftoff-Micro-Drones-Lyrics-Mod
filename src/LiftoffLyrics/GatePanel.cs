using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// One midair gate: two columns of words with a clear hole between them. The gate is
    /// fixed in the world and stands across the flight line, like a gate to fly through.
    /// The base holds every cue of the phrase, dim. A second, separate object holds the
    /// words already sung, at full colour, a little in front of the base. Unsung words
    /// inside a cue row become spaces, so a row keeps its place while one word in it lights.
    /// Both layers are font-outline signs, so no style falls back to a text mesh.
    /// </summary>
    internal sealed class GatePanel
    {
        private readonly GameObject _root;
        private readonly NeonWorkshop _workshop;
        private readonly Settings _settings;
        private NeonSign _leftSign;
        private NeonSign _rightSign;
        private NeonSign _leftLitSign;
        private NeonSign _rightLitSign;
        private NeonSignMesh _leftLitMesh;
        private NeonSignMesh _rightLitMesh;
        private NeonSignMesh _leftMesh;
        private NeonSignMesh _rightMesh;
        private float _capHeight = 0.55f;
        private float _columnCentre;
        private float _alpha = 1f;
        private float _leftFullWidth;
        private float _rightFullWidth;
        private float _leftMinY;
        private float _leftMaxY;
        private float _rightMinY;
        private float _rightMaxY;
        private Color _colour = Color.white;
        private int _leftLitCount;
        private int _rightLitCount;
        private CueGatePlan _plan;

        public bool Passed;
        public Vector3 Position;
        public Quaternion Rotation = Quaternion.identity;

        /// <summary>The whole phrase, dim. The bright rows are drawn over it.</summary>
        public string LeftText = string.Empty;

        public string RightText = string.Empty;
        public double ShowAt;
        public PatchTiming Timing;
        public WorldStyle Style = WorldStyle.Neon;

        /// <summary>Cues of the gate's phrase that are up on the bright layer.</summary>
        public int Revealed;

        public Color Colour
        {
            get { return _colour; }
        }

        /// <summary>Cues the gate's phrase holds.</summary>
        public int CueCount
        {
            get { return _plan != null ? _plan.Count : 0; }
        }

        /// <summary>1.101.0: words held by this gate, for logs\\report.txt.</summary>
        public int WordCount
        {
            get { return _plan != null ? _plan.WordCount : 0; }
        }

        /// <summary>Cues that may show at this song time.</summary>
        public int RevealedAt(double songTime)
        {
            return _plan != null ? _plan.RevealedAt(songTime) : 0;
        }

        public GatePanel(Transform parent, string name, Settings settings, NeonWorkshop workshop)
        {
            _workshop = workshop;
            _settings = settings;
            _root = new GameObject(name);
            _root.transform.SetParent(parent, false);
            _root.SetActive(false);
        }

        public bool IsAlive
        {
            get { return _root != null; }
        }

        public GameObject RootObject
        {
            get { return _root; }
        }

        /// <summary>Every sign style needs the workshop; there is no text fallback.</summary>
        private bool WantsSign
        {
            get { return WorldStyles.IsSign(Style) && _workshop != null && _workshop.Ready; }
        }

        private float DimLevel
        {
            get { return _settings != null ? _settings.DimLevel : 0.45f; }
        }

        /// <summary>Put the gate's phrase in the air, with the cues that are due already up.</summary>
        public void Place(Vector3 position, Quaternion rotation, float scale, CueGatePlan plan, int cues,
            float columnCentre, Color colour, double showAt, double hideAt, double fadeSeconds, float capHeight)
        {
            _root.SetActive(true);
            _root.transform.position = position;
            _root.transform.rotation = rotation;

            _colour = colour;
            Rotation = rotation;
            _plan = plan;
            StoreGate(columnCentre, capHeight, hideAt, fadeSeconds);

            var fullLeft = plan != null ? plan.LeftText(plan.Count) : string.Empty;
            var fullRight = plan != null ? plan.RightText(plan.Count) : string.Empty;
            LeftText = fullLeft;
            RightText = fullRight;

            if (WantsSign)
            {
                ShowSign(false, fullLeft, 0f, false);
                ShowSign(true, fullRight, 0f, false);
            }

            // The base is whole from the first frame. The bright words wait for the song.
            Revealed = -1;
            _leftLitCount = -1;
            _rightLitCount = -1;
            ApplyReveal(cues, 0, 0);
            Position = position;
            ShowAt = showAt;
            Passed = false;
        }

        private void StoreGate(float columnCentre, float capHeight, double hideAt, double fadeSeconds)
        {
            _columnCentre = columnCentre;
            _capHeight = Mathf.Max(0.05f, capHeight);
            Timing = PatchTimingMath.ForLine(hideAt, 0.0, fadeSeconds);
            _alpha = 1f;
        }

        /// <summary>Light every word of the first <paramref name="cues"/> cue rows.</summary>
        public void Reveal(int cues)
        {
            if (_plan == null || _root == null)
            {
                return;
            }

            cues = cues < 0 ? 0 : (cues > _plan.Count ? _plan.Count : cues);
            ApplyReveal(cues, _plan.WordsAt(cues, false), _plan.WordsAt(cues, true));
        }

        /// <summary>Light the words whose own 0.08 s rise is over at <paramref name="songTime"/>.</summary>
        public void Reveal(int cues, double songTime)
        {
            if (_plan == null || _root == null)
            {
                return;
            }

            cues = cues < 0 ? 0 : (cues > _plan.Count ? _plan.Count : cues);
            ApplyReveal(cues, _plan.FullyLitWords(songTime, false), _plan.FullyLitWords(songTime, true));
        }

        private void ApplyReveal(int cues, int leftWords, int rightWords)
        {
            if (cues == Revealed && leftWords == _leftLitCount && rightWords == _rightLitCount)
            {
                return;
            }

            Revealed = cues;
            _leftLitCount = leftWords;
            _rightLitCount = rightWords;

            if (WantsSign && _plan != null)
            {
                ShowSign(false, _plan.LeftText(_plan.Count), 0f, true, leftWords);
                ShowSign(true, _plan.RightText(_plan.Count), 0f, true, rightWords);
            }

            SetAlpha(_alpha);
        }

        private bool ShowSign(bool right, string text, float dy, bool lit, int words = 0)
        {
            var sign = lit ? (right ? _rightLitSign : _leftLitSign) : (right ? _rightSign : _leftSign);
            if (string.IsNullOrEmpty(text))
            {
                if (sign != null)
                {
                    sign.Hide();
                }

                return false;
            }

            if (sign == null)
            {
                var signName = (right ? "sign-right" : "sign-left") + (lit ? "-lit" : string.Empty);
                sign = _workshop.Create(_root.transform, signName, lit);
                if (right)
                {
                    if (lit)
                    {
                        _rightLitSign = sign;
                    }
                    else
                    {
                        _rightSign = sign;
                    }
                }
                else
                {
                    if (lit)
                    {
                        _leftLitSign = sign;
                    }
                    else
                    {
                        _leftSign = sign;
                    }
                }
            }

            NeonSignMesh mesh;
            if (lit)
            {
                if (right && _rightLitMesh != null)
                {
                    NeonMeshCache.DisposeMesh(_rightLitMesh);
                    _rightLitMesh = null;
                }
                else if (!right && _leftLitMesh != null)
                {
                    NeonMeshCache.DisposeMesh(_leftLitMesh);
                    _leftLitMesh = null;
                }

                mesh = _workshop.Bright(text, words, _capHeight, true, Style);
                if (right)
                {
                    _rightLitMesh = mesh;
                }
                else
                {
                    _leftLitMesh = mesh;
                }
            }
            else
            {
                // A font base mesh is owned by this gate, so a full workshop cache cannot
                // destroy a mesh that a live gate still draws.
                if (right && _rightMesh != null)
                {
                    ReleaseBaseMesh(_rightMesh);
                    _rightMesh = null;
                }
                else if (!right && _leftMesh != null)
                {
                    ReleaseBaseMesh(_leftMesh);
                    _leftMesh = null;
                }

                mesh = _workshop.MeshOwned(text, _capHeight, true, Style);
                if (right)
                {
                    _rightMesh = mesh;
                }
                else
                {
                    _leftMesh = mesh;
                }
            }

            if (mesh == null || mesh.Core == null)
            {
                sign.Hide();
                return false;
            }

            float fullWidth;
            float minY;
            float maxY;
            if (lit)
            {
                fullWidth = right ? _rightFullWidth : _leftFullWidth;
                minY = right ? _rightMinY : _leftMinY;
                maxY = right ? _rightMaxY : _leftMaxY;
            }
            else
            {
                fullWidth = Mathf.Max(0.05f, (float)mesh.Width);
                minY = (float)mesh.MinY;
                maxY = (float)mesh.MaxY;
                if (right)
                {
                    _rightFullWidth = fullWidth;
                    _rightMinY = minY;
                    _rightMaxY = maxY;
                }
                else
                {
                    _leftFullWidth = fullWidth;
                    _leftMinY = minY;
                    _leftMaxY = maxY;
                }
            }

            var centreX = right ? _columnCentre : -_columnCentre;
            var local = new Vector3(centreX - fullWidth * 0.5f, dy - (minY + maxY) * 0.5f,
                lit ? -0.012f : 0f);
            var world = _root.transform.position + _root.transform.rotation * local;
            sign.Show(mesh, _colour, world, _root.transform.rotation, _workshop,
                _root.transform.rotation * Vector3.back, true, Style, false);
            sign.SetDim(lit ? 0f : DimLevel);
            sign.SetAlpha(_alpha);
            return true;
        }

        private void HideSigns()
        {
            if (_leftSign != null)
            {
                _leftSign.Hide();
            }

            if (_rightSign != null)
            {
                _rightSign.Hide();
            }

            if (_leftLitSign != null)
            {
                _leftLitSign.Hide();
            }

            if (_rightLitSign != null)
            {
                _rightLitSign.Hide();
            }
        }

        /// <summary>Kept for the caller; the sign colours are set when the sign is shown.</summary>
        public void UpdateColourMotion(double now)
        {
        }

        /// <summary>Apply a menu change to the gate that is up.</summary>
        public void RefreshTextLook()
        {
            SetAlpha(_alpha);
        }

        /// <summary>Read the room's light for every sign, a few times a second.</summary>
        public void RefreshLight(double now)
        {
            RefreshSign(_leftSign, now);
            RefreshSign(_rightSign, now);
            RefreshSign(_leftLitSign, now);
            RefreshSign(_rightLitSign, now);
        }

        private void RefreshSign(NeonSign sign, double now)
        {
            if (sign != null && sign.IsShown)
            {
                sign.RefreshLight(_workshop, sign.RootObject.transform.position,
                    _root.transform.rotation * Vector3.back, now, false);
            }
        }

        /// <summary>Start the fade now: the drone has flown through.</summary>
        public void StartFade(double now, double fadeSeconds)
        {
            Passed = true;
            Timing.FadeStart = now;
            Timing.HideAt = now + Mathf.Max(0.05f, (float)fadeSeconds);
        }

        public void SetAlpha(float alpha)
        {
            _alpha = Mathf.Clamp01(alpha);
            if (_leftSign != null)
            {
                _leftSign.SetAlpha(_alpha);
            }

            if (_rightSign != null)
            {
                _rightSign.SetAlpha(_alpha);
            }

            if (_leftLitSign != null)
            {
                _leftLitSign.SetAlpha(_alpha);
            }

            if (_rightLitSign != null)
            {
                _rightLitSign.SetAlpha(_alpha);
            }
        }

        private static void ReleaseBaseMesh(NeonSignMesh mesh)
        {
            if (mesh != null && mesh.Owned)
            {
                NeonMeshCache.DisposeMesh(mesh);
            }
        }

        public void Release()
        {
            LeftText = string.Empty;
            RightText = string.Empty;
            _plan = null;
            Revealed = 0;
            _leftLitCount = 0;
            _rightLitCount = 0;

            if (_leftMesh != null)
            {
                ReleaseBaseMesh(_leftMesh);
                _leftMesh = null;
            }

            if (_rightMesh != null)
            {
                ReleaseBaseMesh(_rightMesh);
                _rightMesh = null;
            }

            if (_leftLitMesh != null)
            {
                NeonMeshCache.DisposeMesh(_leftLitMesh);
                _leftLitMesh = null;
            }

            if (_rightLitMesh != null)
            {
                NeonMeshCache.DisposeMesh(_rightLitMesh);
                _rightLitMesh = null;
            }

            HideSigns();
            _root.SetActive(false);
        }

        /// <summary>Free the signs, meshes and GameObject owned by this gate.</summary>
        public void Dispose()
        {
            if (_leftMesh != null)
            {
                ReleaseBaseMesh(_leftMesh);
                _leftMesh = null;
            }

            if (_rightMesh != null)
            {
                ReleaseBaseMesh(_rightMesh);
                _rightMesh = null;
            }

            if (_leftLitMesh != null)
            {
                NeonMeshCache.DisposeMesh(_leftLitMesh);
                _leftLitMesh = null;
            }

            if (_rightLitMesh != null)
            {
                NeonMeshCache.DisposeMesh(_rightLitMesh);
                _rightLitMesh = null;
            }

            if (_leftSign != null)
            {
                _leftSign.Dispose();
                _leftSign = null;
            }

            if (_rightSign != null)
            {
                _rightSign.Dispose();
                _rightSign = null;
            }

            if (_leftLitSign != null)
            {
                _leftLitSign.Dispose();
                _leftLitSign = null;
            }

            if (_rightLitSign != null)
            {
                _rightLitSign.Dispose();
                _rightLitSign = null;
            }

            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
            }
        }
    }
}
