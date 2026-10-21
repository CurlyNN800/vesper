using Unity.AI.Navigation;
using UnityEditor;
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

        private const float DigX0 = 3.9f;
        private const float DigX1 = 16.4f;
        private const float DigZ0 = RampStart - 0.4f;
        private const float DigZ1 = BunkerZ1 + 0.4f;

        public static float YardZ0(LevelLayout layout) => -layout.baseGateOffset;

        public static void Build(Scene scene, LevelLayout layout)
        {
            var segment = layout.baseTrack;
            var hangarStart = layout.BaseHangarStart;
            if (!layout.IsStraightAndFlat(segment, layout.BaseGateDistance - 6f, segment.length))
                Debug.LogWarning("[Graybox] Двор базы в LevelLayout попадает на кривую или уклон.");

            var root = GrayboxKit.BeginRoot(scene, RootName);
            var t = root.transform;

            GrayboxKit.Progress(Title, "Rails", 0.2f);
            GrayboxTrack.Build(t, layout, segment, true);

            var pose = layout.Evaluate(segment, hangarStart);
            var walkable = GrayboxKit.Frame(t, "Walkable", pose.position, pose.FlatRotation);
            var markers = GrayboxKit.Group(t, "Markers").transform;
            var lights = GrayboxKit.Frame(t, "Lights", pose.position, pose.FlatRotation).transform;
            var w = walkable.transform;

            GrayboxKit.Progress(Title, "Bunker", 0.5f);
            BuildYardSlab(w, layout);
            BuildBunker(w);
            BuildEarthCover(w);
            BuildRamp(w);

            GrayboxKit.Progress(Title, "Props", 0.7f);
            BuildBufferStop(w, segment.length - hangarStart);
            BuildYardProps(w);
            BuildRooms(w, markers);

            var end = layout.Evaluate(segment, segment.length - 1f);
            GrayboxKit.Marker(markers, "Marker_TrackEnd", end.position, end.FlatRotation);
            GrayboxKit.Marker(markers, "Marker_DisembarkPoint", w.TransformPoint(new Vector3(2.2f, FloorTop, segment.length - hangarStart - 3f)),
                Quaternion.LookRotation(pose.Right));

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

            var zone = GrayboxKit.Frame(t, "LeashFreeZone", w.TransformPoint(new Vector3((YardX0 + YardX1) * 0.5f, 1f, (YardZ0(layout) + YardZ1) * 0.5f)), w.rotation);
            zone.AddComponent<LeashFreeZone>().Setup(new Vector3(YardX1 - YardX0 + 3f, 14f, YardZ1 - YardZ0(layout) + 3f));

            var surface = walkable.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3((YardX0 + YardX1) * 0.5f, 0f, (YardZ0(layout) + YardZ1) * 0.5f);
            surface.size = new Vector3(YardX1 - YardX0 + 2f, 8f, YardZ1 - YardZ0(layout) + 2f);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.08f;

            foreach (Transform child in t)
            {
                if (child == markers || child == lights || child == zone.transform)
                    continue;
                GrayboxKit.MarkStatic(child.gameObject);
            }

            GrayboxKit.EndRoot(scene, root);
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

        private static readonly float[] ApproachLaterals =
        {
            -1f, -0.8f, -0.64f, -0.5f, -0.4f, -0.31f, -0.24f, -0.18f, -0.13f, -0.09f, -0.06f, -0.04f, 0f,
            0.04f, 0.06f, 0.09f, 0.13f, 0.18f, 0.24f, 0.31f, 0.4f, 0.5f, 0.64f, 0.8f, 1f
        };

        private const float ApproachHalfWidth = 95f;
        private const float GroundStep = 4f;
        private const float GroundChunk = 50f;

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

        private static Vector3 YardLocal(LevelLayout layout, Vector3 world)
        {
            var pose = layout.Evaluate(layout.baseTrack, layout.BaseHangarStart);
            return Quaternion.Inverse(pose.FlatRotation) * (world - pose.position);
        }

        internal static bool IsInsidePerimeter(LevelLayout layout, Vector3 world)
        {
            var local = YardLocal(layout, world);
            return local.x > YardX0 - 2f && local.x < YardX1 + 2f && local.z > YardZ0(layout) - 2f && local.z < YardZ1 + 2f;
        }

        public static Vector3 MastTop(LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.baseTrack, layout.BaseHangarStart);
            return pose.position + pose.FlatRotation * new Vector3(MastX, FloorTop + MastHeight + 5.2f, MastZ);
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
            BuildFence(approach, w, layout);
            BuildFloodlights(approach, lights, w, layout);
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
            var yardStart = layout.BaseHangarStart;
            var index = 0;
            for (var from = from0; from < to0 - 0.01f; from += GroundChunk)
            {
                var to = Mathf.Min(to0, from + GroundChunk);
                var rows = Mathf.Max(2, Mathf.CeilToInt((to - from) / GroundStep) + 1);
                var origin = layout.Evaluate(layout.baseTrack, from).position;
                var points = new Vector3[rows, ApproachLaterals.Length];
                var rowS = new float[rows];
                for (var i = 0; i < rows; i++)
                {
                    var s = Mathf.Lerp(from, to, i / (rows - 1f));
                    rowS[i] = s;
                    for (var j = 0; j < ApproachLaterals.Length; j++)
                        points[i, j] = ApproachGround(layout, s, ApproachLaterals[j] * ApproachHalfWidth) - origin;
                }

                bool Dug(int i, int j)
                {
                    var z0 = rowS[i] - yardStart;
                    var z1 = rowS[i + 1] - yardStart;
                    var x0 = ApproachLaterals[j] * ApproachHalfWidth;
                    var x1 = ApproachLaterals[j + 1] * ApproachHalfWidth;
                    return z1 > DigZ0 && z0 < DigZ1 && x1 > DigX0 && x0 < DigX1;
                }

                var builder = new MeshBuilder(1);
                builder.AddGrid(0, points, Dug);
                var mesh = builder.ToMesh($"Base_Ground_{index:00}", true);
                GrayboxKit.MeshObject(group, $"Ground_{index:00}", origin, mesh, material, true);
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

            GrayboxKit.BoxMinMax(bunker, "Roof", new Vector3(BunkerX0 - 0.2f, Ceiling, BunkerZ0 - 0.2f), new Vector3(BunkerX1 + 0.2f, RoofTop, BunkerZ1 + 0.2f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(bunker, "Visor", new Vector3(TrenchX0 - 0.5f, RoofTop - 0.25f, BunkerZ0 - 1.4f), new Vector3(TrenchX1 + 0.5f, RoofTop, BunkerZ0 - 0.2f),
                GrayMat.Concrete);

            var door = GrayboxKit.Group(bunker, "BlastDoor").transform;
            GrayboxKit.BoxMinMax(door, "Frame_L", new Vector3(DoorX - FrontDoorWidth * 0.5f - 0.15f, InnerFloor, BunkerZ0 - 0.1f),
                new Vector3(DoorX - FrontDoorWidth * 0.5f, InnerFloor + 2.35f, BunkerZ0 + 0.05f), GrayMat.Metal);
            GrayboxKit.BoxMinMax(door, "Frame_R", new Vector3(DoorX + FrontDoorWidth * 0.5f, InnerFloor, BunkerZ0 - 0.1f),
                new Vector3(DoorX + FrontDoorWidth * 0.5f + 0.15f, InnerFloor + 2.35f, BunkerZ0 + 0.05f), GrayMat.Metal);
            GrayboxKit.BoxMinMax(door, "Frame_Top", new Vector3(DoorX - FrontDoorWidth * 0.5f - 0.15f, InnerFloor + 2.2f, BunkerZ0 - 0.1f),
                new Vector3(DoorX + FrontDoorWidth * 0.5f + 0.15f, InnerFloor + 2.35f, BunkerZ0 + 0.05f), GrayMat.Metal);
            var hinge = new Vector3(DoorX - FrontDoorWidth * 0.5f - 0.05f, InnerFloor, BunkerZ0 - 0.15f);
            var leaf = GrayboxKit.Frame(door, "Leaf", w.TransformPoint(hinge), w.rotation * Quaternion.Euler(0f, 95f, 0f)).transform;
            GrayboxKit.Box(leaf, "Plate", new Vector3(FrontDoorWidth * 0.5f, 1.1f, -0.1f), new Vector3(FrontDoorWidth, 2.15f, 0.2f), GrayMat.Metal);
            GrayboxKit.Box(leaf, "Wheel", new Vector3(FrontDoorWidth * 0.55f, 1.15f, -0.24f), new Vector3(0.45f, 0.45f, 0.06f), GrayMat.Metal, false);
            for (var i = 0; i < 3; i++)
                GrayboxKit.Box(leaf, $"Dog_{i}", new Vector3(FrontDoorWidth - 0.05f, 0.4f + i * 0.7f, -0.12f), new Vector3(0.18f, 0.12f, 0.12f), GrayMat.Metal, false);
        }

        private static void BuildEarthCover(Transform w)
        {
            var earth = GrayboxKit.Group(w, "EarthCover").transform;
            GrayboxKit.BoxMinMax(earth, "Roof_Sod", new Vector3(BunkerX0 + 0.3f, RoofTop, BunkerZ0 + 1.2f), new Vector3(BunkerX1, RoofTop + 0.35f, BunkerZ1 + 0.2f), GrayMat.Ground);
            GrayboxKit.BoxMinMax(earth, "Core_East", new Vector3(BunkerX1, FloorTop, BunkerZ0 - 0.5f), new Vector3(BunkerX1 + 2f, RoofTop - 0.6f, BunkerZ1 + 2.2f), GrayMat.Ground);
            GrayboxKit.BoxMinMax(earth, "Core_North", new Vector3(BunkerX0 + 1f, FloorTop, BunkerZ1), new Vector3(BunkerX1 + 2f, RoofTop - 0.6f, BunkerZ1 + 2f), GrayMat.Ground);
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

            GrayboxKit.Box(parent, name, center, size, GrayMat.Ground, true, rotation);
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
                new[] { GrayboxKit.Mat(GrayMat.Concrete), GrayboxKit.Mat(GrayMat.Metal) }, false);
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

            GrayboxKit.MeshObject(mast, "Lattice", mast.position, lattice.ToMesh("Base_MastLattice"), new[] { GrayboxKit.Mat(GrayMat.Metal) }, false);

            GrayboxKit.Cylinder(mast, "Antenna", new Vector3(0f, MastHeight + 2.5f, 0f), 0.06f, 5f, GrayMat.Metal, false);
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

        private static void BuildBufferStop(Transform w, float trackLength)
        {
            var stop = GrayboxKit.Group(w, "BufferStop").transform;
            GrayboxKit.BoxMinMax(stop, "Frame", new Vector3(-1.2f, FloorTop, trackLength), new Vector3(1.2f, 1.1f, trackLength + 0.4f), GrayMat.Metal);
            GrayboxKit.Box(stop, "Bumper_L", new Vector3(-0.8f, 0.7f, trackLength - 0.15f), new Vector3(0.35f, 0.35f, 0.3f), GrayMat.Marker);
            GrayboxKit.Box(stop, "Bumper_R", new Vector3(0.8f, 0.7f, trackLength - 0.15f), new Vector3(0.35f, 0.35f, 0.3f), GrayMat.Marker);
            GrayboxKit.BoxMinMax(stop, "Block", new Vector3(-1.5f, FloorTop, trackLength + 0.4f), new Vector3(1.5f, 0.9f, trackLength + 1.6f), GrayMat.Concrete);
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
