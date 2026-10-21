using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.EditorSetup;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.Detail
{
    internal static class DetailLayer
    {
        private const string Root = "Vesper/Detail/";
        private static readonly string[] Locations = { ForestGraybox.SceneName, MetroGraybox.SceneName, BaseGraybox.SceneName };

        public static void Apply(Scene scene, LevelLayout layout) => Apply(scene, layout, GrayboxDetailSettings.Load(), true);

        public static void Apply(Scene scene, LevelLayout layout, GrayboxDetailSettings settings, bool allowed)
        {
            var name = scene.name;
            var details = allowed && settings.Wants(name);
            var textured = allowed && settings.buildDetails && settings.texturedMaterials;
            var atmosphere = allowed && settings.buildDetails && settings.buildAtmosphere;
            if (details || textured || atmosphere)
                EnsureAssets(settings, false);

            if (details)
            {
                switch (name)
                {
                    case ForestGraybox.SceneName: ForestDetail.Build(scene, layout, settings); break;
                    case MetroGraybox.SceneName: MetroDetail.Build(scene, layout, settings); break;
                    case BaseGraybox.SceneName: BaseDetail.Build(scene, layout, settings); break;
                }
            }
            else
            {
                DetailKit.RemoveRoot(scene, DetailRootName(name));
                if (name == ForestGraybox.SceneName)
                    ForestDetail.SetGrayboxTrees(scene, true);
                if (name == BaseGraybox.SceneName)
                    BaseDetail.SetGrayboxReplaced(scene, true);
            }

            var swapped = DetailMaterials.SwapGraybox(scene, textured);

            if (atmosphere)
                AtmosphereBuilder.BuildLocation(scene, settings);
            else
                AtmosphereBuilder.ClearLocation(scene);

            if (name == BaseGraybox.SceneName)
                BaseGraybox.BakeNavMesh(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Detail] {name}: детали {(details ? "вкл" : "выкл")}, текстуры {(textured ? "вкл" : "выкл")} ({swapped} рендереров), " +
                      $"атмосфера {(atmosphere ? "вкл" : "выкл")}.");
        }

        public static string DetailRootName(string sceneName) => sceneName switch
        {
            ForestGraybox.SceneName => ForestDetail.RootName,
            MetroGraybox.SceneName => MetroDetail.RootName,
            _ => BaseDetail.RootName
        };

        public static void EnsureAssets(GrayboxDetailSettings settings, bool force)
        {
            ProceduralTextures.EnsureAll(Mathf.ClosestPowerOfTwo(Mathf.Clamp(settings.textureSize, 64, 2048)), settings.seed, force);
            if (force || !File.Exists(DetailMaterials.SignTexturePath))
                StationSignBaker.Bake(settings.stationName, settings.seed);
            if (force)
                DetailMaterials.Rebuild();
            AtmosphereBuilder.EnsurePresets(settings);
            AtmosphereBuilder.SkyMaterial();
            AtmosphereBuilder.Reflection();
        }

        public static void SyncCoreScene(Scene core, bool allowed = true)
        {
            var settings = GrayboxDetailSettings.Load();
            if (allowed && settings.buildDetails && settings.buildAtmosphere)
            {
                EnsureAssets(settings, false);
                AtmosphereBuilder.BuildCore(core, settings);
            }
            else
            {
                AtmosphereBuilder.ClearCore(core);
                EditorSceneManager.SaveScene(core);
            }
        }

        public static void SyncCore(bool allowed = true)
        {
            var path = GrayboxKit.ScenePath(CoreSceneSetup.SceneName);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                Debug.Log("[Detail] Core.unity ещё нет — TimeOfDayController добавится при Vesper → Setup Core.");
                return;
            }

            var core = SceneManager.GetSceneByPath(path);
            var openedHere = !core.isLoaded;
            if (openedHere)
                core = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            SyncCoreScene(core, allowed);
            if (openedHere)
                EditorSceneManager.CloseScene(core, true);
        }

        private static void Run(string label, bool openAll, bool allowed)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Detail] Выйдите из Play Mode.");
                return;
            }

            if (openAll && !GrayboxKit.PrepareScenes(Locations))
                return;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(label);
            var group = Undo.GetCurrentGroup();
            try
            {
                var layout = GrayboxKit.LoadLayout();
                var settings = GrayboxDetailSettings.Load();
                var any = false;
                for (var i = 0; i < Locations.Length; i++)
                {
                    var scene = SceneManager.GetSceneByPath(GrayboxKit.ScenePath(Locations[i]));
                    if (!scene.isLoaded)
                    {
                        if (!openAll)
                            continue;
                        scene = GrayboxKit.OpenScene(Locations[i], true);
                    }

                    Apply(scene, layout, settings, allowed);
                    any = true;
                }

                if (!any)
                    Debug.LogWarning("[Detail] Нет открытых сцен локаций. Используйте Rebuild All.");

                SyncCore(allowed);
                Debug.Log($"[Detail] {label}: готово.");
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
            }
        }

        [MenuItem(Root + "Rebuild Open Scenes", priority = 1)]
        private static void RebuildOpen() => Run("Rebuild Details", false, true);

        [MenuItem(Root + "Rebuild All", priority = 2)]
        private static void RebuildAll() => Run("Rebuild All Details", true, true);

        [MenuItem(Root + "Clear All (clean graybox)", priority = 3)]
        private static void ClearAll() => Run("Clear Details", true, false);

        [MenuItem(Root + "Details Enabled", priority = 20)]
        private static void ToggleEnabled()
        {
            var settings = GrayboxDetailSettings.Load();
            settings.buildDetails = !settings.buildDetails;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            Debug.Log($"[Detail] Детали {(settings.buildDetails ? "включены" : "выключены")}. Пересоберите: Vesper → Detail → Rebuild All или Vesper → Graybox → Build All.");
        }

        [MenuItem(Root + "Details Enabled", true)]
        private static bool ToggleEnabledValidate()
        {
            var settings = AssetDatabase.LoadAssetAtPath<GrayboxDetailSettings>(GrayboxDetailSettings.AssetPath);
            Menu.SetChecked(Root + "Details Enabled", settings == null || settings.buildDetails);
            return true;
        }

        [MenuItem(Root + "Bake Textures", priority = 40)]
        private static void BakeTextures()
        {
            try
            {
                EnsureAssets(GrayboxDetailSettings.Load(), true);
                Debug.Log("[Detail] Текстуры, вывеска и материалы пересозданы.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
            }
        }

        [MenuItem(Root + "Select Settings", priority = 41)]
        private static void SelectSettings()
        {
            Selection.activeObject = GrayboxDetailSettings.Load();
            EditorGUIUtility.PingObject(Selection.activeObject);
        }
    }
}
