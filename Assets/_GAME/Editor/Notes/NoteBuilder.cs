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

        private struct Entry
        {
            public string id;
            public string scene;
            public string marker;
            public int index;
            public string title;
            public string body;
        }

        private static readonly Entry[] Entries =
        {
            new Entry
            {
                id = "Note_Forest_Hut", scene = ForestGraybox.SceneName, marker = "Marker_HutNote", index = 0,
                title = "Листок из путевого журнала",
                body = "Будка обходчика, 14-й км.\n\n" +
                       "Дошли вдвоём. Он почти не говорит после «Заречной». Сидит у окна и считает шпалы. Я не мешаю.\n\n" +
                       "Ночью кто-то ходил вокруг будки. Не зверь: зверь не стоит так долго под окном.\n\n" +
                       "Утром пойду к вышке на холме. Поймаю частоту — скажу одно слово: «Веспер». Пусть запишут, что мы дошли хоть куда-то.\n\n" +
                       "Журнал начал заново. Старые листы кто-то вырвал. Почерк на корешках мой.\n\n— С."
            },
            new Entry
            {
                id = "Note_Metro_Body", scene = MetroGraybox.SceneName, marker = "Marker_Note", index = 0,
                title = "Записка у тела",
                body = "Лёша.\n\n" +
                       "Мы не смогли тебя нести. Прости. Патронов на один рожок, а в тоннеле их больше, чем мы видели за всю службу.\n\n" +
                       "Командир остался у гермозатвора. Твой жетон у меня. На нём теперь нет фамилии, только номер. Не знаю, как так вышло. Матери скажу сам, если дойду.\n\n" +
                       "Идём к лесу, там вышка. Жди.\n\n" +
                       "— С.\nВторой не смог писать: руки трясутся."
            },
            new Entry
            {
                id = "Note_Base_Barracks", scene = BaseGraybox.SceneName, marker = "Marker_Note", index = 0,
                title = "Список личного состава",
                body = "Пост «Веспер». Личный состав на 03:00.\n\n" +
                       "Гордеев А. — командир, в строю\n" +
                       "Савельев С. — в строю\n" +
                       "Ковалёв А. — в строю\n" +
                       "████████ — ранен, в строю\n\n" +
                       "Остальные пятнадцать фамилий вычеркнуты одной линией. Ручка давила так, что порвала бумагу.\n\n" +
                       "Внизу приписка: «Уходим через метро. Вчетвером»."
            },
            new Entry
            {
                id = "Note_Base_Radio", scene = BaseGraybox.SceneName, marker = "Marker_Note", index = 1,
                title = "Инструкция к передатчику",
                body = "Передатчик «Веспер». Резервный канал.\n\n" +
                       "Аккумуляторов хватит на один сеанс, не больше трёх минут. Включать, только когда больше некого ждать.\n\n" +
                       "Позывной произнести трижды. Отвечать не будут.\n\n" +
                       "На корпусе счётчик включений: 46. По журналу передатчик не включали ни разу."
            },
            new Entry
            {
                id = "Note_Base_Infirmary", scene = BaseGraybox.SceneName, marker = "Marker_Note", index = 2,
                title = "Журнал лазарета",
                body = "02:40. Привели Дёмина. Укус в предплечье. Через час жар.\n\n" +
                       "03:15. Дёмин меня не узнаёт.\n\n" +
                       "03:20. Заперла лазарет снаружи. Не открывайте, что бы вы ни услышали.\n\n" +
                       "03:30. Всем, кто выходил за периметр, надела датчик на запястье. Пищит редко — живи. Пищит часто — времени нет. Снимать бесполезно.\n\n" +
                       "03:40. Они в коридоре. Свет мигает. Дышат за дверью. В такт со мной."
            },
            new Entry
            {
                id = "Note_Base_Yard", scene = BaseGraybox.SceneName, marker = "Marker_Note", index = 3,
                title = "Вахтенный журнал КПП",
                body = "Ветер с леса.\n\n" +
                       "01:50. У периметра движение, прожектор ничего не показывает.\n" +
                       "02:05. Пропала связь с постом №3.\n" +
                       "02:12. Сирена.\n\n" +
                       "Дальше другой почерк, торопливый:\n" +
                       "«Ворота не держат. Кто читает — не ищите выживших во дворе. Мы ушли к тоннелю. Нас четверо»."
            }
        };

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
            {
                var path = $"{DataFolder}/{entry.id}.asset";
                var note = AssetDatabase.LoadAssetAtPath<NoteData>(path);
                if (note == null)
                {
                    note = ScriptableObject.CreateInstance<NoteData>();
                    AssetDatabase.CreateAsset(note, path);
                }

                note.title = entry.title;
                note.body = entry.body;
                EditorUtility.SetDirty(note);

                result[entry.id] = note;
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
                HidePlaceholders(scene, marker.position);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, root.transform);
                instance.name = entry.id;
                instance.transform.SetPositionAndRotation(marker.position + Vector3.up * 0.012f, Quaternion.Euler(0f, marker.rotation.eulerAngles.y + 8f * (entry.index % 2 == 0 ? 1f : -1f), 0f));
                var note = instance.GetComponent<Note>();
                note.SetData(data[entry.id]);
                PrefabUtility.RecordPrefabInstancePropertyModifications(note);
                placed++;
            }

            Debug.Log($"[Notes] {scene.name}: расставлено записок {placed}");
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
