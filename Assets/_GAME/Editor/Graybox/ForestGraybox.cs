using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal static class ForestGraybox
    {
        public const string SceneName = "Forest";
        public const string RootName = "Forest_Graybox";

        public const string BehindGroup = "TrackBehind";
        public const float TrackBehind = 150f;
        public const float GroundBehind = 172f;

        private const string Title = "Graybox: Forest";
        private const float GroundStep = 4f;
        private const float GroundChunk = 100f;
        private const float BigTreeDistance = 26f;
        private const float BigTreeLateral = 20f;
        private const float BigTreeRadius = 0.7f;

        private static readonly float[] LateralFractions =
        {
            -1f, -0.85f, -0.72f, -0.6f, -0.5f, -0.41f, -0.32f, -0.25f, -0.18f, -0.13f, -0.09f, -0.07f, -0.05f, -0.04f, -0.03f, 0f,
            0.03f, 0.04f, 0.05f, 0.07f, 0.09f, 0.13f, 0.18f, 0.25f, 0.32f, 0.41f, 0.5f, 0.6f, 0.72f, 0.85f, 1f
        };

        public static void Build(Scene scene, LevelLayout layout)
        {
            var segment = layout.forest;
            if (!layout.IsStraightAndFlat(segment, layout.ForestBridgeStart - 4f, layout.ForestBridgeEnd + 4f))
                Debug.LogWarning("[Graybox] Мост в LevelLayout попадает на кривую или уклон — геометрия моста может разойтись с путём.");

            ForestFeatures.Refresh(layout);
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
            BuildBehind(t, layout);
            BuildPortal(t, layout);
            BuildSun(t);

            GrayboxKit.Progress(Title, "Hut, swamp, fork, vista", 0.9f);
            ForestSpots.Build(t, layout);
            ForestStops.Build(t, layout);

            BuildMarkers(t, layout);

            foreach (Transform child in t)
            {
                if (child.name is "Markers" || child.name == ForestSpots.BeaconGroup || child.GetComponent<Light>() != null)
                    continue;
                GrayboxKit.MarkStatic(child.gameObject);
            }

            GrayboxKit.EndRoot(scene, root);
        }

        internal static Vector3 GroundPoint(LevelLayout layout, float s, float lateral)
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

            mask *= ForestFeatures.FlatMask(s, lateral);
            var noise = (Mathf.PerlinNoise(point.x * 0.025f + 113f, point.z * 0.025f + 71f) - 0.5f) * 4f;
            noise *= 1f - 0.75f * ForestFeatures.SwampMask(s);
            noise *= 1f - 0.85f * ForestFeatures.GullyMask(s, lateral);
            var y = baseY + noise * mask - ForestFeatures.GullyDrop(s, lateral);
            var branch = ForestFeatures.BranchDistance(layout, point, out var branchY);
            if (branch < 16f)
                y = Mathf.Lerp(branchY, y, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.5f, 16f, branch)));
            point.y = y - ForestFeatures.SwampDrop(s, lateral);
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
                index = BuildGroundRange(group, layout, range.x, range.y, material, index);
        }

        private static int BuildGroundRange(Transform group, LevelLayout layout, float start, float end, Material[] material, int index)
        {
            for (var from = start; from < end - 0.01f; from += GroundChunk)
            {
                var to = Mathf.Min(end, from + GroundChunk);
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
                GrayboxKit.MeshObject(group, $"Ground_{index:00}", origin, mesh, material, true, false);
                index++;
            }

            return index;
        }

        public static void BuildBehind(Transform root, LevelLayout layout)
        {
            var existing = root.Find(BehindGroup);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var group = GrayboxKit.Group(root, BehindGroup).transform;
            GrayboxTrack.BuildBehind(group, layout, layout.forest, TrackBehind, true);
            var end = layout.Evaluate(layout.forest, -TrackBehind);
            var stop = BaseGraybox.BufferStop(group, "DeadEnd", end.position, end.FlatRotation * Quaternion.Euler(0f, 180f, 0f), false);
            GrayboxKit.Box(stop, "Berm", new Vector3(0f, -GrayboxTrack.BedDepth + 0.15f, 2.1f), new Vector3(4.4f, 1.1f, 2.4f), GrayMat.Ground, false,
                Quaternion.Euler(-14f, 0f, 0f));
            BuildGroundRange(group, layout, -GroundBehind, -layout.forestGroundBehindStart, new[] { GrayboxKit.Mat(GrayMat.Ground) }, 0);

            var trees = GrayboxKit.Group(group, "Trees").transform;
            var random = new System.Random(layout.forestTreeSeed + 7919);
            var minS = -GroundBehind + 2f;
            var maxS = -layout.forestGroundBehindStart + 2f;
            var target = Mathf.RoundToInt(layout.forestTreeCount * (maxS - minS) / (layout.forest.length - 2f - maxS));
            var placed = 0;
            for (var attempt = 0; attempt < target * 30 && placed < target; attempt++)
            {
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
                AddTree(trees, $"Tree_{placed:000}", GroundPoint(layout, s, lateral), yaw, height, trunkRadius, crownRadius);
                placed++;
            }

            GrayboxKit.MarkStatic(group.gameObject);
        }

        public static bool RefreshBehind(Scene scene, LevelLayout layout)
        {
            Transform root = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == RootName)
                    root = go.transform;
            }

            if (root == null)
            {
                Debug.LogError("[Graybox] Forest: нет Forest_Graybox.");
                return false;
            }

            ForestFeatures.Refresh(layout);
            var buffer = root.Find("StartBuffer");
            if (buffer != null)
                Object.DestroyImmediate(buffer.gameObject);
            var mainTrees = root.Find("Trees");
            BuildBehind(root, layout);
            if (mainTrees != null)
                root.Find(BehindGroup).Find("Trees").gameObject.SetActive(mainTrees.gameObject.activeSelf);
            return true;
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

            var guards = GrayboxKit.Group(bridge, "Guards").transform;
            foreach (var side in new[] { -1f, 1f })
            {
                GrayboxKit.Blocker(guards, side < 0f ? "Deck_L" : "Deck_R", new Vector3(side * 2.2f, deckTop + 0.7f, 0f), new Vector3(0.1f, 1.4f, layout.forestBridgeLength + 4f));
                foreach (var end in new[] { -1f, 1f })
                {
                    var x0 = side * 2.15f;
                    var x1 = side * width;
                    GrayboxKit.Blocker(guards, $"Cliff_{(end < 0f ? "Start" : "End")}_{(side < 0f ? "L" : "R")}",
                        new Vector3((x0 + x1) * 0.5f, -bed + 0.8f, end * (half + 0.35f)), new Vector3(Mathf.Abs(x1 - x0), 2.2f, 0.3f));
                }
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

        internal static bool IsTreeExcluded(LevelLayout layout, float s, float lateral)
        {
            var abs = Mathf.Abs(lateral);
            if (s > layout.ForestBridgeStart - 12f && s < layout.ForestBridgeEnd + 12f)
                return true;
            if (s > layout.forestClearingStart - 4f && s < layout.forestClearingEnd + 4f && lateral > 4f && lateral < 38f)
                return true;
            if (s > layout.forest.length - 25f && abs < 30f)
                return true;
            return ForestFeatures.Excluded(layout, s, lateral);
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

        private static void BuildMarkers(Transform parent, LevelLayout layout)
        {
            var segment = layout.forest;
            var markers = GrayboxKit.Group(parent, "Markers").transform;

            var treePose = layout.Evaluate(segment, BigTreeDistance);
            var prologue = GroundPoint(layout, BigTreeDistance, BigTreeLateral - BigTreeRadius - 0.45f);
            GrayboxKit.Marker(markers, "Marker_Prologue", prologue, Quaternion.LookRotation(-treePose.Right));

            var start = layout.Evaluate(segment, 0f);
            GrayboxKit.Marker(markers, "Marker_DraisineStart", start.position, start.FlatRotation);
            GrayboxKit.Marker(markers, "Marker_WakeUp", start.position + start.Rotation * GrayboxDraisine.RigAnchorLocal, start.FlatRotation);

            OnTrack(markers, layout, "Marker_BridgeStart", layout.ForestBridgeStart);
            OnTrack(markers, layout, "Marker_BridgeEnd", layout.ForestBridgeEnd);
            OnTrack(markers, layout, "Marker_TunnelEntrance", segment.length - 5f);
            ForestSpots.BuildMarkers(markers, layout);
            ForestStops.BuildMarkers(markers, layout);

            var spawns = new List<Vector2>
            {
                new Vector2(layout.forestMutantSpawn1, -22f),
                new Vector2(layout.forestMutantSpawn2, 16f),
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
