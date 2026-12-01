using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vesper.Graybox;
using Vesper.Visuals;

namespace Vesper.EditorVisuals
{
    internal static class RealityBreaksBuilder
    {
        [MenuItem("Vesper/Build/Reality Breaks", priority = 125)]
        private static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                RebuildInCore();
        }

        public static bool RebuildInCore()
        {
            var scene = EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"), OpenSceneMode.Single);
            Install();
            EditorSceneManager.MarkSceneDirty(scene);
            return EditorSceneManager.SaveScene(scene);
        }

        public static RealityBreaks Install()
        {
            foreach (var old in Object.FindObjectsByType<RealityBreaks>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(RealityBreaks.ObjectName);
            var breaks = go.AddComponent<RealityBreaks>();
            Debug.Log("[RealityBreaks] Компонент прорывов реальности установлен в Core");
            return breaks;
        }
    }
}
