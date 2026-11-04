using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace Vesper.Visuals
{
    public static class GraphicsQuality
    {
        private const string Key = "Vesper.GraphicsLow";

        private static bool? low;
        private static UniversalRenderPipelineAsset pipeline;
        private static int highMsaa;
        private static int highCascades;
        private static float highShadowDistance;

        public static event Action<bool> Changed;

        public static bool Low
        {
            get
            {
                low ??= PlayerPrefs.GetInt(Key, 0) == 1;
                return low.Value;
            }
            set
            {
                low = value;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                Apply();
                Changed?.Invoke(value);
            }
        }

        public static bool Effects => !Low;

        public static string Label => Low ? "Качество графики: низкое" : "Качество графики: высокое";

        public static void Apply()
        {
            XRSettings.eyeTextureResolutionScale = Low ? 0.8f : 1f;
            ApplyPipeline();
            for (var i = 0; i < SceneManager.sceneCount; i++)
                ApplyScene(SceneManager.GetSceneAt(i));
        }

        private static void ApplyPipeline()
        {
            if (Application.isEditor)
                return;

            if (pipeline == null)
            {
                pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (pipeline == null)
                    return;
                highMsaa = pipeline.msaaSampleCount;
                highCascades = pipeline.shadowCascadeCount;
                highShadowDistance = pipeline.shadowDistance;
                Application.quitting += RestorePipeline;
            }

            pipeline.msaaSampleCount = Low ? Mathf.Min(highMsaa, 2) : highMsaa;
            pipeline.shadowCascadeCount = Low ? Mathf.Min(highCascades, 2) : highCascades;
            pipeline.shadowDistance = Low ? Mathf.Min(highShadowDistance, 25f) : highShadowDistance;
        }

        private static void RestorePipeline()
        {
            Application.quitting -= RestorePipeline;
            if (pipeline == null)
                return;
            pipeline.msaaSampleCount = highMsaa;
            pipeline.shadowCascadeCount = highCascades;
            pipeline.shadowDistance = highShadowDistance;
            pipeline = null;
        }

        private static void ApplyScene(Scene scene)
        {
            if (!scene.isLoaded)
                return;
            foreach (var root in scene.GetRootGameObjects())
            {
                var detail = root.name.EndsWith("_Detail") || root.name == "Detail_Extra";
                if (!detail)
                    continue;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("Small") && t.name != "Decals" && t.name != "Moss")
                        continue;
                    t.gameObject.SetActive(!Low);
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Apply();
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Low)
                ApplyScene(scene);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            low = null;
            Changed = null;
            pipeline = null;
        }
    }
}
