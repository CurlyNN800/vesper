using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.Detail
{
    internal static class BaseApproachDetail
    {
        private const float ChunkLength = 50f;
        private const float MinTrackDistance = GrayboxTrack.RailHalfGauge + 3f;

        public static ForestStats LastStats { get; private set; }

        private class Context
        {
            public LevelLayout layout;
            public System.Random random;
            public Keepout markers;
            public Keepout solids;
            public ChunkedMeshes casters;
            public ChunkedMeshes small;
            public LodCells forest;
            public float density;
            public float from;
            public float to;
        }

        public static void Build(Transform root, Scene scene, LevelLayout layout, GrayboxDetailSettings settings)
        {
            var c = new Context
            {
                layout = layout,
                random = new System.Random(settings.seed + 7),
                markers = DetailKit.MarkerKeepout(scene, 3f),
                solids = new Keepout(),
                casters = new ChunkedMeshes(ChunkLength),
                small = new ChunkedMeshes(ChunkLength),
                forest = new LodCells(40f),
                density = settings.density,
                from = layout.basePortalDistance + 3f,
                to = layout.BaseGateDistance - 3f
            };

            var approach = GrayboxKit.Group(root, "Approach").transform;
            BuildWaterTower(c, 78f, -40f);
            foreach (var (s, l, yaw) in new[] { (45f, -28f, 20f), (88f, 25f, -15f), (122f, -36f, 70f), (160f, 31f, 5f) })
                BuildShed(c, s, l, yaw);
            foreach (var (s, l, flipped) in new[] { (35f, 18f, false), (70f, -21f, false), (105f, 14f, true), (140f, -17f, false), (176f, 21f, true) })
                BuildCar(c, s, l, flipped);
            BuildFences(c);
            BuildDetails(c);
            BuildDeadForest(c);

            var props = GrayboxKit.Group(approach, "Props").transform;
            c.casters.Emit(props, "Large", true);
            c.small.Emit(props, "Small", false);
            GrayboxKit.MarkStatic(props.gameObject);
            LastStats = c.forest.Emit(approach, "DeadForest", 0.3f, 0.05f);

            var portal = layout.basePortalDistance;
            var gate = layout.BaseGateDistance;
            DetailFog.Build(approach, (s, l) => BaseGraybox.ApproachGround(layout, s, l), portal + 1f, gate - 4f, 88f,
                s => Mathf.Clamp01((s - portal - 1f) / 12f) * Mathf.Clamp01((gate - 6f - s) / 24f));
            Debug.Log($"[Detail] Подход к базе: мёртвый лес — ячеек {LastStats.cells}, треугольников LOD0 {LastStats.lod0Triangles:N0}, LOD1 {LastStats.lod1Triangles:N0}.");
        }

        private static Vector3 Ground(Context c, float s, float lateral) => BaseGraybox.ApproachGround(c.layout, s, lateral);

        private static Quaternion Frame(Context c, float s, float yaw) => c.layout.Evaluate(c.layout.baseTrack, s).FlatRotation * Quaternion.Euler(0f, yaw, 0f);

        private static bool Free(Context c, float lateral, Vector3 position, float radius)
        {
            if (Mathf.Abs(lateral) - radius < MinTrackDistance)
                return false;
            return !c.markers.Blocked(position, radius) && !c.solids.Blocked(position, radius) && !BaseGraybox.IsInsidePerimeter(c.layout, position);
        }

        private static void BuildWaterTower(Context c, float s, float lateral)
        {
            var ground = Ground(c, s, lateral);
            var rotation = Frame(c, s, 12f);
            var mesh = c.casters.At(s, ground);
            Vector3 P(float x, float y, float z) => ground + rotation * new Vector3(x, y, z);
            const float legTop = 15f;
            var corners = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            foreach (var k in corners)
                mesh.Cylinder(DetailMat.Rust, P(k.x * 2.4f, -0.5f, k.y * 2.4f), P(k.x * 1.8f, legTop, k.y * 1.8f), 0.18f, 0.14f, 6);
            for (var level = 0; level < 3; level++)
            {
                var y0 = 1f + level * 4.6f;
                var y1 = y0 + 4.6f;
                for (var i = 0; i < 4; i++)
                {
                    var a = corners[i];
                    var b = corners[(i + 1) % 4];
                    var r0 = Mathf.Lerp(2.4f, 1.8f, y0 / legTop);
                    var r1 = Mathf.Lerp(2.4f, 1.8f, y1 / legTop);
                    mesh.Cylinder(DetailMat.Rust, P(a.x * r0, y0, a.y * r0), P(b.x * r1, y1, b.y * r1), 0.04f, 0.04f, 4, false);
                    mesh.Cylinder(DetailMat.Rust, P(b.x * r0, y0, b.y * r0), P(a.x * r1, y1, a.y * r1), 0.04f, 0.04f, 4, false);
                }
            }

            mesh.Cylinder(DetailMat.Rust, P(0f, legTop, 0f), P(0f, legTop + 5.5f, 0f), 3.2f, 3.2f, 16);
            mesh.Cylinder(DetailMat.Rust, P(0f, legTop + 5.5f, 0f), P(0f, legTop + 7.3f, 0f), 3.4f, 0.25f, 16);
            mesh.Cylinder(DetailMat.DarkPaint, P(0f, legTop - 0.1f, 0f), P(0f, legTop + 0.15f, 0f), 3.7f, 3.7f, 16);
            mesh.Cylinder(DetailMat.Rust, P(0f, 0f, 0f), P(0f, legTop, 0f), 0.22f, 0.22f, 6, false);
            mesh.Box(DetailMat.Rust, P(2.45f, legTop * 0.5f, 0.25f), rotation, new Vector3(0.04f, legTop, 0.04f));
            mesh.Box(DetailMat.Rust, P(2.45f, legTop * 0.5f, -0.25f), rotation, new Vector3(0.04f, legTop, 0.04f));
            for (var y = 0.5f; y < legTop; y += 0.4f)
                mesh.Box(DetailMat.Rust, P(2.45f, y, 0f), rotation, new Vector3(0.03f, 0.03f, 0.5f));
            c.solids.Add(ground, 4.5f);
        }

        private static void BuildShed(Context c, float s, float lateral, float yaw)
        {
            var ground = Ground(c, s, lateral);
            if (!Free(c, lateral, ground, 4.5f))
                return;
            var rotation = Frame(c, s, yaw);
            var mesh = c.casters.At(s, ground);
            Vector3 P(float x, float y, float z) => ground + rotation * new Vector3(x, y, z);
            const float w = 5f;
            const float d = 7f;
            const float h = 2.7f;
            mesh.Box(DetailMat.Concrete, P(0f, -0.1f, 0f), rotation, new Vector3(w + 0.4f, 0.4f, d + 0.4f));
            mesh.Box(DetailMat.Rust, P(-w * 0.5f, h * 0.5f, 0f), rotation, new Vector3(0.08f, h, d));
            if (DetailKit.Chance(c.random, 0.6f))
                mesh.Box(DetailMat.Rust, P(0f, h * 0.5f, d * 0.5f), rotation, new Vector3(w, h, 0.08f));
            else
                mesh.Box(DetailMat.Rust, P(0.2f, 0.12f, d * 0.5f + h * 0.45f), rotation * Quaternion.Euler(85f, 0f, 0f), new Vector3(w, h, 0.08f));
            mesh.Box(DetailMat.Rust, P(w * 0.5f, h * 0.3f, -d * 0.2f), rotation * Quaternion.Euler(0f, 0f, -18f), new Vector3(0.08f, h * 0.7f, d * 0.6f));
            mesh.Box(DetailMat.Rust, P(0f, h * 0.55f, 0.6f), rotation * Quaternion.Euler(4f, 0f, -24f), new Vector3(w + 0.6f, 0.06f, d * 0.85f));
            mesh.Box(DetailMat.Wood, P(-1.2f, 0.15f, -2f), rotation * Quaternion.Euler(0f, 30f, 0f), new Vector3(0.15f, 0.1f, 2.6f));
            mesh.Box(DetailMat.Wood, P(-0.6f, 0.2f, -1.7f), rotation * Quaternion.Euler(0f, -20f, 10f), new Vector3(0.15f, 0.1f, 2.2f));
            for (var i = 0; i < 4; i++)
                TreeKit.DeadShrub(c.small.At(s, ground), c.random, P(DetailKit.Range(c.random, -3f, 3f), 0f, DetailKit.Range(c.random, -4f, 4f)), 1f);
            c.solids.Add(ground, 5f);
        }

        private static void BuildCar(Context c, float s, float lateral, bool flipped)
        {
            var ground = Ground(c, s, lateral);
            if (!Free(c, lateral, ground, 2.6f))
                return;
            var rotation = Frame(c, s, DetailKit.Range(c.random, 0f, 360f)) * Quaternion.Euler(DetailKit.Range(c.random, -4f, 4f), 0f, DetailKit.Range(c.random, -4f, 4f));
            if (flipped)
                rotation *= Quaternion.Euler(0f, 0f, 172f);
            var lift = flipped ? 1.45f : 0f;
            var mesh = c.casters.At(s, ground);
            Vector3 P(float x, float y, float z) => ground + Vector3.up * lift + rotation * new Vector3(x, y, z);

            mesh.Box(DetailMat.Rust, P(0f, 0.6f, 0f), rotation, new Vector3(1.75f, 0.7f, 4.1f));
            mesh.Box(DetailMat.Rust, P(0f, 1.22f, -0.25f), rotation, new Vector3(1.55f, 0.56f, 2.0f));
            mesh.Box(DetailMat.Cable, P(0f, 1.24f, 0.77f), rotation * Quaternion.Euler(-28f, 0f, 0f), new Vector3(1.4f, 0.5f, 0.02f));
            mesh.Box(DetailMat.Cable, P(0.78f, 1.24f, -0.25f), rotation, new Vector3(0.02f, 0.42f, 1.7f));
            mesh.Box(DetailMat.Cable, P(-0.78f, 1.24f, -0.25f), rotation, new Vector3(0.02f, 0.42f, 1.7f));
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1.3f, 1.3f })
            {
                if (DetailKit.Chance(c.random, 0.25f))
                    continue;
                mesh.Cylinder(DetailMat.DarkPaint, P(sx * 0.82f, 0.32f, sz), P(sx * 0.98f, 0.32f, sz), 0.33f, 0.33f, 10);
            }

            if (!flipped)
                for (var i = 0; i < 3; i++)
                    TreeKit.Bush(c.small.At(s, ground), c.random, P(DetailKit.Range(c.random, -1.5f, 1.5f), 0f, DetailKit.Range(c.random, -2.5f, 2.5f)), 0.6f);
            c.solids.Add(ground, 2.8f);
        }

        private static void BuildFences(Context c)
        {
            foreach (var (lateral, ranges) in new[]
                     {
                         (-14f, new[] { new Vector2(24f, 82f), new Vector2(96f, 150f), new Vector2(158f, 185f) }),
                         (16f, new[] { new Vector2(30f, 70f), new Vector2(84f, 132f), new Vector2(146f, 186f) })
                     })
            {
                foreach (var range in ranges)
                {
                    Vector3? previous = null;
                    for (var s = range.x; s <= Mathf.Min(range.y, c.to); s += 3f)
                    {
                        var ground = Ground(c, s, lateral);
                        if (c.markers.Blocked(ground, 1f) || c.solids.Blocked(ground, 0.5f) || BaseGraybox.IsInsidePerimeter(c.layout, ground))
                        {
                            previous = null;
                            continue;
                        }

                        var rotation = Frame(c, s, 0f) * Quaternion.Euler(DetailKit.Range(c.random, -6f, 6f), 0f, DetailKit.Range(c.random, -9f, 9f));
                        var mesh = c.small.At(s, ground);
                        if (DetailKit.Chance(c.random, 0.85f))
                            mesh.Box(DetailMat.Concrete, ground + rotation * new Vector3(0f, 0.7f, 0f), rotation, new Vector3(0.16f, 2f, 0.16f));

                        if (previous.HasValue)
                        {
                            var a = previous.Value;
                            var mid = (a + ground) * 0.5f;
                            var along = ground - a;
                            var flat = Quaternion.LookRotation(new Vector3(along.x, 0f, along.z), Vector3.up);
                            var roll = c.random.NextDouble();
                            if (roll < 0.5)
                                mesh.Box(DetailMat.Concrete, mid + Vector3.up * 0.75f, flat, new Vector3(0.08f, 1.5f, along.magnitude - 0.2f));
                            else if (roll < 0.68)
                                mesh.Box(DetailMat.Concrete, mid + Vector3.up * 0.1f + flat * Vector3.right * 0.8f, flat * Quaternion.Euler(0f, 0f, 84f),
                                    new Vector3(0.08f, 1.5f, along.magnitude - 0.3f));
                            else if (roll < 0.85)
                                mesh.Box(DetailMat.Concrete, mid + Vector3.up * 0.55f, flat * Quaternion.Euler(0f, 0f, DetailKit.Range(c.random, -25f, 25f)),
                                    new Vector3(0.08f, 1.1f, along.magnitude - 0.4f));

                            if (DetailKit.Chance(c.random, 0.7f))
                                mesh.Tube(DetailMat.Cable, DetailKit.Catenary(a + Vector3.up * 1.75f, ground + Vector3.up * 1.75f, DetailKit.Range(c.random, 0.05f, 0.4f), 6), 0.008f, 3);
                        }

                        previous = ground;
                    }
                }
            }
        }

        private static void BuildDetails(Context c)
        {
            var gate = c.layout.BaseGateDistance;
            var s = gate - 12f;
            var lantern = Ground(c, s, -4.7f);
            if (!c.markers.Blocked(lantern, 0.8f))
                ForestDetail.Lantern(c.small.At(s, lantern), Frame(c, s, 180f), lantern, c.solids);

            s = 104f;
            var post = Ground(c, s, -14f) + Vector3.up * 1.55f;
            var mesh = c.small.At(s, post);
            for (var i = 0; i < 2; i++)
            {
                var length = DetailKit.Range(c.random, 0.6f, 1f);
                mesh.Box(DetailMat.Cloth, post + new Vector3(0.06f * i, -length * 0.5f, 0.05f * i), Frame(c, s, DetailKit.Range(c.random, -30f, 30f)) * Quaternion.Euler(0f, 0f, 6f - 12f * i),
                    new Vector3(DetailKit.Range(c.random, 0.14f, 0.25f), length, 0.006f));
            }
        }

        private static void BuildDeadForest(Context c)
        {
            var d = c.density;
            var trees = 0;
            for (int i = 0, target = Mathf.RoundToInt(320 * d); i < target * 15 && trees < target; i++)
            {
                var s = DetailKit.Range(c.random, c.from, c.to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 12f, 88f);
                var depth = BaseGraybox.LowlandDepth(c.layout, s, lateral);
                if (depth < 4f)
                    continue;
                var ground = Ground(c, s, lateral);
                var reach = DetailKit.Range(c.random, 1f, 2.4f);
                if (!Free(c, lateral, ground, reach))
                    continue;
                var height = Mathf.Min(DetailKit.Range(c.random, 5f, 12f), depth + 2f);
                var rotation = Quaternion.Euler(DetailKit.Range(c.random, -8f, 8f), DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, -8f, 8f));
                var cell = c.forest.At(s, lateral, ground);
                if (DetailKit.Chance(c.random, 0.18f))
                    TreeKit.Pine(cell, ground, rotation, height, DetailKit.Range(c.random, 0.12f, 0.25f), DetailKit.Range(c.random, 1f, 1.8f), 3,
                        DetailKit.Chance(c.random, 0.5f) ? DetailMat.DeadWood : DetailMat.Foliage);
                else
                    TreeKit.Dead(cell, c.random, ground, rotation, height, DetailKit.Range(c.random, 0.12f, 0.28f), reach, DetailKit.Chance(c.random, 0.5f), true,
                        c.layout.Evaluate(c.layout.baseTrack, s).Right * Mathf.Sign(lateral));
                c.solids.Add(ground, 1f);
                trees++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(260 * d); i < target * 10 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, c.from, c.to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 7f, 88f);
                var ground = Ground(c, s, lateral);
                var size = DetailKit.Range(c.random, 0.5f, 1.3f);
                if (!Free(c, lateral, ground, size * 0.5f))
                    continue;
                var cell = c.forest.At(s, lateral, ground);
                if (DetailKit.Chance(c.random, 0.6f))
                    TreeKit.DeadShrub(cell.small, c.random, ground, size);
                else
                    TreeKit.Bush(cell.small, c.random, ground, size * 0.8f);
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(70 * d); i < target * 10 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, c.from, c.to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 8f, 88f);
                var ground = Ground(c, s, lateral);
                var size = Mathf.Lerp(0.3f, 1.4f, Mathf.Pow((float)c.random.NextDouble(), 2f));
                if (!Free(c, lateral, ground, size))
                    continue;
                c.forest.At(s, lateral, ground).small.Blob(DetailMat.Rock, ground + Vector3.up * size * 0.1f, Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f),
                    new Vector3(size, size * 0.6f, size * 0.9f), c.random.Next(), 0.25f, 4, 8);
                c.solids.Add(ground, size);
                placed++;
            }

            Debug.Log($"[Detail] Подход к базе: мёртвых деревьев {trees}.");
        }
    }
}
