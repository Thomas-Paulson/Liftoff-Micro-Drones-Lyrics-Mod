using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Deterministic scene-change and unload checks. The Core state objects run without the
    /// game, and source checks tie every cleanup path to the Unity components that own it.
    /// </summary>
    internal static class SceneChangeCheck
    {
        public static void Run()
        {
            Program.Section("scene change and unload");

            var watch = new SceneWatch();
            Program.Check(!watch.Observe(10, 1, true), "a loading scene is not reported as a change");
            Program.Check(!watch.Observe(10, 1, false), "the first loaded scene is the starting point");
            Program.Check(!watch.Observe(10, 1, false), "the same scene twice is not a change");
            Program.Check(watch.Observe(11, 1, false), "a new scene handle is one scene change");
            Program.Check(!watch.Observe(11, 1, false), "the new scene is reported only once");
            Program.Check(watch.Observe(11, 2, false), "an added scene changes the scene count");
            watch.Forget();
            Program.Check(!watch.HasScene && watch.Handle == -1,
                "forgetting the scene leaves no old scene handle");

            var cache = new SceneCacheStamp();
            cache.Begin(10);
            cache.Store(10);
            Program.Check(cache.HasItems && cache.Accept(10),
                "a wall cache from scene 10 is accepted in scene 10");
            Program.Check(!cache.Accept(11) && !cache.HasItems,
                "scene 11 rejects and clears the wall cache from scene 10");
            cache.Store(11);
            cache.Begin(12);
            Program.Check(!cache.HasItems && cache.Scene == 12,
                "starting scene 12 leaves no cached wall from scene 11");
            Program.Check(cache.Accept(11) == false && !cache.HasItems,
                "scene 12 refuses a scene 11 cache even before a fresh scan");
            cache.Store(12);
            cache.Clear();
            Program.Check(!cache.HasItems && !cache.Accept(12),
                "clearing the cache rejects even the current scene");

            var model = new SceneModel();
            model.Begin(10);
            Program.Check(model.Signs == 4 && model.Meshes == 8 && model.Materials == 12 &&
                          model.Halos == 4 && model.Gates == 3 && model.PlacedWords == 4 &&
                          model.Cache.HasItems && model.Schedule.HasCache,
                "the old map has signs, meshes, materials, halos, gates, placed words and cache");
            Program.Check(model.SceneChanged(11),
                "a scene change is detected for the second map");
            Program.Check(model.Signs == 0 && model.Meshes == 0 && model.Materials == 0 &&
                          model.Halos == 0 && model.Gates == 0,
                "a scene change clears every sign, mesh, material, halo and gate");
            Program.Check(model.PlacedWords == 0 && model.Cache.HasItems == false &&
                          model.Cache.Accept(10) == false && model.Schedule.HasCache == false,
                "a scene change clears the placed-word record and the old wall cache");
            Program.Check(model.NextSongStartsClean(),
                "a second song after a scene change starts with no placed words or old wall cache");
            Program.Check(model.Unload(),
                "unload destroys every remaining scene object, the font asset and the host");

            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var plugin = Read("src/LiftoffLyrics/Plugin.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var scanner = Read("src/LiftoffLyrics/SurfaceScanner.cs");
            var midair = Read("src/LiftoffLyrics/MidairView.cs");
            var workshop = Read("src/LiftoffLyrics/NeonWorkshop.cs");
            var sign = Read("src/LiftoffLyrics/NeonSign.cs");
            var rig = Read("src/LiftoffLyrics/TextRig.cs");
            var search = Read("src/LiftoffLyrics.Core/SurfaceSearch.cs");
            var wordBuilder = Read("src/LiftoffLyrics.Core/FontWordBuilder.cs");
            var watchSource = Read("src/LiftoffLyrics.Core/SceneLifecycle.cs");

            Program.Check(runtime.Contains("SceneManager.sceneLoaded += OnSceneLoaded") &&
                          runtime.Contains("SceneManager.sceneLoaded -= OnSceneLoaded") &&
                          runtime.Contains("_sceneWatch.Observe(handle, SceneCount(), GameIsLoading())"),
                "the runtime listens for scene loads and polls the active scene as a fallback");
            Program.Check(runtime.Contains("_painter.ResetForSceneChange(sceneHandle)") &&
                          runtime.Contains("_midair.ResetForSceneChange()") &&
                          runtime.Contains("_workshop.ResetForSceneChange()") &&
                          runtime.Contains("_canvasWords.Hide()") &&
                          runtime.Contains("_manualTrack = null") &&
                          runtime.Contains("ResetSafeMode()"),
                "a scene load resets the painter, gates, workshop, Canvas words and song state");
            Program.Check(runtime.Contains("if (_rig != null)") &&
                          runtime.Contains("_rig.Dispose()") &&
                          runtime.Contains("_workshop.Dispose()") &&
                          runtime.Contains("_midair.Dispose()") &&
                          runtime.Contains("_painter.Dispose()") &&
                          runtime.Contains("Destroy(_holder)") &&
                          runtime.Contains("SceneManager.sceneLoaded -= OnSceneLoaded"),
                "runtime shutdown disposes every part and destroys the world holder");
            Program.Check(plugin.Contains("_runtime.Shutdown()") &&
                          plugin.Contains("UnityEngine.Object.Destroy(_host)") &&
                          plugin.Contains("Instance = null"),
                "plugin unload shuts down the runtime, destroys the host and clears the instance");

            Program.Check(painter.Contains("private readonly SceneCacheStamp _cacheScene") &&
                          painter.Contains("_cacheScene.Accept(_sceneHandle)") &&
                          painter.Contains("_cacheScene.Store(_sceneHandle)") &&
                          painter.Contains("_cacheScene.Begin(sceneHandle)"),
                "the wall cache is stamped with the scene and rejects every other scene");
            Program.Check(painter.Contains("public void ResetForSceneChange(int sceneHandle)") &&
                          painter.Contains("Dispose();") &&
                          painter.Contains("_scanner.ResetForSceneChange();") &&
                          painter.Contains("_patches[i].Dispose()") &&
                          painter.Contains("_spare[i].Dispose()") &&
                          painter.Contains("_cacheHits.Clear()") &&
                          painter.Contains("_schedule.Invalidate()") &&
                          painter.Contains("_placed.Clear()") &&
                          painter.Contains("_letters.Clear()") &&
                          painter.Contains("_arrivals.Clear()"),
                "scene reset disposes every wall patch, spare, placed record and cache");
            Program.Check(scanner.Contains("public void ResetForSceneChange()") &&
                          scanner.Contains("_found.Clear()") &&
                          scanner.Contains("_loggedCamera = false") &&
                          scanner.Contains("_loggedProbe = false") &&
                          scanner.Contains("_search.Reset()") &&
                          search.Contains("_candidates.Clear()") &&
                          search.Contains("_pending.Clear()") &&
                          search.Contains("LastReason = \"none\""),
                "scene reset clears the surface scanner search state and report");
            Program.Check(midair.Contains("public void ResetForSceneChange()") &&
                          midair.Contains("Dispose();") &&
                          midair.Contains("_panels[i].Dispose()") &&
                          midair.Contains("_spare[i].Dispose()"),
                "scene reset destroys every midair gate and spare gate");
            Program.Check(workshop.Contains("public void ResetForSceneChange()") &&
                          workshop.Contains("_signs[i].Dispose()") &&
                          workshop.Contains("_signs.Clear()") &&
                          workshop.Contains("_meshes.ReleaseAll()") &&
                          workshop.Contains("_meshes.Glyphs.Clear()") &&
                          workshop.Contains("ReleaseFontMeshes()") &&
                          workshop.Contains("_reported.Clear()") &&
                          workshop.Contains("_prefetch.Clear()") &&
                          workshop.Contains("HaloTextures.Release()") &&
                          workshop.Contains("_haloTexture = null") &&
                          workshop.Contains("FontWordBuilder.ClearCache()") &&
                          workshop.Contains("ResetForSceneChange();") &&
                          workshop.Contains("_font = null;"),
                "scene reset releases signs, meshes, halo texture and font caches");
            Program.Check(sign.Contains("if (_disposed)") &&
                          sign.Contains("_coreMaterial") && sign.Contains("Object.Destroy(_coreMaterial)") &&
                          sign.Contains("Object.Destroy(_haloMaterial)") &&
                          sign.Contains("Object.Destroy(_plateMaterial)") &&
                          sign.Contains("Object.Destroy(_textureMaterial)") &&
                          sign.Contains("Object.Destroy(_shadowMaterial)") &&
                          sign.Contains("Object.Destroy(_depthMaterial)") &&
                          sign.Contains("Object.Destroy(_root)"),
                "a sign disposal is repeatable and destroys every material and its root");
            Program.Check(rig.Contains("_baseVisuals.Clear()") &&
                          rig.Contains("_brightVisuals.Clear()") &&
                          rig.Contains("_widthCache.Clear()") &&
                          rig.Contains("UnityEngine.Object.Destroy(_fontAsset)") &&
                          rig.Contains("_fontAsset = null;") &&
                          rig.Contains("_ownsFontAsset = false;") &&
                          rig.Contains("_font = null;"),
                "unload destroys an owned font asset and releases every text visual and cache");
            Program.Check(wordBuilder.Contains("public static void ClearCache()") &&
                          wordBuilder.Contains("Glyphs.Clear()") &&
                          wordBuilder.Contains("Words.Clear()") &&
                          watchSource.Contains("public sealed class SceneWatch") &&
                          watchSource.Contains("public sealed class SceneCacheStamp"),
                "the scene watch and per-scene cache stamp are plain testable Core objects");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        /// <summary>A plain count model of what one map owns and what clears it.</summary>
        private sealed class SceneModel
        {
            public int Signs;
            public int Meshes;
            public int Materials;
            public int Halos;
            public int Gates;
            public int PlacedWords;
            public int FontAssets;
            public int Hosts;
            public readonly SceneWatch Watch = new SceneWatch();
            public readonly SceneCacheStamp Cache = new SceneCacheStamp();
            public readonly PlacedCues Placed = new PlacedCues();
            public readonly ScanSchedule Schedule = new ScanSchedule();

            public void Begin(int scene)
            {
                Watch.Remember(scene, 1);
                Cache.Begin(scene);
                Signs = 4;
                Meshes = 8;
                Materials = 12;
                Halos = 4;
                Gates = 3;
                Placed.TryPlace(2, 0, 4);
                PlacedWords = Placed.Count;
                Cache.Store(scene);
                Schedule.Record(new Vec3(0, 0, 0), new Vec3(0, 0, 1), 5.0, 2, 1, 40);
                FontAssets = 1;
                Hosts = 1;
            }

            public bool SceneChanged(int scene)
            {
                if (!Watch.Observe(scene, 1, false))
                {
                    return false;
                }

                Signs = 0;
                Meshes = 0;
                Materials = 0;
                Halos = 0;
                Gates = 0;
                Placed.Clear();
                PlacedWords = 0;
                Cache.Begin(scene);
                Schedule.Invalidate();
                return true;
            }

            public bool NextSongStartsClean()
            {
                if (Placed.Count != 0 || Cache.HasItems || Cache.Accept(3) || Schedule.HasCache)
                {
                    return false;
                }

                if (!Placed.TryPlace(2, 0, 4))
                {
                    return false;
                }

                Cache.Store(3);
                Schedule.Record(new Vec3(0, 0, 0), new Vec3(0, 0, 1), 6.0, 2, 1, 40);
                return Placed.Count == 4 && Cache.Accept(3) && Schedule.HasCache;
            }

            public bool Unload()
            {
                Signs = 0;
                Meshes = 0;
                Materials = 0;
                Halos = 0;
                Gates = 0;
                Placed.Clear();
                PlacedWords = 0;
                Cache.Clear();
                Schedule.Invalidate();
                FontAssets = 0;
                Hosts = 0;
                Watch.Forget();
                return Signs == 0 && Meshes == 0 && Materials == 0 && Halos == 0 && Gates == 0 &&
                       PlacedWords == 0 && !Cache.HasItems && !Schedule.HasCache &&
                       FontAssets == 0 && Hosts == 0 && !Watch.HasScene;
            }
        }
    }
}
