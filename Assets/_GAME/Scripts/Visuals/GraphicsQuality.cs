using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace Vesper.Visuals
{
    public static class GraphicsQuality
    {
        private const string Key = "Vesper.GraphicsLow";

        private static bool? low;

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
            for (var i = 0; i < SceneManager.sceneCount; i++)
                ApplyScene(SceneManager.GetSceneAt(i));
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
        }
    }
}
