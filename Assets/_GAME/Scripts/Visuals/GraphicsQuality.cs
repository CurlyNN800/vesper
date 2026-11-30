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
        private const string EffectsKey = "Vesper.GraphicsEffects";

        private static bool? low;
        private static bool? postEffects;
        private static Volume suppressor;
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

        public static bool PostEffects
        {
            get
            {
                postEffects ??= PlayerPrefs.GetInt(EffectsKey, 1) == 1;
                return postEffects.Value;
            }
            set
            {
                if (PostEffects == value)
                    return;
                postEffects = value;
                PlayerPrefs.SetInt(EffectsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                ApplyEffects();
                Changed?.Invoke(Low);
            }
        }

        public static bool Effects => !Low && PostEffects;

        public static string Label => Low ? "Качество графики: низкое" : "Качество графики: высокое";

        public static string EffectsLabel => $"Эффекты изображения: {(PostEffects ? "вкл" : "выкл")}";

        public static void Apply()
        {
            XRSettings.eyeTextureResolutionScale = Low ? 0.8f : 1f;
            ApplyPipeline();
            ApplyEffects();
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

        private static void ApplyEffects()
        {
            if (!Application.isPlaying)
                return;
            if (suppressor == null)
            {
                if (Effects)
                    return;
                var go = new GameObject("GraphicsQuality_EffectsOff");
                UnityEngine.Object.DontDestroyOnLoad(go);
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "GraphicsQuality_EffectsOff";
                profile.Add<Bloom>().intensity.Override(0f);
                profile.Add<ChromaticAberration>().intensity.Override(0f);
                profile.Add<FilmGrain>().intensity.Override(0f);
                profile.Add<MotionBlur>().intensity.Override(0f);
                profile.Add<LensDistortion>().intensity.Override(0f);
                profile.Add<PaniniProjection>().distance.Override(0f);
                suppressor = go.AddComponent<Volume>();
                suppressor.isGlobal = true;
                suppressor.priority = 1000f;
                suppressor.sharedProfile = profile;
            }

            suppressor.weight = Effects ? 0f : 1f;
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
            postEffects = null;
            suppressor = null;
            Changed = null;
            pipeline = null;
        }
    }
}
