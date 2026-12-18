using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// The Unity half of the custom shader loader. It reads the AssetBundle beside the DLL
    /// through the same <see cref="IShaderBundleReader"/> and decision code the tests use, then
    /// returns the Shader whose name matches. No exception leaves this class.
    /// </summary>
    internal static class UnityShaderBundleHost
    {
        public static Shader Load(string pluginFolder, out AssetBundle bundle, out string detail)
        {
            bundle = null;
            string path;
            try
            {
                path = ShaderBundlePlan.PathFor(pluginFolder);
            }
            catch (Exception exception)
            {
                detail = "bundle not usable: " + exception.Message + "; built-in eight-layer halo stays";
                return null;
            }

            var reader = new UnityBundleReader();
            try
            {
                var probe = ShaderBundlePlan.Load(path, true, reader);
                detail = probe.Detail;
                if (!probe.HasShader)
                {
                    reader.Release();
                    return null;
                }

                var shader = reader.Find(ShaderBundlePlan.ShaderName);
                if (shader == null)
                {
                    detail = "bundle at " + path + " has no shader named " +
                             ShaderBundlePlan.ShaderName + "; built-in eight-layer halo stays";
                    reader.Release();
                    return null;
                }

                bundle = reader.TakeBundle();
                return shader;
            }
            catch (Exception exception)
            {
                reader.Release();
                detail = "bundle not usable at " + path + ": " + exception.Message +
                         "; built-in eight-layer halo stays";
                return null;
            }
        }

        private sealed class UnityBundleReader : IShaderBundleReader
        {
            private AssetBundle _bundle;
            private Shader[] _shaders;

            public bool Exists(string path)
            {
                return File.Exists(path);
            }

            public string[] Names(string path, out string error)
            {
                error = null;
                try
                {
                    _bundle = AssetBundle.LoadFromFile(path);
                    if (_bundle == null)
                    {
                        error = "AssetBundle.LoadFromFile returned null";
                        return null;
                    }

                    _shaders = _bundle.LoadAllAssets<Shader>();
                    var names = new List<string>(_shaders != null ? _shaders.Length : 0);
                    if (_shaders != null)
                    {
                        for (var i = 0; i < _shaders.Length; i++)
                        {
                            if (_shaders[i] != null)
                            {
                                names.Add(_shaders[i].name);
                            }
                        }
                    }

                    return names.ToArray();
                }
                catch (Exception exception)
                {
                    error = exception.Message;
                    return null;
                }
            }

            public Shader Find(string name)
            {
                if (_shaders == null)
                {
                    return null;
                }

                for (var i = 0; i < _shaders.Length; i++)
                {
                    var shader = _shaders[i];
                    if (shader != null && string.Equals(shader.name, name, StringComparison.Ordinal))
                    {
                        return shader;
                    }
                }

                return null;
            }

            public AssetBundle TakeBundle()
            {
                var bundle = _bundle;
                _bundle = null;
                _shaders = null;
                return bundle;
            }

            public void Release()
            {
                if (_bundle != null)
                {
                    try
                    {
                        _bundle.Unload(true);
                    }
                    catch (Exception)
                    {
                        // ignored: the bundle is going away either way.
                    }

                    _bundle = null;
                }

                _shaders = null;
            }
        }
    }
}
