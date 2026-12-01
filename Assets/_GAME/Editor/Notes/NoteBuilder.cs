using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Vesper.EditorEnemies;
using Vesper.Graybox;
using Vesper.Level;
using Vesper.Notes;

namespace Vesper.EditorNotes
{
    internal static class NoteBuilder
    {
        public const string DataFolder = GrayboxKit.DataFolder + "/Notes";
        public const string PrefabPath = MutantPrefabBuilder.PrefabFolder + "/Note.prefab";
        public const string RootName = "Notes";
        public const string MarkName = "Mark";
        public const string StrokeName = "Stroke";
        public const string CrossName = "Cross";

        private enum Mount
        {
            Flat,
            Wall,
            Chalk
        }

        private struct Entry
        {
            public string id;
            public string title;
            public string scene;
            public string marker;
            public int index;
            public string body;
            public Mount mount;
            public System.Func<Transform, Pose> pose;
            public float blood;
            public string[] laps;
            public bool post;
            public bool stand;
            public float scale;
            public int strokes;
            public bool crossed;
        }

        private const float WallGap = 0.004f;
        private const float ChalkGap = 0.012f;
        private const float StationWallLateral = MetroGraybox.InnerHalfWidth - 0.02f;
        private const float StationEdgeInset = 0.13f;
        private const float StationNoteHeight = 0.75f;
        private const float PostDepth = 0.08f;
        private const float TrackPostS = 18f;
        private const float TrackSideLateral = 1.85f;
        private const float TrackSideHeight = 1.45f;
        private const float StandDepth = 4.5f;
        private const float ChalkHeight = 1.45f;
        private const float PaperWidth = 0.21f;
        private const float PaperHeight = 0.297f;
        private const float FaceScale = 0.0002f;
        private static readonly Vector2 ChalkSize = new Vector2(2.4f, 0.9f);
        private static readonly Color Ink = new Color(0.1f, 0.1f, 0.14f, 0.92f);
        private static readonly Color ChalkColor = new Color(0.66f, 0.66f, 0.62f, 0.9f);
        private static readonly Color LampColor = new Color(1f, 0.72f, 0.45f);

        private static LevelLayout layout;

        private static readonly Entry[] Entries =
        {
            new Entry
            {
                id = "Note_Forest_Track", scene = ForestGraybox.SceneName, mount = Mount.Wall, stand = true, scale = 1.5f,
                pose = _ => TrackSide(TrackPostS, 1f),
                body = "До VESPER по путям на север. Огни увидишь за метро. Там примут. Ночью с рельсов не сходи."
            },
            new Entry
            {
                id = "Note_Forest_HutDoor", title = "Утро", scene = ForestGraybox.SceneName, marker = "Marker_HutDoorNote", mount = Mount.Wall, scale = 2f, strokes = 2,
                body = "Переночевали. Его трясло до утра, говорит — от холода. Огни за спиной ещё видно. Не оборачиваемся."
            },
            new Entry
            {
                id = "Note_Forest_HutInside", title = "Три дня", scene = ForestGraybox.SceneName, marker = "Marker_HutNote",
                body = "Три дня прожил на VESPER. Койка, суп, патроны. Огни горят всю ночь, чтобы идущие не заблудились. Впервые за год спал. Иду за вами."
            },
            new Entry
            {
                id = "Note_Forest_House2", title = "…те туда", scene = ForestGraybox.SceneName, marker = "Marker_House2Note", blood = 0.5f,
                body = "…ночью. Втроём. Если кто читает — не …те туда. Огни ещё горят, но…"
            },
            new Entry
            {
                id = "Note_Forest_SwampPost", title = "Восемь", scene = ForestGraybox.SceneName, mount = Mount.Wall, stand = true, scale = 1.5f, strokes = 2,
                pose = _ => TrackSide(ForestFeatures.SwampStopS - 5f, -1f),
                body = "Рюкзак утопили. Патронов на двоих — восемь. Он сказал: если что, один оставь мне. Я сделал вид, что не понял."
            },
            new Entry
            {
                id = "Note_Forest_Swamp", title = "Бинт", scene = ForestGraybox.SceneName, marker = "Marker_SwampNote", strokes = 2,
                body = "Перевязал ему руку. Под бинтом чернеет. Он смеётся: царапина. Я тоже смеюсь."
            },
            new Entry
            {
                id = "Note_Metro_Chalk", scene = MetroGraybox.SceneName, mount = Mount.Chalk, strokes = 2, crossed = true,
                pose = _ => LeftWall(layout.Evaluate(layout.metro, layout.metroStationStart - 15f)),
                body = "Здесь нас стало двое. Его тоже задело. Не останавливаемся."
            },
            new Entry
            {
                id = "Note_Metro_Order", title = "Распоряжение по базе", scene = MetroGraybox.SceneName, marker = "Marker_Note", mount = Mount.Wall, pose = StationEdge, post = true,
                scale = 1.3f,
                body = "Распоряжение. При прорыве уходить через метро к лесу. Огни не гасить: пусть думают, что база жива."
            },
            new Entry
            {
                id = "Note_Metro_Third", title = "Ребятам", scene = MetroGraybox.SceneName, marker = "Marker_Body", pose = NearBody,
                body = "Дошёл до сюда. Они быстрые. Ребята ушли дальше, так и надо. Скажите им, что я не испугался."
            },
            new Entry
            {
                id = "Note_Metro_Loop", scene = MetroGraybox.SceneName, marker = "Marker_LoopStart", mount = Mount.Wall, pose = LoopWall, blood = 1f,
                laps = new[] { "Ты здесь уже был.", "Ты здесь уже был. Не останавливайся.", "Не засыпай." }
            },
            new Entry
            {
                id = "Note_Base_Gates", scene = BaseGraybox.SceneName, mount = Mount.Chalk, strokes = 3,
                pose = _ => LeftWall(layout.Evaluate(layout.baseTrack, 5f)),
                body = "Уходим втроём. По путям, через метро. Огни не гасим."
            },
            new Entry
            {
                id = "Note_Base_Shift", title = "Смена", scene = BaseGraybox.SceneName, mount = Mount.Wall, scale = 1.25f, pose = BaseCorridor,
                body = "Смена четвёртая. Тихо. Огни горят. Сегодня с севера пришли ещё двое."
            },
            new Entry
            {
                id = "Note_Base_Journal", title = "Журнал. Ночь прорыва", scene = BaseGraybox.SceneName, marker = "Marker_Note", index = 1,
                body = "Журнал. 23:40 — периметр прорван. 23:52 — восточный блок не отвечает. 00:10 — ставлю запись на автомат. Кто уцелел — уходите к лесу. Огни оставляю."
            }
        };

        private static Pose TrackSide(float s, float side)
        {
            var p = layout.Evaluate(layout.forest, s);
            var position = p.position + p.Right * (side * TrackSideLateral) + Vector3.up * TrackSideHeight;
            var normal = (-side * p.Right - 0.45f * p.FlatForward).normalized;
            return new Pose(position, Quaternion.LookRotation(normal));
        }

        private static Pose LeftWall(LevelLayout.TrackPose p)
        {
            var position = p.position - p.Right * (MetroGraybox.InnerHalfWidth - ChalkGap) + Vector3.up * ChalkHeight;
            return new Pose(position, Quaternion.LookRotation(p.Right));
        }

        private static Pose BaseCorridor(Transform marker)
        {
            BaseGraybox.Frame(layout, out var origin, out var rotation);
            var position = origin + rotation * new Vector3(BaseGraybox.CorridorX0, BaseGraybox.InnerFloor + 1.45f, 22.1f);
            return new Pose(position, rotation * Quaternion.LookRotation(Vector3.right));
        }

        private static Pose StationEdge(Transform marker)
        {
            var position = marker.position + marker.forward * StationEdgeInset - marker.right * 13f + Vector3.up * StationNoteHeight;
            return new Pose(position, Quaternion.LookRotation(marker.forward));
        }

        private static void AddPost(Transform parent, string name, Pose pose)
        {
            var normal = pose.rotation * Vector3.forward;
            var height = StationNoteHeight + 0.22f;
            var frame = GrayboxKit.Frame(parent, name, pose.position - Vector3.up * StationNoteHeight, Quaternion.LookRotation(normal)).transform;
            GrayboxKit.Box(frame, "Post", new Vector3(0f, height * 0.5f, -PostDepth * 0.5f), new Vector3(0.36f, height, PostDepth), GrayMat.Wood);
            GrayboxKit.Box(frame, "Foot", new Vector3(0f, 0.03f, -0.2f), new Vector3(0.5f, 0.06f, 0.4f), GrayMat.Wood);
        }

        private static void AddStand(Transform parent, string name, Pose pose, float scale)
        {
            var frame = GrayboxKit.Frame(parent, name, pose.position, pose.rotation).transform;
            var board = new Vector3(PaperWidth * scale + 0.08f, PaperHeight * scale + 0.1f, 0.03f);
            GrayboxKit.Box(frame, "Board", new Vector3(0f, 0.02f, -board.z * 0.5f), board, GrayMat.Wood, false);
            var top = board.y * 0.5f + 0.1f;
            GrayboxKit.Box(frame, "Pole", new Vector3(0f, (top - StandDepth) * 0.5f, -board.z - 0.05f), new Vector3(0.1f, top + StandDepth, 0.1f), GrayMat.Wood, false);
        }

        private static Pose NearBody(Transform marker) =>
            new Pose(marker.position + marker.right * 0.85f + marker.forward * 0.35f, marker.rotation * Quaternion.Euler(0f, 25f, 0f));

        private static Pose LoopWall(Transform marker)
        {
            var floor = -GrayboxTrack.BedDepth;
            var position = marker.position + marker.forward * 12f - marker.right * StationWallLateral + Vector3.up * (floor + 1.5f);
            return new Pose(position, Quaternion.LookRotation(marker.right));
        }

        private static IEnumerable<(string id, string title, string body)> Assets(Entry entry)
        {
            if (entry.laps == null)
            {
                yield return (entry.id, entry.title ?? string.Empty, entry.body);
                yield break;
            }

            for (var i = 0; i < entry.laps.Length; i++)
                yield return ($"{entry.id}_{i + 1}", entry.title ?? string.Empty, entry.laps[i]);
        }

        [MenuItem("Vesper/Notes/Rebuild Notes", priority = 75)]
        private static void RebuildMenu()
        {
            if (!GrayboxKit.PrepareScenes(ForestGraybox.SceneName, MetroGraybox.SceneName, BaseGraybox.SceneName))
                return;
            RebuildAll();
        }

        public static void RebuildAll()
        {
            layout = GrayboxKit.LoadLayout();
            var prefab = BuildPrefab();
            var data = EnsureData();
            foreach (var sceneName in new[] { ForestGraybox.SceneName, MetroGraybox.SceneName, BaseGraybox.SceneName })
                WithScene(sceneName, scene => Place(scene, prefab, data));
            AssetDatabase.SaveAssets();
        }

        private static Dictionary<string, NoteData> EnsureData()
        {
            GrayboxKit.EnsureFolder(DataFolder);
            var result = new Dictionary<string, NoteData>();
            foreach (var entry in Entries)
            foreach (var (id, title, body) in Assets(entry))
            {
                var path = $"{DataFolder}/{id}.asset";
                var note = AssetDatabase.LoadAssetAtPath<NoteData>(path);
                if (note == null)
                {
                    note = ScriptableObject.CreateInstance<NoteData>();
                    AssetDatabase.CreateAsset(note, path);
                }

                note.title = title;
                note.body = body;
                EditorUtility.SetDirty(note);
                result[id] = note;
            }

            foreach (var guid in AssetDatabase.FindAssets("t:NoteData", new[] { DataFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (result.ContainsKey(name))
                    continue;
                AssetDatabase.DeleteAsset(path);
                Debug.Log($"[Notes] Удалена старая записка {name}");
            }

            return result;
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

        private static List<Transform> Markers(Scene scene, string name)
        {
            var result = new List<Transform>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    result.Add(t);
            }

            return result;
        }

        private static void Place(Scene scene, Note prefab, Dictionary<string, NoteData> data)
        {
            foreach (var existing in scene.GetRootGameObjects())
            {
                if (existing.name == RootName)
                    Object.DestroyImmediate(existing);
            }

            var previous = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            var root = new GameObject(RootName);
            SceneManager.SetActiveScene(previous);

            var placed = 0;
            foreach (var entry in Entries)
            {
                if (entry.scene != scene.name)
                    continue;
                Transform marker = null;
                if (!string.IsNullOrEmpty(entry.marker))
                {
                    var markers = Markers(scene, entry.marker);
                    if (entry.index >= markers.Count)
                    {
                        Debug.LogWarning($"[Notes] В {scene.name} нет {entry.marker} №{entry.index + 1} для {entry.id}.");
                        continue;
                    }

                    marker = markers[entry.index];
                    HidePlaceholders(scene, marker.position);
                }

                var pose = entry.pose != null ? entry.pose(marker) : new Pose(marker.position, marker.rotation);
                HidePlaceholders(scene, pose.position);
                if (entry.mount == Mount.Chalk)
                {
                    AddChalk(root.transform, entry, pose, data[entry.id]);
                    placed++;
                    continue;
                }

                var scale = entry.scale > 0f ? entry.scale : 1f;
                if (entry.post)
                    AddPost(root.transform, $"{entry.id}_Post", pose);
                if (entry.stand)
                    AddStand(root.transform, $"{entry.id}_Post", pose, scale);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, root.transform);
                instance.name = entry.id;
                if (entry.mount == Mount.Wall)
                {
                    var normal = pose.rotation * Vector3.forward;
                    instance.transform.SetPositionAndRotation(pose.position + normal * WallGap, Quaternion.LookRotation(Vector3.up, normal));
                }
                else
                {
                    var yaw = pose.rotation.eulerAngles.y + 8f * (placed % 2 == 0 ? 1f : -1f);
                    instance.transform.SetPositionAndRotation(pose.position + Vector3.up * 0.012f, Quaternion.Euler(0f, yaw, 0f));
                }

                if (!Mathf.Approximately(scale, 1f))
                {
                    instance.transform.localScale = Vector3.one * scale;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                    var panel = instance.transform.Find("Panel");
                    if (panel != null)
                    {
                        panel.localScale = Vector3.one * (0.001f / scale);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
                    }
                }

                var note = instance.GetComponent<Note>();
                var first = entry.laps != null ? $"{entry.id}_1" : entry.id;
                note.SetData(data[first]);
                PrefabUtility.RecordPrefabInstancePropertyModifications(note);
                if (note.Face != null)
                    PrefabUtility.RecordPrefabInstancePropertyModifications(note.Face);
                if (entry.strokes > 0)
                    AddMarks(instance.transform, InkMat(), new Vector3(PaperWidth * 0.5f - 0.06f, 0.0047f, -PaperHeight * 0.5f + 0.03f), Vector3.right, Vector3.forward,
                        Vector3.up, 0.026f, 0.0035f, entry.strokes, entry.crossed);
                var blood = entry.blood > 0f ? AddBlood(instance.transform, entry.blood) : null;
                if (entry.laps != null)
                {
                    var laps = new NoteData[entry.laps.Length];
                    for (var i = 0; i < laps.Length; i++)
                        laps[i] = data[$"{entry.id}_{i + 1}"];
                    if (blood != null)
                        blood.SetActive(false);
                    instance.AddComponent<LoopNote>().Setup(laps, blood, laps.Length);
                }

                placed++;
            }

            foreach (var spare in Markers(scene, "Marker_Note"))
                HidePlaceholders(scene, spare.position);

            if (scene.name == ForestGraybox.SceneName)
                AddLamps(scene, root.transform);

            Debug.Log($"[Notes] {scene.name}: расставлено записок {placed}");
        }

        private static Material InkMat() => MutantPrefabBuilder.Mat("Note_Ink", new Color(0.12f, 0.12f, 0.16f), Color.black);

        private static void AddChalk(Transform parent, Entry entry, Pose pose, NoteData note)
        {
            var normal = pose.rotation * Vector3.forward;
            var go = GrayboxKit.Frame(parent, entry.id, pose.position, Quaternion.LookRotation(-normal, Vector3.up));
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGo = new GameObject("Writing", typeof(RectTransform));
            canvasGo.transform.SetParent(go.transform, false);
            var rect = (RectTransform)canvasGo.transform;
            rect.sizeDelta = ChalkSize / 0.001f;
            rect.localScale = Vector3.one * 0.001f;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 1f;
            var text = Label(canvasGo.transform, "Text", font, 120, FontStyle.Italic, ChalkColor);
            Stretch(text.rectTransform, 40f, 30f, 40f, 260f);
            text.alignment = TextAnchor.UpperLeft;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 40;
            text.resizeTextMaxSize = 120;
            text.lineSpacing = 0.95f;
            var chalk = MutantPrefabBuilder.Mat("Note_Chalk", new Color(0.85f, 0.85f, 0.8f), new Color(0.14f, 0.14f, 0.13f));
            AddMarks(go.transform, chalk, new Vector3(ChalkSize.x * 0.5f - 0.6f, -ChalkSize.y * 0.5f + 0.13f, -0.002f), Vector3.right, Vector3.up, Vector3.back,
                0.2f, 0.022f, entry.strokes, entry.crossed);
            go.AddComponent<ChalkNote>().Setup(note, text, entry.strokes, entry.crossed);
        }

        private static void AddMarks(Transform parent, Material material, Vector3 origin, Vector3 right, Vector3 up, Vector3 normal, float height, float width, int count,
            bool crossed)
        {
            var group = new GameObject(MarkName);
            group.transform.SetParent(parent, false);
            var basis = Quaternion.LookRotation(up, normal);
            var gap = height * 0.42f;
            var thickness = Mathf.Max(0.0006f, width * 0.15f);
            for (var i = 0; i < count; i++)
                Stroke(group.transform, $"{StrokeName}_{i}", origin + right * (i * gap), basis * Quaternion.Euler(0f, i % 2 == 0 ? 3f : -4f, 0f),
                    new Vector3(width, thickness, height), material);
            if (!crossed)
                return;
            var center = origin + right * (count * gap + gap * 0.35f);
            var cross = new GameObject(CrossName);
            cross.transform.SetParent(group.transform, false);
            Stroke(cross.transform, "Line_A", center, basis * Quaternion.Euler(0f, 38f, 0f), new Vector3(width, thickness, height * 0.85f), material);
            Stroke(cross.transform, "Line_B", center, basis * Quaternion.Euler(0f, -38f, 0f), new Vector3(width, thickness, height * 0.85f), material);
        }

        private static void Stroke(Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void AddLamps(Scene scene, Transform root)
        {
            var group = GrayboxKit.Group(root, "Lamps").transform;
            var house2 = Markers(scene, "Marker_House2Note");
            if (house2.Count > 0)
                Lamp(group, "Lamp_House2", house2[0].position + house2[0].rotation * new Vector3(0.38f, 0f, 0.2f));
            var swamp = Markers(scene, "Marker_SwampNote");
            if (swamp.Count > 0)
                Lamp(group, "Lamp_SwampPath", swamp[0].position + swamp[0].rotation * new Vector3(0.55f, 0f, 0f) - Vector3.up * 0.5f);
            if (Markers(scene, "HutInside").Count > 0)
                return;
            var hut = Markers(scene, "Marker_HutNote");
            if (hut.Count > 0)
                Lamp(group, "Lamp_Hut", hut[0].position + hut[0].rotation * new Vector3(-0.3f, 0f, 0.25f));
        }

        private static void Lamp(Transform parent, string name, Vector3 foot)
        {
            var material = MutantPrefabBuilder.Mat("Note_Lantern", new Color(0.3f, 0.24f, 0.16f), new Color(1.5f, 0.9f, 0.42f));
            var body = GrayboxKit.Box(parent, name, foot + Vector3.up * 0.09f, new Vector3(0.1f, 0.18f, 0.1f), GrayMat.Metal, false);
            var renderer = body.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var light = GrayboxKit.PointLight(parent, $"{name}_Light", foot + Vector3.up * 0.4f, 4.5f, 0.8f, LampColor);
            light.renderMode = LightRenderMode.Auto;
        }

        private static GameObject AddBlood(Transform note, float cover)
        {
            var material = MutantPrefabBuilder.Mat("Note_Blood", new Color(0.24f, 0.015f, 0.012f), Color.black);
            var group = new GameObject("Blood");
            group.transform.SetParent(note, false);
            const float width = PaperWidth;
            const float height = PaperHeight;
            var covered = height * Mathf.Clamp01(cover) * (cover >= 1f ? 0.7f : 1f);
            var edge = -height * 0.5f + covered;
            Splat(group.transform, "Main", new Vector3(0.003f, 0f, -height * 0.5f + covered * 0.5f), new Vector3(width + 0.004f, 1f, covered), 0f, material);
            Splat(group.transform, "Drip_0", new Vector3(-0.05f, 0f, edge + 0.012f), new Vector3(0.05f, 1f, 0.035f), 18f, material);
            Splat(group.transform, "Drip_1", new Vector3(0.06f, 0f, edge + 0.02f), new Vector3(0.03f, 1f, 0.05f), -10f, material);
            Splat(group.transform, "Drip_2", new Vector3(0.01f, 0f, edge + 0.008f), new Vector3(0.07f, 1f, 0.02f), 4f, material);
            return group;
        }

        private static void Splat(Transform parent, string name, Vector3 center, Vector3 size, float yaw, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(center.x, 0.0053f, center.z);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(size.x, 0.0006f, size.z);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void HidePlaceholders(Scene scene, Vector3 position)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == RootName)
                    continue;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Note" && t.GetComponent<MeshRenderer>() != null && Vector3.Distance(t.position, position) < 0.35f)
                        t.gameObject.SetActive(false);
                }
            }
        }

        public static Note BuildPrefab()
        {
            GrayboxKit.EnsureFolder(MutantPrefabBuilder.PrefabFolder);
            var paperMat = MutantPrefabBuilder.Mat("Note_Paper", new Color(0.86f, 0.83f, 0.74f), new Color(0.1f, 0.095f, 0.08f));
            paperMat.SetFloat("_Smoothness", 0.5f);
            EditorUtility.SetDirty(paperMat);

            var root = new GameObject("Note");
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(PaperWidth, 0.012f, 0.3f);
            collider.center = new Vector3(0f, 0.006f, 0f);
            var body = root.AddComponent<Rigidbody>();
            body.mass = 0.05f;
            body.linearDamping = 4f;
            body.angularDamping = 4f;
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            paper.name = "Paper";
            Object.DestroyImmediate(paper.GetComponent<Collider>());
            paper.transform.SetParent(root.transform, false);
            paper.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            paper.transform.localScale = new Vector3(PaperWidth, 0.004f, PaperHeight);
            paper.GetComponent<MeshRenderer>().sharedMaterial = paperMat;
            paper.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var grab = root.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            grab.selectMode = InteractableSelectMode.Single;

            var panel = BuildPanel(root.transform, out var title, out var text);
            var face = BuildFace(root.transform);
            var note = root.AddComponent<Note>();
            note.Setup(null, panel, title, text);
            note.SetFace(face);
            root.AddComponent<NoteRustle>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return prefab.GetComponent<Note>();
        }

        private static Text BuildFace(Transform parent)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Face", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.localPosition = new Vector3(0f, 0.0046f, 0f);
            rect.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            rect.sizeDelta = new Vector2(PaperWidth, PaperHeight) / FaceScale;
            rect.localScale = Vector3.one * FaceScale;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 1f;
            var text = Label(go.transform, "Text", font, 64, FontStyle.Normal, Ink);
            Stretch(text.rectTransform, 80f, 90f, 80f, 270f);
            text.alignment = TextAnchor.UpperLeft;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 28;
            text.resizeTextMaxSize = 72;
            text.lineSpacing = 1f;
            return text;
        }

        public static GameObject BuildPanel(Transform parent, out Text title, out Text body)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Panel", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(380f, 520f);
            rect.localScale = Vector3.one * 0.001f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;

            var background = new GameObject("Background", typeof(RectTransform)).AddComponent<Image>();
            background.transform.SetParent(go.transform, false);
            Stretch(background.rectTransform, 0f, 0f, 0f, 0f);
            background.color = new Color(0.08f, 0.07f, 0.06f, 0.92f);
            background.raycastTarget = false;

            title = Label(go.transform, "Title", font, 26, FontStyle.Bold, new Color(0.93f, 0.86f, 0.7f));
            Stretch(title.rectTransform, 22f, 18f, 22f, 0f);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.sizeDelta = new Vector2(-44f, 64f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -50f);
            title.alignment = TextAnchor.MiddleLeft;

            body = Label(go.transform, "Body", font, 20, FontStyle.Normal, new Color(0.86f, 0.84f, 0.78f));
            Stretch(body.rectTransform, 22f, 90f, 22f, 20f);
            body.alignment = TextAnchor.UpperLeft;
            body.resizeTextForBestFit = true;
            body.resizeTextMinSize = 12;
            body.resizeTextMaxSize = 20;
            body.lineSpacing = 1.05f;

            go.SetActive(false);
            return go;
        }

        private static Text Label(Transform parent, string name, Font font, int size, FontStyle style, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
