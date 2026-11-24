using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vesper.Detail;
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
        private const float MoveSpeed = 3f;

        [MenuItem("Vesper/Setup Core", priority = 0)]
        private static void SetupMenu() => Setup();

        public static bool Setup()
        {
            if (!GrayboxKit.PrepareScenes(SceneName))
                return false;

            var rigPrefab = LoadPrefab(XROriginPrefabGuid, "XR Origin (XR Rig)");
            var simulatorPrefab = LoadPrefab(DeviceSimulatorPrefabGuid, "XR Device Simulator");
            if (rigPrefab == null || simulatorPrefab == null)
                return false;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Setup Core");
            var group = Undo.GetCurrentGroup();
            try
            {
                var scene = GrayboxKit.OpenScene(SceneName, false);
                var layout = GrayboxKit.LoadLayout();
                var root = GrayboxKit.BeginRoot(scene, RootName);
                var t = root.transform;

                var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, t);
                rig.name = "XR Origin (XR Rig)";
                ConfigureRig(rig);

                var simulator = (GameObject)PrefabUtility.InstantiatePrefab(simulatorPrefab, t);
                simulator.name = "XR Device Simulator";
                simulator.SetActive(false);

                BuildPlatform(t);
                GrayboxKit.Group(t, "DesktopMode").AddComponent<Vesper.Desktop.DesktopMode>();

                var mover = GrayboxDraisine.Build(t, layout);

                var streamerGo = GrayboxKit.Group(t, "LevelStreamer");
                var streamer = streamerGo.AddComponent<LevelStreamer>();
                var serialized = new SerializedObject(streamer);
                serialized.FindProperty("layout").objectReferenceValue = layout;
                serialized.FindProperty("progressSource").objectReferenceValue = mover;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var events = Vesper.EditorEvents.TrackEventBuilder.Load();
                if (events.events.Count == 0)
                    events = Vesper.EditorEvents.TrackEventBuilder.Rebuild();
                var directorGo = GrayboxKit.Group(t, "EventDirector");
                directorGo.AddComponent<Vesper.Events.EventDirector>().Setup(events, mover);
                directorGo.AddComponent<Vesper.Events.LoopController>().Setup(layout);
                directorGo.AddComponent<Vesper.Cutscenes.CutscenePlayer>();
                var gameplay = GrayboxKit.Group(t, "Gameplay");
                gameplay.AddComponent<Vesper.Debugging.DebugHotkeys>();
                gameplay.AddComponent<Vesper.Finale.BaseArrival>().Setup(layout);
                gameplay.AddComponent<Vesper.Combat.PlayerHealth>();
                gameplay.AddComponent<Vesper.Combat.HitVignette>();
                gameplay.AddComponent<Vesper.Audio.AudioManager>();
                gameplay.AddComponent<Vesper.UI.GameFlow>();
                gameplay.AddComponent<Vesper.Visuals.GlitchLook>();
                gameplay.AddComponent<PlayerRecenter>();
                gameplay.AddComponent<Vesper.Combat.ControllerHaptics>();
                gameplay.AddComponent<Vesper.Events.DarkHourDirector>();
                gameplay.AddComponent<Vesper.UI.DemoMode>();
                gameplay.AddComponent<StartOnFoot>();
                gameplay.AddComponent<Vesper.Combat.WeaponMount>();
                gameplay.AddComponent<Vesper.Finale.FinaleSequence>();
                AddImmersion(gameplay);
                Vesper.EditorCutscenes.VideoCutsceneBuilder.Build(t);
                var mutants = GrayboxKit.Group(t, "Mutants");
                var spawner = mutants.AddComponent<Vesper.Enemies.MutantSpawner>();
                spawner.Setup(Vesper.EditorEnemies.MutantPrefabBuilder.Build(), layout, mover);
                mutants.AddComponent<Vesper.Enemies.TunnelAmbush>().Setup(spawner, layout);

                if (!AssignLayout(root))
                    return false;

                GrayboxKit.EndRoot(scene, root);
                DetailLayer.SyncCoreScene(scene);
                OrderBuildSettings(layout);
                Debug.Log("[Core] Core.unity собрана.");
                return true;
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
                EditorUtility.ClearProgressBar();
            }
        }

        private static void AddImmersion(GameObject target)
        {
            Require<Vesper.Combat.HapticsOutput>(target);
            Require<Vesper.Visuals.MetroVolumetrics>(target);
            Require<Vesper.Visuals.LocationGrade>(target);
            Require<Vesper.Visuals.AirParticles>(target);
            Require<Vesper.Visuals.PuddleReflections>(target);
            Require<Vesper.Visuals.BaseBounce>(target);
        }

        private static void Require<T>(GameObject target) where T : Component
        {
            if (target.GetComponent<T>() == null)
                target.AddComponent<T>();
        }

        public static bool ApplyOperatorSetup()
        {
            var scene = EditorSceneManager.OpenScene(GrayboxKit.ScenePath(SceneName), OpenSceneMode.Single);
            var flow = Object.FindFirstObjectByType<Vesper.UI.GameFlow>(FindObjectsInactive.Include);
            if (flow == null)
            {
                Debug.LogError("[Core] В Core нет GameFlow.");
                return false;
            }

            if (flow.GetComponent<PlayerRecenter>() == null)
                flow.gameObject.AddComponent<PlayerRecenter>();
            if (flow.GetComponent<Vesper.Combat.ControllerHaptics>() == null)
                flow.gameObject.AddComponent<Vesper.Combat.ControllerHaptics>();
            if (flow.GetComponent<Vesper.Events.DarkHourDirector>() == null)
                flow.gameObject.AddComponent<Vesper.Events.DarkHourDirector>();
            if (flow.GetComponent<Vesper.UI.DemoMode>() == null)
                flow.gameObject.AddComponent<Vesper.UI.DemoMode>();
            if (flow.GetComponent<StartOnFoot>() == null)
                flow.gameObject.AddComponent<StartOnFoot>();
            if (flow.GetComponent<Vesper.Combat.WeaponMount>() == null)
                flow.gameObject.AddComponent<Vesper.Combat.WeaponMount>();
            if (flow.GetComponent<Vesper.Finale.FinaleSequence>() == null)
                flow.gameObject.AddComponent<Vesper.Finale.FinaleSequence>();
            AddImmersion(flow.gameObject);

            foreach (var simulator in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRDeviceSimulator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                simulator.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(simulator.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            return EditorSceneManager.SaveScene(scene);
        }

        private const string LayoutPropertyType = "PPtr<$" + nameof(LevelLayout) + ">";

        private static bool AssignLayout(GameObject root)
        {
            var layout = AssetDatabase.LoadAssetAtPath<LevelLayout>(GrayboxKit.LayoutPath);
            if (layout == null)
            {
                Debug.LogError($"[Core] Не найден {GrayboxKit.LayoutPath}.");
                return false;
            }

            var missing = 0;
            foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null)
                    continue;

                var serialized = new SerializedObject(component);
                var property = serialized.GetIterator();
                while (property.NextVisible(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.type != LayoutPropertyType)
                        continue;
                    if (property.objectReferenceValue == null)
                        property.objectReferenceValue = layout;
                    if (property.objectReferenceValue == null)
                    {
                        missing++;
                        Debug.LogError($"[Core] {component.GetType().Name}.{property.propertyPath}: не удалось назначить LevelLayout.", component);
                    }
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return missing == 0;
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
            var futuriftGo = GrayboxKit.Group(platform.transform, "FuturiftOutput");
            var futurift = futuriftGo.AddComponent<FuturiftOutput>();
            var motion = platform.AddComponent<PlatformMotion>();

            var serializedBroadcaster = new SerializedObject(broadcaster);
            var outputs = serializedBroadcaster.FindProperty("outputs");
            outputs.arraySize = 2;
            outputs.GetArrayElementAtIndex(0).objectReferenceValue = emulator;
            outputs.GetArrayElementAtIndex(1).objectReferenceValue = futurift;
            serializedBroadcaster.ApplyModifiedPropertiesWithoutUndo();

            var serializedKeyboard = new SerializedObject(keyboard);
            serializedKeyboard.FindProperty("outputBehaviour").objectReferenceValue = broadcaster;
            serializedKeyboard.FindProperty("driveOutput").boolValue = false;
            serializedKeyboard.ApplyModifiedPropertiesWithoutUndo();

            var serializedMotion = new SerializedObject(motion);
            serializedMotion.FindProperty("outputBehaviour").objectReferenceValue = broadcaster;
            serializedMotion.FindProperty("keyboard").objectReferenceValue = keyboard;
            serializedMotion.ApplyModifiedPropertiesWithoutUndo();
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
