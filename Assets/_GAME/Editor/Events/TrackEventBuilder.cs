using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Events;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.EditorEvents
{
    internal static class TrackEventBuilder
    {
        public const string AssetPath = GrayboxKit.DataFolder + "/TrackEvents.asset";

        private const float AmbushLead = 30f;
        private const float AmbushCluster = 45f;

        private struct Marker
        {
            public string name;
            public Vector3 position;
            public Quaternion rotation;
            public float distance;
            public float lateral;
        }

        [MenuItem("Vesper/Events/Rebuild Track Events", priority = 60)]
        private static void RebuildMenu()
        {
            if (!GrayboxKit.PrepareScenes(ForestGraybox.SceneName, MetroGraybox.SceneName, BaseGraybox.SceneName))
                return;
            var list = Rebuild();
            Selection.activeObject = list;
        }

        public static TrackEventList Load()
        {
            var list = AssetDatabase.LoadAssetAtPath<TrackEventList>(AssetPath);
            if (list != null)
                return list;
            GrayboxKit.EnsureFolder(GrayboxKit.DataFolder);
            list = ScriptableObject.CreateInstance<TrackEventList>();
            AssetDatabase.CreateAsset(list, AssetPath);
            return list;
        }

        public static TrackEventList Rebuild()
        {
            var layout = GrayboxKit.LoadLayout();
            var markers = new Dictionary<string, List<Marker>>();
            for (var index = 0; index < LevelLayout.LocationCount; index++)
            {
                var sceneName = layout.GetSceneName(index);
                var path = GrayboxKit.ScenePath(sceneName);
                var scene = SceneManager.GetSceneByPath(path);
                var opened = false;
                if (!scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    opened = true;
                }

                var found = new List<Marker>();
                foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("Marker_"))
                        continue;
                    var distance = layout.ProjectGlobal(index, t.position, out var lateral);
                    found.Add(new Marker { name = t.name, position = t.position, rotation = t.rotation, distance = distance, lateral = lateral });
                }

                markers[sceneName] = found.OrderBy(m => m.distance).ToList();
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }

            var list = Load();
            list.events = Build(layout, markers);
            list.Sort();
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssetIfDirty(list);
            Debug.Log($"[Events] Событий: {list.events.Count}\n" + string.Join("\n", list.events.Select(e => $"{e} спавнов {e.spawns.Count}")));
            return list;
        }

        private static List<TrackEvent> Build(LevelLayout layout, Dictionary<string, List<Marker>> markers)
        {
            var events = new List<TrackEvent>();
            var forest = layout.forestScene;
            var metro = layout.metroScene;
            var baseScene = layout.baseScene;

            Marker? One(string scene, string name)
            {
                if (markers.TryGetValue(scene, out var list))
                {
                    foreach (var m in list)
                    {
                        if (m.name == name)
                            return m;
                    }
                }

                Debug.LogWarning($"[Events] Нет маркера {name} в {scene}.");
                return null;
            }

            void Point(string id, TrackEventKind kind, string scene, Marker? marker, float before = 0f, float length = 1f, Marker? anchor = null)
            {
                if (marker == null)
                    return;
                var a = anchor ?? marker.Value;
                events.Add(new TrackEvent
                {
                    id = id,
                    kind = kind,
                    scene = scene,
                    distance = Mathf.Max(0f, marker.Value.distance - before),
                    length = length,
                    anchorPosition = a.position,
                    anchorRotation = a.rotation
                });
            }

            void Zone(string id, TrackEventKind kind, string scene, Marker? from, Marker? to, Marker? anchor = null)
            {
                if (from == null || to == null)
                    return;
                Point(id, kind, scene, from, 0f, Mathf.Max(1f, to.Value.distance - from.Value.distance), anchor);
            }

            var start = One(forest, "Marker_DraisineStart");
            Point("Prologue", TrackEventKind.Prologue, forest, start, 0f, 1f, One(forest, "Marker_Prologue"));
            Point("HutStop", TrackEventKind.HutStop, forest, One(forest, "Marker_HutStop"), 10f, 14f);
            Zone("Bridge", TrackEventKind.Bridge, forest, One(forest, "Marker_BridgeStart"), One(forest, "Marker_BridgeEnd"));
            Point("MastView", TrackEventKind.MastView, forest, One(forest, "Marker_MastView"), 6f, 12f);
            Point("TunnelEntry", TrackEventKind.TunnelEntry, forest, One(forest, "Marker_TunnelEntrance"), 0f, 6f);

            var forestSpawns = markers[forest].Where(m => m.name == "Marker_MutantSpawn").ToList();
            var swamp = forestSpawns.Where(m => InSwamp(layout, m.distance)).ToList();
            AddAmbush(events, "SwampAmbush", TrackEventKind.SwampAmbush, forest, swamp);
            var other = forestSpawns.Except(swamp).ToList();
            var clusters = Cluster(other);
            for (var i = 0; i < clusters.Count; i++)
                AddAmbush(events, $"Ambush_Forest_{i + 1}", TrackEventKind.Ambush, forest, clusters[i]);

            var metroOffset = layout.GetSegmentOffset(1);
            events.Add(new TrackEvent
            {
                id = "Station",
                kind = TrackEventKind.Station,
                scene = metro,
                distance = metroOffset + layout.metroStationStart,
                length = layout.metroStationLength,
                anchorPosition = layout.Evaluate(layout.metro, layout.metroStationStart).position,
                anchorRotation = layout.Evaluate(layout.metro, layout.metroStationStart).FlatRotation
            });
            Point("TurretPickup", TrackEventKind.TurretPickup, metro, One(metro, "Marker_Turret"), 8f, 6f);
            var turret = One(metro, "Marker_Turret");
            var metroSpawns = markers[metro].Where(m => m.name == "Marker_MutantSpawn").ToList();
            if (turret != null)
            {
                var ambushStart = metroOffset + layout.metroAmbushStart;
                events.Add(new TrackEvent
                {
                    id = "MetroAmbush",
                    kind = TrackEventKind.MetroAmbush,
                    scene = metro,
                    distance = ambushStart,
                    length = layout.metroAmbushLength,
                    anchorPosition = turret.Value.position,
                    anchorRotation = turret.Value.rotation,
                    spawns = metroSpawns.Select(Spawn).ToList()
                });
            }

            Point("DarkHour", TrackEventKind.DarkHour, metro, One(metro, "Marker_DarkHourStop"), 10f, 16f);
            Zone("Loop", TrackEventKind.Loop, metro, One(metro, "Marker_LoopStart"), One(metro, "Marker_LoopEnd"));
            Point("DepotGates", TrackEventKind.DepotGates, metro, One(metro, "Marker_DepotGates"), 0f, 2f);

            Point("TunnelExit", TrackEventKind.TunnelExit, baseScene, One(baseScene, "Marker_TunnelExit"), 0f, 2f);
            Point("BaseView", TrackEventKind.BaseView, baseScene, One(baseScene, "Marker_BaseView"), 0f, 10f);
            var end = One(baseScene, "Marker_TrackEnd");
            if (end != null)
            {
                var e = end.Value;
                e.distance = Mathf.Min(e.distance, layout.TotalLength - 1.5f);
                Point("DeadEnd", TrackEventKind.DeadEnd, baseScene, e, 0f, 3f);
            }

            Manual(events, "BaseArrival", TrackEventKind.BaseArrival, baseScene, One(baseScene, "Marker_PerimeterGate"), layout.TotalLength);
            Manual(events, "Finale", TrackEventKind.Finale, baseScene, One(baseScene, "Marker_Transmitter"), layout.TotalLength + 1f);
            return events;
        }

        private static void Manual(List<TrackEvent> events, string id, TrackEventKind kind, string scene, Marker? anchor, float distance)
        {
            if (anchor == null)
                return;
            events.Add(new TrackEvent
            {
                id = id,
                kind = kind,
                scene = scene,
                distance = distance,
                length = 1f,
                manual = true,
                anchorPosition = anchor.Value.position,
                anchorRotation = anchor.Value.rotation
            });
        }

        private static bool InSwamp(LevelLayout layout, float distance) =>
            distance > ForestFeatures.SwampStart - 5f && distance < ForestFeatures.SwampEnd + 5f;

        private static SpawnPoint Spawn(Marker m) => new SpawnPoint { position = m.position, rotation = m.rotation, distance = m.distance, lateral = m.lateral };

        private static List<List<Marker>> Cluster(List<Marker> spawns)
        {
            var result = new List<List<Marker>>();
            foreach (var m in spawns.OrderBy(m => m.distance))
            {
                if (result.Count == 0 || m.distance - result[result.Count - 1].Last().distance > AmbushCluster)
                    result.Add(new List<Marker>());
                result[result.Count - 1].Add(m);
            }

            return result;
        }

        private static void AddAmbush(List<TrackEvent> events, string id, TrackEventKind kind, string scene, List<Marker> spawns)
        {
            if (spawns.Count == 0)
                return;
            var first = spawns.Min(m => m.distance);
            var last = spawns.Max(m => m.distance);
            events.Add(new TrackEvent
            {
                id = id,
                kind = kind,
                scene = scene,
                distance = Mathf.Max(0f, first - AmbushLead),
                length = last - first + AmbushLead + 20f,
                anchorPosition = spawns[0].position,
                anchorRotation = spawns[0].rotation,
                spawns = spawns.Select(Spawn).ToList()
            });
        }
    }
}
