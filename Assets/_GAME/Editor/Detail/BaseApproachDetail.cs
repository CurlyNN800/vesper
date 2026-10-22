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
            public Transform colliders;
            public List<Vector3> path;
            public Collider walk;
            public float density;
            public float from;
            public float to;
        }

        public static void Build(Transform root, Scene scene, LevelLayout layout, GrayboxDetailSettings settings)
        {
            var graybox = DetailKit.FindGraybox(scene, BaseGraybox.RootName);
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
                to = layout.baseTrack.length - 2f,
                path = BaseGraybox.PathPoints(layout)
            };

            var walk = graybox != null ? graybox.Find("Footpath/" + BaseGraybox.WalkGroundName) : null;
            c.walk = walk != null ? walk.GetComponent<Collider>() : null;
            Physics.SyncTransforms();

            var approach = GrayboxKit.Group(root, "Approach").transform;
            c.colliders = GrayboxKit.Group(approach, "Colliders").transform;
            BuildWaterTower(c, 78f, -40f);
            foreach (var (s, l, yaw) in new[] { (45f, -28f, 20f), (88f, 25f, -15f), (122f, -36f, 70f), (160f, 31f, 5f) })
                BuildShed(c, s, l, yaw);
            foreach (var (s, l, flipped) in new[] { (35f, 18f, false), (70f, -21f, false), (105f, 14f, true), (140f, -17f, false), (176f, 21f, true) })
                BuildCar(c, s, l, flipped);
            BuildFences(c);
            BuildDetails(c);
            BuildWreck(c);
            BuildHill(c);
            BuildPathDressing(c);
            BuildWalkDressing(c);
            BuildDeadForest(c);
            BuildTrackGrass(c);
            var portalFrame = graybox != null ? graybox.Find("Approach/TunnelPortal") : null;
            if (portalFrame != null)
            {
                PortalMound.HideBoxes(portalFrame);
                PortalMound.Build(approach, "PortalMound", portalFrame, -1f, -GrayboxTrack.BedDepth, c.random, c.forest, layout.basePortalDistance);
            }

            var props = GrayboxKit.Group(approach, "Props").transform;
            c.casters.Emit(props, "Large", true);
            c.small.Emit(props, "Small", false);
            GrayboxKit.MarkStatic(props.gameObject);
            LastStats = c.forest.Emit(approach, "DeadForest", 0.3f, 0.05f);

            GrayboxKit.MarkStatic(c.colliders.gameObject);
            var portal = layout.basePortalDistance;
            var fogEnd = layout.baseTrack.length + 40f;
            DetailFog.Build(approach, (s, l) => BaseGraybox.ApproachGround(layout, s, l), portal + 1f, fogEnd, 88f,
                s => Mathf.Clamp01((s - portal - 1f) / 12f) * Mathf.Clamp01((fogEnd - s) / 30f));
            Debug.Log($"[Detail] Подход к базе: мёртвый лес — ячеек {LastStats.cells}, треугольников LOD0 {LastStats.lod0Triangles:N0}, LOD1 {LastStats.lod1Triangles:N0}.");
        }

        private static Vector3 Ground(Context c, float s, float lateral) => BaseGraybox.ApproachGround(c.layout, s, lateral);

        // Высота неровной тропы (WalkGround), если точка на ней; иначе — обычная земля.
        private static float WalkY(Context c, Vector3 at)
        {
            var ground = BaseGraybox.GroundAt(c.layout, at).y;
            if (c.walk != null && c.walk.Raycast(new Ray(new Vector3(at.x, ground + 3f, at.z), Vector3.down), out var hit, 6f))
                return hit.point.y;
            return ground;
        }

        private static Quaternion Frame(Context c, float s, float yaw) => c.layout.Evaluate(c.layout.baseTrack, s).FlatRotation * Quaternion.Euler(0f, yaw, 0f);

        private static bool Free(Context c, float lateral, Vector3 position, float radius)
        {
            if (Mathf.Abs(lateral) - radius < MinTrackDistance)
                return false;
            if (PathDistance(c, position) < radius + 1.6f)
                return false;
            return !c.markers.Blocked(position, radius) && !c.solids.Blocked(position, radius) && !BaseGraybox.IsInsidePerimeter(c.layout, position);
        }

        private static float PathDistance(Context c, Vector3 world)
        {
            var best = float.MaxValue;
            var p = new Vector2(world.x, world.z);
            for (var i = 0; i + 1 < c.path.Count; i++)
            {
                var a = new Vector2(c.path[i].x, c.path[i].z);
                var ab = new Vector2(c.path[i + 1].x, c.path[i + 1].z) - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
                best = Mathf.Min(best, (a + ab * t - p).sqrMagnitude);
            }

            return Mathf.Sqrt(best);
        }

        private static void Trunk(Context c, Vector3 ground, float radius, float height = 3f)
        {
            DetailKit.Trunk(c.colliders, ground, radius, height);
        }

        private static void BuildWreck(Context c)
        {
            var length = c.layout.baseTrack.length;
            var end = c.layout.Evaluate(c.layout.baseTrack, length);
            var mesh = c.casters.At(length, end.position);
            var crater = Ground(c, length + 7f, 0f);
            c.small.At(length, crater).Disc(DetailMat.Ash, crater + Vector3.up * 0.03f, 5.2f, 4.6f, 20f, c.random.Next(), 14);
            for (var i = 0; i < 14; i++)
            {
                var s = length + DetailKit.Range(c.random, 1f, 18f);
                var lateral = DetailKit.Range(c.random, -7f, 7f);
                var ground = Ground(c, s, lateral);
                var rotation = Quaternion.Euler(DetailKit.Range(c.random, -20f, 20f), DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, -30f, 30f));
                if (i % 3 == 0)
                    mesh.Box(DetailMat.Rust, ground + Vector3.up * 0.1f, rotation, new Vector3(DetailKit.Range(c.random, 0.05f, 0.12f), 0.08f, DetailKit.Range(c.random, 0.5f, 1.6f)));
                else
                    mesh.Box(DetailMat.Ash, ground + Vector3.up * 0.06f, rotation, new Vector3(DetailKit.Range(c.random, 0.6f, 2.2f), 0.12f, 0.22f));
            }

            for (var i = 0; i < 10; i++)
            {
                var p = crater + Quaternion.Euler(0f, i * 36f + DetailKit.Range(c.random, -10f, 10f), 0f) * Vector3.forward * DetailKit.Range(c.random, 3.5f, 6.5f);
                p.y = BaseGraybox.GroundAt(c.layout, p).y;
                var size = DetailKit.Range(c.random, 0.2f, 0.6f);
                c.small.At(length, p).Blob(DetailMat.Rock, p, Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f), new Vector3(size, size * 0.6f, size), c.random.Next(), 0.3f, 3, 6);
            }

            var stop = end.position + end.Right * 1.6f;
            c.small.At(length, stop).Box(DetailMat.Paper, stop + Vector3.up * 1.45f + end.FlatForward * 0.84f, end.FlatRotation, new Vector3(0.38f, 0.38f, 0.005f));
        }

        private static void BuildHill(Context c)
        {
            var layout = c.layout;
            var center = BaseGraybox.HillCenter(layout);
            var plateau = BaseGraybox.PlateauY(layout);
            var trees = 0;
            for (int i = 0, target = Mathf.RoundToInt(80 * c.density); i < target * 20 && trees < target; i++)
            {
                var angle = DetailKit.Range(c.random, 0f, Mathf.PI * 2f);
                var radius = DetailKit.Range(c.random, BaseGraybox.PlateauRadius + 3f, BaseGraybox.PlateauRadius + BaseGraybox.HillSpread * 0.85f);
                var p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                var ground = BaseGraybox.GroundAt(layout, p);
                if (ground.y < plateau - BaseGraybox.HillRise * 0.75f)
                    continue;
                if (BaseGraybox.IsInsidePerimeter(layout, ground) || PathDistance(c, ground) < 3.5f || c.solids.Blocked(ground, 1.4f) || c.markers.Blocked(ground, 2f))
                    continue;
                var snowy = BaseGraybox.IsSnowy(layout, ground.y);
                var s = layout.baseTrack.length;
                var cell = c.forest.At(s + radius, angle * 10f, ground);
                var rotation = Quaternion.Euler(DetailKit.Range(c.random, -5f, 5f), DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, -5f, 5f));
                var height = DetailKit.Range(c.random, 5f, 13f);
                var trunk = DetailKit.Range(c.random, 0.14f, 0.3f);
                if (DetailKit.Chance(c.random, 0.55f))
                    TreeKit.Pine(cell, ground, rotation, height, trunk, DetailKit.Range(c.random, 1.1f, 2f), c.random.Next(3, 5), DetailMat.Foliage,
                        snowy ? TreeKit.SnowNeedles : (Color?)null);
                else
                    TreeKit.Dead(cell, c.random, ground, rotation, height, trunk, DetailKit.Range(c.random, 0.8f, 1.8f), DetailKit.Chance(c.random, 0.4f), false, default,
                        snowy ? TreeKit.SnowWood : (Color?)null);
                c.solids.Add(ground, 1.3f);
                Trunk(c, ground, trunk + 0.05f);
                trees++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(160 * c.density); i < target * 10 && placed < target; i++)
            {
                var angle = DetailKit.Range(c.random, 0f, Mathf.PI * 2f);
                var radius = DetailKit.Range(c.random, 0f, BaseGraybox.PlateauRadius + BaseGraybox.HillSpread * 0.6f);
                var p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                var ground = BaseGraybox.GroundAt(layout, p);
                if (!BaseGraybox.IsSnowy(layout, ground.y + 0.8f) || BaseGraybox.IsInsidePerimeter(layout, ground))
                    continue;
                var mesh = c.forest.At(layout.baseTrack.length + radius, angle * 10f, ground).small;
                mesh.Disc(DetailMat.Snow, ground + Vector3.up * 0.02f, DetailKit.Range(c.random, 0.8f, 2.6f), DetailKit.Range(c.random, 0.6f, 1.8f),
                    DetailKit.Range(c.random, 0f, 180f), c.random.Next(), 11);
                if (DetailKit.Chance(c.random, 0.35f))
                {
                    var size = DetailKit.Range(c.random, 0.3f, 0.9f);
                    mesh.Blob(DetailMat.Rock, ground + Vector3.up * size * 0.15f, Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f), new Vector3(size, size * 0.6f, size), c.random.Next(), 0.25f, 4, 7);
                    mesh.Blob(DetailMat.Snow, ground + Vector3.up * size * 0.5f, Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f), new Vector3(size * 0.85f, size * 0.25f, size * 0.85f), c.random.Next(), 0.2f, 3, 7);
                    if (size > 0.55f)
                        Trunk(c, ground, size * 0.7f, size);
                }

                placed++;
            }

            Debug.Log($"[Detail] Горка базы: деревьев {trees}.");
        }

        private static void BuildPathDressing(Context c)
        {
            var layout = c.layout;
            for (var i = 0; i < c.path.Count; i++)
            {
                var p = c.path[i];
                var next = c.path[Mathf.Min(c.path.Count - 1, i + 1)];
                var dir = next - p;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-4f)
                    continue;
                var side = Vector3.Cross(Vector3.up, dir.normalized);
                var mesh = c.small.At(layout.baseTrack.length + i, p);
                var count = c.random.Next(2, 6);
                for (var k = 0; k < count; k++)
                {
                    var offset = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 0.55f, 3.2f);
                    if (DetailKit.Chance(c.random, 0.12f))
                        offset = DetailKit.Range(c.random, -0.4f, 0.4f);
                    var at = p + side * offset + dir.normalized * DetailKit.Range(c.random, -0.5f, 0.5f);
                    at.y = WalkY(c, at);
                    if (BaseGraybox.IsInsidePerimeter(layout, at))
                        continue;
                    var snowy = BaseGraybox.IsSnowy(layout, at.y);
                    if (snowy && DetailKit.Chance(c.random, 0.88f))
                        continue;
                    TreeKit.Grass(mesh, c.random, at, DetailKit.Range(c.random, 0.3f, Mathf.Abs(offset) < 0.5f ? 0.45f : 0.8f), TreeKit.GrassTint(c.random, snowy));
                }

                if (i % 9 == 0 && !BaseGraybox.IsSnowy(layout, p.y))
                {
                    var edge = p + side * ((i / 9) % 2 == 0 ? 1.1f : -1.1f);
                    edge.y = WalkY(c, edge);
                    if (!BaseGraybox.IsInsidePerimeter(layout, edge))
                        TreeKit.Bush(mesh, c.random, edge + side * 0.8f, DetailKit.Range(c.random, 0.4f, 0.8f));
                }

                if (i % 6 == 3)
                {
                    var stone = p + side * DetailKit.Range(c.random, -1f, 1f) * 0.9f;
                    stone.y = WalkY(c, stone);
                    var size = DetailKit.Range(c.random, 0.08f, 0.22f);
                    mesh.Blob(DetailMat.Rock, stone, Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f), new Vector3(size, size * 0.5f, size), c.random.Next(), 0.3f, 3, 5);
                }

                if (i % 14 == 7 && i > 10)
                {
                    var post = p + side * 1.4f;
                    post.y = WalkY(c, post);
                    if (!BaseGraybox.IsInsidePerimeter(layout, post))
                    {
                        var tilt = Quaternion.Euler(DetailKit.Range(c.random, -10f, 10f), 0f, DetailKit.Range(c.random, -10f, 10f));
                        mesh.Cylinder(DetailMat.DeadWood, post - Vector3.up * 0.2f, post + tilt * Vector3.up * 1.2f, 0.06f, 0.05f, 6);
                        Trunk(c, post, 0.08f, 1.3f);
                    }
                }
            }
        }

        // Камни и корни на тропе и на площадке схода — низкие (до ~10 см), с коллайдерами, капсула игрока их перешагивает.
        private static void BuildWalkDressing(Context c)
        {
            var layout = c.layout;
            var length = layout.baseTrack.length;
            var stones = 0;
            var roots = 0;
            var nextRoot = DetailKit.Range(c.random, 6f, 10f);
            var travelled = 0f;
            for (var i = 0; i + 1 < c.path.Count; i++)
            {
                var p = c.path[i];
                var dir = c.path[i + 1] - p;
                dir.y = 0f;
                var step = dir.magnitude;
                if (step < 1e-4f)
                    continue;
                dir /= step;
                travelled += step;
                var side = Vector3.Cross(Vector3.up, dir);
                if (BaseGraybox.IsInsidePerimeter(layout, p))
                    continue;

                if (DetailKit.Chance(c.random, 0.5f))
                {
                    var offset = DetailKit.Range(c.random, -2f, 2f);
                    var size = Mathf.Abs(offset) < 0.75f ? DetailKit.Range(c.random, 0.05f, 0.11f) : DetailKit.Range(c.random, 0.07f, 0.2f);
                    if (Stone(c, p + side * offset + dir * DetailKit.Range(c.random, -0.4f, 0.4f), size, length + i))
                        stones++;
                }

                if (travelled < nextRoot)
                    continue;
                travelled = 0f;
                nextRoot = DetailKit.Range(c.random, 7f, 12f);
                if (BaseGraybox.IsSnowy(layout, p.y) && DetailKit.Chance(c.random, 0.6f))
                    continue;
                var angle = DetailKit.Range(c.random, 55f, 80f) * (DetailKit.Chance(c.random, 0.5f) ? 1f : -1f);
                var axis = Quaternion.Euler(0f, angle, 0f) * dir;
                if (Root(c, p + side * DetailKit.Range(c.random, -0.3f, 0.3f), axis, DetailKit.Range(c.random, 3.2f, 4.6f), DetailKit.Range(c.random, 0.03f, 0.05f), length + i))
                    roots++;
            }

            var end = layout.Evaluate(layout.baseTrack, length);
            for (var k = 0; k < Mathf.RoundToInt(36 * c.density); k++)
            {
                var s = DetailKit.Range(c.random, -24f, 2f);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 2.5f, 8.4f);
                if (Stone(c, end.position + end.FlatForward * s + end.Right * lateral, DetailKit.Range(c.random, 0.05f, 0.18f), length + s))
                    stones++;
            }

            for (var k = 0; k < 4; k++)
            {
                var s = DetailKit.Range(c.random, -22f, -4f);
                var lateral = (k % 2 == 0 ? -1f : 1f) * DetailKit.Range(c.random, 4.5f, 7.5f);
                var axis = Quaternion.Euler(0f, DetailKit.Range(c.random, -50f, 50f), 0f) * end.FlatForward;
                if (Root(c, end.position + end.FlatForward * s + end.Right * lateral, axis, DetailKit.Range(c.random, 2.5f, 4f), DetailKit.Range(c.random, 0.03f, 0.055f), length + s))
                    roots++;
            }

            Debug.Log($"[Detail] Тропа и площадка схода: камней {stones}, корней {roots} (с коллайдерами).");
        }

        private static bool Stone(Context c, Vector3 at, float size, float chunk)
        {
            if (BaseGraybox.IsInsidePerimeter(c.layout, at) || c.markers.Blocked(at, 0.3f))
                return false;
            at.y = WalkY(c, at);
            var rotation = Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f);
            c.small.At(chunk, at).Blob(DetailMat.Rock, at + Vector3.up * size * 0.18f, rotation, new Vector3(size, size * 0.55f, size * 0.85f), c.random.Next(), 0.3f, 3, 6);
            DetailKit.Collider(c.colliders, "Stone", at + Vector3.up * size * 0.2f, rotation, new Vector3(size * 1.5f, size * 0.55f, size * 1.3f));
            return true;
        }

        // Корень поперёк тропы: наполовину в земле, с горбом посередине. Коллайдер — низкие плоские бруски под ним:
        // на круглую капсулу CharacterController «шагнуть» не может (нормаль слишком крутая) и застревает.
        private static bool Root(Context c, Vector3 center, Vector3 axis, float length, float radius, float chunk)
        {
            const int segments = 7;
            var points = new List<Vector3>(segments + 1);
            var ground = new List<float>(segments + 1);
            for (var k = 0; k <= segments; k++)
            {
                var u = (float)k / segments;
                var at = center + axis * ((u - 0.5f) * length) + Vector3.Cross(Vector3.up, axis) * (Mathf.Sin(u * 7f) * 0.08f);
                if (BaseGraybox.IsInsidePerimeter(c.layout, at))
                    return false;
                ground.Add(WalkY(c, at));
                at.y = ground[k] + radius * 0.35f + Mathf.Sin(u * Mathf.PI) * 0.025f;
                points.Add(at);
            }

            var mesh = c.small.At(chunk, center);
            mesh.Tube(DetailMat.Bark, points.GetRange(0, segments / 2 + 1), radius * 1.25f, 6);
            mesh.Tube(DetailMat.Bark, points.GetRange(segments / 2, segments - segments / 2 + 1), radius, 6);
            for (var k = 0; k < segments; k++)
            {
                var r = k < segments / 2 ? radius * 1.25f : radius;
                var a = points[k];
                var b = points[k + 1];
                var floor = Mathf.Min(ground[k], ground[k + 1]);
                var top = Mathf.Max(a.y, b.y) + r * 0.7f;
                var along = b - a;
                along.y = 0f;
                var mid = (a + b) * 0.5f;
                mid.y = (floor + top) * 0.5f;
                DetailKit.Collider(c.colliders, "Root", mid, Quaternion.LookRotation(along), new Vector3(r * 1.8f, top - floor, along.magnitude + 0.04f));
            }

            return true;
        }

        private static void BuildTrackGrass(Context c)
        {
            var layout = c.layout;
            var placed = 0;
            for (int i = 0, target = Mathf.RoundToInt(2600 * c.density); i < target * 3 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, c.from, layout.baseTrack.length + 20f);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * (1.9f + 18f * Mathf.Pow((float)c.random.NextDouble(), 1.5f));
                var ground = Ground(c, s, lateral);
                if (BaseGraybox.IsInsidePerimeter(layout, ground) || PathDistance(c, ground) < 0.5f)
                    continue;
                var snowy = BaseGraybox.IsSnowy(layout, ground.y);
                if (snowy && DetailKit.Chance(c.random, 0.9f))
                    continue;
                if (s > layout.baseTrack.length && Mathf.Abs(lateral) < 6f && s < layout.baseTrack.length + 13f)
                    continue;
                var cell = c.forest.At(s, lateral, ground);
                TreeKit.Grass(cell.small, c.random, ground, DetailKit.Range(c.random, 0.3f, 0.8f), TreeKit.GrassTint(c.random, snowy));
                placed++;
            }

            for (int i = 0, bushes = 0, target = Mathf.RoundToInt(900 * c.density); i < target * 6 && bushes < target; i++)
            {
                var s = DetailKit.Range(c.random, c.from, layout.baseTrack.length + 40f);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, MinTrackDistance, 22f);
                var ground = Ground(c, s, lateral);
                if (!Free(c, lateral, ground, 0.5f) || BaseGraybox.IsSnowy(c.layout, ground.y + 1.5f))
                    continue;
                var cell = c.forest.At(s, lateral, ground);
                var roll = c.random.NextDouble();
                if (roll < 0.45)
                    TreeKit.Bush(cell.small, c.random, ground, DetailKit.Range(c.random, 0.5f, 1.3f));
                else if (roll < 0.75)
                    TreeKit.DeadShrub(cell.small, c.random, ground, DetailKit.Range(c.random, 0.7f, 1.5f));
                else
                    TreeKit.Pine(cell, ground, Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f), DetailKit.Range(c.random, 1.5f, 3.5f), 0.06f,
                        DetailKit.Range(c.random, 0.5f, 1f), 2, DetailKit.Chance(c.random, 0.3f) ? DetailMat.DeadWood : DetailMat.Foliage);
                bushes++;
            }

            Debug.Log($"[Detail] Подход к базе: травы {placed}.");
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
            var s = c.layout.baseTrack.length - 12f;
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
                if (Mathf.Abs(lateral) < 25f)
                    Trunk(c, ground, 0.24f);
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
