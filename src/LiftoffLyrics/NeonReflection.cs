using System.Collections.Generic;
using LiftoffLyrics.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiftoffLyrics
{
    /// <summary>
    /// The light of a neon sign on what is near it. It is not a reflection probe: a few sampled
    /// points of the glass send rays to the floor and to the wall beside the sign, and every
    /// hit becomes one small flat patch of glow. The patches sit on the real surface, so a
    /// level floor and rough ground both work, and a wall in front of them hides them, because
    /// the material still tests depth like any other object in the world.
    /// </summary>
    internal sealed class NeonReflection
    {
        private const int Samples = 14;

        private readonly GameObject _root;
        private readonly MeshFilter _filter;
        private readonly MeshRenderer _renderer;
        private readonly Material _material;
        private readonly Mesh _mesh;
        private readonly PhysicsProbe _probe = new PhysicsProbe();
        private readonly List<Vec3> _points = new List<Vec3>(Samples);
        private readonly List<ReflectionQuad> _quads = new List<ReflectionQuad>(ReflectionPlanner.MaxQuads);
        private readonly Vector3[] _vertices = new Vector3[ReflectionPlanner.MaxQuads * 4];
        private readonly Vector3[] _normals = new Vector3[ReflectionPlanner.MaxQuads * 4];
        private readonly Color[] _colours = new Color[ReflectionPlanner.MaxQuads * 4];
        private readonly Vector2[] _uvs = new Vector2[ReflectionPlanner.MaxQuads * 4];
        private readonly int[] _triangles = new int[ReflectionPlanner.MaxQuads * 6];

        private Color _colour = Color.white;
        private float _alpha = 1f;

        public NeonReflection(Transform parent, string name, NeonShaders shaders)
        {
            _root = new GameObject(name);
            _root.transform.SetParent(parent, false);
            _root.hideFlags = HideFlags.HideAndDontSave;

            _filter = _root.AddComponent<MeshFilter>();
            _renderer = _root.AddComponent<MeshRenderer>();
            _material = NeonMaterials.Glow(shaders.Halo, name + ".reflection");
            _material.renderQueue = 2900;
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;

            _mesh = new Mesh { name = name + ".mesh" };
            _mesh.MarkDynamic();
            _filter.sharedMesh = _mesh;
            _root.SetActive(false);
        }

        public GameObject RootObject
        {
            get { return _root; }
        }

        /// <summary>
        /// Rebuild the patches for this sign. Called when the sign appears or moves, and when
        /// the light of the room changes a lot, never per frame.
        /// </summary>
        public bool Build(Mesh glass, Vector3 position, Quaternion rotation, Vector3 normal, Color colour,
            float strength, int mask)
        {
            if (glass == null || glass.vertexCount == 0)
            {
                Hide();
                return false;
            }

            _colour = colour;
            _points.Clear();
            var all = glass.vertices;
            var stride = Mathf.Max(1, all.Length / Samples);
            for (var i = 0; i < all.Length && _points.Count < Samples; i += stride)
            {
                var world = position + rotation * all[i];
                _points.Add(new Vec3(world.x, world.y, world.z));
            }

            _probe.Mask = mask;
            var centre = new Vec3(position.x, position.y, position.z);
            var right = rotation * Vector3.right;
            var up = rotation * Vector3.up;
            var facing = rotation * Vector3.back;

            var settings = ReflectionSettings.Default;
            settings.Strength = Mathf.Clamp01(strength);
            ReflectionPlanner.Plan(_points, centre, new Vec3(right.x, right.y, right.z),
                new Vec3(up.x, up.y, up.z), new Vec3(facing.x, facing.y, facing.z), _probe, settings, _quads);

            return Upload();
        }

        private bool Upload()
        {
            var count = _quads.Count;
            if (count == 0)
            {
                Hide();
                return false;
            }

            for (var i = 0; i < count; i++)
            {
                var quad = _quads[i];
                var centre = ToVector3(quad.Centre);
                var right = ToVector3(quad.Right) * (float)quad.HalfWidth;
                var up = ToVector3(quad.Up) * (float)quad.HalfHeight;
                var normal = ToVector3(quad.Normal);
                var colour = _colour;
                colour.a = Mathf.Clamp01((float)quad.Alpha) * _alpha;

                var at = i * 4;
                _vertices[at] = centre - right - up;
                _vertices[at + 1] = centre + right - up;
                _vertices[at + 2] = centre + right + up;
                _vertices[at + 3] = centre - right + up;
                for (var v = 0; v < 4; v++)
                {
                    _normals[at + v] = normal;
                    _colours[at + v] = colour;
                    _uvs[at + v] = new Vector2(v == 1 || v == 2 ? 1f : 0f, v >= 2 ? 1f : 0f);
                }

                var t = i * 6;
                _triangles[t] = at;
                _triangles[t + 1] = at + 1;
                _triangles[t + 2] = at + 2;
                _triangles[t + 3] = at;
                _triangles[t + 4] = at + 2;
                _triangles[t + 5] = at + 3;
            }

            _mesh.Clear();
            _mesh.vertices = Trim(_vertices, count * 4);
            _mesh.normals = Trim(_normals, count * 4);
            _mesh.colors = TrimColors(_colours, count * 4);
            _mesh.uv = TrimUvs(_uvs, count * 4);
            var triangles = new int[count * 6];
            System.Array.Copy(_triangles, triangles, triangles.Length);
            _mesh.triangles = triangles;
            _mesh.RecalculateBounds();

            _root.SetActive(true);
            _renderer.enabled = true;
            return true;
        }

        public void SetAlpha(float alpha)
        {
            var value = Mathf.Clamp01(alpha);
            if (Mathf.Abs(value - _alpha) < 0.004f)
            {
                return;
            }

            _alpha = value;
            if (_quads.Count > 0)
            {
                Upload();
            }
        }

        private static Vector3[] Trim(Vector3[] source, int count)
        {
            if (source.Length == count)
            {
                return source;
            }

            var result = new Vector3[count];
            System.Array.Copy(source, result, count);
            return result;
        }

        private static Vector2[] TrimUvs(Vector2[] source, int count)
        {
            if (source.Length == count)
            {
                return source;
            }

            var result = new Vector2[count];
            System.Array.Copy(source, result, count);
            return result;
        }

        private static Color[] TrimColors(Color[] source, int count)
        {
            if (source.Length == count)
            {
                return source;
            }

            var result = new Color[count];
            System.Array.Copy(source, result, count);
            return result;
        }

        private static Vector3 ToVector3(Vec3 value)
        {
            return new Vector3((float)value.X, (float)value.Y, (float)value.Z);
        }

        public void Hide()
        {
            if (_renderer != null)
            {
                _renderer.enabled = false;
            }

            if (_root != null)
            {
                _root.SetActive(false);
            }
        }

        public void Dispose()
        {
            if (_material != null)
            {
                Object.Destroy(_material);
            }

            if (_mesh != null)
            {
                Object.Destroy(_mesh);
            }

            if (_root != null)
            {
                Object.Destroy(_root);
            }
        }

        /// <summary>The game's own raycast, as the planner asks for it.</summary>
        private sealed class PhysicsProbe : IReflectionProbe
        {
            public int Mask;

            public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out ReflectionHit hit)
            {
                hit = new ReflectionHit();
                RaycastHit info;
                var from = ToVector3(origin);
                var ray = ToVector3(direction);
                if (!Physics.Raycast(from, ray, out info, (float)maxDistance, Mask,
                        QueryTriggerInteraction.Ignore))
                {
                    return false;
                }

                hit.Point = new Vec3(info.point.x, info.point.y, info.point.z);
                hit.Normal = new Vec3(info.normal.x, info.normal.y, info.normal.z);
                hit.Distance = info.distance;
                return true;
            }
        }
    }
}
