using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Graybox;
using Vesper.Level;
using static Vesper.Graybox.BaseGraybox;

namespace Vesper.Detail
{
    internal static class BaseDetail
    {
        public const string RootName = "Base_Detail";

        private const string Title = "Detail: Base";

        private class Context
        {
            public Vector3 origin;
            public Quaternion rotation;
            public float floor;
            public float yardZ0;
            public DetailMesh mesh;
            public DetailMesh outside;
            public Transform colliders;
            public Keepout keepout;
            public System.Random random;

            public Vector3 P(float x, float y, float z) => origin + rotation * new Vector3(x, floor + y, z);
            public Vector3 A(float x, float y, float z) => origin + rotation * new Vector3(x, y, z);
            public Quaternion R(float yaw) => rotation * Quaternion.Euler(0f, yaw, 0f);
        }

        public static void Build(Scene scene, LevelLayout layout, GrayboxDetailSettings settings)
        {
            var root = GrayboxKit.BeginRoot(scene, RootName);
            var pose = layout.Evaluate(layout.baseTrack, layout.BaseHangarStart);
            var c = new Context
            {
                origin = pose.position,
                rotation = pose.FlatRotation,
                floor = InnerFloor,
                yardZ0 = YardZ0(layout),
                mesh = new DetailMesh(pose.position),
                outside = new DetailMesh(pose.position),
                colliders = GrayboxKit.Group(root.transform, "Colliders").transform,
                keepout = DetailKit.MarkerKeepout(scene, 1.2f),
                random = new System.Random(settings.seed + 2)
            };

            GrayboxKit.Progress(Title, "Barracks", 0.2f);
            BuildBarracks(c);
            GrayboxKit.Progress(Title, "Radio room", 0.35f);
            BuildRadioRoom(c);
            BuildInfirmary(c);
            BuildCorridor(c);
            BuildLamps(c);
            BuildInteriorClutter(c, settings.density);

            GrayboxKit.Progress(Title, "Yard", 0.55f);
            c.floor = FloorTop;
            BuildBunkerShell(c);
            BuildSandbags(c);
            BuildFenceWire(c);
            BuildYard(c, settings.density);
            SetGrayboxReplaced(scene, false);

            GrayboxKit.Progress(Title, "Meshes", 0.9f);
            var props = DetailKit.Emit(root.transform, "Props", c.mesh, false);
            var yard = DetailKit.Emit(root.transform, "Yard", c.outside, true);
            GrayboxKit.MarkStatic(props);
            GrayboxKit.MarkStatic(yard);
            GrayboxKit.MarkStatic(c.colliders.gameObject);

            GrayboxKit.Progress(Title, "Approach", 0.95f);
            BaseApproachDetail.Build(root.transform, scene, layout, settings);
            GrayboxKit.EndRoot(scene, root);
        }

        private static readonly string[] ReplacedGraybox = { "Walkable/YardProps/Sandbags", "Walkable/Barracks" };

        public static void SetGrayboxReplaced(Scene scene, bool visible)
        {
            var graybox = DetailKit.FindGraybox(scene, BaseGraybox.RootName);
            if (graybox == null)
                return;
            foreach (var path in ReplacedGraybox)
            {
                var group = graybox.Find(path);
                if (group == null)
                    continue;
                foreach (var renderer in group.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.enabled == visible)
                        continue;
                    Undo.RecordObject(renderer, "Toggle Graybox Props");
                    renderer.enabled = visible;
                }
            }
        }

        private static void Crate(Context c, DetailMesh mesh, float x, float z, Vector3 size, float yaw, float stackY = 0f)
        {
            var rotation = c.R(yaw);
            var center = c.P(x, stackY + size.y * 0.5f, z);
            mesh.Box(DetailMat.Wood, center, rotation, size);
            var hx = size.x * 0.5f;
            var hz = size.z * 0.5f;
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
                mesh.Box(DetailMat.DeadWood, center + rotation * new Vector3(sx * (hx - 0.025f), 0f, sz * (hz - 0.025f)), rotation,
                    new Vector3(0.07f, size.y + 0.01f, 0.07f));
            foreach (var y in new[] { -0.3f, 0.3f })
                mesh.Box(DetailMat.DeadWood, center + rotation * new Vector3(0f, y * size.y, 0f), rotation, new Vector3(size.x + 0.02f, 0.06f, size.z + 0.02f));
            DetailKit.Collider(c.colliders, "Crate", center, rotation, size);
        }

        private static void Barrel(Context c, DetailMesh mesh, float x, float z, bool tipped = false, float yaw = 0f)
        {
            Vector3 a;
            Vector3 b;
            if (tipped)
            {
                var dir = c.R(yaw) * Vector3.forward;
                var center = c.P(x, 0.3f, z);
                a = center - dir * 0.45f;
                b = center + dir * 0.45f;
            }
            else
            {
                a = c.P(x, 0f, z);
                b = c.P(x, 0.9f, z);
            }

            mesh.Cylinder(DetailMat.Rust, a, b, 0.3f, 0.3f, 12);
            foreach (var t in new[] { 0.3f, 0.7f })
            {
                var p = Vector3.Lerp(a, b, t);
                var d = (b - a).normalized * 0.025f;
                mesh.Cylinder(DetailMat.DarkPaint, p - d, p + d, 0.315f, 0.315f, 12, false);
            }

            var rotation = Quaternion.LookRotation(b - a, Mathf.Abs(Vector3.Dot((b - a).normalized, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up);
            DetailKit.Collider(c.colliders, "Barrel", (a + b) * 0.5f, rotation, new Vector3(0.6f, 0.6f, 0.9f));
        }

        private static void Table(Context c, float x, float z, Vector2 size, float yaw)
        {
            var rotation = c.R(yaw);
            c.mesh.Box(DetailMat.Wood, c.P(x, 0.76f, z), rotation, new Vector3(size.x, 0.05f, size.y));
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
                c.mesh.Box(DetailMat.Metal, c.P(x, 0.37f, z) + rotation * new Vector3(sx * (size.x * 0.5f - 0.06f), 0f, sz * (size.y * 0.5f - 0.06f)), rotation,
                    new Vector3(0.05f, 0.74f, 0.05f));
        }

        private static void Stool(Context c, float x, float z)
        {
            c.mesh.Cylinder(DetailMat.Wood, c.P(x, 0.42f, z), c.P(x, 0.47f, z), 0.18f, 0.18f, 10);
            for (var i = 0; i < 3; i++)
            {
                var angle = i * 120f + 30f;
                var offset = c.R(angle) * Vector3.forward * 0.13f;
                c.mesh.Cylinder(DetailMat.Wood, c.P(x, 0f, z) + offset * 1.3f, c.P(x, 0.42f, z) + offset, 0.02f, 0.02f, 4, false);
            }

            DetailKit.Collider(c.colliders, "Stool", c.P(x, 0.24f, z), c.rotation, new Vector3(0.36f, 0.48f, 0.36f));
        }

        private static void Bunk(Context c, float x, float z)
        {
            Vector3 L(float dx, float y, float dz) => c.P(x + dx, y, z + dz);
            foreach (var sz in new[] { -1.02f, 1.02f })
            foreach (var sx in new[] { -0.475f, 0.475f })
                c.mesh.Box(DetailMat.Metal, L(sx, 0.88f, sz), c.rotation, new Vector3(0.05f, 1.76f, 0.05f));
            foreach (var y in new[] { 0.42f, 1.32f })
            foreach (var sx in new[] { -0.47f, 0.47f })
            {
                c.mesh.Box(DetailMat.DarkPaint, L(sx, y, 0f), c.rotation, new Vector3(0.03f, 0.06f, 2f));
                c.mesh.Box(DetailMat.Fabric, L(sx * 1.01f, y + 0.1f, 0f), c.rotation, new Vector3(0.02f, 0.13f, 1.94f));
            }

            foreach (var y in new[] { 0.52f, 1.42f })
            {
                c.mesh.Box(DetailMat.Fabric, L(0f, y, 0f), c.rotation, new Vector3(0.86f, 0.12f, 1.92f));
                c.mesh.Box(DetailMat.Fabric, L(0f, y + 0.11f, 0.72f), c.rotation * Quaternion.Euler(-5f, 0f, 0f), new Vector3(0.55f, 0.09f, 0.34f));
                c.mesh.Blob(DetailMat.Fabric, L(0.05f, y + 0.1f, -0.35f), c.rotation, new Vector3(0.4f, 0.07f, 0.5f), c.random.Next(), 0.3f, 3, 8);
            }
        }

        private static void Locker(Context c, float x, float z, float yaw)
        {
            var rotation = c.R(yaw);
            var center = c.P(x, 0.95f, z);
            c.mesh.Box(DetailMat.Equipment, center + rotation * new Vector3(0f, 0f, -0.01f), rotation, new Vector3(0.58f, 1.88f, 0.5f));
            c.mesh.Box(DetailMat.DarkPaint, center + rotation * new Vector3(0f, 0.6f, -0.265f), rotation, new Vector3(0.4f, 0.12f, 0.01f));
            c.mesh.Box(DetailMat.Metal, center + rotation * new Vector3(0.22f, 0f, -0.28f), rotation, new Vector3(0.03f, 0.18f, 0.03f));
        }

        private static void RadioBox(Context c, Vector3 baseCenter, Quaternion rotation, Vector3 size)
        {
            var center = baseCenter + rotation * new Vector3(0f, size.y * 0.5f, 0f);
            c.mesh.Box(DetailMat.Equipment, center, rotation, size);
            var front = rotation * new Vector3(0f, 0f, -size.z * 0.5f - 0.004f);
            c.mesh.Box(DetailMat.DialGlow, center + front + rotation * new Vector3(-size.x * 0.2f, size.y * 0.15f, 0f), rotation, new Vector3(size.x * 0.35f, size.y * 0.15f, 0.006f));
            for (var i = 0; i < 3; i++)
            {
                var k = center + front + rotation * new Vector3(size.x * (0.05f + i * 0.12f), -size.y * 0.2f, -0.01f);
                c.mesh.Cylinder(DetailMat.DarkPaint, k, k + rotation * new Vector3(0f, 0f, -0.025f), 0.02f, 0.02f, 6);
            }
        }

        private static void BuildBarracks(Context c)
        {
            foreach (var z in new[] { 21.6f, 24f, 29.4f, 32.4f })
                Bunk(c, 4.9f, z);

            Table(c, 6.9f, 23.6f, new Vector2(0.8f, 1.5f), 0f);
            c.mesh.Cylinder(DetailMat.Metal, c.P(6.75f, 0.785f, 23.2f), c.P(6.75f, 0.9f, 23.2f), 0.04f, 0.035f, 8);
            c.mesh.Box(DetailMat.Wood, c.P(7.05f, 0.8f, 24.3f), c.R(20f), new Vector3(0.25f, 0.03f, 0.35f));
            Stool(c, 6.1f, 23.1f);
            Stool(c, 6.15f, 24.3f);
            Stool(c, 7.6f, 22.4f);

            for (var i = 0; i < 3; i++)
                Locker(c, CorridorX0 - Partition - 0.25f, 30.2f + i * 0.62f, 90f);
            Crate(c, c.mesh, 7.75f, 33f, new Vector3(0.7f, 0.5f, 0.6f), 10f);
            c.mesh.Cylinder(DetailMat.Rust, c.P(7.6f, 0f, 21.1f), c.P(7.6f, 0.75f, 21.1f), 0.22f, 0.22f, 10);
            c.mesh.Cylinder(DetailMat.Rust, c.P(7.6f, 0.75f, 21.1f), c.P(7.6f, Ceiling - InnerFloor, 21.1f), 0.06f, 0.06f, 6, false);
            DetailKit.Collider(c.colliders, "Stove", c.P(7.6f, 0.38f, 21.1f), c.rotation, new Vector3(0.45f, 0.75f, 0.45f));
        }

        private static void BuildRadioRoom(Context c)
        {
            var wallX = BunkerX1 - Wall;
            var panel = c.R(90f);
            var face = wallX - 0.9f - 0.006f;
            c.mesh.Box(DetailMat.DarkPaint, c.P(face, 1.25f, RadioDoorZ), panel, new Vector3(1.8f, 1.2f, 0.01f));
            for (var row = 0; row < 3; row++)
            for (var col = 0; col < 5; col++)
            {
                var p = c.P(face - 0.01f, 0.85f + row * 0.35f, RadioDoorZ - 0.7f + col * 0.35f);
                if ((row + col) % 2 == 0)
                    c.mesh.Box(DetailMat.DialGlow, p, panel, new Vector3(0.22f, 0.12f, 0.006f));
                else
                    c.mesh.Cylinder(DetailMat.Metal, p, p + c.rotation * Vector3.left * 0.04f, 0.035f, 0.03f, 8);
            }

            c.mesh.Box(DetailMat.Equipment, c.P(face - 0.12f, 0.8f, RadioDoorZ), panel, new Vector3(1.6f, 0.06f, 0.25f));
            c.mesh.Box(DetailMat.Paper, c.P(face - 0.2f, 1.95f, RadioDoorZ + 0.55f), panel, new Vector3(0.3f, 0.4f, 0.004f));
            c.mesh.Cylinder(DetailMat.Cable, c.P(wallX - 0.5f, 2f, RadioDoorZ + 0.7f), c.P(wallX - 0.2f, Ceiling - InnerFloor, RadioDoorZ + 0.9f), 0.03f, 0.03f, 4, false);

            RadioBox(c, c.P(12f, 0.75f, 20.85f), c.R(180f), new Vector3(0.36f, 0.28f, 0.34f));
            RadioBox(c, c.P(12.75f, 0.75f, 20.85f), c.R(180f), new Vector3(0.3f, 0.22f, 0.3f));
            Stool(c, 12.3f, 21.8f);

            foreach (var z in new[] { 21.2f, 25.8f })
            {
                var y = 0.05f;
                var level = 0;
                while (y < 1.8f)
                {
                    var h = 0.28f + DetailMesh.Hash(7, level, Mathf.RoundToInt(z)) * 0.2f;
                    RadioBox(c, c.P(wallX - 0.33f, y, z), c.R(90f), new Vector3(0.9f, h, 0.58f));
                    y += h + 0.04f;
                    level++;
                }
            }

            c.mesh.Tube(DetailMat.Cable, new List<Vector3> { c.P(wallX - 0.6f, 0.02f, 22.3f), c.P(13.6f, 0.02f, 22f), c.P(12.8f, 0.02f, 21.5f), c.P(12.6f, 0.76f, 21.1f) }, 0.02f, 4);
            c.mesh.Tube(DetailMat.Cable, new List<Vector3> { c.P(wallX - 0.6f, 0.02f, 24.6f), c.P(14.6f, 0.02f, 25.2f), c.P(wallX - 0.3f, 0.02f, 25.6f) }, 0.02f, 4);
        }

        private static void BuildInfirmary(Context c)
        {
            foreach (var z in new[] { 27.9f, 30.2f, 32.5f })
            {
                Vector3 L(float dx, float y, float dz) => c.P(14.55f + dx, y, z + dz);
                c.mesh.Box(DetailMat.Fabric, L(0f, 0.62f, 0f), c.rotation, new Vector3(1.9f, 0.06f, 0.82f));
                c.mesh.Box(DetailMat.Fabric, L(0.72f, 0.68f, 0f), c.rotation * Quaternion.Euler(0f, 0f, -6f), new Vector3(0.35f, 0.09f, 0.55f));
                c.mesh.Blob(DetailMat.Cloth, L(-0.25f, 0.68f, 0.05f), c.rotation, new Vector3(0.6f, 0.07f, 0.42f), c.random.Next(), 0.3f, 3, 8);
                c.mesh.Box(DetailMat.Metal, L(0.98f, 0.45f, 0f), c.rotation, new Vector3(0.04f, 0.9f, 0.86f));
            }

            var iv = c.P(13.3f, 0f, 29.1f);
            c.mesh.Cylinder(DetailMat.Metal, iv, iv + Vector3.up * 1.85f, 0.015f, 0.015f, 5, false);
            c.mesh.Cylinder(DetailMat.Metal, iv + Vector3.up * 1.8f, iv + Vector3.up * 1.8f + c.rotation * Vector3.forward * 0.25f, 0.01f, 0.01f, 4, false);
            c.mesh.Box(DetailMat.Paper, iv + Vector3.up * 1.6f + c.rotation * Vector3.forward * 0.22f, c.rotation, new Vector3(0.08f, 0.2f, 0.05f));
            for (var i = 0; i < 3; i++)
                c.mesh.Cylinder(DetailMat.Metal, iv + Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 0.25f, iv + Vector3.up * 0.15f, 0.012f, 0.012f, 4, false);

            var cabinet = CorridorX1 + Partition + 0.3f;
            foreach (var y in new[] { 0.5f, 0.95f, 1.4f })
                c.mesh.Box(DetailMat.Metal, c.P(cabinet + 0.31f, y, 32.6f), c.R(0f), new Vector3(0.02f, 0.02f, 1.1f));
            for (var i = 0; i < 7; i++)
            {
                var p = c.P(cabinet + 0.15f, 0.97f + (i % 3) * 0.45f, 32.2f + i * 0.12f);
                c.mesh.Cylinder(i % 2 == 0 ? DetailMat.Paper : DetailMat.DialGlow, p, p + Vector3.up * 0.12f, 0.03f, 0.03f, 6);
            }

            c.mesh.Box(DetailMat.Metal, c.P(13.6f, 2.35f, 30.2f), c.R(0f), new Vector3(0.03f, 0.03f, 6.4f));
            for (var i = 0; i < 4; i++)
                c.mesh.Box(DetailMat.Cloth, c.P(13.62f, 1.6f, 27.4f + i * 0.45f), c.R(DetailKit.Range(c.random, -8f, 8f)), new Vector3(0.006f, 1.45f, 0.42f));
        }

        private static void BuildCorridor(Context c)
        {
            var top = Ceiling - InnerFloor;
            var z0 = BunkerZ0 + Wall;
            var z1 = BunkerZ1 - Wall;
            foreach (var (x, r) in new[] { (CorridorX0 + 0.2f, 0.07f), (CorridorX0 + 0.42f, 0.05f) })
                c.mesh.Cylinder(DetailMat.Rust, c.P(x, top - 0.18f, z0), c.P(x, top - 0.18f, z1), r, r, 8, false);
            c.mesh.Box(DetailMat.Metal, c.P(CorridorX1 - 0.15f, top - 0.12f, (z0 + z1) * 0.5f), c.rotation, new Vector3(0.25f, 0.03f, z1 - z0));
            for (var z = z0 + 1f; z < z1; z += 1.5f)
                c.mesh.Box(DetailMat.Metal, c.P(CorridorX0 + 0.3f, top - 0.08f, z), c.rotation, new Vector3(0.55f, 0.16f, 0.04f));
            c.mesh.Box(DetailMat.DarkPaint, c.P(CorridorX1 - 0.02f, 1.6f, 21.8f), c.R(90f), new Vector3(0.4f, 0.3f, 0.01f));
            c.mesh.Box(DetailMat.Paper, c.P(CorridorX1 - 0.03f, 1.6f, 21.8f), c.R(90f), new Vector3(0.34f, 0.22f, 0.006f));
            c.mesh.Box(DetailMat.DarkPaint, c.P(CorridorX0 + 0.02f, 1.2f, 25.2f), c.R(-90f), new Vector3(0.3f, 0.45f, 0.1f));
        }

        private static void BuildLamps(Context c)
        {
            var top = Ceiling - InnerFloor;
            foreach (var (x, z) in new[] { (6.35f, 27f), (13f, 23.5f), (13f, 30.2f), (DoorX, 26f), (DoorX, 31.5f) })
            {
                c.mesh.Box(DetailMat.DarkPaint, c.P(x, top - 0.05f, z), c.rotation, new Vector3(0.25f, 0.08f, 0.6f));
                c.mesh.Box(DetailMat.LampGlow, c.P(x, top - 0.095f, z), c.rotation, new Vector3(0.17f, 0.015f, 0.5f));
            }

            var over = c.A(DoorX, RoofTop - 0.35f, BunkerZ0 - 0.25f);
            c.outside.Box(DetailMat.DarkPaint, over, c.rotation, new Vector3(0.3f, 0.2f, 0.25f));
            c.outside.Box(DetailMat.LampGlow, over - Vector3.up * 0.105f, c.rotation, new Vector3(0.22f, 0.012f, 0.18f));
        }

        private static void BuildInteriorClutter(Context c, float density)
        {
            var count = Mathf.RoundToInt(22 * density);
            for (int attempt = 0, placed = 0; attempt < count * 20 && placed < count; attempt++)
            {
                var x = DetailKit.Range(c.random, BunkerX0 + Wall + 0.3f, BunkerX1 - Wall - 0.3f);
                var z = DetailKit.Range(c.random, BunkerZ0 + Wall + 0.3f, BunkerZ1 - Wall - 0.3f);
                var position = c.P(x, 0f, z);
                if (c.keepout.Blocked(position, 0.3f))
                    continue;
                var rotation = c.R(DetailKit.Range(c.random, 0f, 360f));
                if (c.random.NextDouble() < 0.6)
                    c.mesh.Box(DetailMat.Paper, position + Vector3.up * 0.003f, rotation, new Vector3(0.22f, 0.003f, 0.3f));
                else
                    c.mesh.Cylinder(DetailMat.Metal, position + rotation * new Vector3(0f, 0.04f, -0.06f), position + rotation * new Vector3(0f, 0.04f, 0.06f), 0.04f, 0.04f, 8);
                placed++;
            }
        }

        private static void BuildBunkerShell(Context c)
        {
            foreach (var z in new[] { 23f, 27f, 31f })
                c.outside.Box(DetailMat.DarkPaint, c.A(BunkerX0 - 0.01f, 0.65f, z), c.rotation, new Vector3(0.02f, 0.22f, 0.9f));
            foreach (var x in new[] { 6f, 13.2f })
                c.outside.Box(DetailMat.DarkPaint, c.A(x, 0.65f, BunkerZ0 - 0.01f), c.rotation, new Vector3(0.9f, 0.22f, 0.02f));

            foreach (var (x, z) in new[] { (6.5f, 30f), (13.5f, 24f) })
            {
                var foot = c.A(x, RoofTop + 0.3f, z);
                c.outside.Cylinder(DetailMat.Rust, foot, foot + Vector3.up * 0.9f, 0.14f, 0.14f, 8, false);
                c.outside.Cylinder(DetailMat.Rust, foot + Vector3.up * 0.9f, foot + Vector3.up * 1.1f, 0.3f, 0.05f, 10);
            }

            var cabinet = c.A(MastX - 2.6f, FloorTop + 1.6f, MastZ);
            var vent = c.A(13.5f, RoofTop + 1.1f, 24f);
            c.outside.Tube(DetailMat.Cable, DetailKit.Catenary(cabinet, vent, 1.2f, 16), 0.02f, 4);
            c.outside.Tube(DetailMat.Cable, DetailKit.Catenary(cabinet + c.rotation * Vector3.forward * 0.3f, c.A(BunkerX1 + 0.05f, 0.9f, 22f), 0.4f, 10), 0.015f, 3);

            for (var i = 0; i < 6; i++)
            {
                var p = c.A(DetailKit.Range(c.random, BunkerX0 + 0.6f, BunkerX1 - 0.6f), RoofTop + 0.35f, DetailKit.Range(c.random, BunkerZ0 + 1.6f, BunkerZ1 - 0.5f));
                TreeKit.DeadShrub(c.outside, c.random, p, DetailKit.Range(c.random, 0.4f, 0.8f));
            }
        }

        private static void BuildSandbags(Context c)
        {
            var lines = new[]
            {
                (new Vector3(-5.5f, 0f, -5f), new Vector3(-2.6f, 0f, -5f), 1.1f),
                (new Vector3(-5.5f, 0f, -5f), new Vector3(-5.5f, 0f, -2.2f), 1.1f),
                (new Vector3(TrenchX0 - 0.15f, 0.1f, RampStart + 0.2f), new Vector3(TrenchX0 - 0.15f, 0.1f, BunkerZ0 - 0.2f), 0.5f),
                (new Vector3(TrenchX1 + 0.15f, 0.1f, RampStart + 0.2f), new Vector3(TrenchX1 + 0.15f, 0.1f, BunkerZ0 - 0.2f), 0.5f),
                (new Vector3(BunkerX0 + 0.2f, 0f, BunkerZ0 - 0.6f), new Vector3(TrenchX0 - 0.7f, 0f, BunkerZ0 - 0.6f), 0.9f),
                (new Vector3(TrenchX1 + 0.7f, 0f, BunkerZ0 - 0.6f), new Vector3(BunkerX1 - 0.2f, 0f, BunkerZ0 - 0.6f), 0.9f),
                (new Vector3(19.6f, 0f, 40.8f), new Vector3(22.3f, 0f, 40.8f), 1.1f),
                (new Vector3(19.6f, 0f, 40.8f), new Vector3(19.6f, 0f, 39.3f), 1.1f),
                (new Vector3(15.6f, 0f, 2.6f), new Vector3(15.6f, 0f, 9.4f), 0.9f)
            };

            foreach (var (a, b, height) in lines)
            {
                var length = Vector3.Distance(a, b) + 0.5f;
                var dir = (b - a).normalized;
                var flat = c.rotation * Quaternion.LookRotation(dir, Vector3.up);
                var start = (a + b) * 0.5f - dir * (length * 0.5f);
                var rows = Mathf.Max(1, Mathf.RoundToInt(height / 0.22f));
                var bagHeight = height / rows;
                for (var r = 0; r < rows; r++)
                {
                    var count = Mathf.Max(1, Mathf.RoundToInt(length / 0.58f));
                    var step = length / count;
                    var shift = r % 2 == 0 ? 0f : step * 0.5f;
                    for (var i = 0; i < count; i++)
                    {
                        var along = Mathf.Min(length - step * 0.4f, shift + step * (i + 0.5f));
                        var local = start + dir * along + new Vector3(0f, FloorTop + bagHeight * (r + 0.5f), 0f);
                        var radii = new Vector3(0.33f, bagHeight * 0.62f, step * 0.58f);
                        c.outside.Blob(DetailMat.Fabric, c.A(local.x, local.y, local.z), flat * Quaternion.Euler(0f, DetailKit.Range(c.random, -6f, 6f), 0f), radii,
                            c.random.Next(), 0.12f, 3, 6, false);
                    }
                }
            }
        }

        private static void BuildFenceWire(Context c)
        {
            const float height = 2.4f;
            const float gateHalf = 2.8f;
            var z0 = c.yardZ0;
            var runs = new[]
            {
                (new Vector3(YardX0, FloorTop, z0), new Vector3(-gateHalf, FloorTop, z0)),
                (new Vector3(gateHalf, FloorTop, z0), new Vector3(YardX1, FloorTop, z0)),
                (new Vector3(YardX0, FloorTop, YardZ1), new Vector3(YardX1, FloorTop, YardZ1)),
                (new Vector3(YardX0, FloorTop, z0), new Vector3(YardX0, FloorTop, YardZ1)),
                (new Vector3(YardX1, FloorTop, z0), new Vector3(YardX1, FloorTop, YardZ1))
            };

            foreach (var (a, b) in runs)
            {
                var length = Vector3.Distance(a, b);
                var posts = Mathf.Max(1, Mathf.CeilToInt(length / 3f));
                for (var i = 0; i < posts; i++)
                {
                    var p0 = Vector3.Lerp(a, b, (float)i / posts);
                    var p1 = Vector3.Lerp(a, b, (float)(i + 1) / posts);
                    var broken = DetailKit.Chance(c.random, 0.12f);
                    for (var y = 0.35f; y < height - 0.2f; y += 0.28f)
                    {
                        if (broken && y < 1.3f)
                            continue;
                        var wa = c.A(p0.x, p0.y + y, p0.z);
                        var wb = c.A(p1.x, p1.y + y, p1.z);
                        c.outside.Tube(DetailMat.Cable, DetailKit.Catenary(wa, wb, DetailKit.Range(c.random, 0.01f, 0.06f), 3), 0.006f, 3);
                    }

                    if (broken)
                    {
                        var hang = c.A(Mathf.Lerp(p0.x, p1.x, 0.4f), p0.y + 1.25f, Mathf.Lerp(p0.z, p1.z, 0.4f));
                        c.outside.Tube(DetailMat.Cable, new List<Vector3> { c.A(p0.x, p0.y + 1.3f, p0.z), hang, hang + Vector3.down * 0.9f + c.rotation * Vector3.right * 0.3f }, 0.006f, 3);
                    }
                }

                var dir = (b - a) / length;
                var side = Vector3.Cross(Vector3.up, dir);
                var coil = new List<Vector3>();
                for (var d = 0f; d <= length; d += 0.1f)
                {
                    var angle = d / 0.55f * Mathf.PI * 2f;
                    var local = a + dir * d + Vector3.up * (height + 0.22f + Mathf.Sin(angle) * 0.2f) + side * (Mathf.Cos(angle) * 0.2f);
                    coil.Add(c.A(local.x, local.y, local.z));
                }

                c.outside.Tube(DetailMat.Rust, coil, 0.008f, 3);
            }
        }

        private static void BuildYard(Context c, float density)
        {
            Crate(c, c.outside, -4.6f, 29.5f, new Vector3(1f, 0.9f, 1f), 14f);
            Crate(c, c.outside, -4.6f, 29.5f, new Vector3(0.7f, 0.6f, 0.7f), -20f, 0.9f);
            Barrel(c, c.outside, -5.8f, 24.6f);
            Barrel(c, c.outside, -4.9f, 24.2f, true, 70f);
            Barrel(c, c.outside, 21.6f, 15.5f);
            Barrel(c, c.outside, 21.9f, 16.3f);
            Crate(c, c.outside, -3.3f, -3.5f, new Vector3(0.8f, 0.5f, 0.6f), 30f);
            c.outside.Box(DetailMat.Metal, c.P(-3.3f, 0.55f, -3.5f), c.R(32f), new Vector3(0.5f, 0.1f, 0.3f));

            var count = Mathf.RoundToInt(40 * density);
            for (int attempt = 0, placed = 0; attempt < count * 20 && placed < count; attempt++)
            {
                var x = DetailKit.Range(c.random, YardX0 + 0.5f, YardX1 - 0.5f);
                var z = DetailKit.Range(c.random, c.yardZ0 + 0.5f, YardZ1 - 0.5f);
                if (Mathf.Abs(x) < GrayboxTrack.RailHalfGauge + 1.6f)
                    continue;
                if (x > BunkerX0 - 0.6f && x < BunkerX1 + 4.6f && z > RampStart - 0.6f && z < BunkerZ1 + 4.6f)
                    continue;
                var position = c.P(x, 0f, z);
                if (c.keepout.Blocked(position, 0.4f))
                    continue;

                var rotation = c.R(DetailKit.Range(c.random, 0f, 360f));
                var roll = c.random.NextDouble();
                if (roll < 0.3)
                    c.outside.Box(DetailMat.Paper, position + Vector3.up * 0.003f, rotation, new Vector3(0.22f, 0.003f, 0.3f));
                else if (roll < 0.5)
                    c.outside.Box(DetailMat.Wood, position + Vector3.up * 0.02f, rotation, new Vector3(0.12f, 0.03f, DetailKit.Range(c.random, 0.6f, 1.5f)));
                else if (roll < 0.7)
                {
                    var r = DetailKit.Range(c.random, 0.06f, 0.2f);
                    c.outside.Blob(DetailMat.Concrete, position + Vector3.up * (r * 0.3f), rotation, new Vector3(r, r * 0.7f, r), c.random.Next(), 0.35f, 3, 6);
                }
                else if (roll < 0.85)
                    TreeKit.DeadShrub(c.outside, c.random, position, DetailKit.Range(c.random, 0.4f, 0.9f));
                else
                    c.outside.Disc(DetailMat.Puddle, position + Vector3.up * 0.004f, DetailKit.Range(c.random, 0.5f, 1.2f), DetailKit.Range(c.random, 0.4f, 0.8f),
                        DetailKit.Range(c.random, 0f, 180f), c.random.Next());
                placed++;
            }
        }
    }
}
