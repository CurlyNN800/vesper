using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Debugging;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal static class ForestGraybox
    {
        public const string SceneName = "Forest";
        public const string RootName = "Forest_Graybox";

        private const string Title = "Graybox: Forest";
        private const float GroundStep = 4f;
        private const float GroundChunk = 100f;
        private const float BigTreeDistance = 26f;
        private const float BigTreeLateral = 20f;
        private const float BigTreeRadius = 0.7f;
        private const float GraveDistance = 38f;
        private const float GraveLateral = 23f;

        private static readonly float[] LateralFractions =
        {
            -1f, -0.72f, -0.5f, -0.32f, -0.18f, -0.09f, -0.05f, -0.03f, 0f, 0.03f, 0.05f, 0.09f, 0.18f, 0.32f, 0.5f, 0.72f, 1f
        };

        public static void Build(Scene scene, LevelLayout layout)
        {
            var segment = layout.forest;
            if (!layout.IsStraightAndFlat(segment, layout.ForestBridgeStart - 4f, layout.ForestBridgeEnd + 4f))
                Debug.LogWarning("[Graybox] Мост в LevelLayout попадает на кривую или уклон — геометрия моста может разойтись с путём.");

            var root = GrayboxKit.BeginRoot(scene, RootName);
            var t = root.transform;

            GrayboxKit.Progress(Title, "Rails", 0.1f);
            GrayboxTrack.Build(t, layout, segment, true);

            GrayboxKit.Progress(Title, "Ground", 0.3f);
            BuildGround(t, layout);
            BuildRavineAndBridge(t, layout);

            GrayboxKit.Progress(Title, "Trees", 0.5f);
            BuildTrees(t, layout);

            GrayboxKit.Progress(Title, "Clearing & portal", 0.8f);
            BuildClearing(t, layout);
            BuildStartBuffer(t, layout);
            BuildPortal(t, layout);
            BuildSun(t);

            var draisine = BuildDraisine(t, layout, out var rigAnchor);
            BuildMarkers(t, layout, rigAnchor);

            foreach (Transform child in t)
            {
                if (child.name is "Markers" || child.gameObject == draisine || child.GetComponent<Light>() != null)
                    continue;
                GrayboxKit.MarkStatic(child.gameObject);
            }

            GrayboxKit.EndRoot(scene, root);
        }

        private static Vector3 GroundPoint(LevelLayout layout, float s, float lateral)
        {
            var segment = layout.forest;
            var pose = layout.Evaluate(segment, s);
            var point = pose.position + pose.Right * lateral;
            var baseY = pose.position.y - GrayboxTrack.BedDepth;

            var ravineDistance = Mathf.Max(0f, Mathf.Max(layout.ForestBridgeStart - s, s - layout.ForestBridgeEnd));
            var mask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 16f, Mathf.Abs(lateral)))
                       * Mathf.SmoothStep(0f, 1f, ravineDistance / 25f)
                       * Mathf.SmoothStep(0f, 1f, (segment.length - s) / 30f)
                       * ClearingMask(layout, s, lateral);

            var noise = (Mathf.PerlinNoise(point.x * 0.025f + 113f, point.z * 0.025f + 71f) - 0.5f) * 4f;
            point.y = baseY + noise * mask;
            return point;
        }

        private static float ClearingMask(LevelLayout layout, float s, float lateral)
        {
            var ds = Mathf.Max(0f, Mathf.Max(layout.forestClearingStart - s, s - layout.forestClearingEnd));
            var dl = Mathf.Max(0f, Mathf.Max(6f - lateral, lateral - 34f));
            return Mathf.SmoothStep(0f, 1f, Mathf.Sqrt(ds * ds + dl * dl) / 10f);
        }

        private static void BuildGround(Transform parent, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, "Ground").transform;
            var material = new[] { GrayboxKit.Mat(GrayMat.Ground) };
            var ranges = new[]
            {
                new Vector2(-layout.forestGroundBehindStart, layout.ForestBridgeStart),
                new Vector2(layout.ForestBridgeEnd, layout.forest.length)
            };

            var index = 0;
            foreach (var range in ranges)
            {
                for (var from = range.x; from < range.y - 0.01f; from += GroundChunk)
                {
                    var to = Mathf.Min(range.y, from + GroundChunk);
                    var rows = Mathf.Max(2, Mathf.CeilToInt((to - from) / GroundStep) + 1);
                    var origin = layout.Evaluate(layout.forest, from).position;
                    var points = new Vector3[rows, LateralFractions.Length];
                    for (var i = 0; i < rows; i++)
                    {
                        var s = Mathf.Lerp(from, to, i / (rows - 1f));
                        for (var j = 0; j < LateralFractions.Length; j++)
                            points[i, j] = GroundPoint(layout, s, LateralFractions[j] * layout.forestGroundHalfWidth) - origin;
                    }

                    var builder = new MeshBuilder(1);
                    builder.AddGrid(0, points);
                    var mesh = builder.ToMesh($"Forest_Ground_{index:00}", true);
                    GrayboxKit.MeshObject(group, $"Ground_{index:00}", origin, mesh, material, true);
                    index++;
                }
            }
        }

        private static void BuildRavineAndBridge(Transform parent, LevelLayout layout)
        {
            var segment = layout.forest;
            var width = layout.forestGroundHalfWidth;
            var depth = layout.forestRavineDepth;
            var bed = GrayboxTrack.BedDepth;
            var half = layout.forestBridgeLength * 0.5f;

            var center = layout.Evaluate(segment, layout.forestBridgeCenter);
            var ravine = GrayboxKit.Frame(parent, "Ravine", center.position, center.FlatRotation).transform;
            GrayboxKit.BoxMinMax(ravine, "Floor", new Vector3(-width, -bed - depth - 0.5f, -half - 1f), new Vector3(width, -bed - depth, half + 1f), GrayMat.Ground);
            GrayboxKit.BoxMinMax(ravine, "Cliff_Start", new Vector3(-width, -bed - depth, -half - 1f), new Vector3(width, -bed - 0.02f, -half), GrayMat.Ground);
            GrayboxKit.BoxMinMax(ravine, "Cliff_End", new Vector3(-width, -bed - depth, half), new Vector3(width, -bed - 0.02f, half + 1f), GrayMat.Ground);

            var bridge = GrayboxKit.Frame(parent, "Bridge", center.position, center.FlatRotation).transform;
            var deckTop = -bed + 0.02f;
            var deckBottom = deckTop - 0.5f;
            const float trussX = 2.3f;
            const float trussTop = 4.2f;

            GrayboxKit.BoxMinMax(bridge, "Deck", new Vector3(-2.2f, deckBottom, -half - 2f), new Vector3(2.2f, deckTop, half + 2f), GrayMat.Metal);
            GrayboxKit.BoxMinMax(bridge, "Abutment_Start", new Vector3(-3f, -bed - depth, -half - 2.5f), new Vector3(3f, deckBottom, -half + 1.5f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(bridge, "Abutment_End", new Vector3(-3f, -bed - depth, half - 1.5f), new Vector3(3f, deckBottom, half + 2.5f), GrayMat.Concrete);

            const int panels = 6;
            var panel = layout.forestBridgeLength / panels;
            var chordBottom = deckBottom + 0.15f;
            for (var side = -1; side <= 1; side += 2)
            {
                var x = side * trussX;
                var name = side < 0 ? "L" : "R";
                GrayboxKit.Box(bridge, $"Chord_Bottom_{name}", new Vector3(x, chordBottom, 0f), new Vector3(0.3f, 0.3f, layout.forestBridgeLength + 3f), GrayMat.Metal);
                GrayboxKit.Box(bridge, $"Chord_Top_{name}", new Vector3(x, trussTop, 0f), new Vector3(0.3f, 0.3f, layout.forestBridgeLength), GrayMat.Metal);

                for (var k = 0; k <= panels; k++)
                {
                    var z = -half + k * panel;
                    GrayboxKit.Box(bridge, $"Vertical_{name}_{k}", new Vector3(x, (chordBottom + trussTop) * 0.5f, z),
                        new Vector3(0.25f, trussTop - chordBottom, 0.25f), GrayMat.Metal);

                    if (k == panels)
                        continue;

                    var rising = k % 2 == 0;
                    var dir = new Vector3(0f, (trussTop - chordBottom) * (rising ? 1f : -1f), panel);
                    var mid = new Vector3(x, (chordBottom + trussTop) * 0.5f, z + panel * 0.5f);
                    GrayboxKit.Box(bridge, $"Diagonal_{name}_{k}", mid, new Vector3(0.2f, 0.2f, dir.magnitude), GrayMat.Metal, true,
                        Quaternion.LookRotation(dir));
                }
            }

            for (var k = 0; k <= panels; k += 2)
            {
                var z = -half + k * panel;
                GrayboxKit.Box(bridge, $"Brace_{k}", new Vector3(0f, trussTop, z), new Vector3(trussX * 2f + 0.3f, 0.25f, 0.25f), GrayMat.Metal);
            }
        }

        private static void BuildTrees(Transform parent, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, "Trees").transform;
            var random = new System.Random(layout.forestTreeSeed);
            var segment = layout.forest;
            var placed = 0;
            var attempts = 0;
            var minS = -layout.forestGroundBehindStart + 2f;
            var maxS = segment.length - 2f;

            while (placed < layout.forestTreeCount && attempts < layout.forestTreeCount * 30)
            {
                attempts++;
                var height = Range(random, 8f, 16f);
                var trunkRadius = Range(random, 0.18f, 0.35f);
                var crownRadius = Range(random, 1.5f, 2.6f);
                var s = Range(random, minS, maxS);
                var side = random.NextDouble() < 0.5 ? -1f : 1f;
                var minLateral = GrayboxTrack.RailHalfGauge + Mathf.Max(layout.forestTreeMinRailDistance + trunkRadius, crownRadius + 1f);
                var lateral = side * Range(random, minLateral, layout.forestGroundHalfWidth - 3f);
                var yaw = Range(random, 0f, 360f);

                if (IsTreeExcluded(layout, s, lateral))
                    continue;

                var ground = GroundPoint(layout, s, lateral);
                AddTree(group, $"Tree_{placed:000}", ground, yaw, height, trunkRadius, crownRadius);
                placed++;
            }

            if (placed < layout.forestTreeCount)
                Debug.LogWarning($"[Graybox] Поставлено деревьев: {placed} из {layout.forestTreeCount}.");
        }

        private static bool IsTreeExcluded(LevelLayout layout, float s, float lateral)
        {
            var abs = Mathf.Abs(lateral);
            if (s > layout.ForestBridgeStart - 12f && s < layout.ForestBridgeEnd + 12f)
                return true;
            if (s > layout.forestClearingStart - 4f && s < layout.forestClearingEnd + 4f && lateral > 4f && lateral < 38f)
                return true;
            if (s > layout.forest.length - 25f && abs < 30f)
                return true;
            return false;
        }

        private static void AddTree(Transform parent, string name, Vector3 ground, float yaw, float height, float trunkRadius, float crownRadius)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var trunkHeight = height * 0.5f + 0.3f;
            GrayboxKit.Cylinder(parent, $"{name}_Trunk", ground + Vector3.up * (trunkHeight * 0.5f - 0.3f), trunkRadius, trunkHeight,
                GrayMat.TreeTrunk, false, rotation);
            GrayboxKit.ConeObject(parent, $"{name}_Crown", ground + Vector3.up * (height * 0.3f), crownRadius, height * 0.7f, GrayMat.TreeFoliage)
                .transform.localRotation = rotation;
        }

        private static void BuildClearing(Transform parent, LevelLayout layout)
        {
            var segment = layout.forest;
            var group = GrayboxKit.Group(parent, "Clearing").transform;

            var treeBase = GroundPoint(layout, BigTreeDistance, BigTreeLateral);
            GrayboxKit.Cylinder(group, "BigTree_Trunk", treeBase + Vector3.up * 6.7f, BigTreeRadius, 14f, GrayMat.TreeTrunk);
            GrayboxKit.ConeObject(group, "BigTree_Crown", treeBase + Vector3.up * 7f, 5f, 14f, GrayMat.TreeFoliage);
            GrayboxKit.Cylinder(group, "BigTree_Root_A", treeBase + new Vector3(0.6f, 0.15f, 0.4f), 0.25f, 1.4f, GrayMat.TreeTrunk, true,
                Quaternion.Euler(70f, 30f, 0f));
            GrayboxKit.Cylinder(group, "BigTree_Root_B", treeBase + new Vector3(-0.5f, 0.15f, -0.5f), 0.22f, 1.2f, GrayMat.TreeTrunk, true,
                Quaternion.Euler(-70f, -40f, 0f));

            var gravePose = layout.Evaluate(segment, GraveDistance);
            var grave = GroundPoint(layout, GraveDistance, GraveLateral);
            var graveFrame = GrayboxKit.Frame(group, "Grave", grave, gravePose.FlatRotation * Quaternion.Euler(0f, 90f, 0f)).transform;
            GrayboxKit.Box(graveFrame, "Mound", new Vector3(0f, 0.15f, 0f), new Vector3(0.9f, 0.4f, 2f), GrayMat.Ground);
            GrayboxKit.Box(graveFrame, "Cross_Post", new Vector3(0f, 0.6f, 1.1f), new Vector3(0.08f, 1.3f, 0.08f), GrayMat.Wood);
            GrayboxKit.Box(graveFrame, "Cross_Bar", new Vector3(0f, 0.95f, 1.1f), new Vector3(0.6f, 0.08f, 0.08f), GrayMat.Wood);
        }

        private static void BuildStartBuffer(Transform parent, LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.forest, -0.4f);
            var frame = GrayboxKit.Frame(parent, "StartBuffer", pose.position, pose.FlatRotation).transform;
            var bed = GrayboxTrack.BedDepth;
            GrayboxKit.Box(frame, "Beam", new Vector3(0f, 0.55f, 0f), new Vector3(2.2f, 0.3f, 0.3f), GrayMat.Wood);
            GrayboxKit.Box(frame, "Post_L", new Vector3(-0.9f, (0.7f - bed) * 0.5f, 0f), new Vector3(0.2f, 0.7f + bed, 0.2f), GrayMat.Wood);
            GrayboxKit.Box(frame, "Post_R", new Vector3(0.9f, (0.7f - bed) * 0.5f, 0f), new Vector3(0.2f, 0.7f + bed, 0.2f), GrayMat.Wood);
        }

        private static void BuildPortal(Transform parent, LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.forest, layout.forest.length);
            var portal = GrayboxKit.Frame(parent, "TunnelPortal", pose.position, pose.FlatRotation).transform;
            var bottom = -GrayboxTrack.BedDepth - 1f;

            GrayboxKit.BoxMinMax(portal, "Face_L", new Vector3(-8f, bottom, -1.2f), new Vector3(-2.5f, 9f, 0f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(portal, "Face_R", new Vector3(2.5f, bottom, -1.2f), new Vector3(8f, 9f, 0f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(portal, "Face_Top", new Vector3(-2.5f, 5f, -1.2f), new Vector3(2.5f, 9f, 0f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(portal, "Wing_L", new Vector3(-8.6f, bottom, -10f), new Vector3(-8f, 4f, 0f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(portal, "Wing_R", new Vector3(8f, bottom, -10f), new Vector3(8.6f, 4f, 0f), GrayMat.Concrete);

            GrayboxKit.BoxMinMax(portal, "Hill_L", new Vector3(-45f, bottom, 0f), new Vector3(-3.05f, 10f, 40f), GrayMat.Ground);
            GrayboxKit.BoxMinMax(portal, "Hill_R", new Vector3(3.05f, bottom, 0f), new Vector3(45f, 10f, 40f), GrayMat.Ground);
            GrayboxKit.BoxMinMax(portal, "Hill_Top", new Vector3(-3.05f, 5.45f, 0f), new Vector3(3.05f, 10f, 40f), GrayMat.Ground);
        }

        private static void BuildSun(Transform parent)
        {
            var go = new GameObject("Sun");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.shadows = LightShadows.Soft;
        }

        private static GameObject BuildDraisine(Transform parent, LevelLayout layout, out Transform rigAnchor)
        {
            var pose = layout.Evaluate(layout.forest, 0f);
            var draisine = GrayboxKit.Frame(parent, "Draisine", pose.position, pose.Rotation);
            var t = draisine.transform;

            GrayboxKit.Box(t, "Deck", new Vector3(0f, 0.62f, 0f), new Vector3(1.9f, 0.12f, 2.4f), GrayMat.Wood, false);
            GrayboxKit.Box(t, "Frame_L", new Vector3(-GrayboxTrack.RailHalfGauge, 0.5f, 0f), new Vector3(0.12f, 0.15f, 2.4f), GrayMat.Metal, false);
            GrayboxKit.Box(t, "Frame_R", new Vector3(GrayboxTrack.RailHalfGauge, 0.5f, 0f), new Vector3(0.12f, 0.15f, 2.4f), GrayMat.Metal, false);

            var wheelRotation = Quaternion.Euler(0f, 0f, 90f);
            var wheel = 0;
            for (var x = -1; x <= 1; x += 2)
            for (var z = -1; z <= 1; z += 2)
                GrayboxKit.Cylinder(t, $"Wheel_{wheel++}", new Vector3(x * GrayboxTrack.RailHalfGauge, 0.3f, z * 0.8f), 0.3f, 0.08f,
                    GrayMat.Metal, false, wheelRotation);

            GrayboxKit.Box(t, "Bench", new Vector3(0f, 0.905f, -0.75f), new Vector3(1.6f, 0.45f, 0.5f), GrayMat.Wood, false);
            GrayboxKit.Cylinder(t, "Lever_Post", new Vector3(0f, 1.13f, 0.25f), 0.06f, 0.9f, GrayMat.Metal, false);
            GrayboxKit.Box(t, "Lever_Beam", new Vector3(0f, 1.6f, 0.25f), new Vector3(0.08f, 0.08f, 1.6f), GrayMat.Metal, false);
            GrayboxKit.Box(t, "Lever_Handle_F", new Vector3(0f, 1.6f, 1.05f), new Vector3(1f, 0.05f, 0.05f), GrayMat.Metal, false);
            GrayboxKit.Box(t, "Lever_Handle_B", new Vector3(0f, 1.6f, -0.55f), new Vector3(1f, 0.05f, 0.05f), GrayMat.Metal, false);

            rigAnchor = GrayboxKit.Group(t, "RigAnchor").transform;
            rigAnchor.localPosition = new Vector3(0f, 0.68f, -0.75f);

            var cameraGo = GrayboxKit.Group(rigAnchor, "FallbackCamera");
            cameraGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 600f;
            cameraGo.AddComponent<AudioListener>();
            cameraGo.SetActive(false);

            var mover = draisine.AddComponent<DraisineDebugMover>();
            var serialized = new SerializedObject(mover);
            serialized.FindProperty("rigAnchor").objectReferenceValue = rigAnchor;
            serialized.FindProperty("fallbackCamera").objectReferenceValue = cameraGo;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return draisine;
        }

        private static void BuildMarkers(Transform parent, LevelLayout layout, Transform rigAnchor)
        {
            var segment = layout.forest;
            var markers = GrayboxKit.Group(parent, "Markers").transform;

            var treePose = layout.Evaluate(segment, BigTreeDistance);
            var prologue = GroundPoint(layout, BigTreeDistance, BigTreeLateral - BigTreeRadius - 0.45f);
            GrayboxKit.Marker(markers, "Marker_Prologue", prologue, Quaternion.LookRotation(-treePose.Right));

            GrayboxKit.Marker(markers, "Marker_WakeUp", rigAnchor.position, layout.Evaluate(segment, 0f).FlatRotation);

            var gravePose = layout.Evaluate(segment, GraveDistance);
            GrayboxKit.Marker(markers, "Marker_Grave", GroundPoint(layout, GraveDistance, GraveLateral - 1.3f), Quaternion.LookRotation(gravePose.Right));

            OnTrack(markers, layout, "Marker_BridgeStart", layout.ForestBridgeStart);
            OnTrack(markers, layout, "Marker_BridgeEnd", layout.ForestBridgeEnd);
            OnTrack(markers, layout, "Marker_TunnelEntrance", segment.length - 5f);

            var spawns = new List<Vector2>
            {
                new Vector2(layout.forestMutantSpawn1, -22f),
                new Vector2(layout.forestMutantSpawn2, 16f),
                new Vector2(layout.forestMutantSpawn3, -28f),
                new Vector2(layout.forestMutantSpawn4, 14f)
            };
            foreach (var spawn in spawns)
            {
                var pose = layout.Evaluate(segment, spawn.x);
                var facing = spawn.y > 0f ? -pose.Right : pose.Right;
                GrayboxKit.Marker(markers, "Marker_MutantSpawn", GroundPoint(layout, spawn.x, spawn.y), Quaternion.LookRotation(facing));
            }
        }

        private static void OnTrack(Transform markers, LevelLayout layout, string name, float distance)
        {
            var pose = layout.Evaluate(layout.forest, distance);
            GrayboxKit.Marker(markers, name, pose.position, pose.FlatRotation);
        }

        private static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
    }
}
