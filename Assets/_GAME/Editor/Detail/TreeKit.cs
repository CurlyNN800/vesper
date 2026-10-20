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
            var band = (lateral < 0f ? 0 : 4) + (abs < 15f ? 0 : abs < 35f ? 1 : 2);
            var key = (long)Mathf.FloorToInt(s / cellLength) * 16 + band;
            if (!cells.TryGetValue(key, out var cell))
            {
                cell = new Cell { high = new DetailMesh(origin), small = new DetailMesh(origin), low = new DetailMesh(origin) };
                cells[key] = cell;
            }

            return cell;
        }

        public ForestStats Emit(Transform parent, string prefix, float lod0Height = 0.25f, float cullHeight = 0.01f)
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
        public static void Pine(LodCells.Cell cell, Vector3 ground, Quaternion rotation, float height, float radius, float crown, int tiers,
            DetailMat foliage = DetailMat.Foliage)
        {
            Vector3 P(float y) => ground + rotation * new Vector3(0f, y, 0f);
            cell.high.Cylinder(DetailMat.Bark, P(-0.3f), P(height * 0.85f), radius, radius * 0.35f, 6);
            for (var k = 0; k < tiers; k++)
            {
                var bottom = height * (0.22f + 0.62f * k / tiers);
                var top = Mathf.Min(height, bottom + height * (0.42f - 0.05f * k));
                var r = crown * (1f - 0.68f * k / tiers);
                cell.high.Cylinder(foliage, P(bottom), P(top), r, 0f, 7);
            }

            cell.low.Cylinder(DetailMat.Bark, P(-0.3f), P(height * 0.35f), radius, radius * 0.6f, 4, false);
            cell.low.Cylinder(foliage, P(height * 0.22f), P(height), crown * 0.95f, 0f, 5);
        }

        public static void Dead(LodCells.Cell cell, System.Random random, Vector3 ground, Quaternion rotation, float height, float radius, float reach,
            bool broken, bool fallenTop, Vector3 fallAway = default)
        {
            var top = broken ? height * DetailKit.Range(random, 0.45f, 0.75f) : height;
            Vector3 P(float y) => ground + rotation * new Vector3(0f, y, 0f);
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
                cell.high.Cylinder(DetailMat.DeadWood, start, end, r, r * 0.3f, 4, false);
                if (b < 2)
                    cell.low.Cylinder(DetailMat.DeadWood, start, end, r * 1.3f, r * 0.4f, 3, false);
                if (length > 1.1f && DetailKit.Chance(random, 0.6f))
                {
                    var twig = Quaternion.AngleAxis(DetailKit.Range(random, -45f, 45f), Vector3.up) * (dir + Vector3.up * DetailKit.Range(random, -0.4f, 0.6f)).normalized;
                    var mid = Vector3.Lerp(start, end, DetailKit.Range(random, 0.4f, 0.8f));
                    cell.high.Cylinder(DetailMat.DeadWood, mid, mid + twig * length * 0.45f, r * 0.5f, r * 0.12f, 3, false);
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
        }

        public static void Overhang(LodCells.Cell cell, System.Random random, Vector3 ground, Vector3 towardTrack, float height, float radius,
            bool conifer, float minBranchHeight)
        {
            var mid = ground + (Vector3.up * Mathf.Cos(6f * Mathf.Deg2Rad) + towardTrack * Mathf.Sin(6f * Mathf.Deg2Rad)) * (height * 0.5f);
            var upper = Vector3.up * Mathf.Cos(18f * Mathf.Deg2Rad) + towardTrack * Mathf.Sin(18f * Mathf.Deg2Rad);
            var top = mid + upper * (height * 0.5f);
            var wood = conifer ? DetailMat.Bark : DetailMat.DeadWood;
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
                cell.high.Cylinder(wood, start, end, r, r * 0.25f, 4, false);
                if (b < 3)
                    cell.low.Cylinder(wood, start, end, r * 1.4f, r * 0.4f, 3, false);

                for (var k = 0; k < 2; k++)
                {
                    var from = Vector3.Lerp(start, end, DetailKit.Range(random, 0.45f, 0.95f));
                    var twig = (Quaternion.AngleAxis(DetailKit.Range(random, -60f, 60f), Vector3.up) * dir + Vector3.down * DetailKit.Range(random, 0.2f, 0.9f)).normalized;
                    var twigEnd = from + twig * DetailKit.Range(random, 0.4f, 1.1f);
                    if (twigEnd.y - ground.y < minBranchHeight - 1.2f)
                        twigEnd.y = ground.y + minBranchHeight - 1.2f;
                    cell.high.Cylinder(wood, from, twigEnd, r * 0.45f, r * 0.1f, 3, false);
                }

                if (conifer && b % 2 == 0)
                    cell.high.Cylinder(DetailMat.Foliage, end - Vector3.up * 0.4f, end + Vector3.up * 1.4f, 1f, 0f, 6);
            }

            if (conifer)
            {
                cell.high.Cylinder(DetailMat.Foliage, Vector3.Lerp(mid, top, 0.35f), top + upper * 1.5f, 2.1f, 0f, 7);
                cell.low.Cylinder(DetailMat.Foliage, Vector3.Lerp(mid, top, 0.35f), top + upper * 1.5f, 2f, 0f, 5);
            }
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
