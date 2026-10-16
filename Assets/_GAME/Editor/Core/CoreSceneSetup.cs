using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vesper.Graybox;
using Vesper.Level;
using Vesper.Platform;

namespace Vesper.EditorSetup
{
    internal static class CoreSceneSetup
    {
        public const string SceneName = "Core";
        public const string RootName = "Core";

        private const string XROriginPrefabGuid = "f6336ac4ac8b4d34bc5072418cdc62a0";
        private const string DeviceSimulatorPrefabGuid = "18ddb545287c546e19cc77dc9fbb2189";
        private const float MoveSpeed = 1.5f;

        [MenuItem("Vesper/Setup Core", priority = 0)]
        private static void Setup()
        {
            if (!GrayboxKit.PrepareScenes(SceneName))
                return;

            var rigPrefab = LoadPrefab(XROriginPrefabGuid, "XR Origin (XR Rig)");
            var simulatorPrefab = LoadPrefab(DeviceSimulatorPrefabGuid, "XR Device Simulator");
            if (rigPrefab == null || simulatorPrefab == null)
                return;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Setup Core");
            var group = Undo.GetCurrentGroup();
            try
            {
                var layout = GrayboxKit.LoadLayout();
                var scene = GrayboxKit.OpenScene(SceneName, false);
                var root = GrayboxKit.BeginRoot(scene, RootName);
                var t = root.transform;

                var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, t);
                rig.name = "XR Origin (XR Rig)";
                ConfigureRig(rig);

                var simulator = (GameObject)PrefabUtility.InstantiatePrefab(simulatorPrefab, t);
                simulator.name = "XR Device Simulator";

                BuildPlatform(t);

                var mover = GrayboxDraisine.Build(t, layout);

                var streamerGo = GrayboxKit.Group(t, "LevelStreamer");
                var streamer = streamerGo.AddComponent<LevelStreamer>();
                var serialized = new SerializedObject(streamer);
                serialized.FindProperty("layout").objectReferenceValue = layout;
                serialized.FindProperty("progressSource").objectReferenceValue = mover;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                GrayboxKit.EndRoot(scene, root);
                OrderBuildSettings(layout);
                Debug.Log("[Core] Core.unity собрана.");
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
                EditorUtility.ClearProgressBar();
            }
        }

        private static GameObject LoadPrefab(string guid, string label)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                Debug.LogError($"[Core] Не найден префаб «{label}» из XRI Samples. Импортируйте Starter Assets и XR Device Simulator.");
            return prefab;
        }

        private static void ConfigureRig(GameObject rig)
        {
            var moveSet = false;
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Teleportation")
                {
                    t.gameObject.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                }

                if (t.name != "Move")
                    continue;

                foreach (var component in t.GetComponents<MonoBehaviour>())
                {
                    var serialized = new SerializedObject(component);
                    var speed = serialized.FindProperty("m_MoveSpeed");
                    if (speed == null)
                        continue;
                    speed.floatValue = MoveSpeed;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    moveSet = true;
                }
            }

            if (!moveSet)
                Debug.LogWarning("[Core] В XR Origin не найден Move с m_MoveSpeed — скорость не изменена.");
        }

        private static void BuildPlatform(Transform parent)
        {
            var platform = GrayboxKit.Group(parent, "Platform");
            var broadcaster = platform.AddComponent<PlatformOutputBroadcaster>();
            var keyboard = platform.AddComponent<PlatformEmulatorKeyboard>();
            var emulator = GrayboxKit.Group(platform.transform, "PlatformEmulator").AddComponent<PlatformEmulator>();

            var serializedBroadcaster = new SerializedObject(broadcaster);
            var outputs = serializedBroadcaster.FindProperty("outputs");
            outputs.arraySize = 1;
            outputs.GetArrayElementAtIndex(0).objectReferenceValue = emulator;
            serializedBroadcaster.ApplyModifiedPropertiesWithoutUndo();

            var serializedKeyboard = new SerializedObject(keyboard);
            serializedKeyboard.FindProperty("outputBehaviour").objectReferenceValue = broadcaster;
            serializedKeyboard.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void OrderBuildSettings(LevelLayout layout)
        {
            var ordered = new[] { SceneName, layout.forestScene, layout.metroScene, layout.baseScene }
                .Select(GrayboxKit.ScenePath)
                .Where(p => AssetDatabase.LoadAssetAtPath<SceneAsset>(p) != null)
                .ToList();

            var scenes = ordered.Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            scenes.AddRange(EditorBuildSettings.scenes.Where(s => !ordered.Contains(s.path)));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
