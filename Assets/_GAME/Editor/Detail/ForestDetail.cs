using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.Detail
{
    internal static partial class ForestDetail
    {
        public const string RootName = "Forest_Detail";

        private const string Title = "Detail: Forest";
        private const float ChunkLength = 100f;
        private const float CellLength = 40f;
        private const float PoleLateral = -4.6f;
        private const float PoleSpacing = 42f;
        private const float PoleHeight = 7.5f;
        private const float MinTrackDistance = GrayboxTrack.RailHalfGauge + 3f;
        private const float OverheadClearance = 5.2f;
        private const float NearBand = 40f;
        private const float LeashBand = 19f;

        private static readonly float[] InsulatorX = { -0.7f, -0.3f, 0.3f, 0.7f };

        public static ForestStats LastStats { get; private set; }
        public static ForestStats LastFarStats { get; private set; }
        public static int LastColliders { get; private set; }

        private class Context
        {
            public LevelLayout layout;
            public LevelLayout.TrackSegment segment;
            public System.Random random;
            public Keepout markers;
            public Keepout solids;
            public ChunkedMeshes casters;
            public ChunkedMeshes small;
            public LodCells forest;
            public LodCells far;
            public Transform graybox;
            public Transform colliders;
            public int colliderCount;
            public float density;
            public readonly List<float> poleS = new List<float>();
        }

        public static void Build(Scene scene, LevelLayout layout, GrayboxDetailSettings settings)
        {
            ForestFeatures.Refresh(layout);
            var root = GrayboxKit.BeginRoot(scene, RootName);
            var c = new Context
            {
                layout = layout,
                segment = layout.forest,
                random = new System.Random(settings.seed),
                markers = DetailKit.MarkerKeepout(scene, 3f),
                solids = new Keepout(),
                casters = new ChunkedMeshes(ChunkLength),
                small = new ChunkedMeshes(ChunkLength),
                forest = new LodCells(CellLength),
                far = new LodCells(CellLength),
                graybox = DetailKit.FindGraybox(scene, ForestGraybox.RootName),
                colliders = GrayboxKit.Group(root.transform, "Colliders").transform,
                density = settings.density
            };

            var replacements = CollectGrayboxTrees(scene);
            SetGrayboxTrees(scene, false);

            GrayboxKit.Progress(Title, "Telegraph poles", 0.05f);
            BuildPoles(c);
            GrayboxKit.Progress(Title, "Signals, wagon, details", 0.12f);
            BuildSignals(c);
            BuildWagon(c);
            BuildUnsettling(c);
            GrayboxKit.Progress(Title, "Track tunnel", 0.2f);
            BuildOverhang(c, 6f, c.segment.length - 30f);
            GrayboxKit.Progress(Title, "Forest", 0.3f);
            BuildReplacementTrees(c, replacements);
            BuildForest(c, -layout.forestGroundBehindStart + 2f, c.segment.length - 2f, 1f);
            GrayboxKit.Progress(Title, "Ground clutter", 0.6f);
            BuildGroundClutter(c, -layout.forestGroundBehindStart + 2f, c.segment.length - 2f, 1f);
            GrayboxKit.Progress(Title, "Hut, swamp, fork, vista", 0.68f);
            BuildSpots(c, root.transform);

            GrayboxKit.Progress(Title, "Meshes", 0.75f);
            var statics = GrayboxKit.Group(root.transform, "Props").transform;
            c.casters.Emit(statics, "Large", true);
            c.small.Emit(statics, "Small", false);
            GrayboxKit.MarkStatic(statics.gameObject);
            LastStats = c.forest.Emit(root.transform, "Forest", 0.4f, 0.17f);
            LastFarStats = c.far.Emit(root.transform, "ForestFar", 0.12f, 0.12f, true);
            GrayboxKit.MarkStatic(c.colliders.gameObject);
            LastColliders = c.colliderCount;

            GrayboxKit.Progress(Title, "Behind start", 0.85f);
            BuildBehind(scene, root.transform, layout, settings);

            GrayboxKit.Progress(Title, "Ground fog", 0.9f);
            BuildGroundFog(c, root.transform);
            BuildSwampMist(c, root.transform);

            Debug.Log($"[Detail] Лес: ячеек {LastStats.cells}, рендереров {LastStats.renderers}, треугольников LOD0 {LastStats.lod0Triangles:N0}, LOD1 {LastStats.lod1Triangles:N0}; " +
                      $"импостеры: ячеек {LastFarStats.cells}, треугольников {LastFarStats.lod0Triangles:N0}; коллайдеров {LastColliders}.");
            GrayboxKit.EndRoot(scene, root);
        }

        public static void SetGrayboxTrees(Scene scene, bool active)
        {
            var graybox = DetailKit.FindGraybox(scene, ForestGraybox.RootName);
            if (graybox == null)
                return;
            foreach (var path in new[] { "Trees", $"{ForestGraybox.BehindGroup}/Trees" })
            {
                var trees = graybox.Find(path);
                if (trees == null || trees.gameObject.activeSelf == active)
                    continue;
                Undo.RecordObject(trees.gameObject, "Toggle Graybox Trees");
                trees.gameObject.SetActive(active);
            }
        }

        private static List<(Vector3 position, float height)> CollectGrayboxTrees(Scene scene)
        {
            var list = new List<(Vector3, float)>();
            var graybox = DetailKit.FindGraybox(scene, ForestGraybox.RootName);
            var trees = graybox != null ? graybox.Find("Trees") : null;
            if (trees == null)
                return list;

            foreach (Transform t in trees)
            {
                if (!t.name.EndsWith("_Trunk"))
                    continue;
                var trunkHeight = t.localScale.y * 2f;
                var height = Mathf.Max(6f, (trunkHeight - 0.3f) * 2f);
                list.Add((t.position - Vector3.up * (trunkHeight * 0.5f - 0.3f), height));
            }

            return list;
        }

        private static Vector3 Ground(Context c, float s, float lateral) => ForestGraybox.GroundPoint(c.layout, s, lateral);

        private static Vector3 Surface(Context c, float s, float lateral)
        {
            var ground = Ground(c, s, lateral);
            if (ForestFeatures.SwampMask(s) > 0f)
                ground.y = Mathf.Max(ground.y, ForestFeatures.WaterY(c.layout, s));
            return ground;
        }

        private static void Solid(Context c, float lateral, Vector3 ground, float radius, float height = 3f)
        {
            if (Mathf.Abs(lateral) > LeashBand)
                return;
            DetailKit.Trunk(c.colliders, ground, radius, height);
            c.colliderCount++;
        }

        private static void SolidBox(Context c, float lateral, Vector3 center, Quaternion rotation, Vector3 size)
        {
            if (Mathf.Abs(lateral) > LeashBand)
                return;
            DetailKit.Collider(c.colliders, "Box", center, rotation, size);
            c.colliderCount++;
        }

        private static bool Free(Context c, float s, float lateral, Vector3 position, float radius, bool solid)
        {
            if (Mathf.Abs(lateral) - radius < MinTrackDistance)
                return false;
            if (ForestGraybox.IsTreeExcluded(c.layout, s, lateral))
                return false;
            if (c.markers.Blocked(position, radius))
                return false;
            if (solid && c.solids.Blocked(position, radius))
                return false;
            return true;
        }

        private static float SampleLateral(Context c, float min, float max)
        {
            var u = Mathf.Pow((float)c.random.NextDouble(), 0.75f);
            return (c.random.NextDouble() < 0.5 ? -1f : 1f) * Mathf.Lerp(min, max, u);
        }

        private static void BuildPoles(Context c)
        {
            var layout = c.layout;
            var tops = new List<(float s, Vector3 basePoint, Quaternion rotation)>();
            for (var s = 12f; s < c.segment.length - 30f; s += PoleSpacing)
            {
                if (s > layout.ForestBridgeStart - 8f && s < layout.ForestBridgeEnd + 8f)
                    continue;

                var pose = layout.Evaluate(c.segment, s);
                var ground = Ground(c, s, PoleLateral);
                if (c.markers.Blocked(ground, 1f))
                    continue;

                var lean = Quaternion.Euler(DetailKit.Range(c.random, -3f, 3f), 0f, DetailKit.Range(c.random, -3f, 3f));
                var rotation = pose.FlatRotation * lean;
                var basePoint = ground - Vector3.up * 0.4f;
                var mesh = c.casters.At(s, ground);
                mesh.Cylinder(DetailMat.DeadWood, basePoint, basePoint + rotation * Vector3.up * PoleHeight, 0.14f, 0.11f, 7);
                mesh.Box(DetailMat.DeadWood, basePoint + rotation * new Vector3(0f, PoleHeight - 0.5f, 0f), rotation, new Vector3(1.7f, 0.1f, 0.12f));
                mesh.Box(DetailMat.DeadWood, basePoint + rotation * new Vector3(0.35f, PoleHeight - 0.85f, 0f),
                    rotation * Quaternion.Euler(0f, 0f, 45f), new Vector3(0.06f, 0.75f, 0.06f));

                foreach (var x in InsulatorX)
                {
                    var a = basePoint + rotation * new Vector3(x, PoleHeight - 0.45f, 0f);
                    c.small.At(s, ground).Cylinder(DetailMat.Paper, a, a + rotation * Vector3.up * 0.16f, 0.045f, 0.03f, 5);
                }

                c.solids.Add(ground, 1.2f);
                Solid(c, PoleLateral, ground, 0.16f, PoleHeight);
                c.poleS.Add(s);
                tops.Add((s, basePoint, rotation));
            }

            for (var i = 0; i + 1 < tops.Count; i++)
            {
                var a = tops[i];
                var b = tops[i + 1];
                foreach (var x in InsulatorX)
                {
                    var pa = a.basePoint + a.rotation * new Vector3(x, PoleHeight - 0.29f, 0f);
                    var pb = b.basePoint + b.rotation * new Vector3(x, PoleHeight - 0.29f, 0f);
                    var span = Vector3.Distance(pa, pb);
                    var mesh = c.small.At(a.s, a.basePoint);
                    if (x < 0f && DetailKit.Chance(c.random, 0.12f))
                    {
                        var hang = new List<Vector3>();
                        var dir = (pb - pa).normalized;
                        var drop = Mathf.Min(PoleHeight - 0.8f, span * 0.3f);
                        for (var k = 0; k <= 8; k++)
                        {
                            var t = k / 8f;
                            hang.Add(pa + dir * (t * 1.8f) - Vector3.up * (drop * t * t) + a.rotation * Vector3.left * (0.9f * t));
                        }

                        mesh.Tube(DetailMat.Cable, hang, 0.012f, 3);
                        continue;
                    }

                    var sag = 0.5f + span * 0.012f + DetailKit.Range(c.random, 0f, 0.35f);
                    mesh.Tube(DetailMat.Cable, DetailKit.Catenary(pa, pb, sag, 14), 0.012f, 3);
                }
            }
        }

        private static void BuildSignals(Context c)
        {
            var spots = new[] { 140f, 415f, 690f };
            foreach (var spot in spots)
            {
                var s = Mathf.Min(spot, c.segment.length - 45f);
                const float lateral = 4.4f;
                for (var attempt = 0; attempt < 6; attempt++, s += 7f)
                {
                    var ground = Ground(c, s, lateral);
                    if (!Free(c, s, lateral, ground, 0.1f, true))
                        continue;

                    BuildSignal(c, s, ground);
                    c.solids.Add(ground, 1.2f);
                    SolidBox(c, lateral, ground + Vector3.up * 0.4f, c.layout.Evaluate(c.segment, s).FlatRotation, new Vector3(0.8f, 1.2f, 0.8f));
                    Solid(c, lateral, ground, 0.12f, 5.3f);
                    break;
                }
            }
        }

        private static void BuildSignal(Context c, float s, Vector3 ground)
        {
            var pose = c.layout.Evaluate(c.segment, s);
            var rotation = pose.FlatRotation * Quaternion.Euler(DetailKit.Range(c.random, -4f, 4f), 0f, DetailKit.Range(c.random, -4f, 4f));
            var mesh = c.casters.At(s, ground);
            Vector3 P(float x, float y, float z) => ground + rotation * new Vector3(x, y, z);

            mesh.Box(DetailMat.Concrete, P(0f, 0.15f, 0f), rotation, new Vector3(0.8f, 0.7f, 0.8f));
            mesh.Cylinder(DetailMat.Rust, P(0f, 0.5f, 0f), P(0f, 5.3f, 0f), 0.09f, 0.075f, 8);
            mesh.Box(DetailMat.DarkPaint, P(0f, 4.6f, -0.12f), rotation, new Vector3(0.7f, 1.3f, 0.05f));
            mesh.Box(DetailMat.Rust, P(0f, 4.6f, -0.2f), rotation, new Vector3(0.45f, 0.95f, 0.18f));
            foreach (var y in new[] { 4.85f, 4.35f })
            {
                mesh.Cylinder(DetailMat.DarkPaint, P(0f, y, -0.29f), P(0f, y, -0.55f), 0.13f, 0.13f, 8, false);
                mesh.Cylinder(DetailMat.Cable, P(0f, y, -0.3f), P(0f, y, -0.31f), 0.1f, 0.1f, 8);
            }

            mesh.Box(DetailMat.Rust, P(-0.18f, 2.6f, 0.15f), rotation, new Vector3(0.04f, 3.6f, 0.04f));
            mesh.Box(DetailMat.Rust, P(0.18f, 2.6f, 0.15f), rotation, new Vector3(0.04f, 3.6f, 0.04f));
            for (var y = 1f; y < 4.3f; y += 0.35f)
                mesh.Box(DetailMat.Rust, P(0f, y, 0.15f), rotation, new Vector3(0.36f, 0.03f, 0.03f));
        }

        private static void BuildWagon(Context c)
        {
            var s = 255f;
            const float lateral = -10.5f;
            for (var attempt = 0; attempt < 8; attempt++, s += 12f)
            {
                var ground = Ground(c, s, lateral);
                if (!Free(c, s, lateral, ground, 5.5f, true))
                    continue;

                var pose = c.layout.Evaluate(c.segment, s);
                var rotation = Quaternion.Euler(0f, pose.yaw + 14f, 0f) * Quaternion.Euler(-2f, 0f, 5f);
                var center = ground + Vector3.up * (2.45f - 0.35f);
                Vector3 P(float x, float y, float z) => center + rotation * new Vector3(x, y, z);
                var mesh = c.casters.At(s, ground);

                mesh.Box(DetailMat.Rust, P(0f, 0f, 0f), rotation, new Vector3(2.9f, 2.6f, 10f));
                mesh.Box(DetailMat.Rust, P(0f, 1.36f, 0f), rotation, new Vector3(3.05f, 0.14f, 10.15f));
                mesh.Box(DetailMat.Cable, P(1.452f, -0.1f, 0.4f), rotation, new Vector3(0.01f, 2.1f, 2.0f));
                mesh.Box(DetailMat.Rust, P(1.53f, -0.1f, 2.2f), rotation, new Vector3(0.05f, 2.2f, 2.0f));
                mesh.Box(DetailMat.Rust, P(1.53f, 1.05f, 1.6f), rotation, new Vector3(0.08f, 0.08f, 5.2f));
                for (var z = -4.6f; z <= 4.61f; z += 1.15f)
                {
                    if (z > -0.8f && z < 1.6f)
                        continue;
                    mesh.Box(DetailMat.Rust, P(1.48f, 0f, z), rotation, new Vector3(0.06f, 2.6f, 0.1f));
                    mesh.Box(DetailMat.Rust, P(-1.48f, 0f, z), rotation, new Vector3(0.06f, 2.6f, 0.1f));
                }

                mesh.Box(DetailMat.DarkPaint, P(0f, -1.45f, 0f), rotation, new Vector3(2.5f, 0.3f, 10.4f));
                foreach (var bz in new[] { -3.4f, 3.4f })
                {
                    mesh.Box(DetailMat.DarkPaint, P(0f, -1.8f, bz), rotation, new Vector3(2.0f, 0.4f, 2.4f));
                    foreach (var az in new[] { -0.85f, 0.85f })
                    {
                        mesh.Cylinder(DetailMat.Metal, P(-0.85f, -2.0f, bz + az), P(0.85f, -2.0f, bz + az), 0.07f, 0.07f, 6);
                        foreach (var wx in new[] { -0.75f, 0.75f })
                            mesh.Cylinder(DetailMat.Rust, P(wx - 0.06f, -2.0f, bz + az), P(wx + 0.06f, -2.0f, bz + az), 0.45f, 0.45f, 12);
                    }
                }

                foreach (var end in new[] { -1f, 1f })
                foreach (var bx in new[] { -0.9f, 0.9f })
                    mesh.Cylinder(DetailMat.Metal, P(bx, -1.2f, end * 5.2f), P(bx, -1.2f, end * 5.55f), 0.16f, 0.16f, 8);

                for (var k = 0; k < 4; k++)
                    TreeKit.Bush(c.small.At(s, ground), c.random, P(DetailKit.Range(c.random, -2.2f, 2.2f), -2.1f, DetailKit.Range(c.random, -5.5f, 5.5f)),
                        DetailKit.Range(c.random, 0.6f, 1.1f));

                c.solids.Add(ground, 5.5f);
                SolidBox(c, lateral, center + rotation * new Vector3(0f, -0.5f, 0f), rotation, new Vector3(3f, 3.6f, 10.4f));
                return;
            }

            Debug.LogWarning("[Detail] Не нашлось места для вагона.");
        }

        private static bool NearPole(Context c, float s, float lateral)
        {
            if (lateral > 0f)
                return false;
            foreach (var p in c.poleS)
            {
                if (Mathf.Abs(p - s) < 3f)
                    return true;
            }

            return false;
        }

        private static void BuildOverhang(Context c, float from, float to)
        {
            var layout = c.layout;
            var placed = 0;
            foreach (var side in new[] { -1f, 1f })
            {
                for (var s = from + (side > 0f ? 4f : 0f); s < to; s += DetailKit.Range(c.random, 6f, 11f) / Mathf.Max(0.3f, c.density))
                {
                    if (!DetailKit.Chance(c.random, 0.78f))
                        continue;
                    var lateral = side * DetailKit.Range(c.random, MinTrackDistance + 0.5f, MinTrackDistance + 2.6f);
                    var ground = Ground(c, s, lateral);
                    if (!Free(c, s, lateral, ground, 0.2f, true) || NearPole(c, s, lateral))
                        continue;

                    var pose = layout.Evaluate(c.segment, s);
                    var toward = -pose.Right * side;
                    toward = (toward + pose.FlatForward * DetailKit.Range(c.random, -0.25f, 0.25f)).normalized;
                    var conifer = DetailKit.Chance(c.random, 0.3f);
                    var cell = c.forest.At(s, lateral, ground);
                    TreeKit.Overhang(cell, c.random, ground, toward, DetailKit.Range(c.random, 12f, 17f), DetailKit.Range(c.random, 0.2f, 0.34f), conifer,
                        OverheadClearance);
                    c.solids.Add(ground, 1.1f);
                    Solid(c, lateral, ground, 0.3f, 4f);
                    placed++;
                }
            }

            Debug.Log($"[Detail] Лес: нависающих деревьев {placed}.");
        }

        private static void BuildReplacementTrees(Context c, List<(Vector3 position, float height)> spots)
        {
            foreach (var (position, height) in spots)
            {
                var s = 0f;
                var lateral = 0f;
                Project(c, position, ref s, ref lateral);
                if (c.solids.Blocked(position, 0.6f) || c.markers.Blocked(position, 0.6f))
                    continue;

                var room = Mathf.Abs(lateral) - MinTrackDistance - 0.3f;
                if (room < 0.4f)
                    continue;
                var cell = c.forest.At(s, lateral, position);
                var rotation = Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f);
                var away = c.layout.Evaluate(c.segment, s).Right * Mathf.Sign(lateral);
                if (DetailKit.Chance(c.random, 0.25f))
                    TreeKit.Dead(cell, c.random, position, rotation, height * 0.8f, DetailKit.Range(c.random, 0.18f, 0.32f), Mathf.Min(2.2f, room),
                        DetailKit.Chance(c.random, 0.4f), true, away);
                else
                    TreeKit.Pine(cell, position, rotation, height, DetailKit.Range(c.random, 0.2f, 0.34f), Mathf.Min(DetailKit.Range(c.random, 1.6f, 2.5f), room),
                        c.random.Next(3, 6));
                c.solids.Add(position, 1f);
                Solid(c, lateral, position, 0.3f);
            }
        }

        private static void Project(Context c, Vector3 position, ref float s, ref float lateral)
        {
            var best = float.MaxValue;
            for (var t = -c.layout.forestGroundBehindStart; t <= c.segment.length; t += 10f)
            {
                var p = c.layout.Evaluate(c.segment, t).position;
                var d = (new Vector2(p.x, p.z) - new Vector2(position.x, position.z)).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    s = t;
                }
            }

            var pose = c.layout.Evaluate(c.segment, s);
            s += Vector3.Dot(position - pose.position, pose.FlatForward);
            pose = c.layout.Evaluate(c.segment, s);
            lateral = Vector3.Dot(position - pose.position, pose.Right);
        }

        private static float NearLateral(Context c, float min) => (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, min, NearBand);

        private static void BuildForest(Context c, float minS, float maxS, float scale)
        {
            var maxLateral = c.layout.forestGroundHalfWidth - 2f;
            var d = c.density * scale;
            var kinds = new[]
            {
                (name: "big", count: Mathf.RoundToInt(1010 * d), min: MinTrackDistance + 2.2f),
                (name: "dead", count: Mathf.RoundToInt(430 * d), min: MinTrackDistance + 1.5f),
                (name: "young", count: Mathf.RoundToInt(730 * d), min: MinTrackDistance + 0.8f),
                (name: "shrub", count: Mathf.RoundToInt(340 * d), min: MinTrackDistance + 0.3f),
                (name: "farPine", count: Mathf.RoundToInt(1240 * d), min: NearBand),
                (name: "farDead", count: Mathf.RoundToInt(520 * d), min: NearBand)
            };

            foreach (var kind in kinds)
            {
                var placed = 0;
                var far = kind.name.StartsWith("far");
                for (var attempt = 0; attempt < kind.count * 12 && placed < kind.count; attempt++)
                {
                    var s = DetailKit.Range(c.random, minS, maxS);
                    var lateral = far ? SampleLateral(c, kind.min, maxLateral) : NearLateral(c, kind.min);
                    var ground = Ground(c, s, lateral);
                    var rotation = Quaternion.Euler(DetailKit.Range(c.random, -3f, 3f), DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, -3f, 3f));
                    switch (kind.name)
                    {
                        case "big":
                        {
                            var crown = DetailKit.Range(c.random, 1.5f, 2.8f);
                            if (!Free(c, s, lateral, ground, crown, false) || c.solids.Blocked(ground, 1.6f))
                                continue;
                            var height = DetailKit.Range(c.random, 10f, 21f);
                            var radius = DetailKit.Range(c.random, 0.22f, 0.42f);
                            TreeKit.Pine(c.forest.At(s, lateral, ground), ground, rotation, height, radius, crown, c.random.Next(3, 6));
                            c.solids.Add(ground, 1.2f);
                            Solid(c, lateral, ground, radius + 0.05f);
                            break;
                        }
                        case "dead":
                        {
                            var reach = DetailKit.Range(c.random, 1.2f, 2.6f);
                            if (!Free(c, s, lateral, ground, reach, false) || c.solids.Blocked(ground, 1.2f))
                                continue;
                            var lean = DetailKit.Chance(c.random, 0.3f)
                                ? Quaternion.AngleAxis(DetailKit.Range(c.random, -20f, 20f), c.layout.Evaluate(c.segment, s).FlatForward)
                                : Quaternion.identity;
                            var radius = DetailKit.Range(c.random, 0.15f, 0.34f);
                            TreeKit.Dead(c.forest.At(s, lateral, ground), c.random, ground, lean * rotation, DetailKit.Range(c.random, 6f, 15f), radius, reach,
                                DetailKit.Chance(c.random, 0.45f), true, c.layout.Evaluate(c.segment, s).Right * Mathf.Sign(lateral));
                            c.solids.Add(ground, 0.9f);
                            Solid(c, lateral, ground, radius);
                            break;
                        }
                        case "young":
                        {
                            var crown = DetailKit.Range(c.random, 0.5f, 1.1f);
                            if (!Free(c, s, lateral, ground, crown, false) || c.solids.Blocked(ground, 0.7f))
                                continue;
                            TreeKit.Pine(c.forest.At(s, lateral, ground), ground, rotation, DetailKit.Range(c.random, 2f, 5.5f), DetailKit.Range(c.random, 0.05f, 0.1f), crown, 2,
                                DetailKit.Chance(c.random, 0.3f) ? DetailMat.DeadWood : DetailMat.Foliage);
                            c.solids.Add(ground, 0.5f);
                            Solid(c, lateral, ground, 0.14f, 2f);
                            break;
                        }
                        case "shrub":
                        {
                            var size = DetailKit.Range(c.random, 0.5f, 1.2f);
                            if (!Free(c, s, lateral, ground, size, true))
                                continue;
                            TreeKit.DeadShrub(c.forest.At(s, lateral, ground).small, c.random, ground, size);
                            break;
                        }
                        case "farPine":
                        {
                            var crown = DetailKit.Range(c.random, 1.6f, 2.9f);
                            if (!Free(c, s, lateral, ground, crown * 0.6f, false) || c.solids.Blocked(ground, 1.4f))
                                continue;
                            TreeKit.PineImpostor(c.far.At(s, lateral, ground).small, c.random, ground, DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, 11f, 22f), crown);
                            c.solids.Add(ground, 1.1f);
                            break;
                        }
                        default:
                        {
                            if (!Free(c, s, lateral, ground, 1f, false) || c.solids.Blocked(ground, 1.1f))
                                continue;
                            TreeKit.DeadImpostor(c.far.At(s, lateral, ground).small, c.random, ground, DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, 7f, 15f),
                                DetailKit.Range(c.random, 1.2f, 2.4f));
                            c.solids.Add(ground, 0.9f);
                            break;
                        }
                    }

                    placed++;
                }

                if (placed < kind.count)
                    Debug.LogWarning($"[Detail] Лес ({kind.name}): {placed} из {kind.count}.");
            }
        }

        private static void BuildGroundClutter(Context c, float minS, float maxS, float scale)
        {
            var d = c.density * scale;

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(1300 * d); i < target * 10 && placed < target; i++)
            {
                var size = DetailKit.Range(c.random, 0.5f, 1.3f);
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = NearLateral(c, MinTrackDistance + size * 1.4f);
                var ground = Ground(c, s, lateral);
                if (!Free(c, s, lateral, ground, size * 1.4f, false))
                    continue;
                TreeKit.Bush(c.forest.At(s, lateral, ground).small, c.random, ground, size);
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(90 * d); i < target * 15 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = NearLateral(c, MinTrackDistance + 0.5f);
                var ground = Ground(c, s, lateral);
                var radius = DetailKit.Range(c.random, 0.2f, 0.5f);
                if (!Free(c, s, lateral, ground, radius, true))
                    continue;
                var height = DetailKit.Range(c.random, 0.25f, 1.1f);
                var tilt = Quaternion.Euler(DetailKit.Range(c.random, -8f, 8f), 0f, DetailKit.Range(c.random, -8f, 8f));
                c.forest.At(s, lateral, ground).small.Cylinder(DetailMat.DeadWood, ground - Vector3.up * 0.2f, ground + tilt * Vector3.up * height, radius, radius * 0.9f, 7);
                c.solids.Add(ground, radius + 0.3f);
                Solid(c, lateral, ground, radius, height + 0.2f);
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(70 * d); i < target * 20 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = NearLateral(c, MinTrackDistance + 4f);
                var length = DetailKit.Range(c.random, 3f, 9f);
                var radius = DetailKit.Range(c.random, 0.14f, 0.34f);
                var pose = c.layout.Evaluate(c.segment, s);
                var dir = Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f) * Vector3.forward;
                var center = Ground(c, s, lateral);
                var a = center - dir * (length * 0.5f);
                var b = center + dir * (length * 0.5f);
                var la = Vector3.Dot(a - pose.position, pose.Right);
                var lb = Vector3.Dot(b - pose.position, pose.Right);
                if (Mathf.Abs(la) < MinTrackDistance + 1f || Mathf.Abs(lb) < MinTrackDistance + 1f || Mathf.Sign(la) != Mathf.Sign(lb))
                    continue;
                if (!Free(c, s, lateral, center, length * 0.5f, true))
                    continue;
                a.y = Ground(c, s + Vector3.Dot(a - center, pose.FlatForward), la).y + radius * 0.6f;
                b.y = Ground(c, s + Vector3.Dot(b - center, pose.FlatForward), lb).y + radius * 0.6f;
                c.forest.At(s, lateral, center).small.Cylinder(DetailMat.DeadWood, a, b, radius, radius * 0.8f, 7);
                c.solids.Add(center, length * 0.35f);
                SolidBox(c, lateral, (a + b) * 0.5f, Quaternion.LookRotation(b - a), new Vector3(radius * 1.8f, radius * 1.8f, Vector3.Distance(a, b)));
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(200 * d); i < target * 20 && placed < target; i++)
            {
                var size = Mathf.Lerp(0.25f, 1.5f, Mathf.Pow((float)c.random.NextDouble(), 2.5f));
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = NearLateral(c, MinTrackDistance + size);
                var ground = Ground(c, s, lateral);
                if (!Free(c, s, lateral, ground, size, true))
                    continue;
                if (size > 0.55f)
                    Solid(c, lateral, ground, size * 0.75f, size);
                var radii = new Vector3(size * DetailKit.Range(c.random, 0.8f, 1.3f), size * DetailKit.Range(c.random, 0.45f, 0.8f), size * DetailKit.Range(c.random, 0.8f, 1.2f));
                var rotation = Quaternion.Euler(DetailKit.Range(c.random, -10f, 10f), DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, -10f, 10f));
                var cell = c.forest.At(s, lateral, ground);
                (size > 0.9f ? cell.high : cell.small).Blob(DetailMat.Rock, ground + Vector3.up * (radii.y * 0.15f), rotation, radii, c.random.Next(), 0.22f, 5, 9);
                c.solids.Add(ground, size * 0.8f);
                placed++;
            }
        }

        private static Vector3 FindSpot(Context c, ref float s, float lateral, float radius)
        {
            for (var attempt = 0; attempt < 10; attempt++, s += 6f)
            {
                var ground = Ground(c, s, lateral);
                if (Free(c, s, lateral, ground, radius, true))
                    return ground;
            }

            return Vector3.positiveInfinity;
        }

        private static void BuildUnsettling(Context c)
        {
            var s = 410f;
            var fire = FindSpot(c, ref s, 10f, 3f);
            if (float.IsFinite(fire.x))
                Campfire(c, s, fire);

            s = 230f;
            var cloth = FindSpot(c, ref s, -7f, 1f);
            if (float.IsFinite(cloth.x))
                TornCloth(c, s, cloth);

            s = 600f;
            var sign = FindSpot(c, ref s, -4.6f, 0.8f);
            if (float.IsFinite(sign.x))
                FallenSign(c, s, sign);

            s = 700f;
            var lantern = FindSpot(c, ref s, 4.5f, 0.5f);
            if (float.IsFinite(lantern.x))
            {
                Lantern(c.small.At(s, lantern), c.layout.Evaluate(c.segment, s).FlatRotation * Quaternion.Euler(0f, 180f, 0f), lantern, c.solids);
                Solid(c, 4.5f, lantern, 0.12f, 2.6f);
            }
        }

        private static void Campfire(Context c, float s, Vector3 center)
        {
            var mesh = c.small.At(s, center);
            for (var i = 0; i < 9; i++)
            {
                var a = i * Mathf.PI * 2f / 9f;
                var p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.7f;
                mesh.Blob(DetailMat.Rock, p + Vector3.up * 0.06f, Quaternion.Euler(0f, i * 40f, 0f), new Vector3(0.17f, 0.12f, 0.15f), c.random.Next(), 0.3f, 3, 6);
            }

            mesh.Disc(DetailMat.Ash, center + Vector3.up * 0.02f, 0.6f, 0.55f, 0f, c.random.Next());
            for (var i = 0; i < 4; i++)
            {
                var dir = Quaternion.Euler(0f, i * 47f + 10f, 0f) * Vector3.forward;
                mesh.Cylinder(DetailMat.DarkPaint, center - dir * 0.4f + Vector3.up * 0.06f, center + dir * 0.35f + Vector3.up * 0.12f, 0.05f, 0.035f, 5);
            }

            for (var i = 0; i < 3; i++)
            {
                var foot = center + Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 0.75f;
                mesh.Cylinder(DetailMat.DeadWood, foot, center + Vector3.up * 1.2f, 0.025f, 0.02f, 4, false);
            }

            mesh.Cylinder(DetailMat.Rust, center + new Vector3(1.1f, 0.12f, 0.4f), center + new Vector3(1.25f, 0.12f, 0.65f), 0.14f, 0.12f, 8);
            mesh.Cylinder(DetailMat.DeadWood, center + new Vector3(-1.8f, 0.2f, -0.8f), center + new Vector3(-1.4f, 0.2f, 0.9f), 0.2f, 0.18f, 7);
            mesh.Blob(DetailMat.Fabric, center + new Vector3(-1.1f, 0.15f, 1.3f), Quaternion.Euler(0f, 30f, 0f), new Vector3(0.35f, 0.22f, 0.25f), c.random.Next(), 0.35f, 3, 7);
            c.solids.Add(center, 2.6f);
        }

        private static void TornCloth(Context c, float s, Vector3 ground)
        {
            var cell = c.forest.At(s, -7f, ground);
            var rotation = Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f);
            TreeKit.Dead(cell, c.random, ground, rotation, 7f, 0.2f, 1.4f, true, false);
            var pose = c.layout.Evaluate(c.segment, s);
            var branchStart = ground + Vector3.up * 2.6f;
            var branchEnd = branchStart + (pose.Right + Vector3.up * 0.15f).normalized * 1.4f;
            cell.high.Cylinder(DetailMat.DeadWood, branchStart, branchEnd, 0.05f, 0.02f, 4, false);
            for (var i = 0; i < 3; i++)
            {
                var top = Vector3.Lerp(branchStart, branchEnd, 0.45f + i * 0.17f);
                var length = DetailKit.Range(c.random, 0.5f, 0.95f);
                var hang = Quaternion.Euler(DetailKit.Range(c.random, -8f, 8f), DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, -6f, 6f));
                cell.small.Box(DetailMat.Cloth, top - Vector3.up * (length * 0.5f), hang, new Vector3(DetailKit.Range(c.random, 0.12f, 0.24f), length, 0.006f));
            }

            c.solids.Add(ground, 1.2f);
            Solid(c, -7f, ground, 0.22f);
        }

        private static void FallenSign(Context c, float s, Vector3 ground)
        {
            var mesh = c.small.At(s, ground);
            var pose = c.layout.Evaluate(c.segment, s);
            mesh.Cylinder(DetailMat.Rust, ground - Vector3.up * 0.2f, ground + Vector3.up * 0.55f, 0.04f, 0.04f, 6);
            var lying = pose.FlatRotation * Quaternion.Euler(0f, -70f, 0f);
            mesh.Cylinder(DetailMat.Rust, ground + lying * new Vector3(0.3f, 0.04f, 0.2f), ground + lying * new Vector3(0.3f, 0.06f, 1.9f), 0.04f, 0.04f, 6);
            mesh.Box(DetailMat.Rust, ground + lying * new Vector3(0.25f, 0.1f, 2.3f), lying * Quaternion.Euler(-8f, 0f, 4f), new Vector3(0.9f, 0.025f, 0.6f));
            mesh.Box(DetailMat.DarkPaint, ground + lying * new Vector3(0.25f, 0.115f, 2.3f), lying * Quaternion.Euler(-8f, 0f, 4f), new Vector3(0.75f, 0.005f, 0.12f));
            c.solids.Add(ground + lying * new Vector3(0.3f, 0f, 1.2f), 1.4f);
        }

        public static void Lantern(DetailMesh mesh, Quaternion rotation, Vector3 ground, Keepout solids)
        {
            Vector3 P(float x, float y, float z) => ground + rotation * new Vector3(x, y, z);
            mesh.Cylinder(DetailMat.DeadWood, P(0f, -0.3f, 0f), P(0f, 2.6f, 0f), 0.08f, 0.065f, 6);
            mesh.Box(DetailMat.Rust, P(0f, 2.45f, 0.25f), rotation, new Vector3(0.03f, 0.03f, 0.55f));
            mesh.Cylinder(DetailMat.Rust, P(0f, 2.43f, 0.5f), P(0f, 2.2f, 0.5f), 0.006f, 0.006f, 3, false);
            mesh.Box(DetailMat.Rust, P(0f, 2.18f, 0.5f), rotation, new Vector3(0.17f, 0.03f, 0.17f));
            mesh.Box(DetailMat.Cable, P(0f, 2.03f, 0.5f), rotation, new Vector3(0.13f, 0.25f, 0.13f));
            mesh.Box(DetailMat.Rust, P(0f, 1.89f, 0.5f), rotation, new Vector3(0.18f, 0.03f, 0.18f));
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
                mesh.Box(DetailMat.Rust, P(sx * 0.075f, 2.03f, 0.5f + sz * 0.075f), rotation, new Vector3(0.015f, 0.28f, 0.015f));
            solids?.Add(ground, 0.8f);
        }
    }
}
