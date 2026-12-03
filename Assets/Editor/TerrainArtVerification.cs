using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.World;
using UnityEditor;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class TerrainArtVerification
    {
        private const string Key = "SpartaPlanet.Terrain.Verify";
        private static IEnumerator routine;
        private static double deadline;
        private static readonly List<string> checks = new List<string>();

        [Serializable]
        private sealed class Result
        {
            public bool passed;
            public string error;
            public string[] checks;
        }

        static TerrainArtVerification()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
                {
                    checks.Clear();
                    deadline = EditorApplication.timeSinceStartup + 120;
                    routine = Run();
                }
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key, false))
                {
                    SessionState.SetBool(Key, false);
                    routine = null;
                    if (Application.isBatchMode)
                    {
                        EditorApplication.Exit(SessionState.GetBool(Key + ".Passed", false) ? 0 : 1);
                    }
                }
            };
        }

        [MenuItem("Tools/SpartaPlanet/Verify Terrain Artwork")]
        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            {
                throw new InvalidOperationException("Stop Play Mode and save scene edits before verification.");
            }
            SessionState.SetBool(ResearchTools.TestKey, true);
            SessionState.SetBool(SaveTools.TestKey, false);
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (routine == null || !EditorApplication.isPlaying)
            {
                return;
            }
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                {
                    throw new Exception("Terrain verification timed out.");
                }
                if (!routine.MoveNext())
                {
                    Finish(true, "");
                }
            }
            catch (Exception error)
            {
                Finish(false, error.ToString());
            }
        }

        private static void Finish(bool passed, string error)
        {
            routine = null;
            Directory.CreateDirectory(TerrainArtTools.Output);
            File.WriteAllText(Path.Combine(TerrainArtTools.Output, "verification.json"), JsonUtility.ToJson(new Result
            {
                passed = passed,
                error = error,
                checks = checks.ToArray()
            }, true));
            SessionState.SetBool(Key + ".Passed", passed);
            EditorApplication.isPlaying = false;
        }

        private static void Check(bool value, string message)
        {
            if (!value)
            {
                throw new Exception(message);
            }
            checks.Add(message);
        }

        private static IEnumerator Run()
        {
            var stage = UnityEngine.Object.FindAnyObjectByType<StageManager>();
            while (!stage.Ready)
            {
                yield return null;
            }
            Check(!SaveManager.Instance, "Player save manager excluded from Play Mode verification");
            foreach (var enemy in Monster.Active.ToArray())
            {
                CPooledObject.Release(enemy.gameObject);
            }
            foreach (var collector in UnityEngine.Object.FindObjectsByType<SpartaPlanet.Economy.ResourceCollector>(FindObjectsSortMode.None))
            {
                collector.enabled = false;
            }
            foreach (var controller in UnityEngine.Object.FindObjectsByType<CameraController>(FindObjectsSortMode.None))
            {
                controller.enabled = false;
            }
            var map = UnityEngine.Object.FindAnyObjectByType<MapManager>();
            var surface = map.GetComponent<CMapSurface>();
            Check(surface, "Scene MapManager has CMapSurface");
            var camera = Camera.main;
            camera.aspect = 16f / 9f;

            for (int biome = 0; biome < 3; biome++)
            {
                var environment = map.Environments[biome];
                CheckRoadWidth(environment);
                Check(environment.GroundTexture && environment.RoadTexture && environment.SurfaceMaterial, environment.kind + ": terrain references assigned");
                Check(environment.GroundTexture.wrapMode == TextureWrapMode.Mirror && environment.RoadTexture.wrapMode == TextureWrapMode.Mirror,
                    environment.kind + ": continuous mirrored texture sampling enabled");
                for (int seed = 1; seed <= 6; seed++)
                {
                    var layout = map.Prepare(biome + 1, seed * 9137);
                    var repeated = map.Prepare(biome + 1, seed * 9137);
                    Check(layout.Validate(out _) && layout.BuildSites >= 30, environment.kind + ": reachable routes and build space, seed " + seed);
                    Check(layout.Roads.Cast<bool>().SequenceEqual(repeated.Roads.Cast<bool>()) && layout.Blocked.Cast<bool>().SequenceEqual(repeated.Blocked.Cast<bool>()),
                        environment.kind + ": seeded layout repeatable, seed " + seed);
                }

                var selected = map.Prepare(biome + 1, 48123);
                bool[] roadsBefore = selected.Roads.Cast<bool>().ToArray();
                bool[] blockedBefore = selected.Blocked.Cast<bool>().ToArray();
                stage.RestoreRun(biome + 1, 48123, null);
                while (!stage.Ready)
                {
                    yield return null;
                }
                selected = map.Layout;
                Check(stage.CurrentPlanet == biome + 1 && selected.Environment == environment, environment.kind + ": actual planet transition selects correct artwork");
                UnityEngine.Object.FindAnyObjectByType<SpartaPlanet.Economy.ResourceCollector>().enabled = false;
                foreach (var beacon in map.Beacons)
                {
                    beacon.enabled = false;
                }
                yield return null;
                yield return null;
                Check(roadsBefore.SequenceEqual(selected.Roads.Cast<bool>()) && blockedBefore.SequenceEqual(selected.Blocked.Cast<bool>()),
                    environment.kind + ": rendering preserves movement and construction cells");
                Check(surface.RoadMask && surface.RoadMask.width == selected.Width * 16, environment.kind + ": continuous road mask created");
                var mask = surface.RoadMask;
                foreach (var route in selected.Routes)
                {
                    foreach (Vector2 point in route)
                    {
                        Vector2 uv = (point - (Vector2)selected.Bounds.min) / (Vector2)selected.Bounds.size;
                        Check(mask.GetPixelBilinear(uv.x, uv.y).r > 0.98f, environment.kind + ": route center covered at " + point);
                    }
                }
                var repeatMask = CMapSurface.CreateRoadMask(selected);
                Check(mask.GetRawTextureData<byte>().SequenceEqual(repeatMask.GetRawTextureData<byte>()), environment.kind + ": road mask deterministic");
                UnityEngine.Object.Destroy(repeatMask);
                int releasedFrame = Time.frameCount + 2;
                while (Time.frameCount < releasedFrame)
                {
                    yield return null;
                }
                int maskCount = Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t.name == "Generated Road Mask");
                Check(maskCount == 1, environment.kind + ": previous map mask released (remaining " + maskCount + ")");
                Check(Resources.FindObjectsOfTypeAll<Material>().Count(t => t.name == "Generated Terrain Surface") == 1, environment.kind + ": previous map material released");
                var visuals = map.GetComponentsInChildren<SpriteRenderer>();
                Check(!visuals.Any(v => v.name == "Route"), environment.kind + ": no square road overlay objects");
                Check(visuals.Any(v => v.name.EndsWith("Obstacle") && v.sprite.name.StartsWith("Terrain_")), environment.kind + ": generated obstacle art connected");
                Check(visuals.Any(v => v.name == "GroundDetail" && v.sprite.name.StartsWith("Terrain_")), environment.kind + ": generated decoration art connected");

                camera.transform.position = new Vector3(selected.Center.x, selected.Center.y, -10f);
                camera.orthographicSize = Mathf.Max(selected.Bounds.size.y * 0.5f, selected.Bounds.size.x / (2f * camera.aspect)) + 1f;
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(TerrainArtTools.Output, environment.kind + ".png"));
                double until = EditorApplication.timeSinceStartup + 0.8;
                while (EditorApplication.timeSinceStartup < until)
                {
                    yield return null;
                }
            }
            stage.NextPlanet();
            while (!stage.Ready)
            {
                yield return null;
            }
            Check(stage.CurrentPlanet == 4 && map.Layout.Environment.kind == EnvironmentKind.Desert, "Next Planet cycles back to desert artwork");
            foreach (var beacon in map.Beacons)
            {
                beacon.enabled = false;
            }
            int transitionReleasedFrame = Time.frameCount + 2;
            while (Time.frameCount < transitionReleasedFrame)
            {
                yield return null;
            }
            Check(Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t.name == "Generated Road Mask") == 1, "Actual Next Planet transition releases previous mask");
            Check(!ShaderUtil.ShaderHasError(Shader.Find("SpartaPlanet/TerrainSurface")), "Terrain shader compiles in actual Unity renderer");
        }

        private static void CheckRoadWidth(EnvironmentData environment)
        {
            var layout = new MapLayout(9, 9, 1f, Vector2.zero, 123, 1, environment);
            layout.Routes.Add(new[] { new Vector2(0f, -3f), new Vector2(0f, 3f) });
            for (int x = 3; x <= 5; x++)
            {
                for (int y = 0; y < 9; y++)
                {
                    layout.Roads[x, y] = true;
                }
            }
            var mask = CMapSurface.CreateRoadMask(layout);
            try
            {
                var pixels = mask.GetPixels32();
                int widthPixels = 0;
                for (int x = 0; x < mask.width; x++)
                {
                    if (pixels[(mask.height / 2) * mask.width + x].r >= 128)
                    {
                        widthPixels++;
                    }
                }
                Check(Mathf.Abs(widthPixels / 16f - environment.RoadWidthCells) <= 0.15f, environment.kind + ": rendered straight road matches configured width");
                Check(pixels.Any(p => p.r > 0 && p.r < 255), environment.kind + ": road edge has a smooth transition");
                bool contained = true;
                for (int y = 0; y < mask.height; y++)
                {
                    for (int x = 0; x < mask.width; x++)
                    {
                        if (!layout.Roads[x / 16, y / 16] && pixels[y * mask.width + x].r != 0)
                        {
                            contained = false;
                        }
                    }
                }
                Check(contained, environment.kind + ": road artwork stays inside reserved cells");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mask);
            }
        }
    }
}
