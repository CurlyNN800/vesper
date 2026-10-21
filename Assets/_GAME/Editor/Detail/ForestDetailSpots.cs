using UnityEngine;
using Vesper.Graybox;
using static Vesper.Graybox.ForestFeatures;

namespace Vesper.Detail
{
    internal static partial class ForestDetail
    {
        private static void BuildSpots(Context c, Transform root)
        {
            BuildSwamp(c);
            BuildSwampLife(c);
            BuildUndergrowth(c);
            BuildHutDressing(c, root);
            BuildBranchOvergrowth(c);
            BuildBoothDressing(c);
            BuildVista(c);
            BuildPortalAndRavine(c, root);
        }

        private static void BuildSwamp(Context c)
        {
            var d = c.density;
            var from = SwampStart + 6f;
            var to = SwampEnd - 6f;

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(75 * d); i < target * 20 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, from, to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 4.5f, SwampHalfWidth - 6f);
                var ground = Ground(c, s, lateral);
                if (c.markers.Blocked(ground, 1f) || c.solids.Blocked(ground, 1.4f))
                    continue;
                var tilt = Quaternion.Euler(DetailKit.Range(c.random, -14f, 14f), DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, -14f, 14f));
                var radius = DetailKit.Range(c.random, 0.12f, 0.3f);
                TreeKit.Dead(c.forest.At(s, lateral, ground), c.random, ground, tilt, DetailKit.Range(c.random, 3f, 10f), radius, DetailKit.Range(c.random, 0.5f, 1.4f),
                    DetailKit.Chance(c.random, 0.7f), false);
                c.solids.Add(ground, 1f);
                Solid(c, lateral, ground, radius, 4f);
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(55 * d); i < target * 20 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, from, to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 4f, SwampHalfWidth - 5f);
                var ground = Ground(c, s, lateral);
                if (c.markers.Blocked(ground, 0.8f) || c.solids.Blocked(ground, 0.6f))
                    continue;
                var water = WaterY(c.layout, s);
                var radius = DetailKit.Range(c.random, 0.15f, 0.4f);
                var top = new Vector3(ground.x, water + DetailKit.Range(c.random, 0.15f, 1.3f), ground.z) +
                          new Vector3(DetailKit.Range(c.random, -0.2f, 0.2f), 0f, DetailKit.Range(c.random, -0.2f, 0.2f));
                c.forest.At(s, lateral, ground).high.Cylinder(DetailMat.DeadWood, ground - Vector3.up * 0.2f, top, radius, radius * 0.75f, 6);
                c.solids.Add(ground, radius + 0.3f);
                Solid(c, lateral, ground, radius, top.y - ground.y + 0.2f);
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(26 * d); i < target * 20 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, from, to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 7f, SwampHalfWidth - 8f);
                var center = Ground(c, s, lateral);
                var length = DetailKit.Range(c.random, 4f, 10f);
                if (c.markers.Blocked(center, length * 0.5f) || c.solids.Blocked(center, length * 0.4f))
                    continue;
                var water = WaterY(c.layout, s);
                var radius = DetailKit.Range(c.random, 0.18f, 0.36f);
                var dir = Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f) * Vector3.forward;
                var a = center - dir * (length * 0.5f);
                var b = center + dir * (length * 0.5f);
                a.y = water - radius * 0.3f;
                b.y = water + DetailKit.Range(c.random, -0.5f, 0.4f);
                c.forest.At(s, lateral, center).high.Cylinder(DetailMat.DeadWood, a, b, radius, radius * 0.7f, 7);
                c.solids.Add(center, length * 0.35f);
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(140 * d); i < target * 10 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, SwampStart + 2f, SwampEnd - 2f);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 3.6f, SwampHalfWidth - 2f);
                var ground = Surface(c, s, lateral);
                if (c.markers.Blocked(ground, 0.5f))
                    continue;
                TreeKit.DeadShrub(c.forest.At(s, lateral, ground).small, c.random, ground, DetailKit.Range(c.random, 0.5f, 1.1f));
                placed++;
            }

            foreach (var side in new[] { -1f, 1f })
            {
                for (var s = SwampStart + 4f; s < SwampEnd - 4f; s += DetailKit.Range(c.random, 1.6f, 3f))
                {
                    var lateral = side * DetailKit.Range(c.random, 2.6f, 3.8f);
                    var ground = Ground(c, s, lateral);
                    var size = DetailKit.Range(c.random, 0.18f, 0.42f);
                    c.small.At(s, ground).Blob(DetailMat.Rock, ground + Vector3.up * size * 0.2f, Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f),
                        new Vector3(size, size * 0.6f, size * 0.9f), c.random.Next(), 0.25f, 3, 6);
                }
            }
        }

        private static bool GrassFree(Context c, float s, float lateral)
        {
            var abs = Mathf.Abs(lateral);
            if (abs < 1.9f)
                return false;
            if (s > c.layout.ForestBridgeStart - 12f && s < c.layout.ForestBridgeEnd + 12f && abs < 40f)
                return false;
            if (s > c.segment.length - 8f)
                return false;
            if (InHut(s, lateral, 0.3f) || InBooth(s, lateral, 0.3f))
                return false;
            if (SwampMask(s) > 0.15f && abs > 3.6f && abs < SwampHalfWidth - 2f)
                return false;
            if (s < ForkS - 6f)
                return true;
            var pose = c.layout.Evaluate(c.segment, s);
            return BranchDistance(c.layout, pose.position + pose.Right * lateral, out _) > 1.5f;
        }

        private static void BuildUndergrowth(Context c)
        {
            var d = c.density;
            var minS = -c.layout.forestGroundBehindStart + 2f;
            var maxS = c.segment.length - 2f;
            var grass = 0;
            for (int i = 0, target = Mathf.RoundToInt(7500 * d); i < target * 3 && grass < target; i++)
            {
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * (1.9f + 26f * Mathf.Pow((float)c.random.NextDouble(), 1.6f));
                if (!GrassFree(c, s, lateral))
                    continue;
                var ground = Ground(c, s, lateral);
                var cell = c.forest.At(s, lateral, ground);
                TreeKit.Grass(cell.small, c.random, ground, DetailKit.Range(c.random, 0.35f, 0.85f), TreeKit.GrassTint(c.random));
                grass++;
            }

            var ferns = 0;
            for (int i = 0, target = Mathf.RoundToInt(1600 * d); i < target * 4 && ferns < target; i++)
            {
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, MinTrackDistance - 0.3f, 32f);
                if (!GrassFree(c, s, lateral))
                    continue;
                var ground = Ground(c, s, lateral);
                if (c.solids.Blocked(ground, 0.3f))
                    continue;
                var tint = Color.Lerp(new Color(0.9f, 1.22f, 0.8f), new Color(1.35f, 1.35f, 0.85f), (float)c.random.NextDouble());
                TreeKit.Fern(c.forest.At(s, lateral, ground).small, c.random, ground, DetailKit.Range(c.random, 0.45f, 0.95f), tint);
                ferns++;
            }

            var bushes = 0;
            for (int i = 0, target = Mathf.RoundToInt(700 * d); i < target * 6 && bushes < target; i++)
            {
                var s = DetailKit.Range(c.random, minS, maxS);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, MinTrackDistance, 18f);
                if (!GrassFree(c, s, lateral) || !Free(c, s, lateral, Ground(c, s, lateral), 0.8f, true))
                    continue;
                var ground = Ground(c, s, lateral);
                TreeKit.Bush(c.forest.At(s, lateral, ground).small, c.random, ground, DetailKit.Range(c.random, 0.45f, 1.1f));
                bushes++;
            }

            Debug.Log($"[Detail] Лес: травы {grass}, папоротников {ferns}, доп. кустов {bushes}.");
        }

        private static void BuildSwampLife(Context c)
        {
            var d = c.density;
            var from = SwampStart + 4f;
            var to = SwampEnd - 4f;

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(240 * d); i < target * 8 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, from, to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * (c.random.NextDouble() < 0.55
                    ? DetailKit.Range(c.random, 3.2f, 7f)
                    : DetailKit.Range(c.random, 7f, SwampHalfWidth - 3f));
                var surface = Surface(c, s, lateral);
                if (c.markers.Blocked(surface, 0.6f))
                    continue;
                var mesh = c.forest.At(s, lateral, surface).small;
                var stems = c.random.Next(7, 15);
                var tint = Color.Lerp(new Color(0.75f, 0.85f, 0.5f), new Color(1.05f, 0.95f, 0.6f), (float)c.random.NextDouble());
                var previous = mesh.Tint;
                mesh.Tint = tint;
                for (var k = 0; k < stems; k++)
                {
                    var root = surface + Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f) * Vector3.forward * DetailKit.Range(c.random, 0f, 0.45f) - Vector3.up * 0.15f;
                    var lean = Quaternion.Euler(DetailKit.Range(c.random, -12f, 12f), 0f, DetailKit.Range(c.random, -12f, 12f));
                    var height = DetailKit.Range(c.random, 0.9f, 1.9f);
                    var dir = lean * Vector3.up;
                    var side = Vector3.Cross(dir, Vector3.forward).normalized * 0.018f;
                    mesh.Card(DetailMat.Foliage, root - side, root + side, root + dir * height, Vector3.Cross(side, dir).normalized, 0.5f, 0.6f);
                    if (k % 3 == 0)
                    {
                        mesh.Tint = new Color(0.55f, 0.38f, 0.28f);
                        var head = root + dir * (height * 0.82f);
                        mesh.Cylinder(DetailMat.DeadWood, head, head + dir * 0.14f, 0.025f, 0.022f, 5, false);
                        mesh.Tint = tint;
                    }
                }

                mesh.Tint = previous;
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(170 * d); i < target * 8 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, from, to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 6f, SwampHalfWidth - 6f);
                var ground = Ground(c, s, lateral);
                var water = WaterY(c.layout, s);
                if (ground.y > water - 0.1f)
                    continue;
                var center = new Vector3(ground.x, water + 0.012f, ground.z);
                var mesh = c.forest.At(s, lateral, center).small;
                var previous = mesh.Tint;
                var pads = c.random.Next(2, 7);
                for (var k = 0; k < pads; k++)
                {
                    mesh.Tint = Color.Lerp(new Color(0.45f, 0.62f, 0.38f), new Color(0.7f, 0.72f, 0.4f), (float)c.random.NextDouble());
                    var p = center + Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f) * Vector3.forward * DetailKit.Range(c.random, 0f, 1.2f);
                    var r = DetailKit.Range(c.random, 0.12f, 0.28f);
                    mesh.Disc(DetailMat.Foliage, p, r, r, DetailKit.Range(c.random, 0f, 360f), c.random.Next(), 7);
                }

                mesh.Tint = previous;
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(55 * d); i < target * 8 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, from, to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 5f, SwampHalfWidth - 6f);
                var ground = Ground(c, s, lateral);
                var water = WaterY(c.layout, s);
                var mesh = c.forest.At(s, lateral, ground).small;
                var previous = mesh.Tint;
                mesh.Tint = new Color(0.32f, 0.42f, 0.26f);
                mesh.Disc(DetailMat.Foliage, new Vector3(ground.x, water + 0.008f, ground.z), DetailKit.Range(c.random, 1.2f, 3.2f), DetailKit.Range(c.random, 0.8f, 2.2f),
                    DetailKit.Range(c.random, 0f, 180f), c.random.Next(), 12);
                mesh.Tint = previous;
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(90 * d); i < target * 8 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, from, to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 4.5f, SwampHalfWidth - 5f);
                var ground = Ground(c, s, lateral);
                if (c.markers.Blocked(ground, 1f) || c.solids.Blocked(ground, 0.8f))
                    continue;
                var water = WaterY(c.layout, s);
                var size = DetailKit.Range(c.random, 0.45f, 1.1f);
                var mesh = c.forest.At(s, lateral, ground).high;
                var previous = mesh.Tint;
                mesh.Tint = Color.Lerp(new Color(0.42f, 0.55f, 0.3f), new Color(0.62f, 0.6f, 0.36f), (float)c.random.NextDouble());
                var top = new Vector3(ground.x, water + DetailKit.Range(c.random, 0.05f, 0.35f), ground.z);
                mesh.Blob(DetailMat.Foliage, top - Vector3.up * (size * 0.3f), Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f),
                    new Vector3(size, size * 0.55f + (top.y - ground.y) * 0.5f, size * 0.85f), c.random.Next(), 0.3f, 4, 7);
                mesh.Tint = previous;
                TreeKit.Grass(c.forest.At(s, lateral, ground).small, c.random, top + Vector3.up * size * 0.2f, size * 0.7f, TreeKit.GrassTint(c.random));
                c.solids.Add(ground, size);
                placed++;
            }

            for (int i = 0, placed = 0, target = Mathf.RoundToInt(45 * d); i < target * 10 && placed < target; i++)
            {
                var s = DetailKit.Range(c.random, from, to);
                var lateral = (c.random.NextDouble() < 0.5 ? -1f : 1f) * DetailKit.Range(c.random, 5f, SwampHalfWidth - 6f);
                var ground = Ground(c, s, lateral);
                var water = WaterY(c.layout, s);
                var height = DetailKit.Range(c.random, 2.5f, 6f);
                var top = new Vector3(ground.x, water + height, ground.z);
                var mesh = c.forest.At(s, lateral, ground).high;
                var previous = mesh.Tint;
                mesh.Tint = TreeKit.DeadTint(ground) * 0.75f;
                mesh.Cylinder(DetailMat.DeadWood, ground - Vector3.up * 0.2f, top, DetailKit.Range(c.random, 0.12f, 0.22f), 0.05f, 6);
                mesh.Tint = new Color(0.5f, 0.58f, 0.36f);
                var strands = c.random.Next(3, 7);
                for (var k = 0; k < strands; k++)
                {
                    var at = Vector3.Lerp(ground, top, DetailKit.Range(c.random, 0.55f, 0.95f)) + new Vector3(DetailKit.Range(c.random, -0.12f, 0.12f), 0f, DetailKit.Range(c.random, -0.12f, 0.12f));
                    var length = DetailKit.Range(c.random, 0.4f, 1.3f);
                    mesh.Box(DetailMat.Foliage, at - Vector3.up * (length * 0.5f), Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 180f), DetailKit.Range(c.random, -6f, 6f)),
                        new Vector3(DetailKit.Range(c.random, 0.06f, 0.16f), length, 0.01f));
                }

                mesh.Tint = previous;
                Solid(c, lateral, ground, 0.2f, 3f);
                placed++;
            }
        }

        private static void BuildPortalAndRavine(Context c, Transform root)
        {
            var portal = c.graybox != null ? c.graybox.Find("TunnelPortal") : null;
            if (portal != null)
            {
                PortalMound.HideBoxes(portal);
                PortalMound.Build(root, "PortalMound", portal, 1f, -GrayboxTrack.BedDepth, c.random, c.forest, c.segment.length);
            }

            var ravine = c.graybox != null ? c.graybox.Find("Ravine") : null;
            if (ravine == null)
                return;
            var half = c.layout.forestBridgeLength * 0.5f;
            var depth = c.layout.forestRavineDepth;
            var bed = GrayboxTrack.BedDepth;
            var width = c.layout.forestGroundHalfWidth;
            foreach (var end in new[] { -1f, 1f })
            {
                var s = c.layout.forestBridgeCenter + end * half;
                for (var x = -width + 1f; x < width - 1f; x += DetailKit.Range(c.random, 1.8f, 3f))
                {
                    if (Mathf.Abs(x) < 3.2f)
                        continue;
                    for (var y = -bed - depth + 0.5f; y < -bed - 0.3f; y += DetailKit.Range(c.random, 1.6f, 2.6f))
                    {
                        var p = ravine.TransformPoint(new Vector3(x, y, end * (half - DetailKit.Range(c.random, 0.1f, 0.6f))));
                        var size = DetailKit.Range(c.random, 1f, 1.9f);
                        var cell = c.forest.At(s, x, p);
                        cell.high.Blob(DetailMat.Rock, p, Quaternion.Euler(DetailKit.Range(c.random, -20f, 20f), DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, -20f, 20f)),
                            new Vector3(size, size * 0.8f, size * 0.7f), c.random.Next(), 0.32f, 4, 7);
                    }

                    if (DetailKit.Chance(c.random, 0.5f))
                    {
                        var lip = ravine.TransformPoint(new Vector3(x, -bed - 0.05f, end * (half + 0.8f)));
                        TreeKit.Grass(c.forest.At(s, x, lip).small, c.random, lip, DetailKit.Range(c.random, 0.4f, 0.9f), TreeKit.GrassTint(c.random));
                    }
                }
            }

            for (var i = 0; i < 90; i++)
            {
                var x = DetailKit.Range(c.random, -width + 2f, width - 2f);
                var z = DetailKit.Range(c.random, -half + 1f, half - 1f);
                var p = ravine.TransformPoint(new Vector3(x, -bed - depth, z));
                var size = Mathf.Lerp(0.3f, 1.6f, Mathf.Pow((float)c.random.NextDouble(), 2f));
                c.forest.At(c.layout.forestBridgeCenter + z, x, p).high.Blob(DetailMat.Rock, p, Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f),
                    new Vector3(size, size * 0.6f, size * 0.9f), c.random.Next(), 0.28f, 4, 7);
            }

            for (var i = 0; i < 160; i++)
            {
                var x = DetailKit.Range(c.random, -width + 2f, width - 2f);
                var z = DetailKit.Range(c.random, -half + 1f, half - 1f);
                var p = ravine.TransformPoint(new Vector3(x, -bed - depth, z));
                TreeKit.Grass(c.forest.At(c.layout.forestBridgeCenter + z, x, p).small, c.random, p, DetailKit.Range(c.random, 0.3f, 0.7f), TreeKit.GrassTint(c.random));
            }

            var stream = new DetailMesh(ravine.position);
            for (var z = -half + 0.5f; z < half - 0.5f; z += 3f)
                stream.Box(DetailMat.Puddle, ravine.TransformPoint(new Vector3(Mathf.Sin(z * 0.2f) * 6f, -bed - depth + 0.03f, z)), ravine.rotation * Quaternion.Euler(0f, Mathf.Cos(z * 0.2f) * 20f, 0f),
                    new Vector3(2.2f, 0.02f, 3.4f));
            var water = DetailKit.Emit(root, "RavineStream", stream, false);
            GrayboxKit.MarkStatic(water);

            var bridge = c.graybox.Find("Bridge");
            if (bridge == null)
                return;
            var rails = new DetailMesh(bridge.position);
            var deckTop = -bed + 0.02f;
            foreach (var side in new[] { -1f, 1f })
            {
                for (var z = -half - 2f; z <= half + 2f; z += 2.5f)
                    rails.Cylinder(DetailMat.Rust, bridge.TransformPoint(new Vector3(side * 2.12f, deckTop, z)), bridge.TransformPoint(new Vector3(side * 2.12f, deckTop + 1.05f, z)), 0.025f, 0.025f, 6);
                rails.Cylinder(DetailMat.Rust, bridge.TransformPoint(new Vector3(side * 2.12f, deckTop + 1.05f, -half - 2f)), bridge.TransformPoint(new Vector3(side * 2.12f, deckTop + 1.05f, half + 2f)), 0.03f, 0.03f, 8);
                rails.Cylinder(DetailMat.Rust, bridge.TransformPoint(new Vector3(side * 2.12f, deckTop + 0.55f, -half - 2f)), bridge.TransformPoint(new Vector3(side * 2.12f, deckTop + 0.55f, half + 2f)), 0.02f, 0.02f, 6);
                for (var z = -half - 1.5f; z < half + 2f; z += 0.6f)
                    rails.Box(DetailMat.DeadWood, bridge.TransformPoint(new Vector3(side * 1.75f, deckTop + 0.02f, z)), bridge.rotation, new Vector3(0.7f, 0.04f, 0.5f));
            }

            GrayboxKit.MarkStatic(DetailKit.Emit(root, "BridgeRails", rails, true));
        }

        private static void BuildSwampMist(Context c, Transform root)
        {
            foreach (var (lift, name) in new[] { (0.45f, "SwampMist_Low"), (1.25f, "SwampMist_High") })
                DetailFog.Build(root, (s, l) => Surface(c, s, l), SwampStart - 4f, SwampEnd + 4f, SwampHalfWidth - 4f,
                    s => SwampMask(s), 40f, 5f, 7f, lift, name);
        }

        private static void BuildHutDressing(Context c, Transform root)
        {
            ForestSpots.HutFrame(c.layout, out var origin, out var rotation);
            Vector3 P(float x, float y, float z) => origin + rotation * new Vector3(x, y, z);
            var cell = c.forest.At(HutS, HutLateral, origin);
            var mesh = cell.small;
            const float hx = HutHalfWidth;
            const float hz = HutHalfLength;

            foreach (var z in new[] { -0.5f, 0.5f })
                mesh.Box(DetailMat.DeadWood, P(-hx - 0.02f, 1.15f, z), rotation, new Vector3(0.06f, 2.05f, 0.1f));
            mesh.Box(DetailMat.DeadWood, P(-hx - 0.02f, 2.18f, 0f), rotation, new Vector3(0.06f, 0.1f, 1.15f));
            mesh.Box(DetailMat.Wood, P(-hx - 0.35f, 1.05f, -0.35f), rotation * Quaternion.Euler(0f, -70f, 0f), new Vector3(0.05f, 1.95f, 0.95f));
            foreach (var z in new[] { -0.55f, 0.55f })
                mesh.Box(DetailMat.DeadWood, P(hx + 0.02f, 1.4f, z), rotation, new Vector3(0.06f, 0.9f, 0.08f));
            foreach (var y in new[] { 0.98f, 1.82f })
                mesh.Box(DetailMat.DeadWood, P(hx + 0.02f, y, 0f), rotation, new Vector3(0.06f, 0.08f, 1.2f));
            mesh.Box(DetailMat.DeadWood, P(hx + 0.03f, 1.4f, 0f), rotation, new Vector3(0.03f, 0.8f, 0.04f));

            for (var y = 0.35f; y < 2.5f; y += 0.28f)
            {
                if (y > 2.15f)
                    mesh.Cylinder(DetailMat.Bark, P(-hx - 0.05f, y, -hz - 0.1f), P(-hx - 0.05f, y, hz + 0.1f), 0.14f, 0.13f, 6, false);
                else
                {
                    mesh.Cylinder(DetailMat.Bark, P(-hx - 0.05f, y, -hz - 0.1f), P(-hx - 0.05f, y, -0.5f), 0.14f, 0.13f, 6, false);
                    mesh.Cylinder(DetailMat.Bark, P(-hx - 0.05f, y, 0.5f), P(-hx - 0.05f, y, hz + 0.1f), 0.14f, 0.13f, 6, false);
                }

                mesh.Cylinder(DetailMat.Bark, P(-hx - 0.1f, y + 0.14f, -hz - 0.05f), P(hx + 0.1f, y + 0.14f, -hz - 0.05f), 0.14f, 0.13f, 6, false);
                mesh.Cylinder(DetailMat.Bark, P(-hx - 0.1f, y + 0.14f, hz + 0.05f), P(hx + 0.1f, y + 0.14f, hz + 0.05f), 0.14f, 0.13f, 6, false);
                if (y < 1f || y > 1.8f)
                    mesh.Cylinder(DetailMat.Bark, P(hx + 0.05f, y, -hz - 0.1f), P(hx + 0.05f, y, hz + 0.1f), 0.14f, 0.13f, 6, false);
                else
                {
                    mesh.Cylinder(DetailMat.Bark, P(hx + 0.05f, y, -hz - 0.1f), P(hx + 0.05f, y, -0.5f), 0.14f, 0.13f, 6, false);
                    mesh.Cylinder(DetailMat.Bark, P(hx + 0.05f, y, 0.5f), P(hx + 0.05f, y, hz + 0.1f), 0.14f, 0.13f, 6, false);
                }
            }

            foreach (var side in new[] { -1f, 1f })
            {
                var tilt = rotation * Quaternion.Euler(0f, 0f, -side * 25f);
                for (var z = -hz - 0.3f; z < hz + 0.35f; z += 0.22f)
                    mesh.Box(DetailMat.DeadWood, P(side * 1.18f, 3.06f, z), tilt, new Vector3(2.8f, 0.03f, 0.24f));
            }

            mesh.Box(DetailMat.Equipment, P(1.3f, 0.95f, -1.4f), rotation, new Vector3(0.22f, 0.15f, 0.28f));
            mesh.Box(DetailMat.Cable, P(1.3f, 1.06f, -1.42f), rotation, new Vector3(0.05f, 0.05f, 0.22f));
            mesh.Box(DetailMat.Equipment, P(hx - 0.25f, 1.55f, -1.3f), rotation, new Vector3(0.12f, 0.3f, 0.22f));
            mesh.Blob(DetailMat.Fabric, P(-0.7f, 0.68f, 1.55f), rotation, new Vector3(0.9f, 0.08f, 0.35f), c.random.Next(), 0.3f, 3, 8);
            for (var i = 0; i < 4; i++)
                mesh.Cylinder(DetailMat.Bark, P(hx + 0.6f + (i % 2) * 0.05f, 0.12f + i * 0.2f, -1.5f), P(hx + 0.6f + (i % 2) * 0.05f, 0.12f + i * 0.2f, 1.1f), 0.1f, 0.1f, 6);

            var pole = c.poleS.Count > 0 ? c.poleS[0] : 0f;
            foreach (var p in c.poleS)
            {
                if (Mathf.Abs(p - HutS) < Mathf.Abs(pole - HutS))
                    pole = p;
            }

            var polePose = c.layout.Evaluate(c.segment, pole);
            var poleTop = Ground(c, pole, PoleLateral) + Vector3.up * (PoleHeight - 0.7f) + polePose.Right * 0.7f;
            c.small.At(HutS, origin).Tube(DetailMat.Cable, DetailKit.Catenary(P(-hx + 0.3f, 3.1f, -hz + 0.2f), poleTop, 1.1f, 14), 0.01f, 3);

            var lamp = P(-hx - 0.25f, 2.05f, 0.75f);
            mesh.Box(DetailMat.Rust, lamp + Vector3.up * 0.15f, rotation, new Vector3(0.3f, 0.03f, 0.03f));
            mesh.Box(DetailMat.Cable, lamp, rotation, new Vector3(0.12f, 0.2f, 0.12f));
            mesh.Box(DetailMat.LampGlow, lamp, rotation, new Vector3(0.07f, 0.12f, 0.07f));
            var lights = GrayboxKit.Group(root, "Lights").transform;
            GrayboxKit.PointLight(lights, "HutLamp", lamp - rotation * Vector3.right * 0.1f, 6f, 0.9f, new Color(1f, 0.72f, 0.45f));
            GrayboxKit.PointLight(lights, "HutInside", P(0.6f, 1.9f, -0.6f), 3.5f, 0.5f, new Color(1f, 0.75f, 0.5f));

            for (var i = 0; i < 8; i++)
            {
                var a = DetailKit.Range(c.random, 0f, Mathf.PI * 2f);
                var r = DetailKit.Range(c.random, 3.2f, 4.5f);
                var g = ForestGraybox.GroundPoint(c.layout, HutS + Mathf.Cos(a) * r, HutLateral + Mathf.Sin(a) * r);
                if (Mathf.Abs(HutLateral + Mathf.Sin(a) * r) < MinTrackDistance)
                    continue;
                TreeKit.Bush(cell.small, c.random, g, DetailKit.Range(c.random, 0.4f, 0.8f));
            }
        }

        private static void BuildBranchOvergrowth(Context c)
        {
            var branch = Branch(c.layout);
            for (var d = 45f; d < branch.length - 2f; d += DetailKit.Range(c.random, 4f, 8f))
            {
                var pose = c.layout.Evaluate(branch, d);
                var offset = DetailKit.Range(c.random, -1.4f, 1.4f);
                var p = pose.position + pose.Right * offset;
                var lateral = MainLateral(c.layout, p, out var s);
                var ground = new Vector3(p.x, pose.position.y - GrayboxTrack.BedDepth, p.z);
                var cell = c.forest.At(s, lateral, ground);
                var age = Mathf.InverseLerp(45f, branch.length, d);
                if (DetailKit.Chance(c.random, 0.35f + age * 0.4f))
                {
                    var rotation = Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f);
                    TreeKit.Pine(cell, ground, rotation, DetailKit.Range(c.random, 1.5f, 3.5f + age * 3f), 0.06f, DetailKit.Range(c.random, 0.5f, 1f), 2,
                        DetailKit.Chance(c.random, 0.35f) ? DetailMat.DeadWood : DetailMat.Foliage);
                    Solid(c, lateral, ground, 0.14f, 2f);
                }
                else
                    TreeKit.Bush(cell.small, c.random, ground, DetailKit.Range(c.random, 0.4f, 0.9f));
            }

            var fall = Mathf.Min(95f, branch.length * 0.6f);
            var fallPose = c.layout.Evaluate(branch, fall);
            var lean = Quaternion.Euler(0f, 70f, 0f) * fallPose.FlatForward;
            var root = fallPose.position + fallPose.Right * -4.5f;
            root.y -= GrayboxTrack.BedDepth;
            var top = root + lean * 11f + Vector3.up * 0.6f;
            var fallLateral = MainLateral(c.layout, root, out var fallS);
            c.forest.At(fallS, fallLateral, root).high.Cylinder(DetailMat.DeadWood, root + Vector3.up * 0.3f, top, 0.32f, 0.12f, 7);
            for (var k = 0; k < 5; k++)
            {
                var from = Vector3.Lerp(root, top, DetailKit.Range(c.random, 0.3f, 0.95f)) + Vector3.up * 0.3f;
                var dir = (Quaternion.Euler(0f, DetailKit.Range(c.random, 0f, 360f), 0f) * Vector3.forward + Vector3.up * 0.6f).normalized;
                c.forest.At(fallS, fallLateral, root).high.Cylinder(DetailMat.DeadWood, from, from + dir * DetailKit.Range(c.random, 0.8f, 1.8f), 0.05f, 0.015f, 4, false);
            }

            var forkPose = c.layout.Evaluate(c.segment, ForkS + 14f);
            var signal = Ground(c, ForkS + 14f, 4.6f);
            var mesh = c.casters.At(ForkS, signal);
            var rot = forkPose.FlatRotation * Quaternion.Euler(0f, 0f, -6f);
            mesh.Cylinder(DetailMat.Rust, signal - Vector3.up * 0.3f, signal + rot * Vector3.up * 4.2f, 0.08f, 0.06f, 7);
            mesh.Box(DetailMat.DarkPaint, signal + rot * new Vector3(0.45f, 3.9f, -0.08f), rot * Quaternion.Euler(0f, 0f, -38f), new Vector3(1.1f, 0.2f, 0.04f));
            mesh.Box(DetailMat.Rust, signal + rot * new Vector3(0f, 3.9f, -0.12f), rot, new Vector3(0.22f, 0.22f, 0.06f));
            Solid(c, 4.6f, signal, 0.12f, 4f);
        }

        private static void BuildBoothDressing(Context c)
        {
            var pose = c.layout.Evaluate(c.segment, BoothS);
            var origin = ForestGraybox.GroundPoint(c.layout, BoothS, BoothLateral);
            var rotation = pose.FlatRotation;
            Vector3 P(float x, float y, float z) => origin + rotation * new Vector3(x, y, z);
            var mesh = c.forest.At(BoothS, BoothLateral, origin).small;
            const float h = BoothHalf;

            foreach (var z in new[] { -1.05f, 1.05f })
                mesh.Box(DetailMat.DeadWood, P(h + 0.02f, 1.5f, z), rotation, new Vector3(0.05f, 0.95f, 0.08f));
            foreach (var y in new[] { 1.05f, 1.95f })
                mesh.Box(DetailMat.DeadWood, P(h + 0.02f, y, 0f), rotation, new Vector3(0.05f, 0.07f, 2.2f));
            var lamp = P(h + 0.45f, 2.2f, 0.7f);
            mesh.Box(DetailMat.Rust, lamp, rotation, new Vector3(0.18f, 0.25f, 0.18f));
            mesh.Box(DetailMat.Rust, lamp + Vector3.up * 0.15f, rotation, new Vector3(0.22f, 0.04f, 0.22f));
            mesh.Box(DetailMat.Rust, P(-0.3f, 0.55f, -h - 0.45f), rotation, new Vector3(0.3f, 0.35f, 0.3f));
            mesh.Box(DetailMat.Wood, P(-h - 0.35f, 0.42f, 0f), rotation, new Vector3(0.35f, 0.06f, 1.6f));
            foreach (var z in new[] { -0.7f, 0.7f })
                mesh.Box(DetailMat.Wood, P(-h - 0.35f, 0.2f, z), rotation, new Vector3(0.3f, 0.4f, 0.06f));
            mesh.Box(DetailMat.Paper, P(h + 0.01f, 2.35f, -0.6f), rotation, new Vector3(0.01f, 0.25f, 0.45f));
            for (var i = 0; i < 5; i++)
            {
                var g = ForestGraybox.GroundPoint(c.layout, BoothS + DetailKit.Range(c.random, -3f, 3f), BoothLateral - DetailKit.Range(c.random, 1.8f, 3.5f));
                TreeKit.Bush(mesh, c.random, g, DetailKit.Range(c.random, 0.4f, 0.8f));
            }
        }

        private static void BuildVista(Context c)
        {
            var count = Mathf.RoundToInt(30 * c.density);
            for (int i = 0, placed = 0; i < count * 20 && placed < count; i++)
            {
                var s = DetailKit.Range(c.random, VistaStart + 4f, c.segment.length - 28f);
                var lateral = -DetailKit.Range(c.random, VistaInner + 1f, VistaOuter - 2f);
                var ground = Ground(c, s, lateral);
                if (c.markers.Blocked(ground, 1f) || c.solids.Blocked(ground, 0.8f))
                    continue;
                var cell = c.forest.At(s, lateral, ground);
                var roll = c.random.NextDouble();
                if (roll < 0.35)
                {
                    var radius = DetailKit.Range(c.random, 0.2f, 0.42f);
                    cell.small.Cylinder(DetailMat.DeadWood, ground - Vector3.up * 0.2f, ground + Vector3.up * DetailKit.Range(c.random, 0.2f, 0.6f), radius, radius * 0.92f, 7);
                    c.solids.Add(ground, radius + 0.3f);
                    Solid(c, lateral, ground, radius, 0.8f);
                }
                else if (roll < 0.8)
                    TreeKit.DeadShrub(cell.small, c.random, ground, DetailKit.Range(c.random, 0.4f, 0.9f));
                else
                    TreeKit.Bush(cell.small, c.random, ground, DetailKit.Range(c.random, 0.3f, 0.6f));
                placed++;
            }

            var view = ForestSpots.MastViewPosition(c.layout);
            var dir = ForestSpots.DistantBeaconDirection(c.layout);
            var side = Vector3.Cross(Vector3.up, dir);
            var logCenter = view - dir * 1.6f + side * 0.6f;
            var a = logCenter - side * 1.6f + Vector3.up * 0.22f;
            var b = logCenter + side * 1.6f + Vector3.up * 0.18f;
            var lateralLog = MainLateral(c.layout, logCenter, out var logS);
            c.forest.At(logS, lateralLog, logCenter).high.Cylinder(DetailMat.DeadWood, a, b, 0.24f, 0.2f, 7);
            SolidBox(c, lateralLog, (a + b) * 0.5f, Quaternion.LookRotation(b - a), new Vector3(0.45f, 0.45f, 3.2f));
        }
    }
}
