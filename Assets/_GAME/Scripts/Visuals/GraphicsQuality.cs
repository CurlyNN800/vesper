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
        public enum Feature
        {
            Fog,
            Grade,
            Particles,
            Reflections,
            BaseLight
        }

        private const string Key = "Vesper.GraphicsLow";
        private const string FeatureKey = "Vesper.Gfx.";

        private static readonly string[] Names = { "Туман и луч фары", "Цветокоррекция", "Частицы", "Отражения в лужах", "Свет базы" };
        private static readonly bool?[] States = new bool?[Names.Length];

        private static bool? low;
        private static UniversalRenderPipelineAsset pipeline;
        private static int highMsaa;
        private static int highCascades;
        private static float highShadowDistance;

        public static event Action<bool> Changed;

        public static event Action<Feature, bool> FeatureChanged;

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
                PlayerPrefs.Save();
                Apply();
                Changed?.Invoke(value);
            }
        }

        public static bool Effects => !Low;

        public static string Label => Low ? "Качество графики: низкое" : "Качество графики: высокое";

        public static int FeatureCount => Names.Length;

        public static bool Get(Feature feature)
        {
            ref var state = ref States[(int)feature];
            state ??= PlayerPrefs.GetInt(FeatureKey + feature, 1) == 1;
            return state.Value;
        }

        public static void Set(Feature feature, bool value)
        {
            if (Get(feature) == value)
                return;
            States[(int)feature] = value;
            PlayerPrefs.SetInt(FeatureKey + feature, value ? 1 : 0);
            PlayerPrefs.Save();
            FeatureChanged?.Invoke(feature, value);
        }

        public static bool On(Feature feature) => !Low && Get(feature);

        public static string LabelOf(Feature feature)
        {
            var state = Low ? "выкл (низкое качество)" : Get(feature) ? "вкл" : "выкл";
            return $"{Names[(int)feature]}: {state}";
        }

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
            Array.Clear(States, 0, States.Length);
            Changed = null;
            FeatureChanged = null;
            pipeline = null;
        }
    }
}
