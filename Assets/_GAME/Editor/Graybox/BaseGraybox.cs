using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Vesper.Events;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal static class BaseGraybox
    {
        public const string SceneName = "Base";
        public const string RootName = "Base_Graybox";

        private const string Title = "Graybox: Base";
        public const float FloorTop = -GrayboxTrack.RailHeight;
        public const float Dig = 1.2f;
        public const float InnerFloor = FloorTop - Dig;
        public const float Ceiling = InnerFloor + 2.6f;
        public const float RoofTop = Ceiling + 0.5f;
        public const float Wall = 0.4f;
        public const float Partition = 0.25f;

        public const float BunkerX0 = 4f;
        public const float BunkerX1 = 16f;
        public const float BunkerZ0 = 20f;
        public const float BunkerZ1 = 34f;
        public const float CorridorX0 = 8.5f;
        public const float CorridorX1 = 10.1f;
        public const float RadioEnd = 26.6f;
        public const float DoorX = (CorridorX0 + CorridorX1) * 0.5f;
        public const float DoorWidth = 1.5f;
        public const float DoorHeight = 2.1f;
        public const float FrontDoorWidth = 1.4f;
        public const float RampStart = 14f;
        public const float RampEnd = 19f;
        public const float TrenchX0 = 8.3f;
        public const float TrenchX1 = 10.3f;
        public const float BarracksDoorZ = 27f;
        public const float RadioDoorZ = 23.5f;
        public const float InfirmaryDoorZ = 30.5f;

        public const float YardX0 = -7f;
        public const float YardX1 = 23f;
        public const float YardZ1 = 42f;
        public const float MastX = 19.5f;
        public const float MastZ = 6f;
        public const float MastHeight = 45f;

        public const float HillRise = 12f;
        public const float PlateauRadius = 34f;
        public const float HillSpread = 72f;
        public const float SnowDrop = 5f;
        private const float BaseForward = 88f;
        private const float BaseLateral = 14f;
        private const float BaseYaw = 10f;
        private const float CraterAt = 7f;
        private const float CraterRadius = 4.5f;
        private const float CraterDepth = 1.1f;
        private const float ApproachBeyond = 150f;

        private const float DigX0 = 3.9f;
        private const float DigX1 = 16.4f;
        private const float DigZ0 = RampStart - 0.4f;
        private const float DigZ1 = BunkerZ1 + 0.4f;

        public static float YardZ0(LevelLayout layout) => -layout.baseGateOffset;

        public static float EndBed(LevelLayout layout) => layout.Evaluate(layout.baseTrack, layout.baseTrack.length).position.y - GrayboxTrack.BedDepth;

        public static float PlateauY(LevelLayout layout) => EndBed(layout) + HillRise;

        public static void Frame(LevelLayout layout, out Vector3 position, out Quaternion rotation)
        {
            var end = layout.Evaluate(layout.baseTrack, layout.baseTrack.length);
            position = end.position + end.FlatRotation * new Vector3(BaseLateral, 0f, BaseForward);
            position.y = PlateauY(layout) - FloorTop;
            rotation = Quaternion.Euler(0f, end.yaw + BaseYaw, 0f);
        }

        public static Vector3 FramePoint(LevelLayout layout, Vector3 local)
        {
            Frame(layout, out var position, out var rotation);
            return position + rotation * local;
        }

        public static Vector3 HillCenter(LevelLayout layout) => FramePoint(layout, new Vector3((YardX0 + YardX1) * 0.5f, 0f, (YardZ0(layout) + YardZ1) * 0.5f));

        public static float HillHeight(LevelLayout layout, Vector3 world)
        {
            var center = HillCenter(layout);
            var d = new Vector2(world.x - center.x, world.z - center.z).magnitude;
            var k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PlateauRadius, PlateauRadius + HillSpread, d));
            return k <= 0f ? float.NegativeInfinity : EndBed(layout) + HillRise * k;
        }

        public static bool IsSnowy(LevelLayout layout, float height) => height > PlateauY(layout) - SnowDrop;

        public static Vector3 GroundAt(LevelLayout layout, Vector3 world)
        {
            var end = layout.Evaluate(layout.baseTrack, layout.baseTrack.length);
            var ahead = Vector3.Dot(world - end.position, end.FlatForward);
            float s;
            float lateral;
            if (ahead > 0f)
            {
                s = layout.baseTrack.length + ahead;
                lateral = Vector3.Dot(world - end.position, end.Right);
            }
            else
            {
                s = layout.Project(layout.baseTrack, world, out lateral);
            }

            return ApproachGround(layout, s, lateral);
        }

        public static List<Vector3> PathPoints(LevelLayout layout)
        {
            var end = layout.Evaluate(layout.baseTrack, layout.baseTrack.length);
            var r = end.FlatRotation;
            var keys = new List<Vector3>
            {
                end.position + r * new Vector3(2.6f, 0f, -4f),
                end.position + r * new Vector3(3.4f, 0f, 6f),
                end.position + r * new Vector3(6.5f, 0f, 24f),
                end.position + r * new Vector3(4f, 0f, 44f),
                FramePoint(layout, new Vector3(-5f, 0f, YardZ0(layout) - 22f)),
                FramePoint(layout, new Vector3(0f, 0f, YardZ0(layout) - 6f)),
                FramePoint(layout, new Vector3(0f, 0f, YardZ0(layout) + 3f))
            };

            var points = new List<Vector3>();
            for (var i = 0; i + 1 < keys.Count; i++)
            {
                var p0 = keys[Mathf.Max(0, i - 1)];
                var p1 = keys[i];
                var p2 = keys[i + 1];
                var p3 = keys[Mathf.Min(keys.Count - 1, i + 2)];
                var steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(p1, p2)));
                for (var k = 0; k < steps; k++)
                {
                    var t = (float)k / steps;
                    var p = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (3f * p1 - p0 - 3f * p2 + p3) * t * t * t);
                    p.y = GroundAt(layout, p).y;
                    points.Add(p);
                }
            }

            var last = keys[keys.Count - 1];
            last.y = PlateauY(layout);
            points.Add(last);
            return points;
        }

        public static void Build(Scene scene, LevelLayout layout)
        {
            var segment = layout.baseTrack;
            var root = GrayboxKit.BeginRoot(scene, RootName);
            var t = root.transform;

            GrayboxKit.Progress(Title, "Rails", 0.2f);
            GrayboxTrack.Build(t, layout, segment, true);

            Frame(layout, out var framePosition, out var frameRotation);
            var walkable = GrayboxKit.Frame(t, "Walkable", framePosition, frameRotation);
            var markers = GrayboxKit.Group(t, "Markers").transform;
            var lights = GrayboxKit.Frame(t, "Lights", framePosition, frameRotation).transform;
            var w = walkable.transform;
            var pose = layout.Evaluate(segment, segment.length);

            GrayboxKit.Progress(Title, "Bunker", 0.5f);
            BuildYardSlab(w, layout);
            BuildBunker(w);
            BuildEarthCover(w);
            BuildRamp(w);

            GrayboxKit.Progress(Title, "Props", 0.7f);
            BuildYardProps(w);
            BuildRooms(w, markers);
            BuildDeadEnd(t, layout);

            var end = layout.Evaluate(segment, segment.length - 1f);
            GrayboxKit.Marker(markers, "Marker_TrackEnd", end.position, end.FlatRotation);
            var disembark = layout.Evaluate(segment, segment.length - 2.5f);
            GrayboxKit.Marker(markers, "Marker_DisembarkPoint", disembark.position + disembark.Right * 2.2f - Vector3.up * GrayboxTrack.BedDepth,
                Quaternion.LookRotation(disembark.Right));
            var pathStart = PathPoints(layout)[0];
            GrayboxKit.Marker(markers, "Marker_PathStart", pathStart, Quaternion.LookRotation(pose.FlatForward));

            AddMarker(w, markers, "Marker_Body", new Vector3(-3.6f, FloorTop, -2f), 30f, true);
            AddMarker(w, markers, "Marker_Body", new Vector3(11.8f, FloorTop, 12.4f), -60f, true);
            AddMarker(w, markers, "Marker_Body", new Vector3(6.4f, InnerFloor, 28.4f), 10f, true);
            AddMarker(w, markers, "Marker_Body", new Vector3(11.9f, InnerFloor, 25.6f), 95f, true);
            AddMarker(w, markers, "Marker_Body", new Vector3(DoorX, InnerFloor, 32.6f), 0f, true);
            AddMarker(w, markers, "Marker_Body", new Vector3(14.55f, InnerFloor + 0.6f, 32.5f), 90f, true);

            AddMarker(w, markers, "Marker_Note", new Vector3(6.9f, InnerFloor + 0.76f, 23.9f), 15f, false);
            AddMarker(w, markers, "Marker_Note", new Vector3(12.9f, InnerFloor + 0.76f, 21.05f), -10f, false);
            AddMarker(w, markers, "Marker_Note", new Vector3(13.2f, InnerFloor + 0.76f, 31.35f), 5f, false);
            AddMarker(w, markers, "Marker_Note", new Vector3(-3.2f, FloorTop + 1.2f, 34f), 40f, false);

            var warm = new Color(1f, 0.85f, 0.65f);
            GrayboxKit.PointLight(lights, "BarracksLight", lights.TransformPoint(new Vector3(6.35f, Ceiling - 0.3f, 27f)), 7f, 1.5f, warm);
            GrayboxKit.PointLight(lights, "RadioLight", lights.TransformPoint(new Vector3(13f, Ceiling - 0.3f, 23.5f)), 6.5f, 1.5f, warm);
            GrayboxKit.PointLight(lights, "InfirmaryLight", lights.TransformPoint(new Vector3(13f, Ceiling - 0.3f, 30.2f)), 6.5f, 1.5f, new Color(0.9f, 1f, 0.95f));
            GrayboxKit.PointLight(lights, "CorridorLight", lights.TransformPoint(new Vector3(DoorX, Ceiling - 0.25f, 26f)), 6f, 1.1f, warm);
            GrayboxKit.PointLight(lights, "EntranceLight", lights.TransformPoint(new Vector3(DoorX, FloorTop + 0.9f, BunkerZ0 - 0.35f)), 5f, 1.2f, warm);

            GrayboxKit.Progress(Title, "Approach", 0.85f);
            BuildApproach(t, markers, lights, w, layout);

            var zones = GrayboxKit.Group(t, "LeashFreeZones");
            var zone = GrayboxKit.Frame(zones.transform, "Yard", w.TransformPoint(new Vector3((YardX0 + YardX1) * 0.5f, 1f, (YardZ0(layout) + YardZ1) * 0.5f)), w.rotation);
            zone.AddComponent<LeashFreeZone>().Setup(new Vector3(YardX1 - YardX0 + 3f, 14f, YardZ1 - YardZ0(layout) + 3f));
            BuildPath(t, zones.transform, layout);
            var deadEnd = layout.Evaluate(segment, segment.length + 6f);
            GrayboxKit.Frame(zones.transform, "DeadEnd", deadEnd.position, deadEnd.FlatRotation).AddComponent<LeashFreeZone>().Setup(new Vector3(22f, 14f, 34f));

            var triggers = GrayboxKit.Group(t, "PlayerTriggers").transform;
            var gate = GrayboxKit.Frame(triggers, "BaseArrival", w.TransformPoint(new Vector3(0f, FloorTop + 1.5f, YardZ0(layout) + 2f)), w.rotation);
            gate.AddComponent<PlayerTrigger>().Setup(TrackEventKind.BaseArrival, new Vector3(7f, 5f, 4f));

            var surface = walkable.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3((YardX0 + YardX1) * 0.5f, 0f, (YardZ0(layout) + YardZ1) * 0.5f);
            surface.size = new Vector3(YardX1 - YardX0 + 2f, 8f, YardZ1 - YardZ0(layout) + 2f);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.08f;

            foreach (Transform child in t)
            {
                if (child == markers || child == lights || child == zones.transform || child == triggers)
                    continue;
                GrayboxKit.MarkStatic(child.gameObject);
            }

            GrayboxKit.EndRoot(scene, root);
        }

        public static Transform BufferStop(Transform parent, string name, Vector3 position, Quaternion rotation, bool colliders)
        {
            var bed = GrayboxTrack.BedDepth;
            var stop = GrayboxKit.Frame(parent, name, position, rotation).transform;
            for (var i = 0; i < 4; i++)
                GrayboxKit.Box(stop, $"Sleeper_Stack_{i}", new Vector3(0f, -bed + 0.08f + i * 0.16f, 0.6f), new Vector3(2.6f, 0.15f, 0.25f), GrayMat.Sleepers, colliders);
            GrayboxKit.Box(stop, "Beam", new Vector3(0f, 0.55f, 0.35f), new Vector3(2.2f, 0.25f, 0.25f), GrayMat.Wood, colliders);
            foreach (var x in new[] { -0.9f, 0.9f })
                GrayboxKit.Box(stop, x < 0f ? "Post_L" : "Post_R", new Vector3(x, (0.7f - bed) * 0.5f, 0.35f), new Vector3(0.2f, 0.7f + bed, 0.2f), GrayMat.Wood, colliders);
            GrayboxKit.Box(stop, "Sign_Post", new Vector3(1.6f, 0.6f, 0.9f), new Vector3(0.06f, 1.8f, 0.06f), GrayMat.Metal, false);
            GrayboxKit.Cylinder(stop, "Sign_Disc", new Vector3(1.6f, 1.45f, 0.86f), 0.25f, 0.03f, GrayMat.Metal, false, Quaternion.Euler(90f, 0f, 0f));
            return stop;
        }

        private static void BuildDeadEnd(Transform parent, LevelLayout layout)
        {
            var segment = layout.baseTrack;
            var end = layout.Evaluate(segment, segment.length);
            var bed = GrayboxTrack.BedDepth;
            BufferStop(parent, "DeadEnd", end.position, end.FlatRotation, true);

            var wreck = GrayboxKit.Frame(parent, "BlownTrack", end.position, end.FlatRotation).transform;
            var random = new System.Random(5150);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var rails = new[]
            {
                (new Vector3(-0.8f, 0.4f, 3.2f), new Vector3(-28f, -14f, 6f), 4.2f),
                (new Vector3(0.8f, 0.9f, 4f), new Vector3(-42f, 18f, -8f), 4.8f),
                (new Vector3(1.6f, 0.2f, 10.5f), new Vector3(-12f, 55f, 20f), 5f),
                (new Vector3(-1.4f, 0.6f, 11.5f), new Vector3(-35f, -40f, -14f), 3.6f)
            };
            for (var i = 0; i < rails.Length; i++)
            {
                var (center, euler, length) = rails[i];
                GrayboxKit.Box(wreck, $"Rail_Torn_{i}", center, new Vector3(0.07f, 0.15f, length), GrayMat.Rails, true, Quaternion.Euler(euler));
            }

            for (var i = 0; i < 12; i++)
                GrayboxKit.Box(wreck, $"Sleeper_Thrown_{i}", new Vector3(R(-5f, 5f), -bed + 0.08f, R(1.5f, 16f)), new Vector3(2.6f, 0.15f, 0.25f), GrayMat.Sleepers, true,
                    Quaternion.Euler(R(-8f, 8f), R(0f, 180f), R(-25f, 25f)));

            var panel = GrayboxKit.Frame(wreck, "CollapsedPanel", end.position + end.FlatRotation * new Vector3(-4.2f, -1.1f, 9f),
                end.FlatRotation * Quaternion.Euler(4f, 14f, 34f)).transform;
            foreach (var x in new[] { -GrayboxTrack.RailHalfGauge, GrayboxTrack.RailHalfGauge })
                GrayboxKit.Box(panel, x < 0f ? "Rail_L" : "Rail_R", new Vector3(x, 0.075f, 0f), new Vector3(0.07f, 0.15f, 6.5f), GrayMat.Rails);
            for (var i = 0; i < 9; i++)
                GrayboxKit.Box(panel, $"Sleeper_{i}", new Vector3(0f, -0.075f, -3f + i * 0.75f), new Vector3(2.6f, 0.15f, 0.25f), GrayMat.Sleepers);
        }

        private static void BuildPath(Transform parent, Transform zones, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, "Footpath").transform;
            var points = PathPoints(layout);
            BuildWalkGround(group, parent.Find("Approach/Ground"), layout, points);

            var step = 8;
            for (var i = 0; i < points.Count - 1; i += step)
            {
                var a = points[i];
                var b = points[Mathf.Min(points.Count - 1, i + step)];
                var mid = (a + b) * 0.5f;
                var dir = b - a;
                var flat = new Vector3(dir.x, 0f, dir.z);
                GrayboxKit.Frame(zones, $"Path_{i:000}", mid + Vector3.up * 1f, Quaternion.LookRotation(flat.normalized))
                    .AddComponent<LeashFreeZone>().Setup(new Vector3(10f, 12f + Mathf.Abs(dir.y), flat.magnitude + 4f));
            }
        }

        public const string WalkGroundName = "WalkGround";
        public const float WalkPathHalf = 2.4f;
        private const float WalkCell = 0.4f;
        private const float DismountBack = 26f;
        private const float DismountAhead = 4f;
        private const float DismountOuter = 9f;

        private static void BuildWalkGround(Transform group, Transform ground, LevelLayout layout, List<Vector3> path)
        {
            if (ground == null)
            {
                Debug.LogWarning("[Graybox] Нет Approach/Ground — неровная тропа не построена.");
                return;
            }

            Physics.SyncTransforms();
            var end = layout.Evaluate(layout.baseTrack, layout.baseTrack.length);
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            void Grow(Vector3 point, float r)
            {
                min = Vector2.Min(min, new Vector2(point.x - r, point.z - r));
                max = Vector2.Max(max, new Vector2(point.x + r, point.z + r));
            }

            foreach (var point in path)
                Grow(point, WalkPathHalf + 0.5f);
            foreach (var s in new[] { -DismountBack, DismountAhead })
            foreach (var l in new[] { -DismountOuter, DismountOuter })
                Grow(end.position + end.FlatForward * s + end.Right * l, 0.5f);

            var x0 = Mathf.Floor(min.x / WalkCell) * WalkCell;
            var z0 = Mathf.Floor(min.y / WalkCell) * WalkCell;
            var cols = Mathf.CeilToInt((max.x - x0) / WalkCell) + 1;
            var rows = Mathf.CeilToInt((max.y - z0) / WalkCell) + 1;
            var origin = path[0];
            var points = new Vector3[rows, cols];
            var mask = new float[rows, cols];
            var trail = new float[rows, cols];
            var valid = new bool[rows, cols];
            var hits = new RaycastHit[16];
            var snowLine = PlateauY(layout) - SnowDrop;

            for (var i = 0; i < rows; i++)
            {
                for (var j = 0; j < cols; j++)
                {
                    var world = new Vector3(x0 + j * WalkCell, 0f, z0 + i * WalkCell);
                    var distance = TrailDistance(path, world);
                    var m = WalkMask(layout, end, world, distance);
                    trail[i, j] = distance;
                    mask[i, j] = m;
                    var guess = m > 0f ? GroundAt(layout, world).y : 0f;
                    points[i, j] = new Vector3(world.x, guess, world.z) - origin;
                    if (m <= 0f)
                        continue;

                    var count = Physics.RaycastNonAlloc(new Vector3(world.x, guess + 4f, world.z), Vector3.down, hits, 10f, ~0, QueryTriggerInteraction.Ignore);
                    var best = float.NegativeInfinity;
                    for (var k = 0; k < count; k++)
                    {
                        if (hits[k].collider.transform.IsChildOf(ground) && hits[k].point.y > best)
                            best = hits[k].point.y;
                    }

                    if (float.IsNegativeInfinity(best))
                        continue;
                    valid[i, j] = true;
                    points[i, j].y = best + 0.012f + 0.065f * m + WalkBumps(world.x, world.z, distance) * m - origin.y;
                }
            }

            bool Skip(int i, int j)
            {
                if (!valid[i, j] || !valid[i + 1, j] || !valid[i, j + 1] || !valid[i + 1, j + 1])
                    return true;
                return Mathf.Max(Mathf.Max(mask[i, j], mask[i + 1, j]), Mathf.Max(mask[i, j + 1], mask[i + 1, j + 1])) <= 0.001f;
            }

            int Surface(int i, int j)
            {
                var center = (points[i, j] + points[i + 1, j] + points[i, j + 1] + points[i + 1, j + 1]) * 0.25f + origin;
                var distance = (trail[i, j] + trail[i + 1, j] + trail[i, j + 1] + trail[i + 1, j + 1]) * 0.25f;
                if (distance < 0.72f + (Mathf.PerlinNoise(center.x * 0.8f + 2f, center.z * 0.8f) - 0.5f) * 0.25f)
                    return 2;
                var jitter = (Mathf.PerlinNoise(center.x * 0.09f + 17f, center.z * 0.09f + 5f) - 0.5f) * 4f;
                return center.y > snowLine + jitter ? 1 : 0;
            }

            var builder = new MeshBuilder(3);
            builder.AddGrid(0, points, Skip, Surface);
            var materials = new[] { GrayboxKit.Mat(GrayMat.Ground), GrayboxKit.Mat(GrayMat.Snow), GrayboxKit.Mat(GrayMat.Path) };
            GrayboxKit.MeshObject(group, WalkGroundName, origin, builder.ToMesh("Base_WalkGround", true), materials, true, false);
        }

        private static float WalkMask(LevelLayout layout, LevelLayout.TrackPose end, Vector3 world, float trailDistance)
        {
            var trail = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WalkPathHalf - 0.9f, WalkPathHalf, trailDistance));
            var rel = world - end.position;
            var s = Vector3.Dot(rel, end.FlatForward);
            var lateral = Mathf.Abs(Vector3.Dot(rel, end.Right));
            var dismount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-DismountBack, -DismountBack + 2f, s))
                           * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DismountAhead - 2f, DismountAhead, s)))
                           * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DismountOuter - 1.2f, DismountOuter, lateral)));
            var rails = s < 1.5f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.95f, 2.55f, lateral)) : 1f;
            var yard = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 1.5f, PerimeterGap(layout, world)));
            return Mathf.Clamp01(Mathf.Max(trail, dismount) * rails * yard);
        }

        private static float PerimeterGap(LevelLayout layout, Vector3 world)
        {
            var local = YardLocal(layout, world);
            var dx = Mathf.Max(YardX0 - 2f - local.x, local.x - YardX1 - 2f, 0f);
            var dz = Mathf.Max(YardZ0(layout) - 2f - local.z, local.z - YardZ1 - 2f, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static float WalkBumps(float x, float z, float trailDistance)
        {
            var n = (Mathf.PerlinNoise(x * 0.55f + 3.1f, z * 0.55f + 8.7f) - 0.5f) * 2f * 0.045f
                    + (Mathf.PerlinNoise(x * 1.7f + 13.3f, z * 1.7f + 5.9f) - 0.5f) * 2f * 0.018f;
            return n * Mathf.Lerp(0.45f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1.1f, trailDistance)));
        }

        public static float TrailDistance(List<Vector3> path, Vector3 world)
        {
            var best = float.MaxValue;
            var p = new Vector2(world.x, world.z);
            for (var i = 0; i + 1 < path.Count; i++)
            {
                var a = new Vector2(path[i].x, path[i].z);
                var ab = new Vector2(path[i + 1].x, path[i + 1].z) - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
                best = Mathf.Min(best, (a + ab * t - p).sqrMagnitude);
            }

            return Mathf.Sqrt(best);
        }

        public static void BakeNavMesh(Scene scene)
        {
            var graybox = FindRoot(scene);
            var surface = graybox != null ? graybox.GetComponentInChildren<NavMeshSurface>(true) : null;
            if (surface == null)
                return;

            Physics.SyncTransforms();
            surface.RemoveData();
            surface.BuildNavMesh();
            var data = surface.navMeshData;
            if (data == null)
            {
                Debug.LogWarning("[Graybox] NavMesh базы не построился.");
                return;
            }

            var folder = $"{GrayboxKit.GeneratedFolder}/{SceneName}";
            var path = $"{folder}/{SceneName}_NavMesh.asset";
            GrayboxKit.EnsureFolder(folder);
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(path) != null)
                AssetDatabase.DeleteAsset(path);
            data.name = $"{SceneName}_NavMesh";
            AssetDatabase.CreateAsset(data, path);
            surface.navMeshData = data;
            surface.AddData();
            EditorUtility.SetDirty(surface);
            var triangulation = NavMesh.CalculateTriangulation();
            Debug.Log($"[Graybox] NavMesh базы: {triangulation.indices.Length / 3} треугольников → {path}");
        }

        private static Transform FindRoot(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == RootName)
                    return root.transform;
            }

            return null;
        }

        private const float ApproachHalfWidth = 95f;
        private const float GroundStep = 4f;
        private const float GroundChunk = 50f;

        internal static Vector3 ApproachGround(LevelLayout layout, float s, float lateral)
        {
            var segment = layout.baseTrack;
            var length = segment.length;
            var pose = layout.Evaluate(segment, s);
            var point = pose.position + pose.Right * lateral;
            var bed = pose.position.y - GrayboxTrack.BedDepth;
            var portalY = layout.Evaluate(segment, layout.basePortalDistance).position.y - GrayboxTrack.BedDepth;
            var climb = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(layout.basePortalDistance, layout.basePortalDistance + 90f, s));
            var valley = portalY - 1.5f - 8f * climb;
            var rising = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(layout.basePortalDistance + 80f, length - 10f, s));
            var low = Mathf.Lerp(valley, bed - 3f, rising);
            var top = Mathf.Lerp(4f, 9f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(length - 40f, length + 5f, s)));
            var slope = Mathf.Max(3f, (bed - low) * 1.7f);
            var mask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(top, top + slope, Mathf.Abs(lateral)));
            var noise = (Mathf.PerlinNoise(point.x * 0.03f + 41f, point.z * 0.03f + 7f) - 0.5f) * 3f * mask;
            var y = Mathf.Lerp(bed, low, mask) + noise;

            var hill = HillHeight(layout, point);
            if (hill > y)
            {
                var bump = (Mathf.PerlinNoise(point.x * 0.07f + 3f, point.z * 0.07f + 11f) - 0.5f) * 1.2f;
                var flat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PlateauRadius, PlateauRadius + 12f,
                    new Vector2(point.x - HillCenter(layout).x, point.z - HillCenter(layout).z).magnitude));
                y = hill + bump * flat;
            }

            var crater = layout.Evaluate(segment, length + CraterAt).position;
            var dc = new Vector2(point.x - crater.x, point.z - crater.z).magnitude;
            if (dc < CraterRadius)
            {
                var k = 1f - dc / CraterRadius;
                y -= CraterDepth * k * k * (3f - 2f * k);
            }

            point.y = y;
            return point;
        }

        internal static float LowlandDepth(LevelLayout layout, float s, float lateral)
        {
            var pose = layout.Evaluate(layout.baseTrack, s);
            return pose.position.y - GrayboxTrack.BedDepth - ApproachGround(layout, s, lateral).y;
        }

        private static Vector3 YardLocal(LevelLayout layout, Vector3 world)
        {
            Frame(layout, out var position, out var rotation);
            return Quaternion.Inverse(rotation) * (world - position);
        }

        internal static bool IsInsidePerimeter(LevelLayout layout, Vector3 world)
        {
            var local = YardLocal(layout, world);
            return local.x > YardX0 - 2f && local.x < YardX1 + 2f && local.z > YardZ0(layout) - 2f && local.z < YardZ1 + 2f;
        }

        public static Vector3 MastTop(LevelLayout layout) => FramePoint(layout, new Vector3(MastX, FloorTop + MastHeight + 5.2f, MastZ));

        private static void BuildApproach(Transform parent, Transform markers, Transform lights, Transform w, LevelLayout layout)
        {
            var segment = layout.baseTrack;
            var approach = GrayboxKit.Group(parent, "Approach").transform;
            var portal = layout.basePortalDistance;

            var tunnel = GrayboxKit.Group(approach, "Tunnel").transform;
            for (var s = 0f; s < portal - 0.01f; s += layout.metroModuleLength)
            {
                var piece = Mathf.Min(layout.metroModuleLength, portal - s);
                var pose = layout.Evaluate(segment, s + piece * 0.5f);
                var frame = GrayboxKit.Frame(tunnel, $"Tunnel_{s:000}", pose.position, pose.Rotation).transform;
                MetroGraybox.BuildTunnelBoxes(frame, 0f, piece + 0.15f, GrayMat.Concrete, new Vector3[0], new Vector3[0]);
            }

            BuildExitPortal(approach, layout);
            BuildApproachGround(approach, layout);
            BuildFence(approach, w, layout);
            BuildFloodlights(approach, lights, w, layout);
            BuildMast(approach, lights, w);

            var exit = layout.Evaluate(segment, portal);
            GrayboxKit.Marker(markers, "Marker_TunnelExit", exit.position, exit.FlatRotation);
            var view = layout.Evaluate(segment, portal + 6f);
            GrayboxKit.Marker(markers, "Marker_BaseView", view.position, view.FlatRotation);
            GrayboxKit.Marker(markers, "Marker_PerimeterGate", w.TransformPoint(new Vector3(0f, FloorTop, YardZ0(layout))), w.rotation);
        }

        private static void BuildExitPortal(Transform parent, LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.baseTrack, layout.basePortalDistance);
            var portal = GrayboxKit.Frame(parent, "TunnelPortal", pose.position, pose.FlatRotation).transform;
            var bottom = -GrayboxTrack.BedDepth - 1.5f;
            GrayboxKit.BoxMinMax(portal, "Face_L", new Vector3(-8f, bottom, 0f), new Vector3(-2.9f, 9f, 1.2f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(portal, "Face_R", new Vector3(2.9f, bottom, 0f), new Vector3(8f, 9f, 1.2f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(portal, "Face_Top", new Vector3(-2.9f, 5f, 0f), new Vector3(2.9f, 9f, 1.2f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(portal, "Wing_L", new Vector3(-8.6f, bottom, 0f), new Vector3(-8f, 4f, 9f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(portal, "Wing_R", new Vector3(8f, bottom, 0f), new Vector3(8.6f, 4f, 9f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(portal, "Hill_L", new Vector3(-50f, bottom, -40f), new Vector3(-3.05f, 11f, 0f), GrayMat.Ground);
            GrayboxKit.BoxMinMax(portal, "Hill_R", new Vector3(3.05f, bottom, -40f), new Vector3(50f, 11f, 0f), GrayMat.Ground);
            GrayboxKit.BoxMinMax(portal, "Hill_Top", new Vector3(-3.05f, 5.45f, -40f), new Vector3(3.05f, 11f, 0f), GrayMat.Ground);
        }

        private static float[] ApproachColumns()
        {
            var columns = new List<float>();
            for (var x = -ApproachHalfWidth; x < -50f; x += 15f)
                columns.Add(x);
            for (var x = -50f; x <= 50.01f; x += 2.5f)
                columns.Add(x);
            for (var x = 65f; x <= ApproachHalfWidth + 0.01f; x += 15f)
                columns.Add(x);
            if (columns[columns.Count - 1] < ApproachHalfWidth)
                columns.Add(ApproachHalfWidth);
            return columns.ToArray();
        }

        private const float UnderSlabDrop = 0.25f;
        private const float UnderSlabSlope = 0.5f;

        private static void BuildApproachGround(Transform parent, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, "Ground").transform;
            var materials = new[] { GrayboxKit.Mat(GrayMat.Ground), GrayboxKit.Mat(GrayMat.Snow) };
            ApproachGroundMeshes(layout, (index, origin, mesh) =>
                GrayboxKit.MeshObject(group, $"Ground_{index:00}", origin, mesh, materials, true, false));
        }

        public static bool RefreshApproachGround(Scene scene, LevelLayout layout)
        {
            var root = FindRoot(scene);
            var group = root != null ? root.Find("Approach/Ground") : null;
            if (group == null)
            {
                Debug.LogError("[Graybox] Base: нет Approach/Ground.");
                return false;
            }

            var ok = true;
            var count = 0;
            ApproachGroundMeshes(layout, (index, origin, mesh) =>
            {
                var child = group.Find($"Ground_{index:00}");
                var filter = child != null ? child.GetComponent<MeshFilter>() : null;
                if (filter == null || filter.sharedMesh == null || (child.position - origin).sqrMagnitude > 1e-4f)
                {
                    Debug.LogError($"[Graybox] Base: Ground_{index:00} не найден или сдвинут.");
                    Object.DestroyImmediate(mesh);
                    ok = false;
                    return;
                }

                var target = filter.sharedMesh;
                var name = target.name;
                EditorUtility.CopySerialized(mesh, target);
                target.name = name;
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(target);
                var collider = child.GetComponent<MeshCollider>();
                if (collider != null)
                {
                    collider.sharedMesh = null;
                    collider.sharedMesh = target;
                }

                count++;
            });
            if (!ok)
                return false;

            AssetDatabase.SaveAssets();
            BakeNavMesh(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Graybox] Base: земля подхода обновлена, кусков {count}.");
            return true;
        }

        private static float UnderSlab(LevelLayout layout, Vector3 local)
        {
            var depth = Mathf.Min(Mathf.Min(local.x - YardX0, YardX1 - local.x), Mathf.Min(local.z - YardZ0(layout), YardZ1 - local.z));
            return Mathf.Clamp(depth * UnderSlabSlope, 0f, UnderSlabDrop);
        }

        private static void ApproachGroundMeshes(LevelLayout layout, System.Action<int, Vector3, Mesh> emit)
        {
            var from0 = layout.basePortalDistance - 1f;
            var to0 = layout.baseTrack.length + ApproachBeyond;
            var columns = ApproachColumns();
            Frame(layout, out var framePosition, out var frameRotation);
            var toFrame = Quaternion.Inverse(frameRotation);
            var index = 0;
            for (var from = from0; from < to0 - 0.01f; from += GroundChunk)
            {
                var to = Mathf.Min(to0, from + GroundChunk);
                var rows = Mathf.Max(2, Mathf.CeilToInt((to - from) / GroundStep) + 1);
                var origin = layout.Evaluate(layout.baseTrack, from).position;
                var points = new Vector3[rows, columns.Length];
                var drops = new float[rows, columns.Length];
                for (var i = 0; i < rows; i++)
                {
                    var s = Mathf.Lerp(from, to, i / (rows - 1f));
                    for (var j = 0; j < columns.Length; j++)
                    {
                        var world = ApproachGround(layout, s, columns[j]);
                        drops[i, j] = UnderSlab(layout, toFrame * (world - framePosition));
                        world.y -= drops[i, j];
                        points[i, j] = world - origin;
                    }
                }

                bool Dug(int i, int j)
                {
                    var min = new Vector2(float.MaxValue, float.MaxValue);
                    var max = new Vector2(float.MinValue, float.MinValue);
                    foreach (var (di, dj) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
                    {
                        var local = toFrame * (points[i + di, j + dj] + origin - framePosition);
                        min = Vector2.Min(min, new Vector2(local.x, local.z));
                        max = Vector2.Max(max, new Vector2(local.x, local.z));
                    }

                    return max.y > DigZ0 && min.y < DigZ1 && max.x > DigX0 && min.x < DigX1;
                }

                var builder = new MeshBuilder(2);
                var snowLine = PlateauY(layout) - SnowDrop;
                int Surface(int i, int j)
                {
                    var center = (points[i, j] + points[i + 1, j] + points[i + 1, j + 1] + points[i, j + 1]) * 0.25f + origin;
                    center.y += (drops[i, j] + drops[i + 1, j] + drops[i + 1, j + 1] + drops[i, j + 1]) * 0.25f;
                    var jitter = (Mathf.PerlinNoise(center.x * 0.09f + 17f, center.z * 0.09f + 5f) - 0.5f) * 4f;
                    return center.y > snowLine + jitter ? 1 : 0;
                }
                builder.AddGrid(0, points, Dug, Surface);

                var mesh = builder.ToMesh($"Base_Ground_{index:00}", true);
                emit(index, origin, mesh);
                index++;
            }
        }

        private static void BuildYardSlab(Transform w, LevelLayout layout)
        {
            var slab = GrayboxKit.Group(w, "Yard").transform;
            var z0 = YardZ0(layout);
            const float bottom = FloorTop - 0.5f;
            void Piece(string name, float x0, float x1, float za, float zb) =>
                GrayboxKit.BoxMinMax(slab, name, new Vector3(x0, bottom, za), new Vector3(x1, FloorTop, zb), GrayMat.Concrete);

            Piece("Slab_West", YardX0, BunkerX0, z0, YardZ1);
            Piece("Slab_East", BunkerX1, YardX1, z0, YardZ1);
            Piece("Slab_Front_L", BunkerX0, TrenchX0 - 0.3f, z0, BunkerZ0);
            Piece("Slab_Front_R", TrenchX1 + 0.3f, BunkerX1, z0, BunkerZ0);
            Piece("Slab_Front_C", TrenchX0 - 0.3f, TrenchX1 + 0.3f, z0, RampStart);
            Piece("Slab_Back", BunkerX0, BunkerX1, BunkerZ1, YardZ1);
        }

        private static void BuildBunker(Transform w)
        {
            var bunker = GrayboxKit.Group(w, "Bunker").transform;
            const float footing = InnerFloor - 0.3f;
            GrayboxKit.BoxMinMax(bunker, "Floor", new Vector3(BunkerX0, footing, BunkerZ0), new Vector3(BunkerX1, InnerFloor, BunkerZ1), GrayMat.Concrete);

            GrayboxKit.WallAlongX(bunker, "Wall_Front", BunkerZ0, BunkerZ0 + Wall, BunkerX0, BunkerX1, InnerFloor, Ceiling, GrayMat.Concrete,
                new Vector3(DoorX, FrontDoorWidth, 2.2f));
            GrayboxKit.BoxMinMax(bunker, "Wall_Front_Footing", new Vector3(BunkerX0, footing, BunkerZ0), new Vector3(BunkerX1, InnerFloor, BunkerZ0 + Wall), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(bunker, "Wall_Back", new Vector3(BunkerX0, footing, BunkerZ1 - Wall), new Vector3(BunkerX1, Ceiling, BunkerZ1), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(bunker, "Wall_West", new Vector3(BunkerX0, footing, BunkerZ0), new Vector3(BunkerX0 + Wall, Ceiling, BunkerZ1), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(bunker, "Wall_East", new Vector3(BunkerX1 - Wall, footing, BunkerZ0), new Vector3(BunkerX1, Ceiling, BunkerZ1), GrayMat.Concrete);

            var z0 = BunkerZ0 + Wall;
            var z1 = BunkerZ1 - Wall;
            GrayboxKit.WallAlongZ(bunker, "Partition_Barracks", CorridorX0 - Partition, CorridorX0, z0, z1, InnerFloor, Ceiling, GrayMat.Concrete,
                new Vector3(BarracksDoorZ, DoorWidth, DoorHeight));
            GrayboxKit.WallAlongZ(bunker, "Partition_East", CorridorX1, CorridorX1 + Partition, z0, z1, InnerFloor, Ceiling, GrayMat.Concrete,
                new Vector3(RadioDoorZ, DoorWidth, DoorHeight), new Vector3(InfirmaryDoorZ, DoorWidth, DoorHeight));
            GrayboxKit.BoxMinMax(bunker, "Partition_Radio", new Vector3(CorridorX1 + Partition, InnerFloor, RadioEnd), new Vector3(BunkerX1 - Wall, Ceiling, RadioEnd + Partition),
                GrayMat.Concrete);

            OpenLintels(bunker, InnerFloor + 1f);

            GrayboxKit.BoxMinMax(bunker, "Roof", new Vector3(BunkerX0 - 0.2f, Ceiling, BunkerZ0 - 0.2f), new Vector3(BunkerX1 + 0.2f, RoofTop, BunkerZ1 + 0.2f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(bunker, "Visor", new Vector3(TrenchX0 - 0.5f, RoofTop - 0.25f, BunkerZ0 - 1.4f), new Vector3(TrenchX1 + 0.5f, RoofTop, BunkerZ0 - 0.2f),
                GrayMat.Concrete);

            var door = GrayboxKit.Group(bunker, "BlastDoor").transform;
            GrayboxKit.BoxMinMax(door, "Frame_L", new Vector3(DoorX - FrontDoorWidth * 0.5f - 0.15f, InnerFloor, BunkerZ0 - 0.1f),
                new Vector3(DoorX - FrontDoorWidth * 0.5f, InnerFloor + 2.35f, BunkerZ0 + 0.05f), GrayMat.Metal);
            GrayboxKit.BoxMinMax(door, "Frame_R", new Vector3(DoorX + FrontDoorWidth * 0.5f, InnerFloor, BunkerZ0 - 0.1f),
                new Vector3(DoorX + FrontDoorWidth * 0.5f + 0.15f, InnerFloor + 2.35f, BunkerZ0 + 0.05f), GrayMat.Metal);
            GrayboxKit.BoxMinMax(door, "Frame_Top", new Vector3(DoorX - FrontDoorWidth * 0.5f - 0.15f, InnerFloor + 2.2f, BunkerZ0 - 0.1f),
                new Vector3(DoorX + FrontDoorWidth * 0.5f + 0.15f, InnerFloor + 2.35f, BunkerZ0 + 0.05f), GrayMat.Metal, false);
            var hinge = new Vector3(DoorX - FrontDoorWidth * 0.5f - 0.05f, InnerFloor, BunkerZ0 - 0.15f);
            var leaf = GrayboxKit.Frame(door, "Leaf", w.TransformPoint(hinge), w.rotation * Quaternion.Euler(0f, 95f, 0f)).transform;
            GrayboxKit.Box(leaf, "Plate", new Vector3(FrontDoorWidth * 0.5f, 1.1f, -0.1f), new Vector3(FrontDoorWidth, 2.15f, 0.2f), GrayMat.Metal);
            GrayboxKit.Box(leaf, "Wheel", new Vector3(FrontDoorWidth * 0.55f, 1.15f, -0.24f), new Vector3(0.45f, 0.45f, 0.06f), GrayMat.Metal, false);
            for (var i = 0; i < 3; i++)
                GrayboxKit.Box(leaf, $"Dog_{i}", new Vector3(FrontDoorWidth - 0.05f, 0.4f + i * 0.7f, -0.12f), new Vector3(0.18f, 0.12f, 0.12f), GrayMat.Metal, false);
        }

        private static void OpenLintels(Transform bunker, float above)
        {
            foreach (var collider in bunker.GetComponentsInChildren<BoxCollider>(true))
            {
                var t = collider.transform;
                if (t.parent != bunker || !(t.name.StartsWith("Wall_Front_") || t.name.StartsWith("Partition_")))
                    continue;
                if (t.localPosition.y - t.localScale.y * 0.5f > above)
                    Object.DestroyImmediate(collider);
            }
        }

        private static void BuildEarthCover(Transform w)
        {
            var earth = GrayboxKit.Group(w, "EarthCover").transform;
            GrayboxKit.BoxMinMax(earth, "Roof_Sod", new Vector3(BunkerX0 + 0.3f, RoofTop, BunkerZ0 + 1.2f), new Vector3(BunkerX1, RoofTop + 0.35f, BunkerZ1 + 0.2f), GrayMat.Snow);
            GrayboxKit.BoxMinMax(earth, "Core_East", new Vector3(BunkerX1, FloorTop, BunkerZ0 - 0.5f), new Vector3(BunkerX1 + 2f, RoofTop - 0.6f, BunkerZ1 + 2.2f), GrayMat.Snow);
            GrayboxKit.BoxMinMax(earth, "Core_North", new Vector3(BunkerX0 + 1f, FloorTop, BunkerZ1), new Vector3(BunkerX1 + 2f, RoofTop - 0.6f, BunkerZ1 + 2f), GrayMat.Snow);
            Berm(earth, "Berm_East", new Vector3(BunkerX1 + 0.2f, RoofTop + 0.3f, (BunkerZ0 + BunkerZ1) * 0.5f + 1f), new Vector3(BunkerX1 + 4.4f, FloorTop, 0f), BunkerZ1 - BunkerZ0 + 5f, true);
            Berm(earth, "Berm_North", new Vector3((BunkerX0 + BunkerX1) * 0.5f + 2.2f, RoofTop + 0.3f, BunkerZ1 + 0.2f), new Vector3(0f, FloorTop, BunkerZ1 + 4.4f), BunkerX1 - BunkerX0 + 4f, false);
        }

        private static void Berm(Transform parent, string name, Vector3 topEdge, Vector3 foot, float length, bool alongZ)
        {
            var run = alongZ ? foot.x - topEdge.x : foot.z - topEdge.z;
            var rise = topEdge.y - foot.y;
            var slopeLength = Mathf.Sqrt(run * run + rise * rise);
            var angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            const float thickness = 1.4f;
            Vector3 center;
            Quaternion rotation;
            Vector3 size;
            if (alongZ)
            {
                rotation = Quaternion.Euler(0f, 0f, -angle);
                var mid = new Vector3(topEdge.x + run * 0.5f, (topEdge.y + foot.y) * 0.5f, topEdge.z);
                center = mid + rotation * new Vector3(0f, -thickness * 0.5f, 0f);
                size = new Vector3(slopeLength, thickness, length);
            }
            else
            {
                rotation = Quaternion.Euler(angle, 0f, 0f);
                var mid = new Vector3(topEdge.x, (topEdge.y + foot.y) * 0.5f, topEdge.z + run * 0.5f);
                center = mid + rotation * new Vector3(0f, -thickness * 0.5f, 0f);
                size = new Vector3(length, thickness, slopeLength);
            }

            GrayboxKit.Box(parent, name, center, size, GrayMat.Snow, true, rotation);
        }

        private static void BuildRamp(Transform w)
        {
            var ramp = GrayboxKit.Group(w, "Ramp").transform;
            var run = RampEnd - RampStart;
            var angle = Mathf.Atan2(Dig, run) * Mathf.Rad2Deg;
            var rotation = Quaternion.Euler(angle, 0f, 0f);
            var length = Mathf.Sqrt(run * run + Dig * Dig);
            var mid = new Vector3(DoorX, FloorTop - Dig * 0.5f, (RampStart + RampEnd) * 0.5f);
            GrayboxKit.Box(ramp, "Slope", mid + rotation * new Vector3(0f, -0.15f, 0f), new Vector3(TrenchX1 - TrenchX0, 0.3f, length + 0.1f), GrayMat.Concrete, true, rotation);
            GrayboxKit.BoxMinMax(ramp, "Landing", new Vector3(TrenchX0, InnerFloor - 0.3f, RampEnd), new Vector3(TrenchX1, InnerFloor, BunkerZ0 + Wall), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(ramp, "Trench_Floor", new Vector3(TrenchX0, InnerFloor - 0.6f, RampStart), new Vector3(TrenchX1, InnerFloor - 0.3f, RampEnd), GrayMat.Concrete, false);
            GrayboxKit.BoxMinMax(ramp, "Retaining_L", new Vector3(TrenchX0 - 0.3f, InnerFloor - 0.6f, RampStart - 0.3f), new Vector3(TrenchX0, FloorTop + 0.1f, BunkerZ0), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(ramp, "Retaining_R", new Vector3(TrenchX1, InnerFloor - 0.6f, RampStart - 0.3f), new Vector3(TrenchX1 + 0.3f, FloorTop + 0.1f, BunkerZ0), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(ramp, "Retaining_Back", new Vector3(TrenchX0 - 0.3f, InnerFloor - 0.6f, RampStart - 0.3f), new Vector3(TrenchX1 + 0.3f, FloorTop - 0.02f, RampStart),
                GrayMat.Concrete, false);
        }

        private static void BuildFence(Transform parent, Transform w, LevelLayout layout)
        {
            var group = GrayboxKit.Frame(parent, "YardFence", w.position, w.rotation).transform;
            var z0 = YardZ0(layout);
            const float height = 2.4f;
            const float gateHalf = 2.8f;
            Run(group, "Front_L", new Vector3(YardX0, FloorTop, z0), new Vector3(-gateHalf, FloorTop, z0), height);
            Run(group, "Front_R", new Vector3(gateHalf, FloorTop, z0), new Vector3(YardX1, FloorTop, z0), height);
            Run(group, "Back", new Vector3(YardX0, FloorTop, YardZ1), new Vector3(YardX1, FloorTop, YardZ1), height);
            Run(group, "Left", new Vector3(YardX0, FloorTop, z0), new Vector3(YardX0, FloorTop, YardZ1), height);
            Run(group, "Right", new Vector3(YardX1, FloorTop, z0), new Vector3(YardX1, FloorTop, YardZ1), height);

            foreach (var side in new[] { -1f, 1f })
                GrayboxKit.BoxMinMax(group, side < 0f ? "GatePost_L" : "GatePost_R", new Vector3(side * gateHalf - 0.2f, FloorTop - 0.6f, z0 - 0.2f),
                    new Vector3(side * gateHalf + 0.2f, FloorTop + 2.9f, z0 + 0.2f), GrayMat.Concrete);
            GrayboxKit.Box(group, "GateLeaf_L", new Vector3(-gateHalf + 0.25f, FloorTop + 1.2f, z0 + 1.35f), new Vector3(0.06f, 2.2f, 2.7f), GrayMat.Metal, true,
                Quaternion.Euler(0f, 8f, 0f));
            GrayboxKit.Box(group, "GateLeaf_R_Fallen", new Vector3(gateHalf + 1.6f, FloorTop + 0.15f, z0 + 1.2f), new Vector3(2.7f, 0.06f, 2.2f), GrayMat.Metal, true,
                Quaternion.Euler(4f, 25f, 6f));
        }

        private static void Run(Transform parent, string name, Vector3 a, Vector3 b, float height)
        {
            var length = Vector3.Distance(a, b);
            var dir = (b - a) / length;
            var rotation = Quaternion.LookRotation(dir, Vector3.up);
            var builder = new MeshBuilder(2);
            var posts = Mathf.Max(1, Mathf.CeilToInt(length / 3f));
            for (var i = 0; i <= posts; i++)
            {
                var p = Vector3.Lerp(a, b, (float)i / posts);
                builder.AddBox(0, Matrix4x4.TRS(p + Vector3.up * (height * 0.5f - 0.2f), rotation, new Vector3(0.12f, height + 0.4f, 0.12f)));
            }

            var mid = (a + b) * 0.5f;
            foreach (var y in new[] { 0.15f, height * 0.5f, height - 0.1f })
                builder.AddBox(1, Matrix4x4.TRS(mid + Vector3.up * y, rotation, new Vector3(0.04f, 0.04f, length)));
            var run = GrayboxKit.MeshObject(parent, $"Fence_{name}", parent.position, builder.ToMesh($"Base_Fence_{name}"),
                new[] { GrayboxKit.Mat(GrayMat.Concrete), GrayboxKit.Mat(GrayMat.Metal) }, false, false);
            GrayboxKit.Blocker(run.transform, "Blocker", mid + Vector3.up * (height * 0.5f), new Vector3(0.1f, height, length), rotation);
        }

        private static void BuildFloodlights(Transform parent, Transform lights, Transform w, LevelLayout layout)
        {
            var z0 = YardZ0(layout);
            var spots = new[]
            {
                (new Vector3(YardX0 + 1f, 0f, z0 + 1.5f), 0f, 9f),
                (new Vector3(YardX1 - 1f, 0f, z0 + 1.5f), 0f, 9f),
                (new Vector3(YardX0 + 1f, 0f, YardZ1 - 1.5f), 180f, 7.5f),
                (new Vector3(YardX1 - 1f, 0f, YardZ1 - 4f), 200f, 7.5f)
            };
            var group = GrayboxKit.Group(parent, "Floodlights").transform;
            for (var i = 0; i < spots.Length; i++)
            {
                var (spotPosition, yaw, height) = spots[i];
                var foot = w.TransformPoint(spotPosition + new Vector3(0f, FloorTop, 0f));
                var rotation = w.rotation * Quaternion.Euler(0f, yaw, 0f);
                var pole = GrayboxKit.Frame(group, $"Floodlight_{i}", foot, rotation).transform;
                GrayboxKit.Cylinder(pole, "Pole", new Vector3(0f, height * 0.5f, 0f), 0.12f, height, GrayMat.Metal, false);
                GrayboxKit.Box(pole, "Arm", new Vector3(0f, height, 0.5f), new Vector3(0.1f, 0.1f, 1.1f), GrayMat.Metal, false);
                GrayboxKit.Box(pole, "Head", new Vector3(0f, height - 0.1f, 1f), new Vector3(0.7f, 0.25f, 0.45f), GrayMat.Metal, false);
                var lamp = GrayboxKit.Box(lights, $"Floodlight_{i}_Lamp", Vector3.zero, new Vector3(0.6f, 0.04f, 0.35f), GrayMat.Lamp, false);
                lamp.transform.SetPositionAndRotation(pole.TransformPoint(new Vector3(0f, height - 0.24f, 1f)), rotation);
                GrayboxKit.Halo(lights, $"Floodlight_{i}_Halo", pole.TransformPoint(new Vector3(0f, height - 0.45f, 1f)),
                    GrayboxKit.GlowMat("Floodlight", new Color(1.6f, 1.25f, 0.85f), 3.5f, 0.6f), 3.5f);
                var lightGo = new GameObject($"Floodlight_{i}_Spot");
                lightGo.transform.SetParent(lights, false);
                lightGo.transform.SetPositionAndRotation(pole.TransformPoint(new Vector3(0f, height - 0.3f, 1.1f)), rotation * Quaternion.Euler(70f, 0f, 0f));
                var spot = lightGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 26f;
                spot.spotAngle = 95f;
                spot.innerSpotAngle = 50f;
                spot.intensity = 9f;
                spot.color = new Color(1f, 0.82f, 0.6f);
                spot.shadows = LightShadows.None;
            }
        }

        private static void BuildMast(Transform parent, Transform lights, Transform w)
        {
            var foot = w.TransformPoint(new Vector3(MastX, FloorTop, MastZ));
            var mast = GrayboxKit.Frame(parent, "RadioMast_Vesper", foot, w.rotation).transform;
            GrayboxKit.Box(mast, "Foundation", new Vector3(0f, -0.3f, 0f), new Vector3(4.4f, 1.2f, 4.4f), GrayMat.Concrete);

            const int legs = 3;
            const float baseRadius = 1.8f;
            const float topRadius = 0.35f;
            Vector3 Leg(int k, float y)
            {
                var r = Mathf.Lerp(baseRadius, topRadius, y / MastHeight);
                var a = (k * 360f / legs + 90f) * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }

            var lattice = new MeshBuilder(1);
            for (var k = 0; k < legs; k++)
                Strut(lattice, Leg(k, 0f), Leg(k, MastHeight), 0.16f);

            for (var y = 3f; y < MastHeight - 0.5f; y += 3.5f)
            {
                for (var k = 0; k < legs; k++)
                {
                    var next = (k + 1) % legs;
                    Strut(lattice, Leg(k, y), Leg(next, y), 0.07f);
                    Strut(lattice, Leg(k, y), Leg(next, Mathf.Min(MastHeight, y + 3.5f)), 0.05f);
                }
            }

            GrayboxKit.MeshObject(mast, "Lattice", mast.position, lattice.ToMesh("Base_MastLattice"), new[] { GrayboxKit.Mat(GrayMat.Metal) }, false, false);

            GrayboxKit.Cylinder(mast, "Antenna", new Vector3(0f, MastHeight + 2.5f, 0f), 0.06f, 5f, GrayMat.Metal, false)
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GrayboxKit.Box(mast, "Dish", new Vector3(0.5f, MastHeight - 6f, 0f), new Vector3(0.15f, 1.6f, 1.6f), GrayMat.Metal, false);
            GrayboxKit.Box(mast, "Cabinet", new Vector3(-2.6f, 0.9f, 0f), new Vector3(1f, 1.8f, 1.4f), GrayMat.Metal);

            Beacon(lights, mast.TransformPoint(new Vector3(0f, MastHeight + 5.2f, 0f)), 0.45f, 14f, "Beacon_Top");
            Beacon(lights, mast.TransformPoint(new Vector3(0f, MastHeight * 0.55f, 0f)), 0.3f, 8f, "Beacon_Mid");
        }

        private static void Beacon(Transform lights, Vector3 position, float radius, float range, string name)
        {
            var glow = GrayboxKit.Primitive(PrimitiveType.Sphere, lights, name, GrayMat.Beacon, false);
            glow.transform.position = position;
            glow.transform.localScale = Vector3.one * radius * 2f;
            var renderer = glow.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var light = GrayboxKit.PointLight(glow.transform, name + "_Light", position, range, 4f, new Color(1f, 0.08f, 0.05f));
            var haloSize = radius * 16f;
            var halo = GrayboxKit.Halo(lights, name + "_Halo", position, GrayboxKit.GlowMat("Beacon", new Color(6f, 0.35f, 0.2f), haloSize, 0.75f), haloSize);
            glow.AddComponent<Vesper.Atmosphere.BeaconBlink>().Setup(renderer, light, new Color(12f, 0.6f, 0.4f), halo, new Color(6f, 0.35f, 0.2f));
        }

        private static void Strut(MeshBuilder builder, Vector3 a, Vector3 b, float thickness)
        {
            var dir = b - a;
            builder.AddBox(0, Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(dir), new Vector3(thickness, thickness, dir.magnitude)));
        }

        private static void BuildYardProps(Transform w)
        {
            var yard = GrayboxKit.Group(w, "YardProps").transform;
            Crate(yard, "Crate_0", new Vector3(-3.2f, 0f, 34f), new Vector3(1.2f, 1.2f, 1.2f), 8f, FloorTop);
            Crate(yard, "Crate_1", new Vector3(-4.8f, 0f, 33.4f), new Vector3(1.2f, 1f, 1.2f), -12f, FloorTop);
            Crate(yard, "Crate_2", new Vector3(-4.2f, 0f, 14f), new Vector3(2.2f, 1f, 1f), 85f, FloorTop);
            Crate(yard, "Crate_3", new Vector3(13.5f, 0f, 11f), new Vector3(1.2f, 1.2f, 1.2f), 20f, FloorTop);
            GrayboxKit.Cylinder(yard, "Barrel_0", new Vector3(-5.6f, FloorTop + 0.45f, 26f), 0.35f, 0.9f, GrayMat.Metal);
            GrayboxKit.Cylinder(yard, "Barrel_1", new Vector3(-5.0f, FloorTop + 0.45f, 26.6f), 0.35f, 0.9f, GrayMat.Metal);
            GrayboxKit.Cylinder(yard, "Barrel_2", new Vector3(14.5f, FloorTop + 0.45f, 13f), 0.35f, 0.9f, GrayMat.Metal);

            var bags = GrayboxKit.Group(yard, "Sandbags").transform;
            Sandbags(bags, "Gate_Nest_A", new Vector3(-5.5f, 0f, -5f), new Vector3(-2.6f, 0f, -5f), 1.1f);
            Sandbags(bags, "Gate_Nest_B", new Vector3(-5.5f, 0f, -5f), new Vector3(-5.5f, 0f, -2.2f), 1.1f);
            Sandbags(bags, "Trench_L", new Vector3(TrenchX0 - 0.15f, 0.1f, RampStart + 0.2f), new Vector3(TrenchX0 - 0.15f, 0.1f, BunkerZ0 - 0.2f), 0.5f);
            Sandbags(bags, "Trench_R", new Vector3(TrenchX1 + 0.15f, 0.1f, RampStart + 0.2f), new Vector3(TrenchX1 + 0.15f, 0.1f, BunkerZ0 - 0.2f), 0.5f);
            Sandbags(bags, "Front_L", new Vector3(BunkerX0 + 0.2f, 0f, BunkerZ0 - 0.6f), new Vector3(TrenchX0 - 0.7f, 0f, BunkerZ0 - 0.6f), 0.9f);
            Sandbags(bags, "Front_R", new Vector3(TrenchX1 + 0.7f, 0f, BunkerZ0 - 0.6f), new Vector3(BunkerX1 - 0.2f, 0f, BunkerZ0 - 0.6f), 0.9f);
            Sandbags(bags, "Corner_NE_A", new Vector3(19.6f, 0f, 40.8f), new Vector3(22.3f, 0f, 40.8f), 1.1f);
            Sandbags(bags, "Corner_NE_B", new Vector3(19.6f, 0f, 40.8f), new Vector3(19.6f, 0f, 39.3f), 1.1f);
            Sandbags(bags, "Mast", new Vector3(15.6f, 0f, 2.6f), new Vector3(15.6f, 0f, 9.4f), 0.9f);
        }

        private static void Sandbags(Transform parent, string name, Vector3 a, Vector3 b, float height)
        {
            var length = Vector3.Distance(a, b);
            var dir = (b - a) / length;
            var rotation = Quaternion.LookRotation(dir, Vector3.up);
            var center = (a + b) * 0.5f + new Vector3(0f, FloorTop + height * 0.5f, 0f);
            GrayboxKit.Box(parent, name, center, new Vector3(0.6f, height, length + 0.5f), GrayMat.Props, true, rotation);
        }

        private static void BuildRooms(Transform w, Transform markers)
        {
            var barracks = GrayboxKit.Group(w, "Barracks").transform;
            var bunkZ = new[] { 21.6f, 24f, 29.4f, 32.4f };
            for (var i = 0; i < bunkZ.Length; i++)
                Crate(barracks, $"Bunk_{i}", new Vector3(4.9f, 0f, bunkZ[i]), new Vector3(0.9f, 1.6f, 2f), 0f, InnerFloor, GrayMat.Wood);
            Crate(barracks, "Table", new Vector3(6.9f, 0f, 23.6f), new Vector3(0.8f, 0.75f, 1.5f), 0f, InnerFloor, GrayMat.Wood);
            for (var i = 0; i < 3; i++)
                Crate(barracks, $"Locker_{i}", new Vector3(CorridorX0 - Partition - 0.25f, 0f, 30.2f + i * 0.62f), new Vector3(0.5f, 1.9f, 0.6f), 0f, InnerFloor, GrayMat.Metal);

            var radio = GrayboxKit.Group(w, "RadioRoom").transform;
            Crate(radio, "Transmitter_Vesper", new Vector3(BunkerX1 - Wall - 0.45f, 0f, RadioDoorZ), new Vector3(0.9f, 2f, 2f), 0f, InnerFloor, GrayMat.Metal);
            GrayboxKit.Cylinder(radio, "Transmitter_Antenna", new Vector3(BunkerX1 - Wall - 0.45f, InnerFloor + 2.3f, RadioDoorZ + 0.7f), 0.04f, 0.6f, GrayMat.Metal, false);
            Crate(radio, "Desk", new Vector3(12.4f, 0f, 21f), new Vector3(1.6f, 0.75f, 0.7f), 0f, InnerFloor, GrayMat.Wood);
            Crate(radio, "Rack_A", new Vector3(BunkerX1 - Wall - 0.3f, 0f, 21.2f), new Vector3(0.6f, 2f, 1f), 0f, InnerFloor, GrayMat.Metal);
            Crate(radio, "Rack_B", new Vector3(BunkerX1 - Wall - 0.3f, 0f, 25.8f), new Vector3(0.6f, 2f, 1f), 0f, InnerFloor, GrayMat.Metal);
            GrayboxKit.Marker(markers, "Marker_Transmitter", w.TransformPoint(new Vector3(14.2f, InnerFloor, RadioDoorZ)), Quaternion.LookRotation(w.right));

            var infirmary = GrayboxKit.Group(w, "Infirmary").transform;
            foreach (var z in new[] { 27.9f, 30.2f, 32.5f })
                Crate(infirmary, $"Bed_{z:0}", new Vector3(14.55f, 0f, z), new Vector3(2f, 0.6f, 0.9f), 0f, InnerFloor, GrayMat.Props);
            Crate(infirmary, "Cabinet", new Vector3(CorridorX1 + Partition + 0.3f, 0f, 32.6f), new Vector3(0.6f, 1.8f, 1.2f), 0f, InnerFloor, GrayMat.Metal);
            Crate(infirmary, "SideTable", new Vector3(13.2f, 0f, 31.35f), new Vector3(0.6f, 0.75f, 0.5f), 0f, InnerFloor, GrayMat.Wood);
        }

        private static void Crate(Transform parent, string name, Vector3 baseCenter, Vector3 size, float yaw, float floor, GrayMat mat = GrayMat.Wood)
        {
            var center = new Vector3(baseCenter.x, floor + baseCenter.y + size.y * 0.5f, baseCenter.z);
            GrayboxKit.Box(parent, name, center, size, mat, true, Quaternion.Euler(0f, yaw, 0f));
        }

        private static void AddMarker(Transform w, Transform markers, string name, Vector3 local, float yaw, bool body)
        {
            var position = w.TransformPoint(local);
            var rotation = w.rotation * Quaternion.Euler(0f, yaw, 0f);
            var props = w.Find("Props") ?? GrayboxKit.Group(w, "Props").transform;
            if (body)
                GrayboxKit.Body(props, "Body", position, rotation.eulerAngles.y);
            else
                GrayboxKit.Note(props, "Note", position, rotation.eulerAngles.y);
            GrayboxKit.Marker(markers, name, position, rotation);
        }
    }
}
