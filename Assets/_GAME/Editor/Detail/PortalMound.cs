using UnityEngine;
using Vesper.Graybox;

namespace Vesper.Detail
{
    internal static class PortalMound
    {
        public static void HideBoxes(Transform portal)
        {
            if (portal == null)
                return;
            foreach (var name in new[] { "Hill_L", "Hill_R" })
            {
                var box = portal.Find(name);
                if (box == null)
                    continue;
                foreach (var renderer in box.GetComponents<MeshRenderer>())
                    renderer.enabled = false;
                foreach (var collider in box.GetComponents<Collider>())
                    collider.enabled = false;
            }
        }

        public static GameObject Build(Transform parent, string name, Transform portal, float direction, float groundY, System.Random random, LodCells cells, float s)
        {
            var go = BuildSurface(parent, name, portal, direction, groundY);
            Decorate(portal, direction, groundY, random, cells, s);
            return go;
        }

        // Холм лежит над тоннелем метро. Где его склон опускается ниже потолка тоннеля, над тоннелем нет ни земли,
        // ни деревьев — иначе трава и стволы торчали внутрь тоннеля (было видно у конца петли метро).
        private const float TunnelKeep = 3.5f;
        private const float TunnelRoof = 6.6f;

        private static bool OverTunnel(float x, float h, float margin = 0f) => Mathf.Abs(x) < TunnelKeep + margin && h < TunnelRoof + margin;

        private static float Height(float x, float z)
        {
            const float halfWidth = 66f;
            const float depth = 58f;
            var ax = Mathf.Abs(x);
            var top = 11.5f - 1.5f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 48f, ax));
            var front = ax < 8.6f ? (z >= -0.5f ? 1f : 0f) : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-7f, 2.5f, z));
            var back = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(40f, depth, z));
            var side = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(48f, halfWidth, ax));
            var wobble = (Mathf.PerlinNoise(x * 0.06f + 7f, z * 0.06f + 3f) - 0.5f) * 3f;
            return Mathf.Max(0f, (top + wobble * front) * front * back * side);
        }

        public static GameObject BuildSurface(Transform parent, string name, Transform portal, float direction, float groundY)
        {
            const float halfWidth = 66f;
            const float depth = 58f;
            const float step = 3f;
            var columns = Mathf.CeilToInt(halfWidth * 2f / step) + 1;
            var rows = Mathf.CeilToInt((depth + 8f) / step) + 1;
            var points = new Vector3[rows, columns];
            var origin = portal.position;

            // Холм «назад» (direction < 0) зеркален по z: ряды кладутся в обратном порядке, иначе треугольники
            // смотрят вниз и сверху холм не виден (так было у портала базы).
            int Row(int i) => direction < 0f ? rows - 1 - i : i;
            for (var i = 0; i < rows; i++)
            {
                var z = -8f + i * step;
                for (var j = 0; j < columns; j++)
                {
                    var x = -halfWidth + j * step;
                    var h = Height(x, z);
                    var local = new Vector3(x, groundY + h - (h <= 0.01f ? 0.4f : 0f), z * direction);
                    points[Row(i), j] = portal.TransformPoint(local) - origin;
                }
            }

            var builder = new MeshBuilder(1);
            builder.AddGrid(0, points, (i, j) =>
            {
                var x = -halfWidth + (j + 0.5f) * step;
                var z = -8f + ((direction < 0f ? rows - 2 - i : i) + 0.5f) * step;
                return Mathf.Abs(x) < 9.5f && z < 1f || OverTunnel(x, Height(x, z));
            });
            var mesh = builder.ToMesh(name, true);
            var material = DetailMaterials.Textured(GrayMat.Ground) ?? GrayboxKit.Mat(GrayMat.Ground);
            var go = GrayboxKit.MeshObject(parent, name, origin, mesh, new[] { material }, true, false);
            GrayboxKit.MarkStatic(go);

            var walls = new DetailMesh(origin);
            foreach (var x in new[] { -3.25f, 3.25f })
            {
                var center = portal.TransformPoint(new Vector3(x, (groundY - 1f + 5.45f) * 0.5f, 20f * direction));
                walls.Box(DetailMat.Concrete, center, portal.rotation, new Vector3(0.4f, 5.45f - groundY + 1f, 40f));
            }

            var stub = DetailKit.Emit(go.transform, name + "_Stub", walls, false);
            stub.AddComponent<MeshCollider>().sharedMesh = stub.GetComponent<MeshFilter>().sharedMesh;
            GrayboxKit.MarkStatic(stub);
            return go;
        }

        private static void Decorate(Transform portal, float direction, float groundY, System.Random random, LodCells cells, float s)
        {
            const float halfWidth = 66f;
            const float depth = 58f;
            for (var k = 0; k < 70; k++)
            {
                var x = DetailKit.Range(random, -halfWidth + 6f, halfWidth - 6f);
                var z = DetailKit.Range(random, 2f, depth - 8f);
                if (Mathf.Abs(x) < 9f && z < 4f)
                    continue;
                var h = Height(x, z);
                if (h < 0.5f || OverTunnel(x, h, 2f))
                    continue;
                var ground = portal.TransformPoint(new Vector3(x, groundY + h, z * direction));
                var cell = cells.At(s + z, x, ground);
                var roll = random.NextDouble();
                if (roll < 0.35)
                {
                    var size = DetailKit.Range(random, 0.6f, 2.2f);
                    cell.high.Blob(DetailMat.Rock, ground, Quaternion.Euler(DetailKit.Range(random, -10f, 10f), DetailKit.Range(random, 0f, 360f), 0f),
                        new Vector3(size, size * 0.55f, size * 0.85f), random.Next(), 0.3f, 4, 8);
                }
                else if (roll < 0.7)
                {
                    TreeKit.Pine(cell, ground, Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f), DetailKit.Range(random, 7f, 15f),
                        DetailKit.Range(random, 0.18f, 0.3f), DetailKit.Range(random, 1.3f, 2.3f), random.Next(3, 5));
                }
                else
                {
                    TreeKit.Dead(cell, random, ground, Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f), DetailKit.Range(random, 5f, 11f),
                        DetailKit.Range(random, 0.14f, 0.26f), DetailKit.Range(random, 0.8f, 1.8f), DetailKit.Chance(random, 0.4f), false);
                }
            }

            for (var k = 0; k < 260; k++)
            {
                var x = DetailKit.Range(random, -halfWidth + 3f, halfWidth - 3f);
                var z = DetailKit.Range(random, -4f, depth - 4f);
                var h = Height(x, z);
                if (h < 0.2f || (Mathf.Abs(x) < 9f && z < 2f) || OverTunnel(x, h, 0.5f))
                    continue;
                var ground = portal.TransformPoint(new Vector3(x, groundY + h, z * direction));
                TreeKit.Grass(cells.At(s + z, x, ground).small, random, ground, DetailKit.Range(random, 0.35f, 0.8f), TreeKit.GrassTint(random));
            }
        }
    }
}
