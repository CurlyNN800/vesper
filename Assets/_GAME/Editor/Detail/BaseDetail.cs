using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.Detail
{
    internal static class BaseDetail
    {
        public const string RootName = "Base_Detail";

        private const string Title = "Detail: Base";
        private const float FloorTop = -GrayboxTrack.RailHeight;
        private const float RoomCeiling = 3.5f;
        private const float HangarCeiling = 8f;

        private class Context
        {
            public Vector3 origin;
            public Quaternion rotation;
            public DetailMesh mesh;
            public Transform colliders;
            public Keepout keepout;
            public System.Random random;

            public Vector3 P(float x, float y, float z) => origin + rotation * new Vector3(x, FloorTop + y, z);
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
                mesh = new DetailMesh(pose.position),
                colliders = GrayboxKit.Group(root.transform, "Colliders").transform,
                keepout = DetailKit.MarkerKeepout(scene, 1.2f),
                random = new System.Random(settings.seed + 2)
            };

            GrayboxKit.Progress(Title, "Hangar", 0.2f);
            BuildHangar(c);
            GrayboxKit.Progress(Title, "Barracks", 0.4f);
            BuildBarracks(c);
            GrayboxKit.Progress(Title, "Radio room", 0.6f);
            BuildRadioRoom(c);
            BuildLamps(c);
            BuildClutter(c, settings.density);

            GrayboxKit.Progress(Title, "Meshes", 0.9f);
            var props = DetailKit.Emit(root.transform, "Props", c.mesh, false);
            GrayboxKit.MarkStatic(props);
            GrayboxKit.MarkStatic(c.colliders.gameObject);

            GrayboxKit.Progress(Title, "Approach", 0.95f);
            BaseApproachDetail.Build(root.transform, scene, layout, settings);
            GrayboxKit.EndRoot(scene, root);
        }

        private static void Crate(Context c, float x, float z, Vector3 size, float yaw, float stackY = 0f)
        {
            var rotation = c.R(yaw);
            var center = c.P(x, stackY + size.y * 0.5f, z);
            c.mesh.Box(DetailMat.Wood, center, rotation, size);
            var hx = size.x * 0.5f;
            var hz = size.z * 0.5f;
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
                c.mesh.Box(DetailMat.DeadWood, center + rotation * new Vector3(sx * (hx - 0.025f), 0f, sz * (hz - 0.025f)), rotation,
                    new Vector3(0.07f, size.y + 0.01f, 0.07f));
            foreach (var y in new[] { -0.3f, 0.3f })
                c.mesh.Box(DetailMat.DeadWood, center + rotation * new Vector3(0f, y * size.y, 0f), rotation, new Vector3(size.x + 0.02f, 0.06f, size.z + 0.02f));
            DetailKit.Collider(c.colliders, "Crate", center, rotation, size);
        }

        private static void Barrel(Context c, float x, float z, bool tipped = false, float yaw = 0f)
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

            c.mesh.Cylinder(DetailMat.Rust, a, b, 0.3f, 0.3f, 12);
            foreach (var t in new[] { 0.3f, 0.7f })
            {
                var p = Vector3.Lerp(a, b, t);
                var d = (b - a).normalized * 0.025f;
                c.mesh.Cylinder(DetailMat.DarkPaint, p - d, p + d, 0.315f, 0.315f, 12, false);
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
            DetailKit.Collider(c.colliders, "Table", c.P(x, 0.4f, z), rotation, new Vector3(size.x, 0.8f, size.y));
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

        private static void Bed(Context c, float x, float z, float yaw)
        {
            var rotation = c.R(yaw);
            Vector3 L(float lx, float ly, float lz) => c.P(x, 0f, z) + rotation * new Vector3(lx, ly, lz);
            foreach (var sx in new[] { -0.95f, 0.95f })
            foreach (var sz in new[] { -0.4f, 0.4f })
                c.mesh.Box(DetailMat.Metal, L(sx, sx > 0 ? 0.4f : 0.3f, sz), rotation, new Vector3(0.04f, sx > 0 ? 0.8f : 0.6f, 0.04f));
            foreach (var sz in new[] { -0.4f, 0.4f })
                c.mesh.Box(DetailMat.Metal, L(0f, 0.38f, sz), rotation, new Vector3(1.9f, 0.05f, 0.04f));
            c.mesh.Box(DetailMat.Metal, L(0.95f, 0.75f, 0f), rotation, new Vector3(0.04f, 0.04f, 0.8f));
            c.mesh.Box(DetailMat.Fabric, L(0f, 0.47f, 0f), rotation, new Vector3(1.86f, 0.14f, 0.8f));
            c.mesh.Box(DetailMat.Fabric, L(0.7f, 0.58f, 0f), rotation * Quaternion.Euler(0f, 0f, -6f), new Vector3(0.35f, 0.09f, 0.55f));
            c.mesh.Blob(DetailMat.Fabric, L(-0.3f, 0.58f, 0.05f), rotation, new Vector3(0.55f, 0.08f, 0.42f), c.random.Next(), 0.3f, 3, 8);
            DetailKit.Collider(c.colliders, "Bed", L(0f, 0.3f, 0f), rotation, new Vector3(2f, 0.6f, 0.85f));
        }

        private static void Locker(Context c, float x, float z, float yaw)
        {
            var rotation = c.R(yaw);
            var center = c.P(x, 0.95f, z);
            c.mesh.Box(DetailMat.Equipment, center, rotation, new Vector3(0.6f, 1.9f, 0.5f));
            c.mesh.Box(DetailMat.DarkPaint, center + rotation * new Vector3(0f, 0.6f, -0.255f), rotation, new Vector3(0.4f, 0.12f, 0.01f));
            c.mesh.Box(DetailMat.Metal, center + rotation * new Vector3(0.22f, 0f, -0.27f), rotation, new Vector3(0.03f, 0.18f, 0.03f));
            DetailKit.Collider(c.colliders, "Locker", center, rotation, new Vector3(0.6f, 1.9f, 0.5f));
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

        private static void BuildHangar(Context c)
        {
            var cube = new Vector3(1.2f, 1.2f, 1.2f);
            Crate(c, -5.2f, 6f, cube, 4f);
            Crate(c, -5.2f, 6.1f, new Vector3(0.9f, 0.8f, 0.9f), 20f, 1.2f);
            Crate(c, -5.2f, 10.5f, new Vector3(1f, 1f, 1f), -8f);
            Crate(c, -5f, 23.5f, new Vector3(1.4f, 1.1f, 1.2f), 2f);
            Crate(c, -5.1f, 37f, cube, 0f);
            Crate(c, -5.1f, 37f, new Vector3(1f, 0.7f, 1f), -15f, 1.2f);

            Barrel(c, -5.1f, 39f);
            Barrel(c, -4.4f, 39.2f);
            Barrel(c, -4.8f, 38.4f);
            Barrel(c, -4.5f, 36.2f, true, 80f);

            Crate(c, 11.2f, 3f, cube, 0f);
            Crate(c, 11.2f, 3f, new Vector3(0.8f, 0.8f, 0.8f), 30f, 1.2f);
            Crate(c, 11.3f, 16f, new Vector3(1f, 1f, 1f), 12f);
            Barrel(c, 11.4f, 28.5f);
            Barrel(c, 11.4f, 29.3f);
            Barrel(c, 10.8f, 28.9f);
            Crate(c, 11.2f, 38.3f, new Vector3(1.3f, 1.2f, 1.3f), -5f);

            Table(c, 7f, 39.2f, new Vector2(2f, 0.8f), 0f);
            RadioBox(c, c.P(6.4f, 0.785f, 39.25f), c.R(0f), new Vector3(0.45f, 0.3f, 0.35f));
            c.mesh.Box(DetailMat.Metal, c.P(7.6f, 0.83f, 39.1f), c.R(15f), new Vector3(0.4f, 0.09f, 0.25f));
        }

        private static void BuildBarracks(Context c)
        {
            foreach (var z in new[] { 2f, 5f, 8f, 11f })
            {
                Vector3 L(float x, float y, float dz) => c.P(22.9f + x, y, z + dz);
                foreach (var sx in new[] { -1.02f, 1.02f })
                foreach (var sz in new[] { -0.475f, 0.475f })
                    c.mesh.Box(DetailMat.Metal, L(sx, 0.88f, sz), c.rotation, new Vector3(0.05f, 1.76f, 0.05f));
                foreach (var y in new[] { 0.42f, 1.32f })
                foreach (var sz in new[] { -0.47f, 0.47f })
                {
                    c.mesh.Box(DetailMat.DarkPaint, L(0f, y, sz), c.rotation, new Vector3(2f, 0.06f, 0.03f));
                    c.mesh.Box(DetailMat.Fabric, L(0f, y + 0.1f, sz * 1.01f), c.rotation, new Vector3(1.94f, 0.13f, 0.02f));
                }

                c.mesh.Box(DetailMat.Fabric, L(0f, 1.66f, 0f), c.rotation, new Vector3(1.92f, 0.12f, 0.86f));
                c.mesh.Box(DetailMat.Fabric, L(0.72f, 1.77f, 0f), c.rotation * Quaternion.Euler(0f, 0f, 5f), new Vector3(0.34f, 0.09f, 0.55f));
                c.mesh.Blob(DetailMat.Fabric, L(-0.4f, 1.76f, 0f), c.rotation, new Vector3(0.5f, 0.07f, 0.4f), c.random.Next(), 0.3f, 3, 8);
            }

            Bed(c, 13.6f, 2.2f, 0f);
            Bed(c, 13.6f, 11.6f, 0f);

            Stool(c, 16.6f, 6.1f);
            Stool(c, 17.4f, 7.9f);
            Stool(c, 15.85f, 7.2f);

            Locker(c, 13.2f, 13.7f, 0f);
            Locker(c, 13.85f, 13.7f, 0f);
            Locker(c, 14.5f, 13.7f, 0f);
            Crate(c, 23.4f, 13.4f, new Vector3(0.7f, 0.5f, 0.6f), 10f);
        }

        private static void BuildRadioRoom(Context c)
        {
            RadioBox(c, c.P(19.38f, 0.75f, 17.05f), c.R(0f), new Vector3(0.32f, 0.28f, 0.4f));
            RadioBox(c, c.P(20.62f, 0.75f, 17.05f), c.R(0f), new Vector3(0.32f, 0.22f, 0.36f));

            foreach (var zRange in new[] { new Vector2(15.2f, 16.6f), new Vector2(23.8f, 25.6f) })
            {
                var z = (zRange.x + zRange.y) * 0.5f;
                var depth = zRange.y - zRange.x;
                var rotation = c.R(90f);
                foreach (var sz in new[] { -1f, 1f })
                    c.mesh.Box(DetailMat.Metal, c.P(23.65f, 1f, z + sz * (depth * 0.5f - 0.03f)), c.rotation, new Vector3(0.6f, 2f, 0.05f));
                var y = 0.05f;
                var level = 0;
                while (y < 1.8f)
                {
                    var h = 0.28f + DetailMesh.Hash(7, level, Mathf.RoundToInt(z)) * 0.2f;
                    RadioBox(c, c.P(23.62f, y, z), rotation, new Vector3(depth - 0.12f, h, 0.55f));
                    y += h + 0.04f;
                    level++;
                }

                DetailKit.Collider(c.colliders, "Rack", c.P(23.65f, 1f, z), c.rotation, new Vector3(0.6f, 2f, depth));
            }

            var cables = new[]
            {
                new List<Vector3> { c.P(23.3f, 0.02f, 19.5f), c.P(23.1f, 0.02f, 18.6f), c.P(23.35f, 0.02f, 17.4f), c.P(23.3f, 0.02f, 16.6f) },
                new List<Vector3> { c.P(23.3f, 0.02f, 21.5f), c.P(23.0f, 0.02f, 22.4f), c.P(23.3f, 0.02f, 23.8f) }
            };
            foreach (var cable in cables)
                c.mesh.Tube(DetailMat.Cable, cable, 0.02f, 4);

            Table(c, 13.4f, 24.5f, new Vector2(1.2f, 0.6f), 90f);
            RadioBox(c, c.P(13.35f, 0.785f, 24.2f), c.R(-90f), new Vector3(0.4f, 0.26f, 0.32f));
            Stool(c, 14.3f, 24.6f);
        }

        private static void BuildLamps(Context c)
        {
            foreach (var z in new[] { 12f, 28f })
            {
                var top = c.P(3f, HangarCeiling, z);
                var shade = c.P(3f, 7.3f, z);
                c.mesh.Cylinder(DetailMat.Cable, top, shade + Vector3.up * 0.1f, 0.012f, 0.012f, 4, false);
                c.mesh.Cylinder(DetailMat.DarkPaint, shade - Vector3.up * 0.12f, shade + Vector3.up * 0.1f, 0.38f, 0.08f, 12, false);
                c.mesh.Blob(DetailMat.LampGlow, shade - Vector3.up * 0.06f, c.rotation, Vector3.one * 0.08f, 1, 0f, 4, 6, false);
            }

            foreach (var z in new[] { 7f, 20.5f, 33.5f })
            {
                c.mesh.Box(DetailMat.DarkPaint, c.P(18f, RoomCeiling - 0.05f, z), c.rotation, new Vector3(0.6f, 0.08f, 0.25f));
                c.mesh.Box(DetailMat.LampGlow, c.P(18f, RoomCeiling - 0.095f, z), c.rotation, new Vector3(0.5f, 0.015f, 0.17f));
            }

            foreach (var z in new[] { 7f, 20.65f, 33.65f })
            {
                c.mesh.Box(DetailMat.DarkPaint, c.P(11.92f, 2.85f, z), c.rotation, new Vector3(0.16f, 0.2f, 0.3f));
                c.mesh.Box(DetailMat.LampGlow, c.P(11.83f, 2.82f, z), c.rotation, new Vector3(0.02f, 0.1f, 0.22f));
            }
        }

        private static void BuildClutter(Context c, float density)
        {
            var count = Mathf.RoundToInt(30 * density);
            for (int attempt = 0, placed = 0; attempt < count * 20 && placed < count; attempt++)
            {
                var x = DetailKit.Range(c.random, -5.5f, 11.5f);
                var z = DetailKit.Range(c.random, 1f, 39.5f);
                if (Mathf.Abs(x) < GrayboxTrack.RailHalfGauge + 4.1f)
                    continue;
                var position = c.P(x, 0f, z);
                if (c.keepout.Blocked(position, 0.3f))
                    continue;

                var rotation = c.R(DetailKit.Range(c.random, 0f, 360f));
                var roll = c.random.NextDouble();
                if (roll < 0.35)
                    c.mesh.Box(DetailMat.Paper, position + Vector3.up * 0.003f, rotation, new Vector3(0.22f, 0.003f, 0.3f));
                else if (roll < 0.6)
                    c.mesh.Box(DetailMat.Wood, position + Vector3.up * 0.02f, rotation, new Vector3(0.12f, 0.03f, DetailKit.Range(c.random, 0.6f, 1.5f)));
                else if (roll < 0.8)
                {
                    var r = DetailKit.Range(c.random, 0.06f, 0.2f);
                    c.mesh.Blob(DetailMat.Concrete, position + Vector3.up * (r * 0.3f), rotation, new Vector3(r, r * 0.7f, r), c.random.Next(), 0.35f, 3, 6);
                }
                else
                    c.mesh.Cylinder(DetailMat.Metal, position + rotation * new Vector3(0f, 0.04f, -0.06f), position + rotation * new Vector3(0f, 0.04f, 0.06f), 0.04f, 0.04f, 8);
                placed++;
            }

            for (var i = 0; i < 3; i++)
            {
                var position = c.P(DetailKit.Range(c.random, -4.5f, 9f), 0.003f, DetailKit.Range(c.random, 1.5f, 6f));
                if (Mathf.Abs(Vector3.Dot(position - c.origin, c.rotation * Vector3.right)) < GrayboxTrack.RailHalfGauge + 4.4f)
                    continue;
                c.mesh.Disc(DetailMat.Puddle, position, DetailKit.Range(c.random, 0.5f, 1.2f), DetailKit.Range(c.random, 0.4f, 0.8f),
                    DetailKit.Range(c.random, 0f, 180f), c.random.Next());
            }
        }
    }
}
