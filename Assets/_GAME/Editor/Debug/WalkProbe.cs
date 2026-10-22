using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Events;
using Vesper.Graybox;
using Vesper.Level;
using static Vesper.Graybox.BaseGraybox;

namespace Vesper.EditorDebug
{
    // Гоняет CharacterController с параметрами XR Origin (r 0.1, шаг 0.5, уклон 45°) по бункеру и по тропе на горку.
    internal static class WalkProbe
    {
        private const float Dt = 1f / 60f;
        private const float WalkSpeed = 1.4f;
        private const float StuckTime = 1.5f;
        private const float ReachRadius = 0.15f;

        private struct Waypoint
        {
            public string name;
            public Vector3 world;
            public bool local;
            public float x;
            public float z;
        }

        private static Waypoint W(string name, float x, float z) => new Waypoint { name = name, local = true, x = x, z = z };

        private static readonly Waypoint[] Bunker =
        {
            W("Двор перед траншеей", DoorX, 8f),
            W("Верх пандуса", DoorX, RampStart + 0.3f),
            W("Низ пандуса", DoorX, RampEnd + 0.2f),
            W("Входная дверь", DoorX, BunkerZ0 + Wall * 0.5f),
            W("Коридор у входа", DoorX, BunkerZ0 + 1.4f),
            W("Коридор у радиорубки", DoorX, RadioDoorZ),
            W("Проём радиорубки", CorridorX1 + Partition * 0.5f, RadioDoorZ),
            W("Радиорубка", 11.8f, RadioDoorZ),
            W("Радиорубка, у стола", 12.4f, 22.2f),
            W("Проём радиорубки (назад)", CorridorX1 + Partition * 0.5f, RadioDoorZ),
            W("Коридор у казармы", DoorX, BarracksDoorZ),
            W("Проём казармы", CorridorX0 - Partition * 0.5f, BarracksDoorZ),
            W("Казарма", 7f, BarracksDoorZ),
            W("Казарма, между нарами", 6.1f, 26.2f),
            W("Проём казармы (назад)", CorridorX0 - Partition * 0.5f, BarracksDoorZ),
            W("Коридор у лазарета", DoorX, InfirmaryDoorZ),
            W("Проём лазарета", CorridorX1 + Partition * 0.5f, InfirmaryDoorZ),
            W("Лазарет", 11.8f, InfirmaryDoorZ),
            W("Лазарет, между койками", 13.4f, 29.1f),
            W("Проём лазарета (назад)", CorridorX1 + Partition * 0.5f, InfirmaryDoorZ),
            W("Конец коридора", DoorX, BunkerZ1 - Wall - 0.6f),
            W("Коридор у входа (назад)", DoorX, BunkerZ0 + 1.4f),
            W("Низ пандуса (назад)", DoorX, RampEnd + 0.2f),
            W("Двор (назад)", DoorX, RampStart - 2f)
        };

        [MenuItem("Vesper/Debug/Probe Walkability (bunker + path)", priority = 201)]
        private static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var ok = Run(out var report);
            Debug.Log(report);
            EditorUtility.DisplayDialog("Vesper", ok ? "Бункер и тропа проходимы." : "Есть непроходимые места — подробности в Console.", "OK");
        }

        public static void Batch()
        {
            var ok = false;
            try
            {
                ok = Run(out var report);
                Debug.Log(report);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Run(out string report)
        {
            var scene = EditorSceneManager.OpenScene(GrayboxKit.ScenePath(SceneName), OpenSceneMode.Single);
            var layout = GrayboxKit.LoadLayout();
            Physics.SyncTransforms();
            Frame(layout, out var origin, out var rotation);
            var text = new StringBuilder("[Probe] Проходимость базы\n");

            var ok = ReportDoorColliders(scene, origin, rotation, text);
            ok &= ReportLeash(scene, origin, rotation, text);
            var bunker = Bunker.Select(w => { w.world = World(origin, rotation, w.x, 0f, w.z); return w; }).ToArray();
            var start = World(origin, rotation, Bunker[0].x, FloorTop + 0.05f, Bunker[0].z);
            foreach (var (radius, height) in new[] { (0.1f, 1.65f), (0.1f, 1.85f), (0.3f, 1.65f) })
                ok &= Walk(scene, "Бункер", start, rotation, bunker, radius, height, text);

            var path = PathRoute(scene, layout, out var pathStart, out var pathRotation);
            foreach (var radius in new[] { 0.1f, 0.3f })
                ok &= Walk(scene, "Сход с дрезины → тропа → ворота базы", pathStart, pathRotation, path, radius, 1.65f, text);
            ok &= ReportWalkGround(scene, layout, text);

            text.Insert(0, ok ? "[Probe] ИТОГ: всё проходимо\n" : "[Probe] ИТОГ: ЕСТЬ ПРОБЛЕМЫ\n");
            report = text.ToString();
            return ok;
        }

        private static Vector3 World(Vector3 origin, Quaternion rotation, float x, float y, float z) => origin + rotation * new Vector3(x, y, z);

        // От точки схода у конца пути по тропе до ворот двора, точки через ~3 м.
        private static Waypoint[] PathRoute(Scene scene, LevelLayout layout, out Vector3 start, out Quaternion rotation)
        {
            var marker = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Marker_DisembarkPoint");
            var end = layout.Evaluate(layout.baseTrack, layout.baseTrack.length);
            start = marker != null ? marker.position : end.position + end.Right * 2.2f;
            start.y += 0.3f;
            rotation = end.FlatRotation;
            var points = PathPoints(layout);
            var route = new List<Waypoint>();
            for (var i = 0; i < points.Count; i += 3)
                route.Add(new Waypoint { name = $"Тропа, точка {i}", world = points[i] });
            route.Add(new Waypoint { name = "Ворота двора", world = FramePoint(layout, new Vector3(0f, FloorTop, YardZ0(layout) + 1f)) });
            return route.ToArray();
        }

        private static bool Walk(Scene scene, string title, Vector3 start, Quaternion rotation, Waypoint[] route, float radius, float height, StringBuilder text)
        {
            var go = new GameObject($"Probe_CC_{radius:0.00}");
            SceneManager.MoveGameObjectToScene(go, scene);
            var controller = go.AddComponent<CharacterController>();
            controller.radius = radius;
            controller.height = height;
            controller.skinWidth = 0.08f;
            controller.stepOffset = 0.5f;
            controller.slopeLimit = 45f;
            controller.minMoveDistance = 0f;
            controller.center = new Vector3(0f, height * 0.5f + controller.skinWidth, 0f);
            go.transform.SetPositionAndRotation(start, rotation);
            Physics.SyncTransforms();

            var ok = true;
            var failures = 0;
            var vertical = 0f;
            var minY = float.MaxValue;
            var maxY = float.MinValue;
            text.Append($"\n— {title}: капсула r={radius:0.00} h={height:0.00}, шаг {controller.stepOffset}, уклон {controller.slopeLimit}°\n");
            for (var i = 0; i < route.Length; i++)
            {
                var wp = route[i];
                var target = wp.world;
                var best = float.MaxValue;
                var sinceProgress = 0f;
                var reached = false;
                for (var t = 0f; t < 40f; t += Dt)
                {
                    var p = go.transform.position;
                    var flat = new Vector3(target.x - p.x, 0f, target.z - p.z);
                    var distance = flat.magnitude;
                    if (distance < ReachRadius)
                    {
                        reached = true;
                        break;
                    }

                    if (distance < best - 0.01f)
                    {
                        best = distance;
                        sinceProgress = 0f;
                    }
                    else if ((sinceProgress += Dt) > StuckTime)
                    {
                        break;
                    }

                    vertical = controller.isGrounded ? -1f : vertical - 9.81f * Dt;
                    controller.Move(flat / distance * Mathf.Min(WalkSpeed * Dt, distance) + Vector3.up * vertical * Dt);
                    minY = Mathf.Min(minY, go.transform.position.y);
                    maxY = Mathf.Max(maxY, go.transform.position.y);
                    if (go.transform.position.y < start.y - 40f)
                        break;
                }

                if (reached)
                {
                    if (wp.local || i == route.Length - 1)
                        text.Append($"  ✓ {wp.name}\n");
                    continue;
                }

                ok = false;
                failures++;
                var position = go.transform.position;
                text.Append($"  ✗ {wp.name}: застрял в ({position.x:0.00}, {position.y:0.00}, {position.z:0.00}), до цели {best:0.00} м. Мешает: {Blockers(position, target, controller)}\n");
                go.transform.position = new Vector3(target.x, position.y + 0.3f, target.z);
                Physics.SyncTransforms();
            }

            if (!route[0].local)
                text.Append(ok ? $"  ✓ весь маршрут ({route.Length} точек), высоты {minY:0.0}…{maxY:0.0} м\n" : $"  ✗ застреваний: {failures}\n");
            Object.DestroyImmediate(go);
            return ok;
        }

        private static string Blockers(Vector3 position, Vector3 target, CharacterController controller)
        {
            var dir = target - position;
            dir.y = 0f;
            var r = controller.radius + controller.skinWidth;
            var bottom = position + Vector3.up * (r + 0.05f);
            var top = position + Vector3.up * (controller.height + controller.stepOffset + controller.skinWidth - r);
            var hits = Physics.CapsuleCastAll(bottom, top, r * 0.95f, dir.normalized, 0.6f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.gameObject != controller.gameObject)
                .Select(h => $"{Path(h.collider.transform)} (на {h.point.y - position.y:0.00} м)")
                .Distinct()
                .ToList();
            return hits.Count == 0 ? "не найдено" : string.Join(", ", hits);
        }

        private static bool ReportDoorColliders(Scene scene, Vector3 origin, Quaternion rotation, StringBuilder text)
        {
            var doors = new[]
            {
                (name: "Вход", center: new Vector3(DoorX, InnerFloor, BunkerZ0 + Wall * 0.5f), size: new Vector3(FrontDoorWidth, 2.2f, 0.9f)),
                (name: "Казарма", center: new Vector3(CorridorX0 - Partition * 0.5f, InnerFloor, BarracksDoorZ), size: new Vector3(0.9f, DoorHeight, DoorWidth)),
                (name: "Радиорубка", center: new Vector3(CorridorX1 + Partition * 0.5f, InnerFloor, RadioDoorZ), size: new Vector3(0.9f, DoorHeight, DoorWidth)),
                (name: "Лазарет", center: new Vector3(CorridorX1 + Partition * 0.5f, InnerFloor, InfirmaryDoorZ), size: new Vector3(0.9f, DoorHeight, DoorWidth))
            };

            var ok = true;
            text.Append("\n— Коллайдеры в проёмах (от 10 см над полом до 2.5 м, т.е. включая перемычку):\n");
            foreach (var door in doors)
            {
                var half = new Vector3(door.size.x * 0.5f - 0.03f, 1.2f, door.size.z * 0.5f - 0.03f);
                var center = World(origin, rotation, door.center.x, door.center.y + 0.1f + half.y, door.center.z);
                var found = Physics.OverlapBox(center, half, rotation, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => c.gameObject.scene == scene && !c.name.StartsWith("Roof"))
                    .Select(c => Path(c.transform))
                    .Distinct()
                    .ToList();
                ok &= found.Count == 0;
                text.Append(found.Count == 0 ? $"  ✓ {door.name}: чисто\n" : $"  ✗ {door.name}: {string.Join(", ", found)}\n");
            }

            return ok;
        }

        private static bool ReportLeash(Scene scene, Vector3 origin, Quaternion rotation, StringBuilder text)
        {
            var zones = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LeashFreeZone>(true)).ToList();
            var triggers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerTrigger>(true)).ToList();
            var ok = true;
            text.Append($"\n— Поводок: зон без поводка {zones.Count}\n");
            foreach (var wp in Bunker)
            {
                foreach (var eye in new[] { 0.1f, 1.65f })
                {
                    var p = World(origin, rotation, wp.x, InnerFloor + eye, wp.z);
                    if (zones.Any(z => Inside(z.transform, z.Size, p)))
                        continue;
                    ok = false;
                    text.Append($"  ✗ {wp.name}: вне зоны без поводка (высота {eye} м)\n");
                    break;
                }

                var trigger = triggers.FirstOrDefault(t => t.Contains(World(origin, rotation, wp.x, InnerFloor + 1.65f, wp.z)));
                if (trigger != null)
                    text.Append($"  • {wp.name}: внутри PlayerTrigger {trigger.Kind}\n");
            }

            if (ok)
                text.Append("  ✓ весь бункер внутри зоны без поводка\n");
            return ok;
        }

        private static bool ReportWalkGround(Scene scene, LevelLayout layout, StringBuilder text)
        {
            var walk = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshCollider>(true)).FirstOrDefault(c => c.name == WalkGroundName);
            if (walk == null)
            {
                text.Append("\n  ✗ WalkGround не найден\n");
                return false;
            }

            var stones = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Collider>(true)).Count(c => c.name == "Stone");
            var roots = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Collider>(true)).Count(c => c.name == "Root");
            var path = PathPoints(layout);
            var min = float.MaxValue;
            var max = float.MinValue;
            var samples = 0;
            foreach (var p in path)
            {
                var ground = GroundAt(layout, p).y;
                if (!walk.Raycast(new Ray(new Vector3(p.x, ground + 3f, p.z), Vector3.down), out var hit, 6f))
                    continue;
                min = Mathf.Min(min, hit.point.y - ground);
                max = Mathf.Max(max, hit.point.y - ground);
                samples++;
            }

            text.Append($"\n— Неровная земля: треугольников {walk.sharedMesh.triangles.Length / 3}, камней с коллайдером {stones}, сегментов корней {roots}; " +
                        $"над гладкой землёй по тропе {min * 100f:0}…{max * 100f:0} см ({samples} точек)\n");
            return samples > 0;
        }

        private static bool Inside(Transform t, Vector3 size, Vector3 world)
        {
            var local = t.InverseTransformPoint(world);
            return Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.y) <= size.y * 0.5f && Mathf.Abs(local.z) <= size.z * 0.5f;
        }

        private static string Path(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent)
                parts.Insert(0, t.name);
            return string.Join("/", parts);
        }
    }
}
