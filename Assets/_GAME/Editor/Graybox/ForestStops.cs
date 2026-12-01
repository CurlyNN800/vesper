using System.Collections.Generic;
using UnityEngine;
using Vesper.EditorCutscenes;
using Vesper.EditorEnemies;
using Vesper.Level;
using static Vesper.Graybox.ForestFeatures;

namespace Vesper.Graybox
{
    internal static class ForestStops
    {
        public const string PlayerStartMarker = StartOnFoot.MarkerName;
        public const string GraveName = "PitGrave";
        public const string StakeName = "Stake_Chalk";

        private static readonly Vector2[] StartSpawns =
        {
            new Vector2(16f, -6.5f),
            new Vector2(26f, -10f),
            new Vector2(31f, -6f)
        };

        private static readonly Vector3 House2NoteLocal = new Vector3(-1.3f, 0.15f + 0.75f, -1.8f);
        private const float House2DoorZ = -0.8f;
        private const float SwampHummockLateral = -13.6f;
        private const float SwampHummockRadius = 2.3f;
        private const float StumpHeight = 0.5f;

        public static void Build(Transform parent, LevelLayout layout)
        {
            BuildStart(parent, layout);
            BuildPitGrave(parent, layout);
            BuildHutStop(parent, layout);
            BuildSwampStop(parent, layout);
            BuildHouse2(parent, layout);
            BuildLeashZones(parent, layout);
        }

        private static Vector3 Track(LevelLayout layout, float s, float lateral, float y)
        {
            var pose = layout.Evaluate(layout.forest, s);
            var p = pose.position + pose.Right * lateral;
            p.y = y;
            return p;
        }

        private static float BaseY(LevelLayout layout, float s) => layout.Evaluate(layout.forest, s).position.y - GrayboxTrack.BedDepth;

        private static void BuildStart(Transform parent, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, "StartOnFoot").transform;
            PathStrip(group, layout, "Path_ToDraisine", new[]
            {
                new Vector2(StartS - 1f, StartLateral + 1f),
                new Vector2(StartS - 5f, StartLateral + 5f),
                new Vector2(StartS - 9f, -6.2f),
                new Vector2(StartS - 13f, -3.6f),
                new Vector2(14f, -2.9f),
                new Vector2(3f, -2.7f)
            });
        }

        public static bool RebuildGrave(UnityEngine.SceneManagement.Scene scene, LevelLayout layout)
        {
            Transform parent = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var old = root.name == GraveName ? root.transform : FindDeep(root.transform, GraveName);
                if (old == null)
                    continue;
                parent = old.parent;
                Object.DestroyImmediate(old.gameObject);
                break;
            }

            if (parent == null)
            {
                Debug.LogError($"[Forest] {GraveName} не найдена в сцене");
                return false;
            }

            BuildPitGrave(parent, layout);
            return true;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            for (var i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.name == name)
                    return c;
                var f = FindDeep(c, name);
                if (f != null)
                    return f;
            }
            return null;
        }

        private static void BuildPitGrave(Transform parent, LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.forest, PitS);
            var ground = ForestGraybox.GroundPoint(layout, PitS, PitLateral);
            var pit = GrayboxKit.Frame(parent, GraveName, ground, pose.FlatRotation * Quaternion.Euler(0f, 8f, 0f)).transform;
            GrayboxKit.BoxMinMax(pit, "Mound_Base", new Vector3(-0.55f, -0.5f, -0.93f), new Vector3(0.55f, 0.005f, 0.93f), GrayMat.Ground);
            if (!FinaleProps.Try("PitGrave_Mound", () => FinaleProps.Mound(pit)))
                GrayboxKit.Box(pit, "Mound", new Vector3(0f, 0.15f, 0f), new Vector3(1f, 0.3f, 2f), GrayMat.Ground, false);
            GrayboxKit.Box(pit, "Earth_Spill", new Vector3(-0.95f, 0.03f, -0.5f), new Vector3(0.7f, 0.1f, 0.6f), GrayMat.Ground, false, Quaternion.Euler(0f, 25f, 4f));

            var shovelFoot = new Vector3(-0.25f, 0.1f, -0.75f);
            var shovelEuler = new Vector3(-12f, 25f, 4f);
            if (!FinaleProps.Try("PitGrave_Shovel", () => FinaleProps.Shovel(pit, shovelFoot, shovelEuler)))
                GrayboxKit.Box(pit, "Shovel", shovelFoot + Quaternion.Euler(shovelEuler) * new Vector3(0f, 0.55f, 0f), new Vector3(0.05f, 1.1f, 0.05f), GrayMat.Wood, false,
                    Quaternion.Euler(shovelEuler));

            var flashlightFoot = new Vector3(0.28f, 0.285f, 0.35f);
            var flashlightEuler = new Vector3(8f, 105f, 0f);
            if (!FinaleProps.Try("PitGrave_Flashlight", () => FinaleProps.Flashlight(pit, flashlightFoot, flashlightEuler)))
                GrayboxKit.Cylinder(pit, "Flashlight", flashlightFoot + Quaternion.Euler(flashlightEuler) * new Vector3(0f, 0f, 0.1f), 0.025f, 0.1f, GrayMat.Metal, false,
                    Quaternion.Euler(flashlightEuler) * Quaternion.Euler(90f, 0f, 0f));

            var stakeFoot = new Vector3(0.05f, 0.02f, 1.42f);
            var stakeEuler = new Vector3(-3f, -6f, 0f);
            if (FinaleProps.Try("PitGrave_Stake", () => FinaleProps.Stake(pit, stakeFoot, stakeEuler, true)))
            {
                var stake = pit.Find("Stake");
                if (stake != null)
                    stake.name = StakeName;
            }
            else
            {
                var stake = GrayboxKit.Frame(pit, StakeName, pit.TransformPoint(stakeFoot), pit.rotation * Quaternion.Euler(stakeEuler)).transform;
                GrayboxKit.Box(stake, "Post", new Vector3(0f, 0.2f, 0f), new Vector3(0.05f, 0.56f, 0.04f), GrayMat.Wood, false);
                var chalk = MutantPrefabBuilder.Mat("Note_Chalk", new Color(0.85f, 0.85f, 0.8f), new Color(0.14f, 0.14f, 0.13f));
                var mark = GrayboxKit.Box(stake, "Chalk_Mark", new Vector3(0f, 0.35f, -0.021f), new Vector3(0.007f, 0.17f, 0.002f), GrayMat.Props, false);
                mark.GetComponent<MeshRenderer>().sharedMaterial = chalk;
            }
        }

        private static void BuildHutStop(Transform parent, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, "HutStop").transform;
            Platform(group, layout, "StopPlatform", HutS - 1f, 1f, 5f);
        }

        private static void BuildSwampStop(Transform parent, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, "SwampStop").transform;
            var s = SwampStopS;
            var bed = BaseY(layout, s);
            var water = WaterY(layout, s);
            var deck = water + 0.2f;

            Platform(group, layout, "StopPlatform", s, -1f, 4f);
            Walkway(group, "Walkway_A_0", Track(layout, s, -4.4f, bed + 0.12f), Track(layout, s, -7.5f, deck), 0.65f, true);
            Walkway(group, "Walkway_A_1", Track(layout, s, -7.5f, deck), Track(layout, s + 0.6f, SwampHummockLateral + SwampHummockRadius - 0.3f, deck), 0.65f, true);

            var hummock = Track(layout, s + 0.6f, SwampHummockLateral, water);
            var island = GrayboxKit.Frame(group, "Hummock", hummock, layout.Evaluate(layout.forest, s).FlatRotation).transform;
            GrayboxKit.Cylinder(island, "Mound", new Vector3(0f, -0.55f, 0f), SwampHummockRadius, 1.7f, GrayMat.Ground);
            GrayboxKit.Cylinder(island, "Mound_Top", new Vector3(0.3f, 0.18f, -0.2f), SwampHummockRadius * 0.7f, 0.24f, GrayMat.Ground, false);
            GrayboxKit.Cylinder(island, "Stump", new Vector3(-0.4f, 0.3f + StumpHeight * 0.5f, 0.3f), 0.32f, StumpHeight, GrayMat.TreeTrunk);
            GrayboxKit.Cylinder(island, "Dead_Tree", new Vector3(-1.3f, 2.2f, -0.9f), 0.16f, 4.6f, GrayMat.TreeTrunk, true, Quaternion.Euler(0f, 0f, 9f));

            var start = Track(layout, s + 2.4f, SwampHummockLateral - 1.6f, deck);
            var mid = Track(layout, s + 7.5f, SwampHummockLateral - 3.2f, deck);
            var end = Track(layout, s + 10.5f, SwampHummockLateral - 3.6f, water - 0.12f);
            Walkway(group, "Walkway_B_0", start, mid, 0.55f, true);
            Walkway(group, "Walkway_B_1", mid, end, 0.85f, false);
        }

        private static void BuildHouse2(Transform parent, LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.forest, House2S);
            var ground = ForestGraybox.GroundPoint(layout, House2S, House2Lateral);
            var house = GrayboxKit.Frame(parent, "RuinedHouse", ground, pose.FlatRotation).transform;
            const float hx = House2HalfWidth;
            const float hz = House2HalfLength;
            const float wall = 0.22f;
            const float floor = 0.15f;
            const float top = 2.6f;

            GrayboxKit.BoxMinMax(house, "Foundation", new Vector3(-hx - 0.1f, -0.4f, -hz - 0.1f), new Vector3(hx + 0.1f, 0.02f, hz + 0.1f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(house, "Floor", new Vector3(-hx, 0.02f, -hz), new Vector3(hx, floor, hz), GrayMat.Wood);
            GrayboxKit.WallAlongZ(house, "Wall_Track", hx - wall, hx, -hz, hz, floor, top, GrayMat.Wood, new Vector3(House2DoorZ, 1.1f, 2.1f));
            GrayboxKit.BoxMinMax(house, "Wall_Back_A", new Vector3(-hx, floor, -hz), new Vector3(-hx + wall, top, -0.7f), GrayMat.Wood);
            GrayboxKit.BoxMinMax(house, "Wall_Back_Broken", new Vector3(-hx, floor, -0.7f), new Vector3(-hx + wall, 0.85f, 1.3f), GrayMat.Wood);
            GrayboxKit.BoxMinMax(house, "Wall_Back_B", new Vector3(-hx, floor, 1.3f), new Vector3(-hx + wall, 1.7f, hz), GrayMat.Wood);
            GrayboxKit.BoxMinMax(house, "Wall_South", new Vector3(-hx, floor, -hz), new Vector3(hx, top, -hz + wall), GrayMat.Wood);
            GrayboxKit.BoxMinMax(house, "Wall_North_A", new Vector3(-hx, floor, hz - wall), new Vector3(0.6f, top, hz), GrayMat.Wood);
            GrayboxKit.BoxMinMax(house, "Wall_North_B", new Vector3(0.6f, floor, hz - wall), new Vector3(hx, 1.25f, hz), GrayMat.Wood);
            GrayboxKit.BoxMinMax(house, "Gable_South", new Vector3(-hx, top, -hz), new Vector3(hx, 3.3f, -hz + wall), GrayMat.Wood, false);

            GrayboxKit.Box(house, "Roof_South", new Vector3(0f, top + 0.18f, -1.55f), new Vector3(hx * 2f + 0.5f, 0.12f, 3.3f), GrayMat.Wood, false, Quaternion.Euler(-7f, 0f, 2f));
            GrayboxKit.Box(house, "Roof_Collapsed", new Vector3(-0.4f, 1.15f, 1.75f), new Vector3(3.6f, 0.12f, 2.6f), GrayMat.Wood, true, Quaternion.Euler(38f, 0f, -6f));
            GrayboxKit.Box(house, "Rafter_0", new Vector3(0f, top + 0.05f, 0.4f), new Vector3(hx * 2f, 0.12f, 0.12f), GrayMat.Wood, false);
            GrayboxKit.Box(house, "Rafter_1", new Vector3(-0.9f, top - 0.6f, 1.1f), new Vector3(0.12f, 0.12f, 2.4f), GrayMat.Wood, false, Quaternion.Euler(28f, 12f, 0f));

            var inside = GrayboxKit.Group(house, "Inside").transform;
            GrayboxKit.Box(inside, "Table", new Vector3(House2NoteLocal.x, floor + 0.375f, House2NoteLocal.z), new Vector3(0.7f, 0.75f, 1.1f), GrayMat.Wood);
            GrayboxKit.Box(inside, "Chair_Fallen", new Vector3(-0.4f, floor + 0.2f, -1.4f), new Vector3(0.4f, 0.4f, 0.4f), GrayMat.Wood, true, Quaternion.Euler(0f, 30f, 80f));
            GrayboxKit.BoxMinMax(inside, "Bunk", new Vector3(0.3f, floor, -hz + wall), new Vector3(hx - wall, floor + 0.45f, -hz + wall + 0.8f), GrayMat.Wood);
            GrayboxKit.Box(inside, "Debris_0", new Vector3(0.6f, floor + 0.1f, 0.9f), new Vector3(1.2f, 0.2f, 0.5f), GrayMat.Wood, true, Quaternion.Euler(0f, 35f, 8f));
            GrayboxKit.Box(inside, "Debris_1", new Vector3(-1.7f, floor + 0.15f, 0.2f), new Vector3(0.5f, 0.3f, 0.9f), GrayMat.Concrete, true, Quaternion.Euler(0f, -20f, 0f));
            GrayboxKit.Box(inside, "Debris_2", new Vector3(1.4f, floor + 0.06f, 1.9f), new Vector3(0.7f, 0.12f, 0.35f), GrayMat.Wood, false, Quaternion.Euler(0f, 70f, 0f));
            var blood = MutantPrefabBuilder.Mat("Note_Blood", new Color(0.24f, 0.015f, 0.012f), Color.black);
            var stain = GrayboxKit.Box(inside, "Stain", new Vector3(-0.9f, floor + 0.004f, -1.2f), new Vector3(1.1f, 0.006f, 0.7f), GrayMat.Ground, false, Quaternion.Euler(0f, 20f, 0f));
            stain.GetComponent<MeshRenderer>().sharedMaterial = blood;

            var outside = GrayboxKit.Group(house, "Outside").transform;
            GrayboxKit.Box(outside, "Door_Fallen", new Vector3(hx + 0.9f, 0.05f, House2DoorZ - 0.3f), new Vector3(0.9f, 0.05f, 2f), GrayMat.Wood, false, Quaternion.Euler(0f, 18f, 3f));
            GrayboxKit.BoxMinMax(outside, "Step", new Vector3(hx, -0.3f, House2DoorZ - 0.6f), new Vector3(hx + 0.55f, 0.08f, House2DoorZ + 0.6f), GrayMat.Wood);
            GrayboxKit.Box(outside, "Beam_Fallen", new Vector3(-hx - 0.8f, 0.12f, 1.2f), new Vector3(0.18f, 0.18f, 3f), GrayMat.Wood, true, Quaternion.Euler(0f, 25f, 0f));

            var group = GrayboxKit.Group(parent, "House2Stop").transform;
            Platform(group, layout, "StopPlatform", House2S + House2DoorZ, -1f, 5f);
            PathStrip(group, layout, "Path_House2", new[]
            {
                new Vector2(House2S + House2DoorZ, -4.4f),
                new Vector2(House2S + House2DoorZ, House2Lateral + hx + 0.6f)
            });
        }

        private static void BuildLeashZones(Transform parent, LevelLayout layout)
        {
            var zones = GrayboxKit.Group(parent, "LeashFreeZones").transform;
            Zone(zones, layout, "Start", 22f, -11f, new Vector3(30f, 20f, 66f));
            Zone(zones, layout, "Hut", HutS, 4f, new Vector3(16f, 14f, 26f));
            Zone(zones, layout, "Swamp", SwampStopS + 3f, -10f, new Vector3(24f, 14f, 30f));
            Zone(zones, layout, "House2", House2S, -6f, new Vector3(16f, 14f, 26f));
        }

        private static void Zone(Transform parent, LevelLayout layout, string name, float s, float lateral, Vector3 size)
        {
            var pose = layout.Evaluate(layout.forest, s);
            GrayboxKit.Frame(parent, name, pose.position + pose.Right * lateral, pose.FlatRotation).AddComponent<LeashFreeZone>().Setup(size);
        }

        private static void Platform(Transform parent, LevelLayout layout, string name, float s, float side, float length)
        {
            var pose = layout.Evaluate(layout.forest, s);
            var y = BaseY(layout, s);
            var center = Track(layout, s, side * 3.5f, y);
            var frame = GrayboxKit.Frame(parent, name, center, pose.FlatRotation).transform;
            GrayboxKit.Box(frame, "Deck", new Vector3(0f, 0.0f, 0f), new Vector3(1.8f, 0.24f, length), GrayMat.Wood);
            for (var i = 0; i < 2; i++)
                GrayboxKit.Box(frame, $"Post_{i}", new Vector3(side * 0.95f, 0.45f, (i == 0 ? -1f : 1f) * (length * 0.5f - 0.2f)), new Vector3(0.12f, 1f, 0.12f), GrayMat.Wood, false);
        }

        private static void PathStrip(Transform parent, LevelLayout layout, string name, Vector2[] points)
        {
            var group = GrayboxKit.Group(parent, name).transform;
            var samples = new List<Vector3>();
            for (var i = 0; i + 1 < points.Length; i++)
            {
                var a = points[i];
                var b = points[i + 1];
                var steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 1.5f));
                for (var k = 0; k < steps; k++)
                {
                    var p = Vector2.Lerp(a, b, k / (float)steps);
                    samples.Add(ForestGraybox.GroundPoint(layout, p.x, p.y));
                }
            }

            var last = points[points.Length - 1];
            samples.Add(ForestGraybox.GroundPoint(layout, last.x, last.y));
            for (var i = 0; i + 1 < samples.Count; i++)
            {
                var a = samples[i];
                var b = samples[i + 1];
                var dir = b - a;
                if (dir.sqrMagnitude < 1e-4f)
                    continue;
                GrayboxKit.Box(group, $"Strip_{i:00}", (a + b) * 0.5f + Vector3.up * 0.03f, new Vector3(1.1f, 0.04f, dir.magnitude + 0.15f), GrayMat.Path, false,
                    Quaternion.LookRotation(dir));
            }
        }

        private static void Walkway(Transform parent, string name, Vector3 from, Vector3 to, float postDepth, bool posts)
        {
            var dir = to - from;
            var length = dir.magnitude;
            if (length < 0.1f)
                return;
            var frame = GrayboxKit.Frame(parent, name, (from + to) * 0.5f, Quaternion.LookRotation(dir)).transform;
            GrayboxKit.Blocker(frame, "Walk", new Vector3(0f, -0.06f, 0f), new Vector3(1.25f, 0.12f, length + 0.2f));
            var count = Mathf.Max(2, Mathf.RoundToInt(length / 0.5f));
            var random = new System.Random(name.Length * 7919 + (int)(length * 100f));
            for (var i = 0; i <= count; i++)
            {
                var z = -length * 0.5f + length * i / count;
                var yaw = ((float)random.NextDouble() - 0.5f) * 10f;
                var drop = (float)random.NextDouble() * 0.03f;
                GrayboxKit.Box(frame, $"Sleeper_{i:00}", new Vector3(((float)random.NextDouble() - 0.5f) * 0.12f, -0.05f - drop, z), new Vector3(1.35f, 0.1f, 0.22f), GrayMat.Sleepers, false,
                    Quaternion.Euler(0f, yaw, 0f));
            }

            foreach (var x in new[] { -0.42f, 0.42f })
                GrayboxKit.Box(frame, x < 0f ? "Stringer_L" : "Stringer_R", new Vector3(x, -0.15f, 0f), new Vector3(0.1f, 0.1f, length), GrayMat.Wood, false);

            if (!posts)
                return;
            foreach (var z in new[] { -length * 0.5f + 0.2f, length * 0.5f - 0.2f })
            foreach (var x in new[] { -0.5f, 0.5f })
            {
                var post = GrayboxKit.Cylinder(frame, "Post", new Vector3(x, -0.2f - postDepth * 0.5f, z), 0.06f, postDepth, GrayMat.Wood, false);
                post.transform.rotation = Quaternion.identity;
            }
        }

        public static void BuildMarkers(Transform markers, LevelLayout layout)
        {
            var start = ForestGraybox.GroundPoint(layout, StartS, StartLateral);
            var draisine = layout.Evaluate(layout.forest, 0f).position;
            var facing = draisine - start;
            facing.y = 0f;
            GrayboxKit.Marker(markers, PlayerStartMarker, start, Quaternion.LookRotation(facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward));

            foreach (var spawn in StartSpawns)
            {
                var pose = layout.Evaluate(layout.forest, spawn.x);
                var toPlayer = start - ForestGraybox.GroundPoint(layout, spawn.x, spawn.y);
                toPlayer.y = 0f;
                GrayboxKit.Marker(markers, "Marker_MutantSpawn", ForestGraybox.GroundPoint(layout, spawn.x, spawn.y),
                    Quaternion.LookRotation(toPlayer.sqrMagnitude > 1e-4f ? toPlayer.normalized : pose.Right));
            }

            var house = layout.Evaluate(layout.forest, House2S);
            var houseFrame = Matrix4x4.TRS(ForestGraybox.GroundPoint(layout, House2S, House2Lateral), house.FlatRotation, Vector3.one);
            GrayboxKit.Marker(markers, "Marker_House2Note", houseFrame.MultiplyPoint3x4(House2NoteLocal), house.FlatRotation * Quaternion.Euler(0f, -80f, 0f));
            GrayboxKit.Marker(markers, "Marker_House2Stop", house.position, house.FlatRotation);

            var swamp = layout.Evaluate(layout.forest, SwampStopS);
            var hummock = Track(layout, SwampStopS + 0.6f, SwampHummockLateral, WaterY(layout, SwampStopS));
            var stump = hummock + swamp.FlatRotation * new Vector3(-0.4f, 0.3f + StumpHeight, 0.3f);
            GrayboxKit.Marker(markers, "Marker_SwampNote", stump, swamp.FlatRotation * Quaternion.Euler(0f, 100f, 0f));
            GrayboxKit.Marker(markers, "Marker_SwampStop", swamp.position, swamp.FlatRotation);
        }
    }
}
