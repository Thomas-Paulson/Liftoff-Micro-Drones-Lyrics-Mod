using System.IO;
using UnityEditor;
using UnityEngine;

namespace LiftoffLyrics.Editor
{
    /// <summary>
    /// Builds the one shader asset into an AssetBundle and copies it beside the mod DLL.
    /// Menu: Liftoff Lyrics > Build shader bundle
    /// </summary>
    public static class BuildShaderBundle
    {
        private const string ShaderPath = "Assets/LiftoffLyrics/Shaders/LiftoffLyricsTMP.shader";
        private const string ShaderName = "Liftoff Lyrics/TMP SDF Custom";
        private const string BundleName = "liftofflyricsshaders";
        private const string BundleFile = "LiftoffLyricsShaders.bundle";
        private const string BuildFolder = "Build";

        [MenuItem("Liftoff Lyrics/Build shader bundle")]
        public static void Build()
        {
            var project = Directory.GetParent(Application.dataPath).FullName;
            var pluginFolder = FindPluginFolder(project);
            if (pluginFolder == null)
            {
                Debug.LogError("Liftoff Lyrics: could not find BepInEx/plugins/LiftoffLyrics. " +
                               "Put the unity-shader folder inside the game folder (beside BepInEx) " +
                               "and run this menu item again. Nothing was written.");
                return;
            }

            var absoluteShader = Path.Combine(project, ShaderPath);
            if (!File.Exists(absoluteShader))
            {
                Debug.LogError("Liftoff Lyrics: missing " + ShaderPath + " in this Unity project.");
                return;
            }

            var build = new AssetBundleBuild
            {
                assetBundleName = BundleName,
                assetNames = new[] { ShaderPath }
            };

            var buildFolder = Path.Combine(project, BuildFolder);
            Directory.CreateDirectory(buildFolder);
            AssetDatabase.Refresh();

            var manifest = BuildPipeline.BuildAssetBundles(
                buildFolder,
                new[] { build },
                BuildAssetBundleOptions.ChunkBasedCompression |
                BuildAssetBundleOptions.ForceRebuildAssetBundle,
                BuildTarget.StandaloneWindows64);

            if (manifest == null)
            {
                Debug.LogError("Liftoff Lyrics: the shader bundle build failed. See the Console above.");
                return;
            }

            var built = Path.Combine(buildFolder, BundleName);
            if (!File.Exists(built))
            {
                Debug.LogError("Liftoff Lyrics: Unity reported success but did not write " + built);
                return;
            }

            var destination = Path.Combine(pluginFolder, BundleFile);
            File.Copy(built, destination, true);
            AssetDatabase.Refresh();

            Debug.Log("Liftoff Lyrics: PASS built " + ShaderName + " and copied it to " + destination);
            EditorUtility.RevealInFinder(destination);
        }

        private static string FindPluginFolder(string project)
        {
            var parent = Directory.GetParent(project);
            var candidates = new[]
            {
                Path.Combine(project, "BepInEx", "plugins", "LiftoffLyrics"),
                parent == null
                    ? string.Empty
                    : Path.Combine(parent.FullName, "BepInEx", "plugins", "LiftoffLyrics")
            };

            for (var i = 0; i < candidates.Length; i++)
            {
                if (Directory.Exists(candidates[i]))
                {
                    return candidates[i];
                }
            }

            return null;
        }
    }
}
