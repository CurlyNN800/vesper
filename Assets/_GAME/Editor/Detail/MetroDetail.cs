using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Atmosphere;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.Detail
{
    internal static class MetroDetail
    {
        public const string RootName = "Metro_Detail";

        private const string Title = "Detail: Metro";
        private const float ChunkLength = 50f;
        private const float Wall = MetroGraybox.InnerHalfWidth;
        private const float Floor = -GrayboxTrack.BedDepth;
        private const float BracketStep = 5f;
        private const float PipeBracketStep = 4f;
        private const float CableY = 3.9f;
        private const float LampY = 3.6f;
        private const float PlatformTop = 0.9f;
        private const float HallRight = 150f;
        private const float HallTop = 6f;

        private static readonly Color LampColor = new Color(1f, 0.74f, 0.45f);

        private struct Opening
        {
            public float from;
            public float to;
            public int side;
        }

        private class Context
        {
            public LevelLayout layout;
            public LevelLayout.TrackSegment segment;
            public GrayboxDetailSettings settings;
            public System.Random random;
            public Keepout keepout;
            public ChunkedMeshes casters;
            public ChunkedMeshes small;
            public List<Opening> openings;
            public Transform root;
        }

        public static void Build(Scene scene, LevelLayout layout, GrayboxDetailSettings settings)
        {
            var root = GrayboxKit.BeginRoot(scene, RootName);
            var c = new Context
            {
                layout = layout,
                segment = layout.metro,
                settings = settings,
                random = new System.Random(settings.seed + 1),
                keepout = DetailKit.MarkerKeepout(scene, 1.5f),
                casters = new ChunkedMeshes(ChunkLength),
                small = new ChunkedMeshes(ChunkLength),
                openings = Openings(layout),
                root = root.transform
            };

            GrayboxKit.Progress(Title, "Cables & pipes", 0.15f);
            BuildCables(c);
            BuildPipes(c);
            GrayboxKit.Progress(Title, "Station", 0.4f);
            BuildStation(c);
            GrayboxKit.Progress(Title, "Debris", 0.6f);
            BuildDebris(c);
            GrayboxKit.Progress(Title, "Meshes", 0.75f);
            var statics = GrayboxKit.Group(root.transform, "Static").transform;
            c.casters.Emit(statics, "Large", true);
            c.small.Emit(statics, "Small", false);
            GrayboxKit.MarkStatic(statics.gameObject);

            GrayboxKit.Progress(Title, "Lamps", 0.85f);
            BuildLamps(c);

            GrayboxKit.EndRoot(scene, root);
        }

        private static List<Opening> Openings(LevelLayout layout)
        {
            var list = new List<Opening>();
            var module = layout.metroModuleLength;
            for (var k = 0; k < 6; k++)
            {
                var s = layout.metroAmbushStart + module + k * module * 2f;
                if (s + module > layout.MetroAmbushEnd + 0.01f)
                    break;
                var start = Mathf.Round(s / module) * module;
                var mid = start + module * 0.5f;
                list.Add(new Opening { from = mid - 2.2f, to = mid + 2.2f, side = k % 2 == 0 ? -1 : 1 });
            }

            list.Add(new Opening { from = layout.metroDarkHourStop - 2.7f, to = layout.metroDarkHourStop + 2.7f, side = 1 });
            var alias = layout.metroDarkHourStop + layout.metroLoopLength;
            if (layout.InMetroLoopZone(layout.metroDarkHourStop) && alias > layout.metroLoopStart && alias < layout.MetroLoopEnd)
                list.Add(new Opening { from = alias - 2.7f, to = alias + 2.7f, side = 1 });
            return list;
        }

        private static bool InOpening(Context c, float s, int side)
        {
            foreach (var o in c.openings)
            {
                if (o.side == side && s > o.from && s < o.to)
                    return true;
            }

            return false;
        }

        private static bool InStation(Context c, float s) => s > c.layout.metroStationStart - 0.5f && s < c.layout.MetroStationEnd + 0.5f;

        // Вся зона повтора петли (модуль + полосы до и после) собирается одинаково: без случайного мусора, лампы — «петлевые».
        private static bool InLoop(Context c, float s) => c.layout.InMetroLoopZone(s);

        private static Vector3 P(Context c, float s, float x, float y)
        {
            var pose = c.layout.Evaluate(c.segment, s);
            return pose.position + pose.Right * x + Vector3.up * y;
        }

        private static IEnumerable<Vector2> Runs(Context c, int side, bool skipStation, float step)
        {
            var end = c.segment.length - 0.5f;
            for (var chunk = 0f; chunk < end; chunk += ChunkLength)
            {
                var chunkEnd = Mathf.Min(chunk + ChunkLength, end);
                float? start = null;
                var previous = chunk;
                for (var s = chunk;; s = Mathf.Min(s + step, chunkEnd))
                {
                    var blocked = InOpening(c, s, side) || (skipStation && InStation(c, s));
                    var last = s >= chunkEnd;
                    if (!blocked && !start.HasValue)
                        start = s;

                    if (start.HasValue && (blocked || last))
                    {
                        var stop = blocked ? previous : s;
                        if (stop - start.Value >= step)
                            yield return new Vector2(start.Value, stop);
                        start = null;
                    }

                    previous = s;
                    if (last)
                        break;
                }
            }
        }

        private static void BuildCables(Context c)
        {
            var offsets = new[] { new Vector2(0.1f, 0f), new Vector2(0.14f, -0.12f), new Vector2(0.1f, -0.24f) };
            foreach (var run in Runs(c, -1, false, 0.5f))
            {
                var mesh = c.small.At(run.x, P(c, run.x, -Wall, CableY));
                for (var k = 0; k < offsets.Length; k++)
                {
                    var points = new List<Vector3>();
                    var sag = 0.1f + k * 0.03f;
                    for (var s = run.x; s <= run.y + 0.001f; s += 0.5f)
                    {
                        var t = Mathf.Repeat(s, BracketStep) / BracketStep;
                        points.Add(P(c, s, -Wall + offsets[k].x, CableY + offsets[k].y - sag * 4f * t * (1f - t)));
                    }

                    mesh.Tube(DetailMat.Cable, points, 0.022f + k * 0.006f, 4);
                }

                for (var s = Mathf.Ceil(run.x / BracketStep) * BracketStep; s < run.y; s += BracketStep)
                {
                    var pose = c.layout.Evaluate(c.segment, s);
                    mesh.Box(DetailMat.Metal, P(c, s, -Wall + 0.08f, CableY - 0.1f), pose.FlatRotation, new Vector3(0.16f, 0.4f, 0.04f));
                }
            }
        }

        private static void BuildPipes(Context c)
        {
            foreach (var run in Runs(c, 1, true, 2f))
            {
                var mesh = c.casters.At(run.x, P(c, run.x, Wall, 1.3f));
                foreach (var pipe in new[] { new Vector2(1.3f, 0.1f), new Vector2(1.75f, 0.06f) })
                {
                    var points = new List<Vector3>();
                    for (var s = run.x; s <= run.y + 0.001f; s += 2f)
                        points.Add(P(c, s, Wall - 0.14f - pipe.y, pipe.x));
                    mesh.Tube(DetailMat.Rust, points, pipe.y, 8, 0.5f);
                }

                for (var s = Mathf.Ceil(run.x / PipeBracketStep) * PipeBracketStep; s < run.y; s += PipeBracketStep)
                {
                    var pose = c.layout.Evaluate(c.segment, s);
                    mesh.Box(DetailMat.Metal, P(c, s, Wall - 0.13f, 1.52f), pose.FlatRotation, new Vector3(0.26f, 0.7f, 0.05f));
                }
            }
        }

        private static void BuildLamps(Context c)
        {
            var group = GrayboxKit.Group(c.root, "Lamps").transform;
            var housings = new DetailMesh(P(c, 0f, Wall, LampY));
            var spacing = c.settings.lampSpacing;
            var index = 0;
            var lights = 0;
            for (var s = spacing * 0.5f; s < c.segment.length - 2f; s += spacing, index++)
            {
                if (InStation(c, s) || InOpening(c, s, 1) || InOpening(c, s + 0.4f, 1) || InOpening(c, s - 0.4f, 1))
                    continue;

                var pose = c.layout.Evaluate(c.segment, s);
                var rotation = pose.Rotation;
                housings.Box(DetailMat.DarkPaint, P(c, s, Wall - 0.13f, LampY), rotation, new Vector3(0.26f, 0.24f, 0.55f));
                housings.Box(DetailMat.Metal, P(c, s, Wall - 0.13f, LampY + 0.2f), rotation, new Vector3(0.1f, 0.2f, 0.06f));

                var loop = InLoop(c, s);
                var dead = !loop && DetailMesh.Hash(c.settings.seed, index, 3) < 0.12f;
                if (dead)
                    continue;

                var ratio = c.settings.lampLightRatio;
                var hasLight = loop || Mathf.FloorToInt((index + 1) * ratio) > Mathf.FloorToInt(index * ratio);
                var flicker = !loop && DetailMesh.Hash(c.settings.seed, index, 5) < c.settings.flickerChance;
                var glowCenter = P(c, s, Wall - 0.27f, LampY - 0.02f);

                Light light = null;
                if (hasLight)
                {
                    // Лампы петли ярче и бьют дальше: под ними должно быть видно, что предметы поменялись.
                    var boost = loop ? 1.75f : 1f;
                    light = GrayboxKit.PointLight(group, $"Lamp_{index:00}_Light", P(c, s, Wall - 0.6f, LampY - 0.3f),
                        c.settings.lampRange * (loop ? 1.4f : 1f), c.settings.lampIntensity * boost, LampColor);
                    light.shadows = LightShadows.None;
                    light.renderMode = LightRenderMode.Auto;
                    lights++;
                }

                if (flicker || loop)
                {
                    var glow = new DetailMesh(glowCenter);
                    glow.Box(DetailMat.LampGlow, glowCenter, rotation, new Vector3(0.03f, 0.13f, 0.42f));
                    var go = DetailKit.Emit(group, $"{(loop ? "LoopLamp" : "Lamp")}_{index:00}_Glow", glow, false);
                    if (loop)
                    {
                        light.name = $"LoopLamp_{index:00}_Light";
                        light.transform.SetParent(go.transform, true);
                    }
                    else
                    {
                        var flick = go.AddComponent<LampFlicker>();
                        flick.Setup(light, go.GetComponent<MeshRenderer>(), DetailMaterials.LampGlowColor, c.settings.seed + index);
                    }
                }
                else
                {
                    housings.Box(DetailMat.LampGlow, glowCenter, rotation, new Vector3(0.03f, 0.13f, 0.42f));
                }
            }

            var housingsGo = DetailKit.Emit(group, "Lamp_Housings", housings, false);
            GrayboxKit.MarkStatic(housingsGo);
            Debug.Log($"[Detail] Метро: ламп {index}, с источником света {lights}.");
        }

        private static void BuildDebris(Context c)
        {
            var length = c.segment.length;
            for (var s = 2f; s < length - 2f; s += DetailKit.Range(c.random, 1.5f, 4f) / Mathf.Max(0.2f, c.settings.density))
            {
                if (InLoop(c, s))
                    continue;

                var side = c.random.NextDouble() < 0.5 ? -1 : 1;
                if (InStation(c, s) && side > 0)
                    continue;

                var x = side * DetailKit.Range(c.random, 1.55f, 2.3f);
                var position = P(c, s, x, Floor);
                if (c.keepout.Blocked(position, 0.4f))
                    continue;

                Clutter(c, c.small.At(s, position), position, c.layout.Evaluate(c.segment, s).yaw);
            }

            for (var s = 6f; s < length - 4f; s += DetailKit.Range(c.random, 8f, 18f))
            {
                if (InLoop(c, s))
                    continue;
                var side = c.random.NextDouble() < 0.5 ? -1 : 1;
                if (InStation(c, s) && side > 0)
                    continue;
                var x = side * DetailKit.Range(c.random, 1.45f, 1.9f);
                var position = P(c, s, x, Floor + 0.004f);
                var yaw = c.layout.Evaluate(c.segment, s).yaw;
                c.small.At(s, position).Disc(DetailMat.Puddle, position, DetailKit.Range(c.random, 0.25f, 0.45f),
                    DetailKit.Range(c.random, 0.6f, 1.6f), yaw, c.random.Next());
            }
        }

        private static void Clutter(Context c, DetailMesh mesh, Vector3 floor, float yaw)
        {
            var rotation = Quaternion.Euler(0f, yaw + DetailKit.Range(c.random, 0f, 360f), 0f);
            var roll = c.random.NextDouble();
            if (roll < 0.4)
            {
                var r = DetailKit.Range(c.random, 0.08f, 0.3f);
                mesh.Blob(DetailMat.Concrete, floor + Vector3.up * (r * 0.3f), rotation, new Vector3(r, r * 0.7f, r * 0.9f), c.random.Next(), 0.35f, 3, 6);
            }
            else if (roll < 0.6)
            {
                var l = DetailKit.Range(c.random, 0.7f, 1.8f);
                mesh.Box(DetailMat.Wood, floor + Vector3.up * 0.02f, rotation * Quaternion.Euler(0f, 0f, DetailKit.Range(c.random, -4f, 4f)), new Vector3(0.14f, 0.03f, l));
            }
            else if (roll < 0.8)
            {
                mesh.Box(DetailMat.Rust, floor + Vector3.up * 0.012f, rotation, new Vector3(DetailKit.Range(c.random, 0.3f, 0.7f), 0.012f, DetailKit.Range(c.random, 0.3f, 0.6f)));
            }
            else
            {
                mesh.Box(DetailMat.Paper, floor + Vector3.up * 0.003f, rotation, new Vector3(0.22f, 0.003f, 0.3f));
            }
        }

        private static void BuildStation(Context c)
        {
            var layout = c.layout;
            var pose = layout.Evaluate(c.segment, layout.metroStationStart);
            var length = layout.metroStationLength;
            var rotation = pose.FlatRotation;
            Vector3 S(float x, float y, float z) => pose.position + rotation * new Vector3(x, y, z);
            var mesh = c.casters.At(layout.metroStationStart + 1f, S(0f, 0f, 0f));
            var small = c.small.At(layout.metroStationStart + 1f, S(0f, 0f, 0f));

            mesh.Box(DetailMat.Tiles, S(-Wall + 0.015f, 2.55f, length * 0.5f), rotation, new Vector3(0.03f, 4.6f, length));
            mesh.Box(DetailMat.Tiles, S(HallRight - 0.015f, 3.35f, length * 0.5f), rotation, new Vector3(0.03f, 4.9f, length));
            mesh.Box(DetailMat.Tiles, S((Wall + HallRight) * 0.5f, 3.35f, 0.015f), rotation, new Vector3(HallRight - Wall, 4.9f, 0.03f));
            mesh.Box(DetailMat.Tiles, S((Wall + HallRight) * 0.5f, 3.35f, length - 0.015f), rotation, new Vector3(HallRight - Wall, 4.9f, 0.03f));
            mesh.Box(DetailMat.DarkPaint, S(-Wall + 0.04f, 0.15f, length * 0.5f), rotation, new Vector3(0.05f, 0.5f, length));
            mesh.Box(DetailMat.DarkPaint, S(HallRight - 0.04f, PlatformTop + 0.15f, length * 0.5f), rotation, new Vector3(0.05f, 0.3f, length));

            for (var z = 8f; z <= length - 8f; z += 9f)
            {
                mesh.Box(DetailMat.Tiles, S(5.6f, PlatformTop + 1.25f, z), rotation, new Vector3(0.7f, 2.5f, 0.7f));
                mesh.Box(DetailMat.DarkPaint, S(5.6f, PlatformTop + 2.55f, z), rotation, new Vector3(0.76f, 0.1f, 0.76f));
                foreach (var side in new[] { -1f, 1f })
                {
                    small.Box(DetailMat.DarkPaint, S(5.6f + side * 0.38f, PlatformTop + 2.9f, z), rotation, new Vector3(0.08f, 0.3f, 0.2f));
                    var lit = DetailMesh.Hash(c.settings.seed, Mathf.RoundToInt(z), side > 0 ? 1 : 2) > 0.35f;
                    if (lit)
                        small.Box(DetailMat.LampGlow, S(5.6f + side * 0.43f, PlatformTop + 2.9f, z), rotation, new Vector3(0.02f, 0.22f, 0.14f));
                }
            }

            for (var i = 0; i < 6; i++)
            {
                var bx = 6f + i * 9f;
                var bz = 20f + (i % 3) * 25f;
                var yaw = rotation * Quaternion.Euler(0f, i * 37f, 0f);
                for (var row = 0; row < 3; row++)
                for (var k = 0; k < 7; k++)
                {
                    var along = (k - 3f) * 0.55f + (row % 2) * 0.27f;
                    var p = S(bx, PlatformTop + 0.13f + row * 0.24f, bz) + yaw * new Vector3(along, 0f, 0f);
                    mesh.Blob(DetailMat.Fabric, p, yaw * Quaternion.Euler(0f, DetailKit.Range(c.random, -8f, 8f), 0f), new Vector3(0.3f, 0.14f, 0.24f), c.random.Next(), 0.12f, 3, 6, false);
                }

                DetailKit.Collider(GrayboxKit.Group(c.root, "Colliders").transform, "Sandbags", S(bx, PlatformTop + 0.4f, bz), yaw, new Vector3(4f, 0.8f, 0.5f));
            }

            var corpse = S(9f, PlatformTop, 42f);
            mesh.Blob(DetailMat.Fabric, corpse + Vector3.up * 0.15f, rotation * Quaternion.Euler(0f, 35f, 0f), new Vector3(0.25f, 0.15f, 0.8f), c.random.Next(), 0.25f, 4, 8);
            mesh.Blob(DetailMat.DarkPaint, corpse + rotation * Quaternion.Euler(0f, 35f, 0f) * new Vector3(0f, 0.12f, 0.95f), rotation, new Vector3(0.12f, 0.11f, 0.13f), c.random.Next(), 0.2f, 3, 6);
            mesh.Disc(DetailMat.Puddle, corpse + Vector3.up * 0.01f, 0.9f, 0.6f, 20f, c.random.Next());

            foreach (var (dx, dz, yawDog) in new[] { (14f, 30f, 60f), (22f, 62f, -110f) })
            {
                var dog = S(dx, PlatformTop, dz);
                var r = rotation * Quaternion.Euler(0f, yawDog, 0f);
                Vector3 D(float x, float y, float z) => dog + r * new Vector3(x, y, z);
                mesh.Cylinder(DetailMat.Paper, D(0f, 0.18f, -0.5f), D(0f, 0.2f, 0.45f), 0.03f, 0.03f, 5);
                for (var k = 0; k < 7; k++)
                {
                    var z = -0.1f + k * 0.07f;
                    mesh.Tube(DetailMat.Paper, new System.Collections.Generic.List<Vector3> { D(-0.02f, 0.2f, z), D(-0.17f, 0.12f, z), D(-0.2f, 0.02f, z + 0.02f) }, 0.012f, 3);
                    mesh.Tube(DetailMat.Paper, new System.Collections.Generic.List<Vector3> { D(0.02f, 0.2f, z), D(0.17f, 0.12f, z), D(0.2f, 0.02f, z + 0.02f) }, 0.012f, 3);
                }

                mesh.Blob(DetailMat.Paper, D(0f, 0.14f, 0.62f), r, new Vector3(0.1f, 0.09f, 0.17f), c.random.Next(), 0.2f, 3, 6);
                mesh.Cylinder(DetailMat.Paper, D(0.04f, 0.06f, 0.75f), D(0.04f, 0.03f, 0.88f), 0.02f, 0.015f, 4);
                foreach (var (lx, lz) in new[] { (-0.14f, -0.42f), (0.15f, -0.38f), (-0.16f, 0.32f), (0.13f, 0.36f) })
                    mesh.Cylinder(DetailMat.Paper, D(lx * 0.5f, 0.12f, lz), D(lx * 2.4f, 0.02f, lz + DetailKit.Range(c.random, -0.2f, 0.2f)), 0.018f, 0.014f, 4);
                mesh.Cylinder(DetailMat.Paper, D(0f, 0.17f, -0.52f), D(0.1f, 0.05f, -0.95f), 0.015f, 0.006f, 4);
            }

            StationSign(c, S(-Wall + 0.03f, 2.7f, length * 0.3f), rotation * Quaternion.Euler(0f, -90f, 0f), rotation, true);
            StationSign(c, S(-Wall + 0.03f, 2.7f, length * 0.7f), rotation * Quaternion.Euler(0f, -90f, 0f), rotation, true);
            StationSign(c, S(HallRight - 0.03f, 3.6f, length * 0.5f), rotation * Quaternion.Euler(0f, 90f, 0f), rotation, false);

            var colliders = GrayboxKit.Group(c.root, "Colliders").transform;
            Bench(mesh, colliders, S(8.45f, PlatformTop, 12f), rotation * Quaternion.Euler(0f, 90f, 0f));
            Bench(mesh, colliders, S(8.45f, PlatformTop, 58f), rotation * Quaternion.Euler(0f, 90f, 0f));
            Bench(mesh, colliders, S(8.45f, PlatformTop, 35f), rotation * Quaternion.Euler(0f, 90f, 0f));

            var keep = new Keepout();
            keep.Add(S(7.8f, 0f, 20f), 1.4f);
            keep.Add(S(7.8f, 0f, 50f), 1.4f);
            keep.Add(S(3.5f, 0f, 28f), 0.9f);
            foreach (var z in new[] { 12f, 35f, 58f })
                keep.Add(S(8.45f, 0f, z), 1.3f);

            for (var i = 0; i < Mathf.RoundToInt(40 * c.settings.density); i++)
            {
                var nearWall = c.random.NextDouble() < 0.6;
                var x = nearWall ? DetailKit.Range(c.random, 8.2f, 8.85f) : DetailKit.Range(c.random, 2.2f, 8.8f);
                var z = DetailKit.Range(c.random, 3.5f, length - 3.5f);
                var position = S(x, PlatformTop, z);
                if (keep.Blocked(position, 0.3f) || c.keepout.Blocked(position, 0.3f) || Mathf.Abs(x - 5.6f) < 0.6f && Mathf.Abs(Mathf.Repeat(z - 8f + 4.5f, 9f) - 4.5f) < 0.6f)
                    continue;
                Clutter(c, small, position, pose.yaw);
            }

            for (var i = 0; i < 4; i++)
            {
                var position = S(DetailKit.Range(c.random, 2.5f, 8f), PlatformTop + 0.004f, DetailKit.Range(c.random, 6f, length - 6f));
                if (keep.Blocked(position, 1f) || c.keepout.Blocked(position, 0.6f))
                    continue;
                small.Disc(DetailMat.Puddle, position, DetailKit.Range(c.random, 0.5f, 1.2f), DetailKit.Range(c.random, 0.4f, 0.9f),
                    DetailKit.Range(c.random, 0f, 180f), c.random.Next());
            }

            var fallen = S(7.2f, PlatformTop, 44f);
            if (!c.keepout.Blocked(fallen, 0.6f))
            {
                var r = rotation * Quaternion.Euler(0f, 35f, 80f);
                small.Box(DetailMat.DarkPaint, fallen + Vector3.up * 0.13f, r, new Vector3(0.26f, 0.24f, 0.55f));
                small.Tube(DetailMat.Cable, new List<Vector3> { fallen + Vector3.up * 0.2f, fallen + rotation * new Vector3(0.6f, 0.05f, 0.4f), fallen + rotation * new Vector3(1.0f, 0.02f, 1.5f) }, 0.015f, 3);
            }
        }

        private static void StationSign(Context c, Vector3 center, Quaternion signRotation, Quaternion frame, bool trackWall)
        {
            var mesh = c.casters.At(c.layout.metroStationStart + 1f, center);
            var normal = signRotation * Vector3.back;
            const float width = 4.4f;
            const float height = width * 192f / 1024f;
            mesh.Box(DetailMat.DarkPaint, center + normal * 0.02f, signRotation, new Vector3(width + 0.16f, height + 0.16f, 0.04f));
            mesh.Quad(DetailMat.Sign, center + normal * 0.045f, signRotation, new Vector2(width, height), new Rect(0f, 0f, 1f, 1f));
            if (trackWall)
                return;
            foreach (var side in new[] { -1f, 1f })
                mesh.Box(DetailMat.Metal, center + normal * 0.02f + signRotation * new Vector3(side * width * 0.4f, height * 0.5f + 0.4f, 0f), frame, new Vector3(0.03f, 0.8f, 0.03f));
        }

        private static void Bench(DetailMesh mesh, Transform colliders, Vector3 floor, Quaternion rotation)
        {
            Vector3 B(float x, float y, float z) => floor + rotation * new Vector3(x, y, z);
            mesh.Box(DetailMat.Wood, B(0f, 0.45f, 0f), rotation, new Vector3(2f, 0.05f, 0.45f));
            mesh.Box(DetailMat.Wood, B(0f, 0.8f, 0.24f), rotation * Quaternion.Euler(-12f, 0f, 0f), new Vector3(2f, 0.35f, 0.04f));
            foreach (var x in new[] { -0.9f, 0.9f })
            {
                mesh.Box(DetailMat.Metal, B(x, 0.22f, -0.15f), rotation, new Vector3(0.05f, 0.44f, 0.05f));
                mesh.Box(DetailMat.Metal, B(x, 0.5f, 0.2f), rotation, new Vector3(0.05f, 1.0f, 0.05f));
                mesh.Box(DetailMat.Metal, B(x, 0.62f, 0.02f), rotation, new Vector3(0.05f, 0.04f, 0.45f));
            }

            DetailKit.Collider(colliders, "Bench_Collider", B(0f, 0.45f, 0.05f), rotation, new Vector3(2f, 0.9f, 0.55f));
        }
    }
}
