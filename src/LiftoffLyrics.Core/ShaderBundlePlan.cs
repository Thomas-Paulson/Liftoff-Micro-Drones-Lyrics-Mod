using System;
using System.IO;

namespace LiftoffLyrics.Core
{
    /// <summary>How the custom shader bundle stands.</summary>
    public enum ShaderBundleState
    {
        Off,
        Missing,
        Bad,
        Good
    }

    /// <summary>What a bundle check found. It never throws and never loads anything by itself.</summary>
    public sealed class ShaderBundleProbe
    {
        public ShaderBundleState State;
        public string Detail = string.Empty;
        public string ShaderName = string.Empty;
        public string[] Names = new string[0];

        public bool HasShader
        {
            get { return State == ShaderBundleState.Good; }
        }
    }

    /// <summary>
    /// The small part of a bundle reader the plan needs: whether the file is there, and the
    /// shader names it holds. The Unity host supplies the real AssetBundle; the tests supply
    /// a stub, so the no-bundle, bad-bundle and good-bundle paths run without Unity.
    /// </summary>
    public interface IShaderBundleReader
    {
        bool Exists(string path);
        string[] Names(string path, out string error);
    }

    /// <summary>
    /// The custom shader bundle: its file name, the shader name inside it, and the plain check
    /// that can be run without Unity. The loader in the plugin reads the same names.
    /// </summary>
    public static class ShaderBundlePlan
    {
        public const string FileName = "LiftoffLyricsShaders.bundle";
        public const string BundleName = "liftofflyricsshaders";

        /// <summary>The shader name in the .shader file. It is the name the loader asks for.</summary>
        public const string ShaderName = "Liftoff Lyrics/TMP SDF Custom";

        public static string PathFor(string pluginFolder)
        {
            return Path.Combine(string.IsNullOrEmpty(pluginFolder) ? "." : pluginFolder, FileName);
        }

        public static string OffDetail()
        {
            return "custom shader off by setting; built-in TMP plus eight-layer halo";
        }

        public static ShaderBundleProbe Inspect(string path, bool enabled, bool exists,
            string loadError, string[] shaderNames)
        {
            var probe = new ShaderBundleProbe();
            probe.Names = shaderNames ?? new string[0];
            path = string.IsNullOrEmpty(path) ? FileName : path;

            if (!enabled)
            {
                probe.State = ShaderBundleState.Off;
                probe.Detail = OffDetail();
                return probe;
            }

            if (!exists)
            {
                probe.State = ShaderBundleState.Missing;
                probe.Detail = "bundle missing at " + path + "; built-in eight-layer halo stays";
                return probe;
            }

            if (!string.IsNullOrEmpty(loadError))
            {
                probe.State = ShaderBundleState.Bad;
                probe.Detail = "bundle not usable at " + path + ": " + loadError +
                               "; built-in eight-layer halo stays";
                return probe;
            }

            if (probe.Names.Length == 0)
            {
                probe.State = ShaderBundleState.Bad;
                probe.Detail = "bundle at " + path + " holds no shader; built-in eight-layer halo stays";
                return probe;
            }

            for (var i = 0; i < probe.Names.Length; i++)
            {
                if (string.Equals(probe.Names[i], ShaderName, StringComparison.Ordinal))
                {
                    probe.State = ShaderBundleState.Good;
                    probe.ShaderName = probe.Names[i];
                    probe.Detail = "shader " + ShaderName + " from " + path;
                    return probe;
                }
            }

            probe.State = ShaderBundleState.Bad;
            probe.Detail = "bundle at " + path + " has no shader named " + ShaderName +
                           " (found " + Join(probe.Names) + "); built-in eight-layer halo stays";
            return probe;
        }

        public static ShaderBundleProbe Load(string path, bool enabled, IShaderBundleReader reader)
        {
            try
            {
                if (!enabled)
                {
                    return Inspect(path, false, false, null, null);
                }

                if (reader == null)
                {
                    return Inspect(path, true, true, "no bundle reader", null);
                }

                if (!reader.Exists(path))
                {
                    return Inspect(path, true, false, null, null);
                }

                string error;
                var names = reader.Names(path, out error);
                return Inspect(path, true, true, error, names);
            }
            catch (Exception exception)
            {
                return Inspect(path, true, true, exception.Message, null);
            }
        }

        private static string Join(string[] names)
        {
            if (names == null || names.Length == 0)
            {
                return "none";
            }

            var text = string.Empty;
            for (var i = 0; i < names.Length; i++)
            {
                if (i > 0)
                {
                    text += ", ";
                }

                text += names[i];
            }

            return text;
        }
    }
}
