using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.Detail
{
    internal static partial class ForestDetail
    {
        private const string BehindName = "Behind";
        private const string FogName = "GroundFog";

        public static bool RefreshBehind(Scene scene, LevelLayout layout, GrayboxDetailSettings settings)
        {
            var root = DetailKit.FindGraybox(scene, RootName);
            if (root == null)
            {
                Debug.LogError("[Detail] Forest: нет Forest_Detail.");
                return false;
            }

            ForestFeatures.Refresh(layout);
            BuildBehind(scene, root, layout, settings);
            BuildGroundFog(new Context { layout = layout, segment = layout.forest }, root);
            return true;
        }

        private static void BuildBehind(Scene scene, Transform root, LevelLayout layout, GrayboxDetailSettings settings)
        {
            var old = root.Find(BehindName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);

            var group = GrayboxKit.Group(root, BehindName).transform;
            var c = new Context
            {
                layout = layout,
                segment = layout.forest,
                random = new System.Random(settings.seed + 7919),
                markers = DetailKit.MarkerKeepout(scene, 3f),
                solids = new Keepout(),
                casters = new ChunkedMeshes(ChunkLength),
                small = new ChunkedMeshes(ChunkLength),
                forest = new LodCells(CellLength),
                far = new LodCells(CellLength),
                graybox = DetailKit.FindGraybox(scene, ForestGraybox.RootName),
                colliders = GrayboxKit.Group(group, "Colliders").transform,
                density = settings.density
            };

            var start = -ForestGraybox.GroundBehind;
            var edge = -layout.forestGroundBehindStart;
            BuildBehindPoles(c, settings.seed);
            BuildOverhang(c, -ForestGraybox.TrackBehind, edge);
            BuildBehindWall(c, start + 1f, -ForestGraybox.TrackBehind - 5f);
            var scale = (edge - start - 4f) / (c.segment.length - edge - 4f);
            BuildForest(c, start + 2f, edge - 2f, scale);
            BuildGroundClutter(c, start + 2f, edge - 2f, scale);

            var statics = GrayboxKit.Group(group, "Props").transform;
            c.casters.Emit(statics, "Large", true);
            c.small.Emit(statics, "Small", false);
            GrayboxKit.MarkStatic(statics.gameObject);
            var stats = c.forest.Emit(group, "Forest", 0.4f, 0.17f);
            var far = c.far.Emit(group, "ForestFar", 0.12f, 0.12f, true);
            GrayboxKit.MarkStatic(c.colliders.gameObject);
            Debug.Log($"[Detail] Лес за стартом: ячеек {stats.cells}, треугольников LOD0 {stats.lod0Triangles:N0}; импостеры: ячеек {far.cells}; коллайдеров {c.colliderCount}.");
        }

        private static void BuildGroundFog(Context c, Transform root)
        {
            var old = root.Find(FogName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);

            var end = c.segment.length;
            var from = -ForestGraybox.GroundBehind;
            DetailFog.Build(root, (s, l) => Surface(c, s, l), from, end - 4f, c.layout.forestGroundHalfWidth - 2f,
                s => Mathf.Clamp01((s - from) / 15f) * Mathf.Clamp01((end - 10f - s) / 30f), name: FogName);
        }

        private static void BuildBehindWall(Context c, float from, float to)
        {
            var maxLateral = c.layout.forestGroundHalfWidth - 2f;
            var count = Mathf.RoundToInt(maxLateral * 2f * (to - from) / 18f * Mathf.Max(0.5f, c.density));
            for (var i = 0; i < count; i++)
            {
                var s = DetailKit.Range(c.random, from, to);
                var lateral = DetailKit.Range(c.random, -maxLateral, maxLateral);
                var ground = Ground(c, s, lateral);
                if (DetailKit.Chance(c.random, 0.75f))
                    TreeKit.PineImpostor(c.far.At(s, lateral, ground).small, c.random, ground, DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, 12f, 22f),
                        DetailKit.Range(c.random, 1.8f, 3f));
                else
                    TreeKit.DeadImpostor(c.far.At(s, lateral, ground).small, c.random, ground, DetailKit.Range(c.random, 0f, 360f), DetailKit.Range(c.random, 8f, 15f),
                        DetailKit.Range(c.random, 1.2f, 2.4f));
            }
        }

        private static void BuildBehindPoles(Context c, int seed)
        {
            var layout = c.layout;
            var tops = new List<(float s, Vector3 basePoint, Quaternion rotation)>();
            const float anchor = 12f;
            var main = new System.Random(seed);
            var anchorLean = Quaternion.Euler(DetailKit.Range(main, -3f, 3f), 0f, DetailKit.Range(main, -3f, 3f));
            var anchorGround = Ground(c, anchor, PoleLateral);
            tops.Add((anchor, anchorGround - Vector3.up * 0.4f, layout.Evaluate(c.segment, anchor).FlatRotation * anchorLean));

            for (var s = anchor - PoleSpacing; s > -ForestGraybox.TrackBehind - 10f; s -= PoleSpacing)
            {
                var pose = layout.Evaluate(c.segment, s);
                var ground = Ground(c, s, PoleLateral);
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
                var a = tops[i + 1];
                var b = tops[i];
                foreach (var x in InsulatorX)
                {
                    var pa = a.basePoint + a.rotation * new Vector3(x, PoleHeight - 0.29f, 0f);
                    var pb = b.basePoint + b.rotation * new Vector3(x, PoleHeight - 0.29f, 0f);
                    var span = Vector3.Distance(pa, pb);
                    var mesh = c.small.At(a.s, a.basePoint);
                    var sag = 0.5f + span * 0.012f + DetailKit.Range(c.random, 0f, 0.35f);
                    mesh.Tube(DetailMat.Cable, DetailKit.Catenary(pa, pb, sag, 14), 0.012f, 3);
                }
            }
        }
    }
}
