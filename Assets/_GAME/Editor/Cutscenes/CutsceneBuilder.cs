using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Vesper.Cutscenes;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.EditorCutscenes
{
    internal static class CutsceneBuilder
    {
        public const string Folder = GrayboxKit.DataFolder + "/Cutscenes";
        public const string SignalFolder = Folder + "/Signals";
        public const string MaterialFolder = "Assets/_GAME/Materials/Cutscenes";

        private static readonly string[] SignalNames =
        {
            "Heartbeat", "Gunshot", "PlatformTilt", "Blink", "Black", "FadeOut", "FadeIn", "TitleOn", "TitleOff", "HoldDraisine", "ReleaseDraisine"
        };

        [MenuItem("Vesper/Cutscenes/Rebuild Cutscenes", priority = 80)]
        private static void RebuildMenu()
        {
            if (!GrayboxKit.PrepareScenes(ForestGraybox.SceneName, BaseGraybox.SceneName))
                return;
            RebuildAll();
        }

        public static void RebuildAll()
        {
            var layout = GrayboxKit.LoadLayout();
            WithScene(ForestGraybox.SceneName, scene => BuildPrologue(scene, layout));
            WithScene(BaseGraybox.SceneName, scene => BuildFinale(scene, layout));
            AssetDatabase.SaveAssets();
        }

        private static void WithScene(string sceneName, System.Action<Scene> build)
        {
            var path = GrayboxKit.ScenePath(sceneName);
            var scene = SceneManager.GetSceneByPath(path);
            var opened = !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            build(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
        }

        private static Dictionary<string, SignalAsset> Signals()
        {
            GrayboxKit.EnsureFolder(SignalFolder);
            var result = new Dictionary<string, SignalAsset>();
            foreach (var name in SignalNames)
            {
                var path = $"{SignalFolder}/{name}.signal";
                var signal = AssetDatabase.LoadAssetAtPath<SignalAsset>(path);
                if (signal == null)
                {
                    signal = ScriptableObject.CreateInstance<SignalAsset>();
                    AssetDatabase.CreateAsset(signal, path);
                }

                result[name] = signal;
            }

            return result;
        }

        private static Material OverlayMaterial(string name, Color color, bool alpha, int queue)
        {
            GrayboxKit.EnsureFolder(MaterialFolder);
            var path = $"{MaterialFolder}/{name}.mat";
            var shader = Shader.Find("Vesper/Overlay");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_Color", color);
            material.SetFloat("_UseAlpha", alpha ? 1f : 0f);
            material.renderQueue = queue;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Transform FindMarker(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }

            return null;
        }

        private class Builder
        {
            public TimelineAsset timeline;
            public SignalTrack signals;
            public PlayableDirector director;
            public CutsceneHooks hooks;
            public SignalReceiver receiver;
            public Dictionary<string, SignalAsset> assets;
            public readonly HashSet<string> bound = new HashSet<string>();

            public void Emit(float time, string signal)
            {
                var emitter = signals.CreateMarker<SignalEmitter>(time);
                emitter.asset = assets[signal];
                emitter.retroactive = false;
                emitter.emitOnce = true;
                if (bound.Add(signal))
                    receiver.AddReaction(assets[signal], Reaction(signal));
            }

            private UnityEvent Reaction(string signal)
            {
                var reaction = new UnityEvent();
                UnityAction action = signal switch
                {
                    "Heartbeat" => hooks.Heartbeat,
                    "Gunshot" => hooks.Gunshot,
                    "PlatformTilt" => hooks.PlatformTilt,
                    "Blink" => hooks.Blink,
                    "Black" => hooks.Black,
                    "FadeOut" => hooks.FadeOut,
                    "FadeIn" => hooks.FadeIn,
                    "TitleOn" => hooks.TitleOn,
                    "TitleOff" => hooks.TitleOff,
                    "HoldDraisine" => hooks.HoldDraisine,
                    _ => hooks.ReleaseDraisine
                };
                UnityEventTools.AddPersistentListener(reaction, action);
                return reaction;
            }

            public void Activation(GameObject target, string name, float start, float duration, ActivationTrack.PostPlaybackState after)
            {
                var track = timeline.CreateTrack<ActivationTrack>(null, name);
                track.postPlaybackState = after;
                var clip = track.CreateDefaultClip();
                clip.start = start;
                clip.duration = duration;
                director.SetGenericBinding(track, target);
                target.SetActive(false);
            }
        }

        private static Builder Begin(Scene scene, string id, Vector3 position, Quaternion rotation, float duration)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Cutscene_" + id)
                    Object.DestroyImmediate(root);
            }

            GrayboxKit.EnsureFolder(Folder);
            var path = $"{Folder}/{id}.playable";
            if (AssetDatabase.LoadAssetAtPath<TimelineAsset>(path) != null)
                AssetDatabase.DeleteAsset(path);
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, path);
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = duration;

            var previous = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            var go = new GameObject("Cutscene_" + id);
            SceneManager.SetActiveScene(previous);
            go.transform.SetPositionAndRotation(position, rotation);
            var director = go.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;
            director.playableAsset = timeline;
            var receiver = go.AddComponent<SignalReceiver>();
            var hooks = go.AddComponent<CutsceneHooks>();
            hooks.Setup(id, OverlayMaterial("Overlay_Shell", Color.black, false, 4000), OverlayMaterial("Overlay_Text", Color.white, true, 4001));

            var signals = timeline.CreateTrack<SignalTrack>(null, "Signals");
            director.SetGenericBinding(signals, receiver);
            return new Builder { timeline = timeline, signals = signals, director = director, hooks = hooks, receiver = receiver, assets = Signals() };
        }

        private static GameObject Placeholder(Transform parent, string name, PrimitiveType type, Vector3 local, Vector3 scale, GrayMat mat)
        {
            var go = GrayboxKit.Primitive(type, parent, name, mat, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            return go;
        }

        private static void BuildPrologue(Scene scene, LevelLayout layout)
        {
            var marker = FindMarker(scene, "Marker_Prologue");
            var position = marker != null ? marker.position : layout.Evaluate(layout.forest, 20f).position;
            var rotation = marker != null ? marker.rotation : Quaternion.identity;
            var b = Begin(scene, "Prologue", position, rotation, 14f);

            var stranger = GrayboxKit.Group(b.director.transform, "Stranger");
            stranger.transform.localPosition = new Vector3(0f, 0f, -0.6f);
            Placeholder(stranger.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.95f, 0f), new Vector3(0.5f, 0.95f, 0.4f), GrayMat.Props);
            Placeholder(stranger.transform, "Lantern", PrimitiveType.Cube, new Vector3(0.3f, 0.9f, 0.15f), new Vector3(0.12f, 0.2f, 0.12f), GrayMat.Lamp);

            b.Emit(0f, "HoldDraisine");
            b.Emit(0.02f, "Black");
            b.Emit(0.6f, "Heartbeat");
            b.Emit(1.4f, "Heartbeat");
            b.Emit(2.2f, "Heartbeat");
            b.Emit(2.5f, "FadeIn");
            b.Activation(stranger, "Stranger", 4f, 7f, ActivationTrack.PostPlaybackState.Inactive);
            b.Emit(5f, "Blink");
            b.Emit(7.5f, "Blink");
            b.Emit(9f, "PlatformTilt");
            b.Emit(13.5f, "ReleaseDraisine");
            Debug.Log($"[Cutscene] Prologue собран в {scene.name} у {(marker != null ? marker.name : "пути")}");
        }

        private static void BuildFinale(Scene scene, LevelLayout layout)
        {
            var marker = FindMarker(scene, "Marker_Transmitter");
            var end = layout.Evaluate(layout.baseTrack, layout.baseTrack.length - 1.5f);
            var position = marker != null ? marker.position : end.position;
            var rotation = marker != null ? marker.rotation : end.FlatRotation;
            var b = Begin(scene, "Finale", position, rotation, 20f);

            var grave = GrayboxKit.Group(b.director.transform, "Grave");
            grave.transform.localPosition = new Vector3(0f, 0f, -1.9f);
            grave.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Placeholder(grave.transform, "Mound", PrimitiveType.Cube, new Vector3(0f, 0.15f, 0f), new Vector3(0.9f, 0.35f, 2f), GrayMat.Ground);
            Placeholder(grave.transform, "Cross_Post", PrimitiveType.Cube, new Vector3(0f, 0.6f, 1.1f), new Vector3(0.08f, 1.3f, 0.08f), GrayMat.Wood);
            Placeholder(grave.transform, "Cross_Bar", PrimitiveType.Cube, new Vector3(0f, 0.95f, 1.1f), new Vector3(0.6f, 0.08f, 0.08f), GrayMat.Wood);

            b.Emit(0f, "HoldDraisine");
            foreach (var t in new[] { 1f, 2f, 2.8f, 3.4f, 3.9f })
                b.Emit(t, "Heartbeat");
            b.Emit(4.5f, "Blink");
            b.Activation(grave, "Grave", 4.7f, 15.3f, ActivationTrack.PostPlaybackState.Active);
            b.Emit(7f, "PlatformTilt");
            b.Emit(8f, "Heartbeat");
            b.Emit(8.5f, "Heartbeat");
            b.Emit(11f, "Gunshot");
            b.Emit(11.05f, "FadeOut");
            b.Emit(11.1f, "PlatformTilt");
            b.Emit(13f, "TitleOn");
            Debug.Log($"[Cutscene] Finale собран в {scene.name} у {(marker != null ? marker.name : "конца пути")}");
        }
    }
}
