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
using Vesper.Notes;

namespace Vesper.EditorNotes
{
    internal static class NoteBuilder
    {
        public const string DataFolder = GrayboxKit.DataFolder + "/Notes";
        public const string PrefabPath = MutantPrefabBuilder.PrefabFolder + "/Note.prefab";
        public const string RootName = "Notes";

        private enum Mount
        {
            Flat,
            Wall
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
        }

        private const float WallGap = 0.004f;
        private const float StationWallLateral = MetroGraybox.InnerHalfWidth - 0.02f;
        private const float StationEdgeInset = 0.13f;
        private const float StationNoteHeight = 0.75f;
        private const float PostDepth = 0.08f;

        private static readonly Entry[] Entries =
        {
            new Entry
            {
                id = "Note_Forest_HutDoor", title = "На север", scene = ForestGraybox.SceneName, marker = "Marker_HutDoorNote", mount = Mount.Wall,
                body = "До VESPER по путям на север. Огни увидишь за метро. Там примут. Ночью с рельсов не сходи."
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
                id = "Note_Forest_Swamp", title = "Шпалы", scene = ForestGraybox.SceneName, marker = "Marker_SwampNote",
                body = "Рюкзак утопили. Одного из нас царапнуло, говорит, пустяки. Идём по шпалам, вниз не смотрим."
            },
            new Entry
            {
                id = "Note_Metro_Order", title = "Распоряжение по базе", scene = MetroGraybox.SceneName, marker = "Marker_Note", mount = Mount.Wall, pose = StationEdge, post = true,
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
                id = "Note_Base_Journal", title = "Журнал. Ночь прорыва", scene = BaseGraybox.SceneName, marker = "Marker_Note", index = 1,
                body = "Журнал. 23:40 — периметр прорван. 23:52 — восточный блок не отвечает. 00:10 — ставлю запись на автомат. Кто уцелел — уходите к лесу. Огни оставляю."
            }
        };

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
                var markers = Markers(scene, entry.marker);
                if (entry.index >= markers.Count)
                {
                    Debug.LogWarning($"[Notes] В {scene.name} нет {entry.marker} №{entry.index + 1} для {entry.id}.");
                    continue;
                }

                var marker = markers[entry.index];
                var pose = entry.pose != null ? entry.pose(marker) : new Pose(marker.position, marker.rotation);
                HidePlaceholders(scene, marker.position);
                if (entry.post)
                    AddPost(root.transform, $"{entry.id}_Post", pose);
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

                var note = instance.GetComponent<Note>();
                var first = entry.laps != null ? $"{entry.id}_1" : entry.id;
                note.SetData(data[first]);
                PrefabUtility.RecordPrefabInstancePropertyModifications(note);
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

            Debug.Log($"[Notes] {scene.name}: расставлено записок {placed}");
        }

        private static GameObject AddBlood(Transform note, float cover)
        {
            var material = MutantPrefabBuilder.Mat("Note_Blood", new Color(0.24f, 0.015f, 0.012f), Color.black);
            var group = new GameObject("Blood");
            group.transform.SetParent(note, false);
            const float width = 0.21f;
            const float height = 0.297f;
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
            var paperMat = MutantPrefabBuilder.Mat("Note_Paper", new Color(0.78f, 0.74f, 0.63f), new Color(0.06f, 0.055f, 0.045f));
            var inkMat = MutantPrefabBuilder.Mat("Note_Ink", new Color(0.12f, 0.12f, 0.16f), Color.black);

            var root = new GameObject("Note");
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(0.21f, 0.012f, 0.3f);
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
            paper.transform.localScale = new Vector3(0.21f, 0.004f, 0.297f);
            paper.GetComponent<MeshRenderer>().sharedMaterial = paperMat;
            paper.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            for (var i = 0; i < 9; i++)
            {
                var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                line.name = $"Line_{i}";
                Object.DestroyImmediate(line.GetComponent<Collider>());
                line.transform.SetParent(root.transform, false);
                var width = i == 0 ? 0.1f : (i % 3 == 2 ? 0.11f : 0.16f);
                line.transform.localPosition = new Vector3(-0.08f + width * 0.5f, 0.0045f, 0.11f - i * 0.025f);
                line.transform.localScale = new Vector3(width, 0.0008f, 0.004f);
                var r = line.GetComponent<MeshRenderer>();
                r.sharedMaterial = inkMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            var grab = root.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            grab.selectMode = InteractableSelectMode.Single;

            var panel = BuildPanel(root.transform, out var title, out var text);
            var note = root.AddComponent<Note>();
            note.Setup(null, panel, title, text);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return prefab.GetComponent<Note>();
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
