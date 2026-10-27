using UnityEngine;
using UnityEngine.SceneManagement;

namespace Vesper.Visuals
{
    public static class MarkerHider
    {
        public static bool ShowMarkers { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            for (var i = 0; i < SceneManager.sceneCount; i++)
                Hide(SceneManager.GetSceneAt(i));
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode) => Hide(scene);

        private static void Hide(Scene scene)
        {
            if (ShowMarkers || !scene.isLoaded)
                return;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Marker_"))
                    continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    r.enabled = false;
            }
        }
    }
}
