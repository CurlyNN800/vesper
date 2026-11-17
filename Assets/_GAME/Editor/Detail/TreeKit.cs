using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Vesper.Graybox;

namespace Vesper.Detail
{
    internal struct ForestStats
    {
        public int cells;
        public int renderers;
        public int lod0Triangles;
        public int lod1Triangles;

        public static ForestStats operator +(ForestStats a, ForestStats b) => new ForestStats
        {
            cells = a.cells + b.cells,
            renderers = a.renderers + b.renderers,
            lod0Triangles = a.lod0Triangles + b.lod0Triangles,
            lod1Triangles = a.lod1Triangles + b.lod1Triangles
        };
    }

    internal class LodCells
    {
        public class Cell
        {
            public DetailMesh high;
            public DetailMesh small;
            public DetailMesh low;
        }

        private readonly Dictionary<long, Cell> cells = new Dictionary<long, Cell>();
        private readonly float cellLength;

        public LodCells(float cellLength)
        {
            this.cellLength = cellLength;
        }

        public Cell At(float s, float lateral, Vector3 origin)
        {
            var abs = Mathf.Abs(lateral);
            var band = (lateral < 0f ? 0 : 4) + (abs < 15f ? 0 : abs < 40f ? 1 : 2);
            var key = (long)Mathf.FloorToInt(s / cellLength) * 16 + band;
            if (!cells.TryGetValue(key, out var cell))
            {
                cell = new Cell { high = new DetailMesh(origin), small = new DetailMesh(origin), low = new DetailMesh(origin) };
                cells[key] = cell;
            }

            return cell;
        }

        public ForestStats Emit(Transform parent, string prefix, float lod0Height = 0.25f, float cullHeight = 0.01f, bool singleLod = false)
        {
            var stats = new ForestStats();
            var group = GrayboxKit.Group(parent, prefix).transform;
            var keys = new List<long>(cells.Keys);
            keys.Sort();
            foreach (var key in keys)
            {
                var cell = cells[key];
                if (cell.high.IsEmpty && cell.small.IsEmpty && cell.low.IsEmpty)
                    continue;

                var go = GrayboxKit.Group(group, $"Cell_{key}");
                go.transform.position = cell.high.Origin;
                var lod0 = new List<Renderer>();
                var lod1 = new List<Renderer>();
                if (!cell.high.IsEmpty)
                    lod0.Add(Add(go.transform, "High", cell.high, true, ref stats.lod0Triangles));
                if (!cell.small.IsEmpty)
                    lod0.Add(Add(go.transform, "Small", cell.small, false, ref stats.lod0Triangles));
                if (!cell.low.IsEmpty)
                    lod1.Add(Add(go.transform, "Low", cell.low, false, ref stats.lod1Triangles));

                var group0 = go.AddComponent<LODGroup>();
                group0.fadeMode = LODFadeMode.None;
                if (singleLod)
                {
                    lod0.AddRange(lod1);
                    group0.SetLODs(new[] { new LOD(cullHeight, lod0.ToArray()) });
                }
                else
                    group0.SetLODs(new[] { new LOD(lod0Height, lod0.ToArray()), new LOD(cullHeight, lod1.ToArray()) });
                group0.RecalculateBounds();
                stats.cells++;
                stats.renderers += lod0.Count + lod1.Count;
            }

            return stats;
        }

        private static Renderer Add(Transform parent, string name, DetailMesh mesh, bool shadows, ref int triangles)
        {
            var go = DetailKit.Emit(parent, name, mesh, shadows);
            var filter = go.GetComponent<MeshFilter>();
            for (var i = 0; i < filter.sharedMesh.subMeshCount; i++)
                triangles += (int)filter.sharedMesh.GetIndexCount(i) / 3;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
            return go.GetComponent<MeshRenderer>();
        }
    }

    internal static class TreeKit
    {
        private static readonly Color White = Color.white;

        private static float H(Vector3 p, int salt) => DetailMesh.Hash(salt, Mathf.RoundToInt(p.x * 7f), Mathf.RoundToInt(p.z * 7f));

        public static Color FoliageTint(Vector3 ground)
        {
            var h = H(ground, 11);
            var k = H(ground, 12);
            if (h < 0.07f)
                return new Color(1.2f, 1.05f, 0.62f);
            if (h < 0.12f)
                return new Color(0.98f, 0.74f, 0.5f);
            var dark = new Color(0.68f, 0.78f, 0.74f);
            var olive = new Color(1.08f, 1.04f, 0.84f);
            var c = Color.Lerp(dark, olive, k);
            return h > 0.85f ? c * new Color(0.88f, 0.95f, 1.05f) : c;
        }

        public static Color BarkTint(Vector3 ground)
        {
            var k = H(ground, 21);
            var warm = H(ground, 22);
            var v = Mathf.Lerp(0.72f, 1.12f, k);
            return new Color(v * Mathf.Lerp(0.95f, 1.06f, warm), v, v * Mathf.Lerp(1.04f, 0.92f, warm));
        }

        public static Color DeadTint(Vector3 ground)
        {
            var k = H(ground, 31);
            return k < 0.3f
                ? Color.Lerp(new Color(1.15f, 1.13f, 1.08f), new Color(1.3f, 1.28f, 1.22f), k / 0.3f)
                : Color.Lerp(new Color(0.58f, 0.56f, 0.53f), new Color(0.95f, 0.9f, 0.84f), (k - 0.3f) / 0.7f);
        }

        private static void SetTint(LodCells.Cell cell, Color tint)
        {
            cell.high.Tint = tint;
            cell.low.Tint = tint;
            cell.small.Tint = tint;
        }
        public static readonly Color SnowNeedles = new Color(1.45f, 1.5f, 1.58f);
        public static readonly Color SnowWood = new Color(1.35f, 1.37f, 1.42f);

        public static void Pine(LodCells.Cell cell, Vector3 ground, Quaternion rotation, float height, float radius, float crown, int tiers,
            DetailMat foliage = DetailMat.Foliage, Color? needleTint = null)
        {
            Vector3 P(float y) => ground + rotation * new Vector3(0f, y, 0f);
            var needles = needleTint ?? (foliage == DetailMat.Foliage ? FoliageTint(ground) : DeadTint(ground));
            SetTint(cell, BarkTint(ground));
            cell.high.Cylinder(DetailMat.Bark, P(-0.3f), P(height * 0.85f), radius, radius * 0.35f, 6);
            cell.low.Cylinder(DetailMat.Bark, P(-0.3f), P(height * 0.35f), radius, radius * 0.6f, 4, false);
            SetTint(cell, needles);
            for (var k = 0; k < tiers; k++)
            {
                var bottom = height * (0.22f + 0.62f * k / tiers);
                var top = Mathf.Min(height, bottom + height * (0.42f - 0.05f * k));
                var r = crown * (1f - 0.68f * k / tiers);
                Whorl(cell.high, foliage, ground, rotation, bottom, top, r, k);
            }

            cell.low.Cylinder(foliage, P(height * 0.22f), P(height), crown * 0.95f, 0f, 5);
            SetTint(cell, White);
        }

        private static void Whorl(DetailMesh mesh, DetailMat mat, Vector3 ground, Quaternion rotation, float bottom, float top, float radius, int tier)
        {
            var seed = Mathf.RoundToInt(ground.x * 13f) * 31 + Mathf.RoundToInt(ground.z * 17f) + tier * 101;
            var lobes = radius > 1.2f ? 9 : radius > 0.6f ? 7 : 5;
            var count = lobes * 2;
            var twist = DetailMesh.Hash(seed, 1, 2) * Mathf.PI * 2f;
            var droop = Mathf.Min(0.55f, (top - bottom) * 0.22f);
            var lean = rotation * new Vector3((DetailMesh.Hash(seed, 3, 4) - 0.5f) * radius * 0.12f, 0f, (DetailMesh.Hash(seed, 5, 6) - 0.5f) * radius * 0.12f);
            var up = rotation * Vector3.up;
            var apex = ground + rotation * new Vector3(0f, top, 0f) + lean;
            var hub = ground + rotation * new Vector3(0f, bottom + droop * 0.6f, 0f);
            var apexIndex = mesh.Point(apex, up, new Vector2(0.5f, 1f));
            var hubIndex = mesh.Point(hub, -up, new Vector2(0.5f, 0f));
            var outer = new int[count];
            var under = new int[count];
            var radials = new Vector3[count];
            for (var i = 0; i < count; i++)
            {
                var tip = i % 2 == 0;
                var angle = twist + i * Mathf.PI * 2f / count + (DetailMesh.Hash(seed, i, 7) - 0.5f) * 0.25f;
                var reach = radius * (tip ? Mathf.Lerp(0.88f, 1.18f, DetailMesh.Hash(seed, i, 8)) : Mathf.Lerp(0.5f, 0.66f, DetailMesh.Hash(seed, i, 9)));
                var y = bottom - (tip ? droop * Mathf.Lerp(0.7f, 1.2f, DetailMesh.Hash(seed, i, 10)) : -droop * 0.25f);
                var local = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var rim = ground + rotation * (local * reach + Vector3.up * y);
                radials[i] = rotation * local;
                var u = (float)i / count * 2f;
                outer[i] = mesh.Point(rim, (radials[i] + up * 0.6f).normalized, new Vector2(u, 0f));
                under[i] = mesh.Point(rim, (radials[i] * 0.4f - up).normalized, new Vector2(u, 0.2f));
            }

            for (var i = 0; i < count; i++)
            {
                var j = (i + 1) % count;
                mesh.Face(mat, apexIndex, outer[i], outer[j], radials[i] + radials[j] + up * 0.5f);
                mesh.Face(mat, hubIndex, under[i], under[j], -up);
            }
        }

        public static void Dead(LodCells.Cell cell, System.Random random, Vector3 ground, Quaternion rotation, float height, float radius, float reach,
            bool broken, bool fallenTop, Vector3 fallAway = default, Color? woodTint = null)
        {
            var top = broken ? height * DetailKit.Range(random, 0.45f, 0.75f) : height;
            Vector3 P(float y) => ground + rotation * new Vector3(0f, y, 0f);
            SetTint(cell, woodTint ?? DeadTint(ground));
            cell.high.Cylinder(DetailMat.DeadWood, P(-0.3f), P(top), radius, broken ? radius * 0.62f : radius * 0.15f, 6);
            cell.low.Cylinder(DetailMat.DeadWood, P(-0.3f), P(top), radius, radius * 0.4f, 4, false);

            var branches = random.Next(3, 8);
            for (var b = 0; b < branches; b++)
            {
                var y = top * DetailKit.Range(random, 0.35f, 0.95f);
                var dir = rotation * (Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f) * Quaternion.Euler(-DetailKit.Range(random, 15f, 70f), 0f, 0f) * Vector3.forward);
                var length = DetailKit.Range(random, 0.6f, reach);
                var r = Mathf.Lerp(0.03f, 0.08f, (float)random.NextDouble()) * Mathf.Clamp01(radius / 0.25f);
                var start = P(y);
                var end = start + dir * length;
                (r < 0.05f ? cell.small : cell.high).Cylinder(DetailMat.DeadWood, start, end, r, r * 0.3f, 4, false);
                if (b < 2)
                    cell.low.Cylinder(DetailMat.DeadWood, start, end, r * 1.3f, r * 0.4f, 3, false);
                if (length > 1.1f && DetailKit.Chance(random, 0.6f))
                {
                    var twig = Quaternion.AngleAxis(DetailKit.Range(random, -45f, 45f), Vector3.up) * (dir + Vector3.up * DetailKit.Range(random, -0.4f, 0.6f)).normalized;
                    var mid = Vector3.Lerp(start, end, DetailKit.Range(random, 0.4f, 0.8f));
                    cell.small.Cylinder(DetailMat.DeadWood, mid, mid + twig * length * 0.45f, r * 0.5f, r * 0.12f, 3, false);
                }
            }

            if (broken && fallenTop)
            {
                var lie = fallAway.sqrMagnitude > 0.01f
                    ? (Quaternion.Euler(0f, DetailKit.Range(random, -50f, 50f), 0f) * new Vector3(fallAway.x, 0f, fallAway.z)).normalized
                    : rotation * Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f) * Vector3.forward;
                var a = ground + lie * 0.6f + Vector3.up * radius * 0.5f;
                var b = a + lie * (height - top) + Vector3.up * DetailKit.Range(random, -0.2f, 0.4f);
                cell.small.Cylinder(DetailMat.DeadWood, a, b, radius * 0.6f, radius * 0.12f, 5);
            }

            SetTint(cell, White);
        }

        public static void Overhang(LodCells.Cell cell, System.Random random, Vector3 ground, Vector3 towardTrack, float height, float radius,
            bool conifer, float minBranchHeight)
        {
            var mid = ground + (Vector3.up * Mathf.Cos(6f * Mathf.Deg2Rad) + towardTrack * Mathf.Sin(6f * Mathf.Deg2Rad)) * (height * 0.5f);
            var upper = Vector3.up * Mathf.Cos(18f * Mathf.Deg2Rad) + towardTrack * Mathf.Sin(18f * Mathf.Deg2Rad);
            var top = mid + upper * (height * 0.5f);
            var wood = conifer ? DetailMat.Bark : DetailMat.DeadWood;
            var needles = FoliageTint(ground);
            SetTint(cell, conifer ? BarkTint(ground) : DeadTint(ground));
            cell.high.Cylinder(wood, ground - Vector3.up * 0.3f, mid, radius, radius * 0.75f, 6);
            cell.high.Cylinder(wood, mid, top, radius * 0.75f, radius * 0.25f, 6, false);
            cell.low.Cylinder(wood, ground - Vector3.up * 0.3f, mid, radius, radius * 0.75f, 4, false);
            cell.low.Cylinder(wood, mid, top, radius * 0.75f, radius * 0.3f, 4, false);

            var branches = random.Next(4, 8);
            for (var b = 0; b < branches; b++)
            {
                var t = DetailKit.Range(random, 0f, 1f);
                var start = Vector3.Lerp(mid, top, t);
                if (start.y - ground.y < minBranchHeight)
                    start = Vector3.Lerp(mid, top, 0.6f + 0.4f * t);
                var yaw = Quaternion.AngleAxis(DetailKit.Range(random, -40f, 40f), Vector3.up);
                var flat = yaw * towardTrack;
                var pitch = DetailKit.Range(random, -6f, 22f) * Mathf.Deg2Rad;
                var dir = (flat * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)).normalized;
                var length = DetailKit.Range(random, 2.5f, 6f);
                var r = DetailKit.Range(random, 0.04f, 0.09f);
                var end = start + dir * length;
                (r < 0.06f ? cell.small : cell.high).Cylinder(wood, start, end, r, r * 0.25f, 4, false);
                if (b < 3)
                    cell.low.Cylinder(wood, start, end, r * 1.4f, r * 0.4f, 3, false);

                for (var k = 0; k < 2; k++)
                {
                    var from = Vector3.Lerp(start, end, DetailKit.Range(random, 0.45f, 0.95f));
                    var twig = (Quaternion.AngleAxis(DetailKit.Range(random, -60f, 60f), Vector3.up) * dir + Vector3.down * DetailKit.Range(random, 0.2f, 0.9f)).normalized;
                    var twigEnd = from + twig * DetailKit.Range(random, 0.4f, 1.1f);
                    if (twigEnd.y - ground.y < minBranchHeight - 1.2f)
                        twigEnd.y = ground.y + minBranchHeight - 1.2f;
                    cell.small.Cylinder(wood, from, twigEnd, r * 0.45f, r * 0.1f, 3, false);
                }

                if (conifer && b % 2 == 0)
                {
                    var woodTint = cell.high.Tint;
                    cell.high.Tint = needles;
                    cell.high.Cylinder(DetailMat.Foliage, end - Vector3.up * 0.4f, end + Vector3.up * 1.4f, 1f, 0f, 6);
                    cell.high.Tint = woodTint;
                }
            }

            if (conifer)
            {
                SetTint(cell, needles);
                cell.high.Cylinder(DetailMat.Foliage, Vector3.Lerp(mid, top, 0.35f), top + upper * 1.5f, 2.1f, 0f, 7);
                cell.low.Cylinder(DetailMat.Foliage, Vector3.Lerp(mid, top, 0.35f), top + upper * 1.5f, 2f, 0f, 5);
            }

            SetTint(cell, White);
        }

        private static Color ImpostorTint(System.Random random, bool dead)
        {
            if (dead)
            {
                var g = DetailKit.Range(random, 0.55f, 0.85f);
                return new Color(g, g * 0.97f, g * 0.95f, 0f);
            }

            var roll = random.NextDouble();
            var v = DetailKit.Range(random, 0.5f, 0.85f);
            if (roll < 0.08)
                return new Color(v * 1.1f, v * 0.85f, v * 0.55f, 0f);
            return new Color(v * DetailKit.Range(random, 0.85f, 1f), v, v * DetailKit.Range(random, 0.95f, 1.12f), 0f);
        }

        public static void PineImpostor(DetailMesh mesh, System.Random random, Vector3 ground, float yaw, float height, float crown)
        {
            mesh.Tint = ImpostorTint(random, false);
            var thin = DetailKit.Chance(random, 0.2f);
            if (thin)
            {
                crown *= 0.6f;
                height *= 1.15f;
            }

            var tiers = random.Next(3, 7);
            var broken = DetailKit.Chance(random, 0.1f) ? DetailKit.Range(random, 0.65f, 0.85f) : 1f;
            var lean = new Vector3(DetailKit.Range(random, -0.05f, 0.05f), 0f, DetailKit.Range(random, -0.05f, 0.05f));
            var second = DetailKit.Range(random, 60f, 120f);
            for (var k = 0; k < 2; k++)
            {
                var rotation = Quaternion.Euler(0f, yaw + k * second, 0f);
                var side = rotation * Vector3.right;
                var facing = rotation * Vector3.forward;
                Vector3 At(float y) => ground + Vector3.up * y + lean * y;
                var trunk = Mathf.Max(0.12f, crown * 0.1f);
                mesh.Card(DetailMat.Impostor, ground - side * trunk, ground + side * trunk, At(height * 0.3f), facing);
                for (var t = 0; t < tiers; t++)
                {
                    var bottom = height * (0.18f + 0.64f * t / tiers) * DetailKit.Range(random, 0.95f, 1.05f);
                    var top = Mathf.Min(height * broken, bottom + height * (0.4f - 0.04f * t) * DetailKit.Range(random, 0.85f, 1.15f));
                    if (top <= bottom + 0.3f)
                        break;
                    var r = crown * (1f - 0.7f * t / tiers);
                    var left = r * DetailKit.Range(random, 0.7f, 1.25f);
                    var right = r * DetailKit.Range(random, 0.7f, 1.25f);
                    var apex = At(top) + side * (r * DetailKit.Range(random, -0.15f, 0.15f));
                    var b = At(bottom - DetailKit.Range(random, 0f, 0.4f));
                    mesh.Card(DetailMat.Impostor, b - side * left, b + side * right, apex, facing);
                }
            }

            mesh.Tint = Color.white;
        }

        public static void DeadImpostor(DetailMesh mesh, System.Random random, Vector3 ground, float yaw, float height, float reach)
        {
            mesh.Tint = ImpostorTint(random, true);
            var second = DetailKit.Range(random, 60f, 120f);
            var lean = new Vector3(DetailKit.Range(random, -0.08f, 0.08f), 0f, DetailKit.Range(random, -0.08f, 0.08f));
            var branches = random.Next(1, 5);
            for (var k = 0; k < 2; k++)
            {
                var rotation = Quaternion.Euler(0f, yaw + k * second, 0f);
                var side = rotation * Vector3.right;
                var facing = rotation * Vector3.forward;
                var top = ground + Vector3.up * height + lean * height;
                mesh.Card(DetailMat.Impostor, ground - side * 0.22f, ground + side * 0.22f, top, facing);
                for (var b = 0; b < branches; b++)
                {
                    var y = height * DetailKit.Range(random, 0.35f, 0.9f);
                    var dir = DetailKit.Chance(random, 0.5f) ? side : -side;
                    var start = ground + Vector3.up * y + lean * y;
                    var end = start + (dir + Vector3.up * DetailKit.Range(random, 0.2f, 1f)).normalized * reach * DetailKit.Range(random, 0.5f, 1.2f);
                    mesh.Card(DetailMat.Impostor, start - Vector3.up * 0.1f, start + Vector3.up * 0.1f, end, facing);
                }
            }

            mesh.Tint = Color.white;
        }

        public static Color GrassTint(System.Random random, bool snowy = false)
        {
            if (snowy)
                return Color.Lerp(new Color(1.5f, 1.38f, 1.02f), new Color(1.8f, 1.72f, 1.5f), (float)random.NextDouble());
            var roll = random.NextDouble();
            if (roll < 0.22)
                return Color.Lerp(new Color(1.7f, 1.5f, 0.88f), new Color(1.85f, 1.62f, 1.05f), (float)random.NextDouble());
            if (roll < 0.32)
                return new Color(1.4f, 1.15f, 0.78f);
            return Color.Lerp(new Color(1.08f, 1.38f, 0.82f), new Color(1.45f, 1.45f, 0.92f), (float)random.NextDouble());
        }

        public static void Grass(DetailMesh mesh, System.Random random, Vector3 ground, float size, Color tint)
        {
            var previous = mesh.Tint;
            mesh.Tint = tint;
            var blades = random.Next(5, 10);
            for (var b = 0; b < blades; b++)
            {
                var yaw = DetailKit.Range(random, 0f, 360f);
                var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var side = Vector3.Cross(Vector3.up, dir);
                var root = ground + Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f) * Vector3.forward * DetailKit.Range(random, 0f, 0.22f * size) - Vector3.up * 0.03f;
                var height = size * DetailKit.Range(random, 0.45f, 1.1f);
                var width = DetailKit.Range(random, 0.025f, 0.05f) * Mathf.Max(0.6f, size);
                var tip = root + Vector3.up * height + dir * (height * DetailKit.Range(random, 0.1f, 0.5f));
                mesh.Card(DetailMat.Foliage, root - side * width, root + side * width, tip, dir, 0.5f, 1.6f);
            }

            mesh.Tint = previous;
        }

        public static void Fern(DetailMesh mesh, System.Random random, Vector3 ground, float size, Color tint)
        {
            var previous = mesh.Tint;
            mesh.Tint = tint;
            var fronds = random.Next(6, 10);
            for (var f = 0; f < fronds; f++)
            {
                var dir = Quaternion.Euler(0f, f * 360f / fronds + DetailKit.Range(random, -15f, 15f), 0f) * Vector3.forward;
                var side = Vector3.Cross(Vector3.up, dir);
                var length = size * DetailKit.Range(random, 0.7f, 1.1f);
                var width = length * 0.16f;
                var p0 = ground + Vector3.up * 0.04f;
                var p1 = p0 + dir * (length * 0.5f) + Vector3.up * (length * DetailKit.Range(random, 0.35f, 0.55f));
                var p2 = p0 + dir * length + Vector3.up * (length * DetailKit.Range(random, 0.05f, 0.2f));
                mesh.Card(DetailMat.Foliage, p0 - side * (width * 0.25f), p0 + side * (width * 0.25f), p1, Vector3.up, 0.5f, 2.5f);
                mesh.Card(DetailMat.Foliage, p1 - side * width, p1 + side * width, p2, Vector3.up, 0.5f, 2.5f);
                mesh.Card(DetailMat.Foliage, p0, p1 - side * width, p1 + side * width, Vector3.up, 0.5f, 2.5f);
            }

            mesh.Tint = previous;
        }

        public static void Bush(DetailMesh mesh, System.Random random, Vector3 ground, float size, DetailMat mat = DetailMat.Foliage)
        {
            var parts = random.Next(1, 4);
            for (var k = 0; k < parts; k++)
            {
                var offset = new Vector3(DetailKit.Range(random, -0.6f, 0.6f), 0f, DetailKit.Range(random, -0.6f, 0.6f)) * size;
                var r = size * DetailKit.Range(random, 0.55f, 1f);
                mesh.Blob(mat, ground + offset + Vector3.up * (r * 0.3f), Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f),
                    new Vector3(r, r * 0.7f, r), random.Next(), 0.38f, 4, 7);
            }
        }

        public static void DeadShrub(DetailMesh mesh, System.Random random, Vector3 ground, float size)
        {
            var stems = random.Next(4, 9);
            for (var k = 0; k < stems; k++)
            {
                var dir = (Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f) * Quaternion.Euler(-DetailKit.Range(random, 40f, 80f), 0f, 0f)) * Vector3.forward;
                mesh.Cylinder(DetailMat.DeadWood, ground, ground + dir * size * DetailKit.Range(random, 0.6f, 1.3f), 0.025f, 0.006f, 3, false);
            }
        }
    }
}
