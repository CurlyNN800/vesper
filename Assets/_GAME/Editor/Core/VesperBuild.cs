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

        public static void Batch() => BatchTo("Build");

        internal static void BatchTo(string folder)
        {
            var ok = false;
            try
            {
                ok = Run(out _, folder);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void ValidateStory()
        {
            var required = new HashSet<string>
            {
                "Note_Forest_HutDoor", "Note_Forest_HutInside",
                "Note_Metro_Order", "Note_Metro_Third", "Note_Base_Journal"
            };
            foreach (var name in new[] { "Forest", "Metro", "Base" })
            {
                EditorSceneManager.OpenScene(GrayboxKit.ScenePath(name), OpenSceneMode.Single);
                foreach (var note in UnityEngine.Object.FindObjectsByType<Vesper.Notes.Note>(FindObjectsSortMode.None))
                {
                    if (note.Data != null && !string.IsNullOrWhiteSpace(note.Data.body))
                        required.Remove(note.Data.name);
                }
            }

            if (required.Count != 0)
                throw new InvalidOperationException("В сценах не найдены активные сюжетные записки: " + string.Join(", ", required));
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

        private static bool Run(out string message, string outputFolder = "Build")
        {
            var problems = Validate();
            if (problems.Count > 0)
            {
                message = "Сборка остановлена:\n" + string.Join("\n", problems);
                Debug.LogError($"[Build] {message}");
                return false;
            }

            var root = Directory.GetParent(Application.dataPath).FullName;
            var folder = Path.Combine(root, outputFolder);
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

            foreach (var name in new[] { "InfectedWorker", "InfectedGuard" })
            {
                var resource = "Infected/" + name;
                var model = Resources.Load<GameObject>(resource);
                var clips = Resources.LoadAll<AnimationClip>(resource);
                if (model == null || model.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
                    problems.Add($"Не импортировалась модель мутанта {name}.");
                foreach (var pose in new[] { "Idle", "Run", "Death" })
                    if (!clips.Any(clip => string.Equals(clip.name.Substring(clip.name.LastIndexOf('|') + 1), pose, StringComparison.OrdinalIgnoreCase)))
                        problems.Add($"У модели {name} отсутствует анимация {pose}.");
            }

            var xr = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (xr == null)
                problems.Add("Нет настроек XR Plug-in Management для Windows.");
            else if (!xr.InitManagerOnStart)
                problems.Add("Выключен Initialize XR on Startup (Project Settings → XR Plug-in Management, вкладка Windows). Без него шлем не запустится.");

            if (problems.Count > 0)
                return problems;

            try
            {
                ValidateStory();
            }
            catch (InvalidOperationException e)
            {
                problems.Add(e.Message);
            }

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
