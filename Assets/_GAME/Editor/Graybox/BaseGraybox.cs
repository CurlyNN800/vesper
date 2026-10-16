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
            var root = GrayboxKit.BeginRoot(scene, RootName);
            var t = root.transform;

            GrayboxKit.Progress(Title, "Rails", 0.2f);
            GrayboxTrack.Build(t, layout, segment, false);

            var pose = layout.Evaluate(segment, 0f);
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
            BuildBufferStop(w, segment.length);
            BuildHangarCover(w);
            BuildRooms(w, markers);

            var end = layout.Evaluate(segment, segment.length - 1f);
            GrayboxKit.Marker(markers, "Marker_TrackEnd", end.position, end.FlatRotation);
            GrayboxKit.Marker(markers, "Marker_DisembarkPoint", w.TransformPoint(new Vector3(2.2f, FloorTop, segment.length - 3f)),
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
