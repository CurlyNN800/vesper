using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Graybox;

namespace Vesper.EditorSetup
{
    [InitializeOnLoad]
    internal static class CorePlayMode
    {
        private static readonly string[] LocationScenes =
        {
            GrayboxKit.ScenePath(ForestGraybox.SceneName),
            GrayboxKit.ScenePath(MetroGraybox.SceneName),
            GrayboxKit.ScenePath(BaseGraybox.SceneName)
        };

        static CorePlayMode()
        {
            EditorSceneManager.sceneOpened += (_, _) => Refresh();
            EditorSceneManager.sceneClosed += _ => Refresh();
            EditorSceneManager.newSceneCreated += (_, _, _) => Refresh();
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.delayCall += Refresh;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode)
                return;

            Refresh();
            if (!CoreExists() && OnlyLocationsOpen())
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += OfferCoreSetup;
                return;
            }

            if (EditorSceneManager.playModeStartScene == null)
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorApplication.isPlaying = false;
                return;
            }

            Debug.Log("[Core] Открыта локация без Core — Play запускается из Core.unity, локации загрузит LevelStreamer.");
        }

        private static void OfferCoreSetup()
        {
            Debug.LogWarning("[Core] Core.unity не найдена — в локациях нет камеры (\"No cameras rendering\"). Запустите Vesper → Setup Core.");
            if (!EditorUtility.DisplayDialog("Vesper",
                    "Core.unity не найдена: в локациях нет XR Origin и камеры, Play покажет «No cameras rendering».\n\n" +
                    "Собрать Core сейчас (Vesper → Setup Core) и запустить Play?",
                    "Собрать и запустить", "Отмена"))
                return;

            if (CoreSceneSetup.Setup())
                EditorApplication.isPlaying = true;
        }

        private static bool CoreExists() =>
            AssetDatabase.LoadAssetAtPath<SceneAsset>(GrayboxKit.ScenePath(CoreSceneSetup.SceneName)) != null;

        private static void Refresh()
        {
            if (EditorApplication.isPlaying)
                return;

            var core = AssetDatabase.LoadAssetAtPath<SceneAsset>(GrayboxKit.ScenePath(CoreSceneSetup.SceneName));
            EditorSceneManager.playModeStartScene = core != null && OnlyLocationsOpen() ? core : null;
        }

        private static bool OnlyLocationsOpen()
        {
            var hasLocation = false;
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var path = SceneManager.GetSceneAt(i).path;
                if (path == GrayboxKit.ScenePath(CoreSceneSetup.SceneName))
                    return false;
                if (System.Array.IndexOf(LocationScenes, path) >= 0)
                    hasLocation = true;
            }

            return hasLocation;
        }
    }
}
