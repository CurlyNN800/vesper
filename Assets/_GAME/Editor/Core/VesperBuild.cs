using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;
using Vesper.Graybox;
using Vesper.Platform;

namespace Vesper.EditorSetup
{
    internal static class VesperBuild
    {
        private const string ExeName = "Vesper.exe";

        private static readonly string[] SceneNames = { "Core", "Forest", "Metro", "Base" };

        [MenuItem("Vesper/Build Windows", priority = 1)]
        private static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            Run(out var message);
            if (setup.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            EditorUtility.DisplayDialog("Vesper", message, "OK");
        }

        public static void Batch()
        {
            var ok = false;
            try
            {
                PrepareStory();
                ok = Run(out _);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void PrepareStory()
        {
            var texts = new Dictionary<string, string> {
                {"Note_Forest_HutDoor", "Всю ночь его трясло. Накрыл своей курткой. Под утро попросил отвернуть фонарь — говорит, в глазах всё ещё светло"},
                {"Note_Forest_HutInside", "Попросил его подержать фонарь, пока меняю бинт. Фонарь выпал. Он даже не почувствовал. Замотал потуже. Пошли дальше"},
                {"Note_Metro_Order", "При прорыве выходить через станцию в лес. Дежурному оставить путевые огни включёнными"},
                {"Note_Metro_Third", "Если разойдёмся в темноте, жду у дрезины. Ключ у меня. В этот раз точно у меня"}
            };
            foreach(var guid in AssetDatabase.FindAssets("t:NoteData", new[]{"Assets/_GAME/Data/Notes"}))
            {
                var note=AssetDatabase.LoadAssetAtPath<Vesper.Notes.NoteData>(AssetDatabase.GUIDToAssetPath(guid));
                if(note == null || !texts.TryGetValue(note.name,out var body)) continue;
                note.body=body;
                if(note.name=="Note_Forest_HutInside") note.title="Бинт";
                if(note.name=="Note_Metro_Order") note.title="Распоряжение";
                EditorUtility.SetDirty(note);
            }
            var hidden=new HashSet<string>{"Note_Forest_Track","Note_Forest_House2","Note_Forest_SwampPost","Note_Forest_Swamp","Note_Base_Shift"};
            foreach(var name in new[]{"Forest","Metro","Base"})
            {
                var scene=EditorSceneManager.OpenScene(GrayboxKit.ScenePath(name),OpenSceneMode.Single);
                foreach(var note in UnityEngine.Object.FindObjectsByType<Vesper.Notes.Note>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                {
                    if(note.Data==null) continue;
                    if(hidden.Contains(note.Data.name)) note.gameObject.SetActive(false);
                    else note.SetData(note.Data);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        public static void Check()
        {
            var ok = false;
            try
            {
                var problems = Validate();
                ok = problems.Count == 0;
                if (ok)
                    Debug.Log("[Build] Проверки пройдены, сборка не запускалась.");
                else
                    Debug.LogError("[Build] Сборка была бы остановлена:\n" + string.Join("\n", problems));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool Run(out string message)
        {
            var problems = Validate();
            if (problems.Count > 0)
            {
                message = "Сборка остановлена:\n" + string.Join("\n", problems);
                Debug.LogError($"[Build] {message}");
                return false;
            }

            var root = Directory.GetParent(Application.dataPath).FullName;
            var folder = Path.Combine(root, "Build");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, ExeName);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = SceneNames.Select(GrayboxKit.ScenePath).ToArray(),
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.CompressWithLz4HC
            });

            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                message = $"Сборка не удалась: {summary.result}, ошибок {summary.totalErrors}.";
                Debug.LogError($"[Build] {message}");
                return false;
            }

            message = $"Сборка готова: {path}, {summary.totalSize / (1024f * 1024f):0} МБ, {summary.totalTime.TotalSeconds:0} с, предупреждений {summary.totalWarnings}.";
            Debug.Log($"[Build] {message}");
            return true;
        }

        private static List<string> Validate()
        {
            var problems = new List<string>();
            foreach (var name in SceneNames)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GrayboxKit.ScenePath(name)) == null)
                    problems.Add($"Нет сцены {GrayboxKit.ScenePath(name)}.");
            }

            var xr = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (xr == null)
                problems.Add("Нет настроек XR Plug-in Management для Windows.");
            else if (!xr.InitManagerOnStart)
                problems.Add("Выключен Initialize XR on Startup (Project Settings → XR Plug-in Management, вкладка Windows). Без него шлем не запустится.");

            if (problems.Count > 0)
                return problems;

            EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"), OpenSceneMode.Single);
            var futurift = UnityEngine.Object.FindFirstObjectByType<FuturiftOutput>(FindObjectsInactive.Include);
            if (futurift == null)
                problems.Add("В Core нет FuturiftOutput. Капсула не получит команд.");
            else if (!futurift.gameObject.activeInHierarchy || !futurift.enabled)
                problems.Add("FuturiftOutput выключен в Core. Капсула не получит команд.");
            return problems;
        }
    }
}
