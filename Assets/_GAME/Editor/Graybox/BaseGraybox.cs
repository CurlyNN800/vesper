using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal static class BaseGraybox
    {
        public const string SceneName = "Base";
        public const string RootName = "Base_Graybox";

        private const string Title = "Graybox: Base";
        private const float FloorTop = -GrayboxTrack.RailHeight;
        private const float Wall = 0.3f;
        private const float HangarLeft = -6f;
        private const float HangarRight = 12f;
        private const float RoomsRight = 24f;
        private const float HangarHeight = 8f;
        private const float RoomHeight = 3.5f;
        private const float GateHalfWidth = 3f;
        private const float GateHeight = 6.5f;
        private const float BarracksEnd = 14f;
        private const float RadioEnd = 27f;
        private const float DoorWidth = 1.6f;
        private const float DoorHeight = 2.4f;

        public static void Build(Scene scene, LevelLayout layout)
        {
            var segment = layout.baseTrack;
            var length = layout.baseHangarLength;
            var hangarStart = layout.BaseHangarStart;
            if (!layout.IsStraightAndFlat(segment, layout.BaseGateDistance - 6f, segment.length))
                Debug.LogWarning("[Graybox] Ворота и ангар базы в LevelLayout попадают на кривую или уклон.");

            var root = GrayboxKit.BeginRoot(scene, RootName);
            var t = root.transform;

            GrayboxKit.Progress(Title, "Rails", 0.2f);
            GrayboxTrack.Build(t, layout, segment, true);

            var pose = layout.Evaluate(segment, hangarStart);
            var walkable = GrayboxKit.Frame(t, "Walkable", pose.position, pose.FlatRotation);
            var roof = GrayboxKit.Frame(t, "Roof", pose.position, pose.FlatRotation).transform;
            var markers = GrayboxKit.Group(t, "Markers").transform;
            var lights = GrayboxKit.Frame(t, "Lights", pose.position, pose.FlatRotation).transform;
            var w = walkable.transform;

            GrayboxKit.Progress(Title, "Hangar", 0.5f);
            GrayboxKit.BoxMinMax(w, "Floor", new Vector3(HangarLeft - Wall, FloorTop - 0.5f, 0f), new Vector3(RoomsRight + Wall, FloorTop, length + Wall), GrayMat.Concrete);
            BuildWalls(w, length);
            GrayboxKit.BoxMinMax(roof, "Roof_Hangar", new Vector3(HangarLeft - Wall, FloorTop + HangarHeight, 0f), new Vector3(HangarRight + Wall, FloorTop + HangarHeight + 0.3f, length + Wall), GrayMat.Metal);
            GrayboxKit.BoxMinMax(roof, "Roof_Rooms", new Vector3(HangarRight + Wall, FloorTop + RoomHeight, 0f), new Vector3(RoomsRight + Wall, FloorTop + RoomHeight + 0.2f, length + Wall), GrayMat.Concrete);

            GrayboxKit.Progress(Title, "Props", 0.7f);
            BuildBufferStop(w, segment.length - hangarStart);
            BuildHangarCover(w);
            BuildRooms(w, markers);

            var end = layout.Evaluate(segment, segment.length - 1f);
            GrayboxKit.Marker(markers, "Marker_TrackEnd", end.position, end.FlatRotation);
            GrayboxKit.Marker(markers, "Marker_DisembarkPoint", w.TransformPoint(new Vector3(2.2f, FloorTop, segment.length - hangarStart - 3f)),
                Quaternion.LookRotation(pose.Right));

            AddMarker(w, markers, "Marker_Body", new Vector3(3.5f, FloorTop, 16f), 30f, true);
            AddMarker(w, markers, "Marker_Body", new Vector3(-3.5f, FloorTop, 33f), -60f, true);
            AddMarker(w, markers, "Marker_Body", new Vector3(19.5f, FloorTop, 8f), 10f, true);
            AddMarker(w, markers, "Marker_Body", new Vector3(16f, FloorTop, 11.5f), 95f, true);
            AddMarker(w, markers, "Marker_Body", new Vector3(18f, FloorTop, 23f), -20f, true);
            AddMarker(w, markers, "Marker_Body", new Vector3(22.5f, FloorTop + 0.6f, 33.5f), 90f, true);

            AddMarker(w, markers, "Marker_Note", new Vector3(5f, FloorTop + 1.2f, 10f), 15f, false);
            AddMarker(w, markers, "Marker_Note", new Vector3(17f, FloorTop + 0.75f, 7f), -10f, false);
            AddMarker(w, markers, "Marker_Note", new Vector3(20f, FloorTop + 0.75f, 17f), 5f, false);
            AddMarker(w, markers, "Marker_Note", new Vector3(16f, FloorTop + 0.75f, 31f), 40f, false);

            GrayboxKit.PointLight(lights, "HangarLight_0", lights.TransformPoint(new Vector3(3f, FloorTop + 7f, 12f)), 18f, 2.5f, new Color(0.85f, 0.9f, 1f));
            GrayboxKit.PointLight(lights, "HangarLight_1", lights.TransformPoint(new Vector3(3f, FloorTop + 7f, 28f)), 18f, 2.5f, new Color(0.85f, 0.9f, 1f));
            GrayboxKit.PointLight(lights, "BarracksLight", lights.TransformPoint(new Vector3(18f, FloorTop + 3f, 7f)), 9f, 1.5f, new Color(1f, 0.85f, 0.65f));
            GrayboxKit.PointLight(lights, "RadioLight", lights.TransformPoint(new Vector3(18f, FloorTop + 3f, 20.5f)), 9f, 1.5f, new Color(1f, 0.85f, 0.65f));
            GrayboxKit.PointLight(lights, "InfirmaryLight", lights.TransformPoint(new Vector3(18f, FloorTop + 3f, 33.5f)), 9f, 1.5f, new Color(0.9f, 1f, 0.95f));

            GrayboxKit.Progress(Title, "Approach", 0.85f);
            BuildApproach(t, markers, lights, w, layout);

            var surface = walkable.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            foreach (Transform child in t)
            {
                if (child == markers || child == lights)
                    continue;
                GrayboxKit.MarkStatic(child.gameObject);
            }

            GrayboxKit.EndRoot(scene, root);
        }

        private static readonly float[] ApproachLaterals =
        {
            -1f, -0.8f, -0.64f, -0.5f, -0.4f, -0.31f, -0.24f, -0.18f, -0.13f, -0.09f, -0.06f, -0.04f, 0f,
            0.04f, 0.06f, 0.09f, 0.13f, 0.18f, 0.24f, 0.31f, 0.4f, 0.5f, 0.64f, 0.8f, 1f
        };

        private const float ApproachHalfWidth = 95f;
        private const float GroundStep = 4f;
        private const float GroundChunk = 50f;
        private const float PerimeterLeft = -18f;
        private const float PerimeterRight = 36f;
        private const float PerimeterBack = 58f;
        private const float MastX = 30f;
        private const float MastZ = 20f;
        private const float MastHeight = 45f;

        internal static Vector3 ApproachGround(LevelLayout layout, float s, float lateral)
        {
            var segment = layout.baseTrack;
            var pose = layout.Evaluate(segment, s);
            var point = pose.position + pose.Right * lateral;
            var bed = pose.position.y - GrayboxTrack.BedDepth;
            var portalY = layout.Evaluate(segment, layout.basePortalDistance).position.y - GrayboxTrack.BedDepth;
            var climb = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(layout.basePortalDistance, layout.basePortalDistance + 90f, s));
            var low = portalY - 1.5f - 8f * climb;
            var plateau = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(layout.BaseGateDistance - 35f, layout.BaseGateDistance - 6f, s));
            var top = Mathf.Lerp(4f, 50f, plateau);
            var slope = Mathf.Max(3f, (bed - low) * 1.7f);
            var mask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(top, top + slope, Mathf.Abs(lateral)));
            var noise = (Mathf.PerlinNoise(point.x * 0.03f + 41f, point.z * 0.03f + 7f) - 0.5f) * 3f * mask;
            point.y = Mathf.Lerp(bed, low, mask) + noise;
            return point;
        }

        internal static float LowlandDepth(LevelLayout layout, float s, float lateral)
        {
            var pose = layout.Evaluate(layout.baseTrack, s);
            return pose.position.y - GrayboxTrack.BedDepth - ApproachGround(layout, s, lateral).y;
        }

        internal static bool IsInsidePerimeter(LevelLayout layout, Vector3 world)
        {
            var pose = layout.Evaluate(layout.baseTrack, layout.BaseHangarStart);
            var local = Quaternion.Inverse(pose.FlatRotation) * (world - pose.position);
            return local.x > PerimeterLeft - 2f && local.x < PerimeterRight + 2f && local.z > -layout.baseGateOffset - 2f && local.z < PerimeterBack + 2f;
        }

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
            BuildPerimeter(approach, w, layout);
            BuildFloodlights(approach, lights, w);
            BuildMast(approach, lights, w);

            var exit = layout.Evaluate(segment, portal);
            GrayboxKit.Marker(markers, "Marker_TunnelExit", exit.position, exit.FlatRotation);
            var view = layout.Evaluate(segment, portal + 6f);
            GrayboxKit.Marker(markers, "Marker_BaseView", view.position, view.FlatRotation);
            var gate = layout.Evaluate(segment, layout.BaseGateDistance);
            GrayboxKit.Marker(markers, "Marker_PerimeterGate", gate.position, gate.FlatRotation);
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

        private static void BuildApproachGround(Transform parent, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, "Ground").transform;
            var material = new[] { GrayboxKit.Mat(GrayMat.Ground) };
            var from0 = layout.basePortalDistance - 1f;
            var to0 = layout.baseTrack.length + 45f;
            var index = 0;
            for (var from = from0; from < to0 - 0.01f; from += GroundChunk)
            {
                var to = Mathf.Min(to0, from + GroundChunk);
                var rows = Mathf.Max(2, Mathf.CeilToInt((to - from) / GroundStep) + 1);
                var origin = layout.Evaluate(layout.baseTrack, from).position;
                var points = new Vector3[rows, ApproachLaterals.Length];
                for (var i = 0; i < rows; i++)
                {
                    var s = Mathf.Lerp(from, to, i / (rows - 1f));
                    for (var j = 0; j < ApproachLaterals.Length; j++)
                        points[i, j] = ApproachGround(layout, s, ApproachLaterals[j] * ApproachHalfWidth) - origin;
                }

                var builder = new MeshBuilder(1);
                builder.AddGrid(0, points);
                var mesh = builder.ToMesh($"Base_Ground_{index:00}", true);
                GrayboxKit.MeshObject(group, $"Ground_{index:00}", origin, mesh, material, true);
                index++;
            }
        }

        private static void BuildPerimeter(Transform parent, Transform w, LevelLayout layout)
        {
            var group = GrayboxKit.Frame(parent, "Perimeter", w.position, w.rotation).transform;
            var front = -layout.baseGateOffset;
            var y0 = FloorTop - 1.2f;
            var y1 = FloorTop + 3f;
            const float thick = 0.4f;
            GrayboxKit.WallAlongX(group, "Wall_Front", front - thick, front, PerimeterLeft, PerimeterRight, y0, y1, GrayMat.Concrete,
                new Vector3(0f, 8.6f, 10f));
            GrayboxKit.WallAlongX(group, "Wall_Back", PerimeterBack, PerimeterBack + thick, PerimeterLeft, PerimeterRight, y0, y1, GrayMat.Concrete);
            GrayboxKit.WallAlongZ(group, "Wall_Left", PerimeterLeft - thick, PerimeterLeft, front - thick, PerimeterBack + thick, y0, y1, GrayMat.Concrete);
            GrayboxKit.WallAlongZ(group, "Wall_Right", PerimeterRight, PerimeterRight + thick, front - thick, PerimeterBack + thick, y0, y1, GrayMat.Concrete);

            foreach (var side in new[] { -1f, 1f })
                GrayboxKit.BoxMinMax(group, side < 0 ? "GatePost_L" : "GatePost_R", new Vector3(side * 4.3f - 0.45f, y0, front - 0.65f),
                    new Vector3(side * 4.3f + 0.45f, FloorTop + 4.2f, front + 0.25f), GrayMat.Concrete);
            GrayboxKit.Box(group, "GateLeaf_L", new Vector3(-3.8f, FloorTop + 1.4f, front + 1.9f), new Vector3(0.08f, 2.8f, 3.8f), GrayMat.Metal, true,
                Quaternion.Euler(0f, 12f, 0f));
            GrayboxKit.Box(group, "GateLeaf_R_Fallen", new Vector3(6.4f, FloorTop + 0.2f, front + 2.2f), new Vector3(3.8f, 0.08f, 2.8f), GrayMat.Metal, true,
                Quaternion.Euler(4f, 25f, 6f));
        }

        private static void BuildFloodlights(Transform parent, Transform lights, Transform w)
        {
            var spots = new[]
            {
                new Vector3(PerimeterLeft + 1f, 0f, -18.5f), new Vector3(PerimeterRight - 1f, 0f, -18.5f),
                new Vector3(-7.5f, 0f, -1.5f), new Vector3(13.5f, 0f, -1.5f)
            };
            var group = GrayboxKit.Group(parent, "Floodlights").transform;
            for (var i = 0; i < spots.Length; i++)
            {
                var foot = w.TransformPoint(spots[i] + new Vector3(0f, FloorTop, 0f));
                var height = i < 2 ? 9f : 7.5f;
                var pole = GrayboxKit.Frame(group, $"Floodlight_{i}", foot, w.rotation).transform;
                GrayboxKit.Cylinder(pole, "Pole", new Vector3(0f, height * 0.5f, 0f), 0.12f, height, GrayMat.Metal, false);
                GrayboxKit.Box(pole, "Arm", new Vector3(0f, height, 0.5f), new Vector3(0.1f, 0.1f, 1.1f), GrayMat.Metal, false);
                GrayboxKit.Box(pole, "Head", new Vector3(0f, height - 0.1f, 1f), new Vector3(0.7f, 0.25f, 0.45f), GrayMat.Metal, false);
                var lamp = GrayboxKit.Box(lights, $"Floodlight_{i}_Lamp", Vector3.zero, new Vector3(0.6f, 0.04f, 0.35f), GrayMat.Lamp, false);
                lamp.transform.SetPositionAndRotation(pole.TransformPoint(new Vector3(0f, height - 0.24f, 1f)), w.rotation);
                GrayboxKit.Halo(lights, $"Floodlight_{i}_Halo", pole.TransformPoint(new Vector3(0f, height - 0.45f, 1f)),
                    GrayboxKit.GlowMat("Floodlight", new Color(1.6f, 1.25f, 0.85f), 3.5f, 0.6f), 3.5f);
                var lightGo = new GameObject($"Floodlight_{i}_Spot");
                lightGo.transform.SetParent(lights, false);
                lightGo.transform.SetPositionAndRotation(pole.TransformPoint(new Vector3(0f, height - 0.3f, 1.1f)),
                    w.rotation * Quaternion.Euler(70f, 0f, 0f));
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

            for (var k = 0; k < legs; k++)
                Strut(mast, $"Leg_{k}", Leg(k, 0f), Leg(k, MastHeight), 0.16f);

            var level = 0;
            for (var y = 3f; y < MastHeight - 0.5f; y += 3.5f, level++)
            {
                for (var k = 0; k < legs; k++)
                {
                    var next = (k + 1) % legs;
                    Strut(mast, $"Ring_{level}_{k}", Leg(k, y), Leg(next, y), 0.07f);
                    Strut(mast, $"Diag_{level}_{k}", Leg(k, y), Leg(next, Mathf.Min(MastHeight, y + 3.5f)), 0.05f);
                }
            }

            GrayboxKit.Cylinder(mast, "Antenna", new Vector3(0f, MastHeight + 2.5f, 0f), 0.06f, 5f, GrayMat.Metal, false);
            GrayboxKit.Box(mast, "Dish", new Vector3(0.5f, MastHeight - 6f, 0f), new Vector3(0.15f, 1.6f, 1.6f), GrayMat.Metal, false);
            GrayboxKit.Box(mast, "Cabinet", new Vector3(2.6f, 0.9f, 0f), new Vector3(1f, 1.8f, 1.4f), GrayMat.Metal);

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

        private static void Strut(Transform parent, string name, Vector3 a, Vector3 b, float thickness)
        {
            var dir = b - a;
            GrayboxKit.Box(parent, name, (a + b) * 0.5f, new Vector3(thickness, thickness, dir.magnitude), GrayMat.Metal, false, Quaternion.LookRotation(dir));
        }

        private static void BuildWalls(Transform w, float length)
        {
            var top = FloorTop + HangarHeight;
            var roomTop = FloorTop + RoomHeight;
            var back = length + Wall;

            GrayboxKit.WallAlongZ(w, "Hangar_Left", HangarLeft - Wall, HangarLeft, 0f, back, FloorTop, top, GrayMat.Concrete);
            GrayboxKit.WallAlongX(w, "Hangar_Front", 0f, Wall, HangarLeft - Wall, HangarRight + Wall, FloorTop, top, GrayMat.Concrete,
                new Vector3(0f, GateHalfWidth * 2f, GateHeight));
            GrayboxKit.WallAlongX(w, "Hangar_Back", length, back, HangarLeft - Wall, HangarRight + Wall, FloorTop, top, GrayMat.Concrete);
            GrayboxKit.WallAlongZ(w, "Hangar_Rooms", HangarRight, HangarRight + Wall, Wall, length, FloorTop, top, GrayMat.Concrete,
                new Vector3(BarracksEnd * 0.5f, DoorWidth, DoorHeight),
                new Vector3((BarracksEnd + RadioEnd) * 0.5f, DoorWidth, DoorHeight),
                new Vector3((RadioEnd + length) * 0.5f, DoorWidth, DoorHeight));

            GrayboxKit.WallAlongX(w, "Rooms_Front", 0f, Wall, HangarRight + Wall, RoomsRight + Wall, FloorTop, roomTop, GrayMat.Concrete);
            GrayboxKit.WallAlongX(w, "Rooms_Back", length, back, HangarRight + Wall, RoomsRight + Wall, FloorTop, roomTop, GrayMat.Concrete);
            GrayboxKit.WallAlongZ(w, "Rooms_Outer", RoomsRight, RoomsRight + Wall, Wall, length, FloorTop, roomTop, GrayMat.Concrete);

            var innerDoor = new Vector3(21f, 1.2f, 2.2f);
            GrayboxKit.WallAlongX(w, "Divider_Barracks", BarracksEnd, BarracksEnd + Wall, HangarRight + Wall, RoomsRight, FloorTop, roomTop, GrayMat.Concrete, innerDoor);
            GrayboxKit.WallAlongX(w, "Divider_Radio", RadioEnd, RadioEnd + Wall, HangarRight + Wall, RoomsRight, FloorTop, roomTop, GrayMat.Concrete, innerDoor);
        }

        private static void BuildBufferStop(Transform w, float trackLength)
        {
            var stop = GrayboxKit.Group(w, "BufferStop").transform;
            GrayboxKit.BoxMinMax(stop, "Frame", new Vector3(-1.2f, FloorTop, trackLength), new Vector3(1.2f, 1.1f, trackLength + 0.4f), GrayMat.Metal);
            GrayboxKit.Box(stop, "Bumper_L", new Vector3(-0.8f, 0.7f, trackLength - 0.15f), new Vector3(0.35f, 0.35f, 0.3f), GrayMat.Marker);
            GrayboxKit.Box(stop, "Bumper_R", new Vector3(0.8f, 0.7f, trackLength - 0.15f), new Vector3(0.35f, 0.35f, 0.3f), GrayMat.Marker);
            GrayboxKit.BoxMinMax(stop, "Block", new Vector3(-1.5f, FloorTop, trackLength + 0.4f), new Vector3(1.5f, 0.9f, trackLength + 1.6f), GrayMat.Concrete);
        }

        private static void BuildHangarCover(Transform w)
        {
            var cover = GrayboxKit.Group(w, "Cover").transform;
            Crate(cover, "Crate_0", new Vector3(5f, 0f, 10f), new Vector3(1.2f, 1.2f, 1.2f), 0f);
            Crate(cover, "Crate_1", new Vector3(8.5f, 0f, 13f), new Vector3(1.2f, 1.2f, 1.2f), 20f);
            Crate(cover, "Crate_2", new Vector3(4.5f, 0f, 22f), new Vector3(2.2f, 1f, 1f), 5f);
            Crate(cover, "Crate_3", new Vector3(6.5f, 0f, 31f), new Vector3(1.2f, 1.2f, 1.2f), -10f);
            Crate(cover, "Crate_4", new Vector3(6.5f, 1.2f, 31f), new Vector3(1f, 0.8f, 1f), 25f);
            Crate(cover, "Crate_5", new Vector3(-4f, 0f, 18f), new Vector3(1.4f, 1.3f, 2.4f), 0f);
            Crate(cover, "Crate_6", new Vector3(-4.2f, 0f, 29f), new Vector3(1.2f, 1.2f, 1.2f), 15f);
            GrayboxKit.Cylinder(cover, "Barrel_0", new Vector3(9.5f, FloorTop + 0.45f, 25f), 0.35f, 0.9f, GrayMat.Metal);
            GrayboxKit.Cylinder(cover, "Barrel_1", new Vector3(10.3f, FloorTop + 0.45f, 25.4f), 0.35f, 0.9f, GrayMat.Metal);
            GrayboxKit.Cylinder(cover, "Barrel_2", new Vector3(9.9f, FloorTop + 0.45f, 26.1f), 0.35f, 0.9f, GrayMat.Metal);
        }

        private static void BuildRooms(Transform w, Transform markers)
        {
            var barracks = GrayboxKit.Group(w, "Barracks").transform;
            for (var i = 0; i < 4; i++)
                Crate(barracks, $"Bunk_{i}", new Vector3(22.9f, 0f, 2f + i * 3f), new Vector3(2f, 1.6f, 0.9f), 0f, GrayMat.Wood);
            Crate(barracks, "Table", new Vector3(17f, 0f, 7f), new Vector3(1.5f, 0.75f, 0.8f), 0f, GrayMat.Wood);

            var radio = GrayboxKit.Group(w, "RadioRoom").transform;
            Crate(radio, "Transmitter_Vesper", new Vector3(23.5f, 0f, 20.5f), new Vector3(0.9f, 2f, 2f), 0f, GrayMat.Metal);
            GrayboxKit.Cylinder(radio, "Transmitter_Antenna", new Vector3(23.5f, FloorTop + 2.7f, 21.2f), 0.04f, 1.4f, GrayMat.Metal, false);
            Crate(radio, "Desk", new Vector3(20f, 0f, 17f), new Vector3(1.6f, 0.75f, 0.7f), 0f, GrayMat.Wood);
            GrayboxKit.Marker(markers, "Marker_Transmitter", w.TransformPoint(new Vector3(22.3f, FloorTop, 20.5f)),
                Quaternion.LookRotation(w.right));

            var infirmary = GrayboxKit.Group(w, "Infirmary").transform;
            for (var i = 0; i < 3; i++)
                Crate(infirmary, $"Bed_{i}", new Vector3(22.5f, 0f, 30f + i * 3.5f), new Vector3(2f, 0.6f, 0.9f), 0f, GrayMat.Props);
            Crate(infirmary, "Cabinet", new Vector3(12.8f, 0f, 38.5f), new Vector3(0.6f, 1.8f, 1.2f), 0f, GrayMat.Metal);
            Crate(infirmary, "SideTable", new Vector3(16f, 0f, 31f), new Vector3(0.8f, 0.75f, 0.6f), 0f, GrayMat.Wood);
        }

        private static void Crate(Transform parent, string name, Vector3 baseCenter, Vector3 size, float yaw, GrayMat mat = GrayMat.Wood)
        {
            var center = new Vector3(baseCenter.x, FloorTop + baseCenter.y + size.y * 0.5f, baseCenter.z);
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
