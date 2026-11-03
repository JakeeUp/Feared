using System;
using System.Diagnostics;
using System.Text;
using Brawler.Player;
using Brawler.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Brawler.Editor
{
    /// <summary>
    /// Headless GPU timing for a scene: renders the game camera at 2560x1440 many times with each costly feature switched
    /// off in turn (depth of field, all post, sun shadows, point lights) and logs ms per frame, so a slowdown can be pinned
    /// on a feature instead of guessed. Everything is restored and nothing is saved.
    /// <c>Unity.exe -batchmode -projectPath . -executeMethod Brawler.Editor.RenderBenchmark.Run [-scene path]</c>
    /// (not -nographics: it needs the GPU).
    /// </summary>
    public static class RenderBenchmark
    {
        private const int Width = 2560;
        private const int Height = 1440;
        private const int Warmup = 10;
        private const int Frames = 120;

        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-scene");
            string scene = at >= 0 && at + 1 < args.Length ? args[at + 1] : "Assets/_MyFiles/Scenes/Showcase.unity";
            try
            {
                EditorSceneManager.OpenScene(scene);
                var player = Object.FindAnyObjectByType<PlayerController>();
                var rig = Object.FindAnyObjectByType<CameraRig>();
                rig.ApplySettings();
                rig.SnapToTarget();
                Camera camera = rig.Camera;
                camera.aspect = Width / (float)Height;

                DepthOfField dof = null;
                foreach (Volume volume in Object.FindObjectsByType<Volume>())
                {
                    if (volume.isGlobal && volume.sharedProfile != null && volume.sharedProfile.TryGet(out dof))
                    {
                        break;
                    }
                }

                Light sun = null;
                foreach (Light light in Object.FindObjectsByType<Light>())
                {
                    if (light.type == LightType.Directional)
                    {
                        sun = light;
                    }
                }

                UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
                var log = new StringBuilder($"[Benchmark] {scene} at {Width}x{Height}, {Frames} frames, player at {player.transform.position}\n");
                log.AppendLine($"  everything on      {Time(camera):0.00} ms");

                if (dof != null)
                {
                    bool was = dof.active;
                    dof.active = false;
                    log.AppendLine($"  no depth of field  {Time(camera):0.00} ms");
                    dof.active = was;
                }

                bool post = data.renderPostProcessing;
                data.renderPostProcessing = false;
                log.AppendLine($"  no post at all     {Time(camera):0.00} ms");
                data.renderPostProcessing = post;

                if (sun != null)
                {
                    LightShadows shadows = sun.shadows;
                    sun.shadows = LightShadows.None;
                    log.AppendLine($"  no sun shadows     {Time(camera):0.00} ms");
                    sun.shadows = shadows;
                }

                Light[] points = Array.FindAll(Object.FindObjectsByType<Light>(), l => l.type == LightType.Point && l.enabled);
                foreach (Light light in points)
                {
                    light.enabled = false;
                }

                log.AppendLine($"  no point lights    {Time(camera):0.00} ms  ({points.Length} lights)");
                foreach (Light light in points)
                {
                    light.enabled = true;
                }

                Debug.Log(log.ToString());
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Average ms per frame, waiting for the GPU after each one (a 1-pixel read forces the sync).</summary>
        private static double Time(Camera camera)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                var clock = new Stopwatch();
                for (int i = 0; i < Warmup + Frames; i++)
                {
                    if (i == Warmup)
                    {
                        clock.Start();
                    }

                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    RenderTexture.active = target;
                    pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                }

                clock.Stop();
                return clock.Elapsed.TotalMilliseconds / Frames;
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(pixel);
            }
        }
    }
}
