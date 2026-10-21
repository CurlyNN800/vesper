using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Detail;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal static class GrayboxMenu
    {
        private const string Root = "Vesper/Graybox/";

        [MenuItem(Root + "Build Forest", priority = 1)]
        private static void BuildForest() => BuildSingle(ForestGraybox.SceneName, ForestGraybox.Build);

        [MenuItem(Root + "Build Metro", priority = 2)]
        private static void BuildMetro() => BuildSingle(MetroGraybox.SceneName, MetroGraybox.Build);

        [MenuItem(Root + "Build Base", priority = 3)]
        private static void BuildBase() => BuildSingle(BaseGraybox.SceneName, BaseGraybox.Build);

        [MenuItem(Root + "Build All", priority = 20)]
        private static void BuildAll()
        {
            if (!GrayboxKit.PrepareScenes(ForestGraybox.SceneName, MetroGraybox.SceneName, BaseGraybox.SceneName))
                return;

            Run("Build All Graybox", layout =>
            {
                var scenes = OpenAll();
                ForestGraybox.Build(scenes[0], layout);
                MetroGraybox.Build(scenes[1], layout);
                BaseGraybox.Build(scenes[2], layout);
                DetailLayer.Apply(scenes[0], layout);
                DetailLayer.Apply(scenes[1], layout);
                DetailLayer.Apply(scenes[2], layout);
                DetailLayer.SyncCore();
                Vesper.EditorEvents.TrackEventBuilder.Rebuild();
                Vesper.EditorCutscenes.CutsceneBuilder.RebuildAll();
                SceneManager.SetActiveScene(scenes[0]);
            });
        }

        [MenuItem(Root + "Open All Scenes", priority = 40)]
        private static void OpenAllScenes()
        {
            if (!GrayboxKit.PrepareScenes(ForestGraybox.SceneName, MetroGraybox.SceneName, BaseGraybox.SceneName))
                return;

            var scenes = OpenAll();
            SceneManager.SetActiveScene(scenes[0]);
        }

        [MenuItem(Root + "Select Layout", priority = 41)]
        private static void SelectLayout()
        {
            Selection.activeObject = GrayboxKit.LoadLayout();
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        private static Scene[] OpenAll()
        {
            var forest = GrayboxKit.OpenScene(ForestGraybox.SceneName, false);
            var metro = GrayboxKit.OpenScene(MetroGraybox.SceneName, true);
            var baseScene = GrayboxKit.OpenScene(BaseGraybox.SceneName, true);
            return new[] { forest, metro, baseScene };
        }

        private static void BuildSingle(string sceneName, Action<Scene, LevelLayout> build)
        {
            if (!GrayboxKit.PrepareScenes(sceneName))
                return;

            Run($"Build {sceneName} Graybox", layout =>
            {
                var scene = GrayboxKit.OpenScene(sceneName, false);
                build(scene, layout);
                DetailLayer.Apply(scene, layout);
            });
        }

        private static void Run(string label, Action<LevelLayout> action)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(label);
            var group = Undo.GetCurrentGroup();
            try
            {
                action(GrayboxKit.LoadLayout());
                Debug.Log($"[Graybox] {label}: готово.");
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
            }
        }
    }
}
