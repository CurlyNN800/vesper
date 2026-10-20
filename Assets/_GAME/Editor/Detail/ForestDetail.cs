using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.Detail
{
    internal static class ForestDetail
    {
        public const string RootName = "Forest_Detail";

        private const string Title = "Detail: Forest";
        private const float ChunkLength = 100f;
        private const float PoleLateral = -4.6f;
        private const float PoleSpacing = 42f;
        private const float PoleHeight = 7.5f;
        private const float MinTrackDistance = GrayboxTrack.RailHalfGauge + 2.5f;

        private static readonly float[] InsulatorX = { -0.7f, -0.3f, 0.3f, 0.7f };

        private struct Context
        {
            public LevelLayout layout;
            public LevelLayout.TrackSegment segment;
            public System.Random random;
            public Keepout markers;
            public Keepout solids;
            public ChunkedMeshes casters;
            public ChunkedMeshes small;
            public float density;
        }

        public static void Build(Scene scene, LevelLayout layout, GrayboxDetailSettings settings)
        {
            var root = GrayboxKit.BeginRoot(scene, RootName);
            var c = new Context
            {
                layout = layout,
                segment = layout.forest,
                random = new System.Random(settings.seed),
                markers = DetailKit.MarkerKeepout(scene, 1.5f),
                solids = new Keepout(),
                casters = new ChunkedMeshes(ChunkLength),
                small = new ChunkedMeshes(ChunkLength),
                density = settings.density
            };

            CollectGrayboxTrees(scene, c.solids);

            GrayboxKit.Progress(Title, "Telegraph poles", 0.1f);
            BuildPoles(c);
            GrayboxKit.Progress(Title, "Signals & wagon", 0.25f);
            BuildSignals(c);
            BuildWagon(c);
            GrayboxKit.Progress(Title, "Trees", 0.4f);
            BuildTrees(c);
            GrayboxKit.Progress(Title, "Ground clutter", 0.7f);
            BuildStumpsAndLogs(c);
            BuildRocksAndBushes(c);

            GrayboxKit.Progress(Title, "Meshes", 0.9f);
            c.casters.Emit(root.transform, "Large", true);
            c.small.Emit(root.transform, "Small", false);
            GrayboxKit.MarkStatic(root);
            GrayboxKit.EndRoot(scene, root);
        }

        private static void CollectGrayboxTrees(Scene scene, Keepout solids)
        {
            var graybox = DetailKit.FindGraybox(scene, ForestGraybox.RootName);
            if (graybox == null)
                return;

            foreach (var t in graybox.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith("_Trunk"))
                    solids.Add(t.position, Mathf.Max(0.5f, t.localScale.x));
            }
        }

        private static Vector3 Ground(Context c, float s, float lateral) => ForestGraybox.GroundPoint(c.layout, s, lateral);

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

                c.solids.Add(ground, 0.8f);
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
                    if (DetailKit.Chance(c.random, 0.08f))
                    {
                        var hang = new List<Vector3>();
                        var dir = (pb - pa).normalized;
                        var drop = Mathf.Min(PoleHeight - 0.8f, span * 0.3f);
                        for (var k = 0; k <= 8; k++)
                        {
                            var t = k / 8f;
                            hang.Add(pa + dir * (t * 1.8f) - Vector3.up * (drop * t * t) + a.rotation * Vector3.right * (0.15f * t));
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
            for (var i = 0; i < spots.Length; i++)
            {
                var s = Mathf.Min(spots[i], c.segment.length - 45f);
                const float lateral = 3.4f;
                var placed = false;
                for (var attempt = 0; attempt < 6 && !placed; attempt++, s += 7f)
                {
                    var ground = Ground(c, s, lateral);
                    if (!Free(c, s, lateral, ground, 0.8f, true))
                        continue;

                    BuildSignal(c, s, ground);
                    c.solids.Add(ground, 1.2f);
                    placed = true;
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
                {
                    var bush = P(DetailKit.Range(c.random, -2.2f, 2.2f), -2.1f, DetailKit.Range(c.random, -5.5f, 5.5f));
                    var r = DetailKit.Range(c.random, 0.6f, 1.1f);
                    c.small.At(s, ground).Blob(DetailMat.Foliage, bush, Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f),
                        new Vector3(r, r * 0.7f, r), c.random.Next(), 0.35f);
                }

                c.solids.Add(ground, 5.5f);
                return;
            }

            Debug.LogWarning("[Detail] Не нашлось места для вагона.");
        }

        private static void BuildTrees(Context c)
        {
            var count = Mathf.RoundToInt(220 * c.density);
            var minS = -c.layout.forestGroundBehindStart + 2f;
            var maxS = c.segment.length - 2f;
            var placed = 0;
            for (var attempt = 0; attempt < count * 30 && placed < count; attempt++)
            {
                var roll = (float)c.random.NextDouble();
                var dead = roll > 0.55f;
                var height = dead ? DetailKit.Range(c.random, 5f, 13f) : DetailKit.Range(c.random, 8f, 18f);
                var radius = DetailKit.Range(c.random, 0.15f, 0.34f);
                var crown = dead ? DetailKit.Range(c.random, 1f, 2.4f) : DetailKit.Range(c.random, 1.3f, 2.5f);
                var s = DetailKit.Range(c.random, minS, maxS);
                var side = c.random.NextDouble() < 0.5 ? -1f : 1f;
                var lateral = side * DetailKit.Range(c.random, MinTrackDistance + crown, c.layout.forestGroundHalfWidth - 3f);
                var ground = Ground(c, s, lateral);
                if (!Free(c, s, lateral, ground, crown, false) || c.solids.Blocked(ground, radius + 1.2f))
                    continue;

                var pose = c.layout.Evaluate(c.segment, s);
                var lean = Quaternion.identity;
                if (DetailKit.Chance(c.random, 0.22f))
                {
                    var angle = DetailKit.Range(c.random, 8f, 22f);
                    lean = Quaternion.AngleAxis(-side * angle, pose.FlatForward) *
                           Quaternion.AngleAxis(DetailKit.Range(c.random, -8f, 8f), pose.Right);
                }

                var rotation = lean * Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f);
                var mesh = c.casters.At(s, ground);
                if (dead)
                    DeadTree(c, mesh, ground, rotation, height, radius, crown);
                else
                    Pine(mesh, ground, rotation, height, radius, crown);

                c.solids.Add(ground, radius + 0.8f);
                placed++;
            }

            if (placed < count)
                Debug.LogWarning($"[Detail] Деревьев поставлено {placed} из {count}.");
        }

        private static void Pine(DetailMesh mesh, Vector3 ground, Quaternion rotation, float height, float radius, float crown)
        {
            Vector3 P(float y) => ground + rotation * new Vector3(0f, y, 0f);
            mesh.Cylinder(DetailMat.Bark, P(-0.3f), P(height * 0.85f), radius, radius * 0.35f, 6);
            for (var k = 0; k < 3; k++)
            {
                var bottom = height * (0.28f + 0.2f * k);
                var top = bottom + height * (0.42f - 0.06f * k);
                var r = crown * (1f - 0.24f * k);
                mesh.Cylinder(DetailMat.Foliage, P(bottom), P(Mathf.Min(top, height)), r, 0f, 7);
            }
        }

        private static void DeadTree(Context c, DetailMesh mesh, Vector3 ground, Quaternion rotation, float height, float radius, float reach)
        {
            var broken = DetailKit.Chance(c.random, 0.4f);
            var top = broken ? height * DetailKit.Range(c.random, 0.5f, 0.75f) : height;
            Vector3 P(float y) => ground + rotation * new Vector3(0f, y, 0f);
            mesh.Cylinder(DetailMat.DeadWood, P(-0.3f), P(top), radius, broken ? radius * 0.6f : radius * 0.15f, 6);

            var branches = c.random.Next(3, 7);
            for (var b = 0; b < branches; b++)
            {
                var y = top * DetailKit.Range(c.random, 0.35f, 0.92f);
                var yaw = DetailKit.Range(c.random, 0f, 360f);
                var pitch = DetailKit.Range(c.random, 20f, 65f);
                var dir = rotation * (Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-pitch, 0f, 0f) * Vector3.forward);
                var length = DetailKit.Range(c.random, 0.6f, reach);
                var r = Mathf.Lerp(0.035f, 0.08f, (float)c.random.NextDouble()) * Mathf.Clamp01(radius / 0.25f);
                var start = P(y);
                var end = start + dir * length;
                mesh.Cylinder(DetailMat.DeadWood, start, end, r, r * 0.35f, 4, false);
                if (length > 1.2f && DetailKit.Chance(c.random, 0.6f))
                {
                    var twigDir = Quaternion.AngleAxis(DetailKit.Range(c.random, -40f, 40f), Vector3.up) * (dir + Vector3.up * 0.5f).normalized;
                    var mid = Vector3.Lerp(start, end, 0.6f);
                    mesh.Cylinder(DetailMat.DeadWood, mid, mid + twigDir * length * 0.4f, r * 0.5f, r * 0.15f, 3, false);
                }
            }
        }

        private static void BuildStumpsAndLogs(Context c)
        {
            var minS = -c.layout.forestGroundBehindStart + 2f;
            var maxS = c.segment.length - 2f;

            var stumps = Mathf.RoundToInt(70 * c.density);
            for (int attempt = 0, placed = 0; attempt < stumps * 20 && placed < stumps; attempt++)
            {
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, MinTrackDistance + 0.5f, c.layout.forestGroundHalfWidth - 3f);
                var ground = Ground(c, s, lateral);
                var radius = DetailKit.Range(c.random, 0.2f, 0.45f);
                if (!Free(c, s, lateral, ground, radius, true))
                    continue;

                var height = DetailKit.Range(c.random, 0.25f, 0.9f);
                var tilt = Quaternion.Euler(DetailKit.Range(c.random, -6f, 6f), 0f, DetailKit.Range(c.random, -6f, 6f));
                c.small.At(s, ground).Cylinder(DetailMat.DeadWood, ground - Vector3.up * 0.2f, ground + tilt * Vector3.up * height, radius, radius * 0.92f, 7);
                c.solids.Add(ground, radius + 0.3f);
                placed++;
            }

            var logs = Mathf.RoundToInt(35 * c.density);
            for (int attempt = 0, placed = 0; attempt < logs * 20 && placed < logs; attempt++)
            {
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, MinTrackDistance + 4f, c.layout.forestGroundHalfWidth - 6f);
                var length = DetailKit.Range(c.random, 3f, 8f);
                var radius = DetailKit.Range(c.random, 0.14f, 0.3f);
                var yaw = DetailKit.Range(c.random, 0f, 360f);
                var pose = c.layout.Evaluate(c.segment, s);
                var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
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
                c.small.At(s, center).Cylinder(DetailMat.DeadWood, a, b, radius, radius * 0.8f, 7);
                c.solids.Add(center, length * 0.4f);
                placed++;
            }
        }

        private static void BuildRocksAndBushes(Context c)
        {
            var minS = -c.layout.forestGroundBehindStart + 2f;
            var maxS = c.segment.length - 2f;

            var rocks = Mathf.RoundToInt(180 * c.density);
            for (int attempt = 0, placed = 0; attempt < rocks * 20 && placed < rocks; attempt++)
            {
                var size = Mathf.Lerp(0.25f, 1.5f, Mathf.Pow((float)c.random.NextDouble(), 2.5f));
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, MinTrackDistance + size, c.layout.forestGroundHalfWidth - 2f);
                var ground = Ground(c, s, lateral);
                if (!Free(c, s, lateral, ground, size, true))
                    continue;

                var radii = new Vector3(size * DetailKit.Range(c.random, 0.8f, 1.3f), size * DetailKit.Range(c.random, 0.45f, 0.8f), size * DetailKit.Range(c.random, 0.8f, 1.2f));
                var rotation = Quaternion.Euler(DetailKit.Range(c.random, -10f, 10f), DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, -10f, 10f));
                var mesh = size > 0.9f ? c.casters.At(s, ground) : c.small.At(s, ground);
                mesh.Blob(DetailMat.Rock, ground + Vector3.up * (radii.y * 0.15f), rotation, radii, c.random.Next(), 0.22f, 5, 9);
                c.solids.Add(ground, size * 0.8f);
                placed++;
            }

            var bushes = Mathf.RoundToInt(220 * c.density);
            for (int attempt = 0, placed = 0; attempt < bushes * 20 && placed < bushes; attempt++)
            {
                var size = DetailKit.Range(c.random, 0.5f, 1.2f);
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, MinTrackDistance + size, c.layout.forestGroundHalfWidth - 2f);
                var ground = Ground(c, s, lateral);
                if (!Free(c, s, lateral, ground, size, true))
                    continue;

                var mesh = c.small.At(s, ground);
                var parts = c.random.Next(1, 4);
                for (var k = 0; k < parts; k++)
                {
                    var offset = new Vector3(DetailKit.Range(c.random, -0.6f, 0.6f), 0f, DetailKit.Range(c.random, -0.6f, 0.6f)) * size;
                    var r = size * DetailKit.Range(c.random, 0.6f, 1f);
                    mesh.Blob(DetailMat.Foliage, ground + offset + Vector3.up * (r * 0.35f),
                        Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f), new Vector3(r, r * 0.75f, r), c.random.Next(), 0.35f);
                }

                c.solids.Add(ground, size * 0.6f);
                placed++;
            }
        }
    }
}
