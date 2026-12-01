using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Combat;
using Vesper.EditorNotes;
using Vesper.Enemies;
using Vesper.Graybox;
using Vesper.Notes;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class SmokeNotes
    {
        private struct Expected
        {
            public int number;
            public string id;
            public string scene;
            public string title;
            public string body;
            public int strokes;
            public bool crossed;
            public bool chalk;
            public bool track;
            public int lap;

            public string Asset => lap > 0 ? $"{id}_{lap}" : id;
        }

        private const int AssetCount = 15;
        private const float TrackReach = 6f;

        private static readonly Expected[] Table =
        {
            new Expected
            {
                number = 1, id = "Note_Forest_Track", scene = ForestGraybox.SceneName, title = "", track = true,
                body = "До VESPER по путям на север. Огни увидишь за метро. Там примут. Ночью с рельсов не сходи."
            },
            new Expected
            {
                number = 2, id = "Note_Forest_HutDoor", scene = ForestGraybox.SceneName, title = "Утро", strokes = 2, track = true,
                body = "Переночевали. Его трясло до утра, говорит — от холода. Огни за спиной ещё видно. Не оборачиваемся."
            },
            new Expected
            {
                number = 3, id = "Note_Forest_HutInside", scene = ForestGraybox.SceneName, title = "Три дня",
                body = "Три дня прожил на VESPER. Койка, суп, патроны. Огни горят всю ночь, чтобы идущие не заблудились. Впервые за год спал. Иду за вами."
            },
            new Expected
            {
                number = 4, id = "Note_Forest_House2", scene = ForestGraybox.SceneName, title = "…те туда",
                body = "…ночью. Втроём. Если кто читает — не …те туда. Огни ещё горят, но…"
            },
            new Expected
            {
                number = 5, id = "Note_Forest_SwampPost", scene = ForestGraybox.SceneName, title = "Восемь", strokes = 2, track = true,
                body = "Рюкзак утопили. Патронов на двоих — восемь. Он сказал: если что, один оставь мне. Я сделал вид, что не понял."
            },
            new Expected
            {
                number = 6, id = "Note_Forest_Swamp", scene = ForestGraybox.SceneName, title = "Бинт", strokes = 2,
                body = "Перевязал ему руку. Под бинтом чернеет. Он смеётся: царапина. Я тоже смеюсь."
            },
            new Expected
            {
                number = 7, id = "Note_Metro_Chalk", scene = MetroGraybox.SceneName, title = "", strokes = 2, crossed = true, chalk = true, track = true,
                body = "Здесь нас стало двое. Его тоже задело. Не останавливаемся."
            },
            new Expected
            {
                number = 8, id = "Note_Metro_Order", scene = MetroGraybox.SceneName, title = "Распоряжение по базе", track = true,
                body = "Распоряжение. При прорыве уходить через метро к лесу. Огни не гасить: пусть думают, что база жива."
            },
            new Expected
            {
                number = 9, id = "Note_Metro_Third", scene = MetroGraybox.SceneName, title = "Ребятам",
                body = "Дошёл до сюда. Они быстрые. Ребята ушли дальше, так и надо. Скажите им, что я не испугался."
            },
            new Expected { number = 10, id = "Note_Metro_Loop", scene = MetroGraybox.SceneName, title = "", lap = 1, body = "Ты здесь уже был." },
            new Expected { number = 10, id = "Note_Metro_Loop", scene = MetroGraybox.SceneName, title = "", lap = 2, body = "Ты здесь уже был. Не останавливайся." },
            new Expected { number = 10, id = "Note_Metro_Loop", scene = MetroGraybox.SceneName, title = "", lap = 3, body = "Не засыпай." },
            new Expected
            {
                number = 11, id = "Note_Base_Gates", scene = BaseGraybox.SceneName, title = "", strokes = 3, chalk = true, track = true,
                body = "Уходим втроём. По путям, через метро. Огни не гасим."
            },
            new Expected
            {
                number = 12, id = "Note_Base_Shift", scene = BaseGraybox.SceneName, title = "Смена",
                body = "Смена четвёртая. Тихо. Огни горят. Сегодня с севера пришли ещё двое."
            },
            new Expected
            {
                number = 13, id = "Note_Base_Journal", scene = BaseGraybox.SceneName, title = "Журнал. Ночь прорыва",
                body = "Журнал. 23:40 — периметр прорван. 23:52 — восточный блок не отвечает. 00:10 — ставлю запись на автомат. Кто уцелел — уходите к лесу. Огни оставляю."
            }
        };

        static SmokeNotes()
        {
            SmokeProbe.RegisterBeforeFinale(Notes);
        }

        private static IEnumerator Notes(SmokeProbe.SmokeContext c)
        {
            CheckAssets(c);
            var health = PlayerHealth.Instance;
            var wasInvulnerable = health != null && health.Invulnerable;
            if (health != null)
                health.Invulnerable = true;

            var forest = c.layout.forest.length;
            var metro = c.layout.metro.length;
            var stops = new[]
            {
                (scene: ForestGraybox.SceneName, distance: 30f),
                (scene: MetroGraybox.SceneName, distance: forest + c.layout.metroStationStart + 40f),
                (scene: BaseGraybox.SceneName, distance: forest + metro + 6f)
            };

            foreach (var stop in stops)
            {
                yield return c.Ride(stop.distance, 0f);
                yield return c.Wait(1f);
                if (MutantSpawner.Instance != null)
                    MutantSpawner.Instance.DespawnAll();
                CheckScene(c, stop.scene);
                if (stop.scene == ForestGraybox.SceneName)
                    CheckGrave(c);
            }

            c.mover.SetTargetSpeed(0f);
            if (health != null)
                health.Invulnerable = wasInvulnerable;
        }

        private static void CheckAssets(SmokeProbe.SmokeContext c)
        {
            var count = AssetDatabase.FindAssets("t:NoteData", new[] { NoteBuilder.DataFolder }).Length;
            c.Check(count == AssetCount, $"Записки: ассетов NoteData {count} (ждём {AssetCount}: 12 записок + 3 круга петли)");
            foreach (var e in Table)
            {
                var data = AssetDatabase.LoadAssetAtPath<NoteData>($"{NoteBuilder.DataFolder}/{e.Asset}.asset");
                var ok = data != null && (data.title ?? string.Empty) == e.title && data.body == e.body;
                c.Check(ok, $"Записка {e.number} ({e.Asset}): ассет, заголовок «{e.title}» и текст как в STORY.md" +
                            (data == null ? " — нет ассета" : ok ? string.Empty : $" — сейчас «{data.title}» / «{data.body}»"));
            }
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

        private static int Count<T>(Scene scene) where T : Component
        {
            var count = 0;
            foreach (var root in scene.GetRootGameObjects())
                count += root.GetComponentsInChildren<T>(true).Length;
            return count;
        }

        private static void CheckScene(SmokeProbe.SmokeContext c, string sceneName)
        {
            var scene = SceneManager.GetSceneByName(sceneName);
            c.Check(scene.isLoaded, $"Записки: сцена {sceneName} загружена для проверки");
            if (!scene.isLoaded)
                return;

            var papers = 0;
            var chalks = 0;
            var done = new HashSet<string>();
            foreach (var e in Table)
            {
                if (e.scene != sceneName || !done.Add(e.id))
                    continue;
                if (e.chalk)
                    chalks++;
                else
                    papers++;
                var t = Find(scene, e.id);
                if (t == null)
                {
                    c.Check(false, $"Записка {e.number} ({e.id}) в сцене {sceneName}");
                    continue;
                }

                string shown;
                NoteData data;
                Vector3 normal;
                if (e.chalk)
                {
                    var chalk = t.GetComponent<ChalkNote>();
                    data = chalk != null ? chalk.Data : null;
                    shown = chalk != null ? chalk.Shown : string.Empty;
                    normal = -t.forward;
                    c.Check(chalk != null && chalk.Strokes == e.strokes && chalk.Crossed == e.crossed, $"Записка {e.number} написана мелом на стене (ChalkNote)");
                }
                else
                {
                    var note = t.GetComponent<Note>();
                    data = note != null ? note.Data : null;
                    shown = note != null && note.Face != null ? note.Face.text : string.Empty;
                    normal = t.up;
                    c.Check(note != null && t.GetComponent<NoteRustle>() != null, $"Записка {e.number}: бумага с шелестом рядом");
                }

                c.Check(Matches(e, data, shown),
                    $"Записка {e.number} ({e.id}): текст{(string.IsNullOrEmpty(e.title) ? string.Empty : $" и заголовок «{e.title}»")} на самой записке");

                var mark = t.Find(NoteBuilder.MarkName);
                var strokes = 0;
                var crossed = false;
                if (mark != null)
                {
                    foreach (Transform child in mark)
                    {
                        if (child.name.StartsWith(NoteBuilder.StrokeName))
                            strokes++;
                        if (child.name == NoteBuilder.CrossName)
                            crossed = true;
                    }
                }

                var label = e.strokes == 0 ? "без метки (чужая)" : $"метка героя «{string.Join(" ", new string('|', e.strokes).ToCharArray())}{(e.crossed ? " ✗" : string.Empty)}»";
                c.Check(strokes == e.strokes && crossed == e.crossed, $"Записка {e.number}: {label} (черт {strokes}{(crossed ? ", крест" : string.Empty)})");

                if (e.track)
                {
                    var index = c.layout.IndexOfScene(sceneName);
                    c.layout.ProjectGlobal(index, t.position, out var lateral);
                    var toTrack = Vector3.Dot(normal, lateral > 0f ? -RightAt(c, index, t.position) : RightAt(c, index, t.position));
                    c.Check(Mathf.Abs(lateral) < TrackReach && toTrack > 0.3f,
                        $"Записка {e.number} читается с дрезины: {Mathf.Abs(lateral):0.0} м от оси пути, лицом к путям {toTrack:0.00}");
                }

                c.Shot($"note_{e.number:00}", t.position + normal * (e.chalk ? 2.6f : 0.9f) + Vector3.up * 0.1f, -normal);
            }

            c.Check(Count<Note>(scene) == papers && Count<ChalkNote>(scene) == chalks,
                $"Записки в {sceneName}: бумажных {Count<Note>(scene)} (ждём {papers}), мелом {Count<ChalkNote>(scene)} (ждём {chalks}) — лишних старых нет");
        }

        private static Vector3 RightAt(SmokeProbe.SmokeContext c, int index, Vector3 world) =>
            c.layout.EvaluateGlobal(c.layout.ProjectGlobal(index, world, out _)).Right;

        private static bool Matches(Expected e, NoteData data, string shown)
        {
            if (data == null)
                return false;
            foreach (var other in Table)
            {
                var same = e.lap > 0 ? other.id == e.id : other.lap == e.lap && other.id == e.id;
                if (same && data.body == other.body && shown.Contains(other.body))
                    return string.IsNullOrEmpty(e.title) || shown.Contains(e.title);
            }

            return false;
        }

        private static void CheckGrave(SmokeProbe.SmokeContext c)
        {
            var scene = SceneManager.GetSceneByName(ForestGraybox.SceneName);
            var grave = scene.isLoaded ? Find(scene, ForestStops.GraveName) : null;
            c.Check(grave != null, "Пасхалка: свежая могила у старта");
            if (grave == null)
                return;
            var mound = grave.Find("Mound");
            var shovel = grave.Find("Shovel");
            var flashlight = grave.Find("Flashlight");
            var stake = grave.Find(ForestStops.StakeName);
            c.Check(mound != null && grave.Find("Pit_Floor") == null, "Могила засыпана: холмик вместо открытой ямы");
            c.Check(shovel != null && flashlight != null, "На могиле лопата и фонарик (как у товарища в финале)");
            c.Check(stake != null && (stake.GetComponent<MeshFilter>() != null || stake.Find("Chalk_Mark") != null), "Колышек с чертой мелом «|» у могилы (записка 0)");
            if (stake != null)
                c.Shot("note_00_grave", stake.position + grave.forward * -2.2f + grave.right * 0.8f + Vector3.up * 1.5f,
                    (grave.position - (stake.position + grave.forward * -2.2f + grave.right * 0.8f + Vector3.up * 1.5f)).normalized);
        }
    }
}
