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
            "Heartbeat", "Gunshot", "PlatformTilt", "Blink", "Black", "FadeOut", "FadeIn", "TitleOn", "TitleOff", "HoldDraisine", "ReleaseDraisine",
            "FinaleShot", "Pulse", "RadioBeep", "Silence", "Struggle", "Growl", "Voice", "RadioStatic", "MemoryOn", "MemoryOff",
            "PoisonBeep", "Glitch", "GlitchHard", "Reveal", "Decay", "Subtitle", "Shovel"
        };

        [MenuItem("Vesper/Cutscenes/Rebuild Cutscenes", priority = 80)]
        private static void RebuildMenu()
        {
            if (!GrayboxKit.PrepareScenes(ForestGraybox.SceneName, MetroGraybox.SceneName, BaseGraybox.SceneName))
                return;
            RebuildAll();
        }

        public static void RebuildAll()
        {
            var layout = GrayboxKit.LoadLayout();
            WithScene(ForestGraybox.SceneName, scene => BuildPrologue(scene, layout));
            WithScene(BaseGraybox.SceneName, scene => BuildFinale(scene, layout));
            WithScene(MetroGraybox.SceneName, scene => BuildFlashback(scene, "Flashback_Metro", Flashback.Metro));
            WithScene(BaseGraybox.SceneName, scene => BuildFlashback(scene, "Flashback_Bunker", Flashback.Bunker));
            WithScene(ForestGraybox.SceneName, scene => BuildFlashback(scene, "Flashback_Forest", Flashback.Forest));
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
            private readonly List<string> lines = new List<string>();
            private readonly List<float> seconds = new List<float>();

            public void Say(float time, string text, float duration)
            {
                Emit(time, "Voice");
                Emit(time, "Subtitle");
                lines.Add(text);
                seconds.Add(duration);
                hooks.SetSubtitles(lines.ToArray(), seconds.ToArray());
            }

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
                    "FinaleShot" => hooks.FinaleShot,
                    "Pulse" => hooks.Pulse,
                    "RadioBeep" => hooks.RadioBeep,
                    "Silence" => hooks.Silence,
                    "Struggle" => hooks.Struggle,
                    "Growl" => hooks.Growl,
                    "Voice" => hooks.Voice,
                    "RadioStatic" => hooks.RadioStatic,
                    "MemoryOn" => hooks.MemoryOn,
                    "MemoryOff" => hooks.MemoryOff,
                    "PoisonBeep" => hooks.PoisonBeep,
                    "Glitch" => hooks.Glitch,
                    "GlitchHard" => hooks.GlitchHard,
                    "Reveal" => hooks.Reveal,
                    "Decay" => hooks.Decay,
                    "Subtitle" => hooks.Subtitle,
                    "Shovel" => hooks.Shovel,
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

        private enum Flashback
        {
            Metro,
            Bunker,
            Forest
        }

        private static GameObject Silhouette(Transform parent, string name, Vector3 local, float yaw, float height = 1.8f, bool kneel = false)
        {
            var root = GrayboxKit.Group(parent, name);
            root.transform.localPosition = local;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var shadow = Vesper.EditorEnemies.MutantPrefabBuilder.Mat("Cutscene_Shadow", new Color(0.02f, 0.02f, 0.025f), Color.black);
            var body = kneel ? height * 0.6f : height;
            Part(root.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, body * 0.45f, 0f), new Vector3(0.45f, body * 0.42f, 0.32f), shadow);
            Part(root.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, body * 0.92f, 0.02f), Vector3.one * 0.24f, shadow);
            return root;
        }

        private static GameObject MutantShape(Transform parent, string name, Vector3 local, float yaw)
        {
            var root = GrayboxKit.Group(parent, name);
            root.transform.localPosition = local;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var skin = Vesper.EditorEnemies.MutantPrefabBuilder.Mat("Mutant_Skin", new Color(0.32f, 0.16f, 0.13f), Color.black);
            var eyes = Vesper.EditorEnemies.MutantPrefabBuilder.Mat("Mutant_Eyes", new Color(0.4f, 0.02f, 0.02f), new Color(4f, 0.25f, 0.1f));
            Part(root.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.95f, 0f), new Vector3(0.7f, 0.95f, 0.6f), skin, Quaternion.Euler(25f, 0f, 0f));
            Part(root.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.6f, 0.45f), new Vector3(0.36f, 0.34f, 0.4f), skin);
            Part(root.transform, "Eye_L", PrimitiveType.Sphere, new Vector3(-0.09f, 1.65f, 0.63f), Vector3.one * 0.07f, eyes);
            Part(root.transform, "Eye_R", PrimitiveType.Sphere, new Vector3(0.09f, 1.65f, 0.63f), Vector3.one * 0.07f, eyes);
            return root;
        }

        private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 local, Vector3 scale, Material material, Quaternion? rotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static void BuildPrologue(Scene scene, LevelLayout layout)
        {
            var marker = FindMarker(scene, "Marker_Prologue");
            var position = marker != null ? marker.position : layout.Evaluate(layout.forest, 20f).position;
            var rotation = marker != null ? marker.rotation : Quaternion.identity;
            var b = Begin(scene, "Prologue", position, rotation, 16f);
            var t = b.director.transform;

            var mutant = MutantShape(t, "Mutant", new Vector3(0.7f, 0f, 2.6f), 200f);
            var comrade = Silhouette(t, "Comrade_Fight", new Vector3(-0.9f, 0f, 2.2f), 150f);
            Placeholder(comrade.transform, "Rifle", PrimitiveType.Cube, new Vector3(0.2f, 1.25f, 0.45f), new Vector3(0.05f, 0.05f, 0.9f), GrayMat.Metal);
            var stranger = Silhouette(t, "Comrade_Wake", new Vector3(0.55f, 0f, 1.1f), 200f, 1.8f, true);
            Placeholder(stranger.transform, "Lantern", PrimitiveType.Cube, new Vector3(0.3f, 0.6f, 0.15f), new Vector3(0.12f, 0.2f, 0.12f), GrayMat.Lamp);

            b.Emit(0f, "HoldDraisine");
            b.Emit(0.02f, "Black");
            b.Emit(0.5f, "Struggle");
            b.Emit(1.4f, "Growl");
            b.Emit(2.2f, "Struggle");
            b.Emit(3f, "Blink");
            b.Activation(mutant, "Mutant", 3f, 3.4f, ActivationTrack.PostPlaybackState.Inactive);
            b.Activation(comrade, "Comrade_Fight", 3f, 3.4f, ActivationTrack.PostPlaybackState.Inactive);
            b.Emit(3.4f, "Growl");
            b.Emit(4.2f, "PlatformTilt");
            b.Emit(4.6f, "Gunshot");
            b.Emit(5.1f, "Gunshot");
            b.Emit(5.4f, "Struggle");
            b.Emit(6.4f, "FadeOut");
            b.Emit(7.5f, "Heartbeat");
            b.Emit(8.6f, "Heartbeat");
            b.Emit(9.8f, "Heartbeat");
            b.Emit(10.2f, "FadeIn");
            b.Activation(stranger, "Comrade_Wake", 10.2f, 4.3f, ActivationTrack.PostPlaybackState.Inactive);
            b.Say(11f, "Живой. Вставай, дрезина цела. До базы надо успеть затемно.", 3.4f);
            b.Emit(12f, "Blink");
            b.Emit(13.6f, "Blink");
            b.Emit(15.5f, "ReleaseDraisine");
            Debug.Log($"[Cutscene] Prologue собран в {scene.name}");
        }

        private static void BuildFinale(Scene scene, LevelLayout layout)
        {
            var marker = FindMarker(scene, "Marker_Transmitter");
            var end = layout.Evaluate(layout.baseTrack, layout.baseTrack.length - 1.5f);
            var position = marker != null ? marker.position : end.position;
            var rotation = marker != null ? marker.rotation : end.FlatRotation;
            var b = Begin(scene, "Finale", position, rotation, 40f);
            b.hooks.SetTitle("vesper", new Color(0.42f, 0.01f, 0.01f), 2.4f);
            b.hooks.SetReveal("СИМУЛЯЦИЯ", "ПРОГОН 47 — ОБЪЕКТ НЕ ВЫЖИЛ", "ЗАВЕРШИТЬ ПРОГОН?");
            var t = b.director.transform;

            var grave = GrayboxKit.Group(t, "Grave");
            grave.transform.localPosition = new Vector3(0f, 0f, 1.9f);
            if (!FinaleProps.Try("Mound", () => FinaleProps.Mound(grave.transform)))
                Placeholder(grave.transform, "Mound", PrimitiveType.Cube, new Vector3(0f, 0.15f, 0f), new Vector3(0.9f, 0.35f, 2f), GrayMat.Ground);
            if (!FinaleProps.Try("Cross", () => FinaleProps.Cross(grave.transform, new Vector3(0f, 0f, 1.1f))))
            {
                Placeholder(grave.transform, "Cross_Post", PrimitiveType.Cube, new Vector3(0f, 0.6f, 1.1f), new Vector3(0.08f, 1.3f, 0.08f), GrayMat.Wood);
                Placeholder(grave.transform, "Cross_Bar", PrimitiveType.Cube, new Vector3(0f, 0.95f, 1.1f), new Vector3(0.6f, 0.08f, 0.08f), GrayMat.Wood);
            }

            if (!FinaleProps.Try("Radio", () => FinaleProps.Radio(grave.transform, new Vector3(0.25f, 0.235f, -0.6f), new Vector3(5f, 14f, 4f))))
            {
                Placeholder(grave.transform, "Radio", PrimitiveType.Cube, new Vector3(0.25f, 0.4f, -0.6f), new Vector3(0.12f, 0.22f, 0.07f), GrayMat.Metal);
                Placeholder(grave.transform, "Radio_Lamp", PrimitiveType.Sphere, new Vector3(0.25f, 0.53f, -0.6f), Vector3.one * 0.03f, GrayMat.Beacon);
            }

            var comrade = Silhouette(t, "Comrade", new Vector3(0.9f, 0f, 1.3f), -100f, 1.8f, true);
            if (!FinaleProps.Try("Shovel", () => FinaleProps.Shovel(comrade.transform, new Vector3(0.35f, 0f, 0.2f), new Vector3(6f, 0f, -5f))))
                Placeholder(comrade.transform, "Shovel", PrimitiveType.Cube, new Vector3(0.35f, 0.55f, 0.2f), new Vector3(0.05f, 1.1f, 0.05f), GrayMat.Wood);

            var funeral = GrayboxKit.Group(t, "Funeral");
            Silhouette(funeral.transform, "Mourner_0", new Vector3(-1.2f, 0f, 2.6f), 100f);
            Silhouette(funeral.transform, "Mourner_1", new Vector3(-0.9f, 0f, 3.6f), 140f, 1.7f);
            Silhouette(funeral.transform, "Mourner_2", new Vector3(1.1f, 0f, 3.5f), 220f, 1.75f);
            if (!FinaleProps.Try("Earth_Pile", () => FinaleProps.EarthPile(funeral.transform, new Vector3(-0.8f, 0f, 1.5f))))
                Placeholder(funeral.transform, "Earth_Pile", PrimitiveType.Sphere, new Vector3(-0.8f, 0.1f, 1.5f), new Vector3(0.7f, 0.3f, 0.6f), GrayMat.Ground);

            var echoes = GrayboxKit.Group(t, "Echoes");
            for (var i = 0; i < 6; i++)
                Silhouette(echoes.transform, $"Echo_{i}", new Vector3(-3.5f + i * 1.4f, 0f, 5.5f + (i % 2) * 0.4f), 180f);

            var grid = GrayboxKit.Group(t, "Grid");
            for (var i = 0; i <= 8; i++)
            {
                var offset = -8f + i * 2f;
                Placeholder(grid.transform, $"Grid_X_{i}", PrimitiveType.Cube, new Vector3(offset, 0.03f, 2f), new Vector3(0.02f, 0.01f, 16f), GrayMat.Lamp);
                Placeholder(grid.transform, $"Grid_Z_{i}", PrimitiveType.Cube, new Vector3(0f, 0.03f, 2f + offset), new Vector3(16f, 0.01f, 0.02f), GrayMat.Lamp);
            }

            b.Emit(0f, "HoldDraisine");
            b.Emit(0f, "FadeOut");
            b.Activation(grave, "Grave", 1f, 39f, ActivationTrack.PostPlaybackState.Active);
            b.Activation(funeral, "Funeral", 1f, 7.6f, ActivationTrack.PostPlaybackState.Inactive);
            b.Activation(comrade, "Comrade", 1f, 7.6f, ActivationTrack.PostPlaybackState.Inactive);
            b.Emit(1.05f, "MemoryOn");
            b.Emit(1.2f, "FadeIn");
            b.Emit(1.6f, "Shovel");
            b.Say(2.4f, "Глубже не вышло. Земля мёрзлая.", 2.2f);
            b.Emit(3.2f, "Shovel");
            b.Emit(3.6f, "Heartbeat");
            b.Say(4.8f, "Рацию оставлю. Вдруг ответят.", 2.2f);
            b.Emit(5.6f, "Shovel");
            b.Emit(6f, "Heartbeat");
            b.Emit(6.6f, "Shovel");
            b.Say(7.2f, "Лежи. Я ещё приду.", 1.4f);
            b.Emit(8.3f, "Blink");
            b.Emit(8.6f, "MemoryOff");

            b.Emit(9.6f, "RadioStatic");
            var beeps = new[] { 10.4f, 11.9f, 13.2f, 14.3f, 15.2f, 16f, 16.7f, 17.3f, 17.85f, 18.35f, 18.8f, 19.2f, 19.55f, 19.9f, 20.2f, 20.5f, 20.75f, 21f, 21.25f, 21.5f, 21.75f, 22f, 22.25f };
            foreach (var beep in beeps)
                b.Emit(beep, "PoisonBeep");
            b.Emit(11.2f, "Heartbeat");
            b.Emit(12.6f, "Heartbeat");

            b.Emit(14f, "Glitch");
            b.Emit(15.6f, "Glitch");
            b.Emit(16.4f, "Reveal");
            b.Emit(17.1f, "Glitch");
            b.Activation(echoes, "Echoes", 17.1f, 5.5f, ActivationTrack.PostPlaybackState.Inactive);
            b.Emit(18f, "Decay");
            b.Activation(grid, "Grid", 18f, 4.6f, ActivationTrack.PostPlaybackState.Inactive);
            b.Emit(18.8f, "Reveal");
            b.Emit(19.3f, "PlatformTilt");
            b.Emit(19.6f, "GlitchHard");
            b.Emit(20.2f, "Decay");
            b.Emit(20.8f, "Reveal");
            b.Emit(21.3f, "GlitchHard");
            b.Say(21.6f, "Всё. Можно больше не ехать.", 1f);
            b.Emit(22.6f, "FinaleShot");
            b.Emit(22.62f, "Black");

            b.Emit(24.6f, "Pulse");
            b.Emit(26.2f, "Pulse");
            b.Emit(28.4f, "Pulse");
            b.Emit(30.6f, "Silence");
            b.Emit(32.6f, "TitleOn");
            Debug.Log($"[Cutscene] Finale собран в {scene.name}");
        }

        private static void BuildFlashback(Scene scene, string id, Flashback kind)
        {
            var b = Begin(scene, id, Vector3.zero, Quaternion.identity, 18f);
            var t = b.director.transform;
            b.Emit(0f, "HoldDraisine");
            b.Emit(0.05f, "Blink");
            b.Emit(0.3f, "MemoryOn");
            switch (kind)
            {
                case Flashback.Metro:
                {
                    var leader = Silhouette(t, "Shadow_Comrade", new Vector3(-1.2f, 0f, 3f), 180f);
                    var hurt = Silhouette(t, "Shadow_Lyosha", new Vector3(0.8f, 0f, 3.4f), 160f, 1.8f, true);
                    var kneel = Silhouette(t, "Shadow_Hero", new Vector3(0.3f, 0f, 2.8f), 20f, 1.8f, true);
                    b.Activation(leader, "Comrade", 0.6f, 15f, ActivationTrack.PostPlaybackState.Inactive);
                    b.Activation(hurt, "Lyosha", 0.6f, 9f, ActivationTrack.PostPlaybackState.Inactive);
                    b.Activation(kneel, "Hero", 0.6f, 15f, ActivationTrack.PostPlaybackState.Inactive);
                    b.Say(1.5f, "Командир: Лёшу не бросаем. Берите под руки.", 3f);
                    b.Emit(3.5f, "Growl");
                    b.Say(5f, "Лёша: Оставьте. Я их подержу, сколько смогу.", 3.5f);
                    b.Emit(7f, "Struggle");
                    b.Emit(9.6f, "Blink");
                    b.Say(11f, "Командир: Дальше сами. Через лес, к вышке. Затвор закрою я.", 4f);
                    break;
                }
                case Flashback.Bunker:
                {
                    for (var i = 0; i < 4; i++)
                        b.Activation(Silhouette(t, $"Shadow_Run_{i}", new Vector3(-3f + i * 1.8f, 0f, 5f + (i % 2) * 1.5f), 90f + i * 30f), $"Run_{i}", 0.6f + i * 0.8f, 4f,
                            ActivationTrack.PostPlaybackState.Inactive);
                    var mutant = MutantShape(t, "Mutant", new Vector3(1.5f, 0f, 6f), 200f);
                    b.Activation(mutant, "Mutant", 6f, 5f, ActivationTrack.PostPlaybackState.Inactive);
                    var trio = GrayboxKit.Group(t, "Trio");
                    for (var i = 0; i < 3; i++)
                        Silhouette(trio.transform, $"Shadow_{i}", new Vector3(-1f + i, 0f, 3.5f), 180f);
                    b.Activation(trio, "Trio", 11f, 5f, ActivationTrack.PostPlaybackState.Inactive);
                    b.Emit(1f, "Struggle");
                    b.Emit(2.5f, "Gunshot");
                    b.Emit(3.2f, "Gunshot");
                    b.Emit(6.2f, "Growl");
                    b.Emit(8f, "Struggle");
                    b.Emit(10.5f, "Blink");
                    b.Say(11.5f, "Командир: Четверо. Больше никого не будет. Уходим через метро.", 4f);
                    break;
                }
                default:
                {
                    var comrade = Silhouette(t, "Shadow_Sava", new Vector3(-0.8f, 0f, 2.6f), 160f);
                    var hero = Silhouette(t, "Shadow_Hero", new Vector3(0.6f, 0f, 3f), 200f);
                    var mutant = MutantShape(t, "Mutant", new Vector3(3f, 0f, 9f), 220f);
                    b.Activation(comrade, "Sava", 0.6f, 15f, ActivationTrack.PostPlaybackState.Inactive);
                    b.Activation(hero, "Hero", 0.6f, 15f, ActivationTrack.PostPlaybackState.Inactive);
                    b.Activation(mutant, "Mutant", 9f, 4f, ActivationTrack.PostPlaybackState.Inactive);
                    b.Say(2f, "Сава: Смотри, на базе огни. Там же никого не осталось.", 2.4f);
                    b.Say(4.5f, "Сава: Поймаю частоту — скажу «Веспер». Пусть хоть кто-то запишет.", 2.5f);
                    b.Emit(7f, "RadioStatic");
                    b.Emit(9.2f, "Growl");
                    b.Emit(11f, "Heartbeat");
                    b.Emit(12f, "Heartbeat");
                    break;
                }
            }

            b.Emit(15.5f, "Blink");
            b.Emit(16f, "MemoryOff");
            b.Emit(17.5f, "ReleaseDraisine");
            Debug.Log($"[Cutscene] {id} собран в {scene.name}");
        }
    }
}
