using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Vesper.EditorEnemies;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Graybox;

namespace Vesper.EditorFinale
{
    internal static class BaseFinaleBuilder
    {
        public const string RootName = "Finale_Base";

        [MenuItem("Vesper/Finale/Rebuild Transmitter", priority = 85)]
        private static void RebuildMenu()
        {
            if (!GrayboxKit.PrepareScenes(BaseGraybox.SceneName))
                return;
            Rebuild();
        }

        public static void Rebuild()
        {
            var path = GrayboxKit.ScenePath(BaseGraybox.SceneName);
            var scene = SceneManager.GetSceneByPath(path);
            var opened = !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            Build(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
        }

        private static Transform Find(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }

            return null;
        }

        private static void Build(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == RootName)
                {
                    Object.DestroyImmediate(root);
                    continue;
                }

                foreach (var trigger in root.GetComponentsInChildren<PlayerTrigger>(true))
                {
                    if (trigger.Kind != TrackEventKind.Finale)
                        continue;
                    Debug.Log($"[Finale] Удалён старый триггер финала «{trigger.name}» (титр при входе в радиорубку).");
                    Object.DestroyImmediate(trigger.gameObject);
                }
            }

            var marker = Find(scene, "Marker_Transmitter");
            if (marker == null)
            {
                Debug.LogError("[Finale] В Base нет Marker_Transmitter.");
                return;
            }

            var forward = Vector3.ProjectOnPlane(marker.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            Vector3 Local(float dx, float dy, float dz) => marker.position + forward * dx + Vector3.up * dy - right * dz;

            var previous = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            var rootGo = new GameObject(RootName);
            SceneManager.SetActiveScene(previous);

            var metal = MutantPrefabBuilder.Mat("Transmitter_Metal", new Color(0.2f, 0.22f, 0.2f), Color.black);
            var dark = MutantPrefabBuilder.Mat("Transmitter_Dark", new Color(0.05f, 0.05f, 0.05f), Color.black);
            var lampMat = MutantPrefabBuilder.Mat("Transmitter_Lamp", new Color(0.55f, 0.1f, 0.08f), new Color(0.6f, 0.06f, 0.02f));
            var handleMat = MutantPrefabBuilder.Mat("Transmitter_Handle", new Color(0.55f, 0.08f, 0.06f), Color.black);

            var transmitterGo = new GameObject("Transmitter_Vesper");
            transmitterGo.transform.SetParent(rootGo.transform, false);
            transmitterGo.transform.SetPositionAndRotation(Local(0.47f, 1.1f, 0f), Quaternion.LookRotation(-forward, Vector3.up));
            var t = transmitterGo.transform;

            Part(PrimitiveType.Cube, t, "Panel", new Vector3(0f, 0f, -0.02f), new Vector3(0.62f, 0.42f, 0.05f), metal);
            for (var i = 0; i < 3; i++)
                Part(PrimitiveType.Cylinder, t, $"Dial_{i}", new Vector3(-0.2f + i * 0.13f, 0.11f, 0.01f), new Vector3(0.07f, 0.01f, 0.07f), dark, Quaternion.Euler(90f, 0f, 0f));
            var lamp = Part(PrimitiveType.Sphere, t, "Lamp", new Vector3(0.21f, 0.12f, 0.01f), Vector3.one * 0.05f, lampMat);
            Part(PrimitiveType.Cube, t, "Lever_Base", new Vector3(0.12f, -0.07f, 0.02f), new Vector3(0.09f, 0.12f, 0.04f), dark);

            var pivot = new GameObject("Lever_Pivot").transform;
            pivot.SetParent(t, false);
            pivot.localPosition = new Vector3(0.12f, -0.07f, 0.04f);
            Part(PrimitiveType.Cube, pivot, "Lever_Arm", new Vector3(0f, 0.07f, 0f), new Vector3(0.02f, 0.14f, 0.02f), metal);
            Part(PrimitiveType.Sphere, pivot, "Lever_Knob", new Vector3(0f, 0.15f, 0f), Vector3.one * 0.045f, handleMat);

            var leverGo = new GameObject("Lever_Interactable");
            leverGo.transform.SetParent(pivot, false);
            leverGo.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            var box = leverGo.AddComponent<BoxCollider>();
            box.size = new Vector3(0.12f, 0.2f, 0.12f);
            var lever = leverGo.AddComponent<XRSimpleInteractable>();
            lever.selectMode = InteractableSelectMode.Single;

            var label = new GameObject("Label");
            label.transform.SetParent(t, false);
            label.transform.localPosition = new Vector3(-0.07f, -0.08f, 0.03f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var text = label.AddComponent<TextMesh>();
            text.text = "«ВЕСПЕР»";
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 64;
            text.characterSize = 0.0045f;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = new Color(0.85f, 0.8f, 0.65f);
            label.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;

            var slot = new GameObject("RadioSlot").transform;
            slot.SetParent(rootGo.transform, false);
            slot.SetPositionAndRotation(Local(-2.3f, 0.75f, -2.5f), Quaternion.LookRotation(-forward, Vector3.up));

            var transmitter = transmitterGo.AddComponent<Transmitter>();
            transmitter.Setup(lever, pivot, lamp.GetComponent<Renderer>(), slot);

            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(t, false);
            glow.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            glow.type = LightType.Point;
            glow.range = 2.2f;
            glow.intensity = 0.6f;
            glow.color = new Color(1f, 0.5f, 0.3f);
            glow.shadows = LightShadows.None;

            Debug.Log($"[Finale] Передатчик «Веспер» собран в {scene.name}, место под рацию: {slot.position}");
        }

        private static GameObject Part(PrimitiveType type, Transform parent, string name, Vector3 local, Vector3 scale, Material material, Quaternion? rotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
    }
}
