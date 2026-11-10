using UnityEngine;
using UnityEngine.Rendering;
using Vesper.Atmosphere;
using Vesper.Level;
using static Vesper.Graybox.ForestFeatures;

namespace Vesper.Graybox
{
    internal static class ForestSpots
    {
        public const string BeaconGroup = "DistantBeacon";

        private static readonly Vector3 HutNoteLocal = new Vector3(1.1f, 0.9f, -1.1f);
        private static readonly Vector3 HutDoorNoteLocal = new Vector3(-HutHalfWidth - 0.072f, 1.45f, -1f);
        private static readonly Vector3 HutAmmoLocal = new Vector3(1.6f, 1.12f, 1.2f);

        private static readonly Vector2[] SwampSpawns =
        {
            new Vector2(199f, 19f)
        };

        public static void Build(Transform parent, LevelLayout layout)
        {
            BuildHut(parent, layout);
            BuildSwampWater(parent, layout);
            BuildFork(parent, layout);
            BuildBooth(parent, layout);
            BuildDistantBeacon(parent, layout);
        }

        public static void HutFrame(LevelLayout layout, out Vector3 position, out Quaternion rotation)
        {
            position = ForestGraybox.GroundPoint(layout, HutS, HutLateral);
            rotation = layout.Evaluate(layout.forest, HutS).FlatRotation;
        }

        private static void BuildHut(Transform parent, LevelLayout layout)
        {
            HutFrame(layout, out var position, out var rotation);
            var hut = GrayboxKit.Frame(parent, "LinemanHut", position, rotation).transform;
            const float hx = HutHalfWidth;
            const float hz = HutHalfLength;
            const float wall = 0.2f;
            const float floor = 0.15f;
            const float top = 2.5f;

            GrayboxKit.BoxMinMax(hut, "Floor", new Vector3(-hx, -0.3f, -hz), new Vector3(hx, floor, hz), GrayMat.Wood);
            GrayboxKit.WallAlongZ(hut, "Wall_Track", -hx, -hx + wall, -hz, hz, floor, top, GrayMat.Wood, new Vector3(0f, 1f, 2.1f));
            GrayboxKit.BoxMinMax(hut, "Wall_Back_Low", new Vector3(hx - wall, floor, -hz), new Vector3(hx, 1f, hz), GrayMat.Wood);
            GrayboxKit.BoxMinMax(hut, "Wall_Back_High", new Vector3(hx - wall, 1.8f, -hz), new Vector3(hx, top, hz), GrayMat.Wood);
            GrayboxKit.BoxMinMax(hut, "Wall_Back_A", new Vector3(hx - wall, 1f, -hz), new Vector3(hx, 1.8f, -0.5f), GrayMat.Wood);
            GrayboxKit.BoxMinMax(hut, "Wall_Back_B", new Vector3(hx - wall, 1f, 0.5f), new Vector3(hx, 1.8f, hz), GrayMat.Wood);
            GrayboxKit.BoxMinMax(hut, "Wall_North", new Vector3(-hx, floor, hz - wall), new Vector3(hx, top, hz), GrayMat.Wood);
            GrayboxKit.BoxMinMax(hut, "Wall_South", new Vector3(-hx, floor, -hz), new Vector3(hx, top, -hz + wall), GrayMat.Wood);

            foreach (var side in new[] { -1f, 1f })
                GrayboxKit.Box(hut, side < 0f ? "Roof_Track" : "Roof_Back", new Vector3(side * 1.18f, 2.98f, 0f), new Vector3(2.75f, 0.12f, hz * 2f + 0.7f),
                    GrayMat.Wood, false, Quaternion.Euler(0f, 0f, -side * 25f));
            GrayboxKit.BoxMinMax(hut, "Gable_North", new Vector3(-hx, top, hz - wall), new Vector3(hx, 3.45f, hz), GrayMat.Wood, false);
            GrayboxKit.BoxMinMax(hut, "Gable_South", new Vector3(-hx, top, -hz), new Vector3(hx, 3.45f, -hz + wall), GrayMat.Wood, false);

            var inside = GrayboxKit.Group(hut, "Inside").transform;
            GrayboxKit.Box(inside, "Table", new Vector3(1.1f, floor + 0.375f, -1.1f), new Vector3(0.7f, 0.75f, 1.1f), GrayMat.Wood);
            GrayboxKit.Box(inside, "Stool", new Vector3(0.45f, floor + 0.22f, -1.1f), new Vector3(0.35f, 0.44f, 0.35f), GrayMat.Wood);
            GrayboxKit.BoxMinMax(inside, "Bunk", new Vector3(-1.75f, floor, 1.15f), new Vector3(0.4f, floor + 0.45f, 1.95f), GrayMat.Wood);
            GrayboxKit.BoxMinMax(inside, "Shelf", new Vector3(1.42f, 1.05f, 0.7f), new Vector3(1.8f, 1.1f, 1.95f), GrayMat.Wood);
            GrayboxKit.BoxMinMax(inside, "Stove", new Vector3(-1.75f, floor, -1.95f), new Vector3(-1.15f, floor + 0.8f, -1.35f), GrayMat.Metal);
            GrayboxKit.Cylinder(inside, "Stove_Pipe", new Vector3(-1.45f, 2.3f, -1.65f), 0.07f, 2.9f, GrayMat.Metal, false);
            GrayboxKit.Box(inside, "AmmoBox", HutAmmoLocal + new Vector3(0f, 0.08f, 0f), new Vector3(0.28f, 0.16f, 0.42f), GrayMat.Metal, false);
            GrayboxKit.Note(inside, "Note", hut.TransformPoint(HutNoteLocal), rotation.eulerAngles.y + 12f);

            var outside = GrayboxKit.Group(hut, "Outside").transform;
            GrayboxKit.BoxMinMax(outside, "Door_Leaf", new Vector3(-hx - 0.07f, floor, -1.45f), new Vector3(-hx - 0.03f, floor + 2f, -0.55f), GrayMat.Wood);
            GrayboxKit.Box(outside, "Door_Handle", new Vector3(-hx - 0.1f, floor + 1f, -1.32f), new Vector3(0.04f, 0.04f, 0.12f), GrayMat.Metal, false);
            GrayboxKit.BoxMinMax(outside, "Step", new Vector3(-hx - 0.6f, -0.3f, -0.6f), new Vector3(-hx, 0.08f, 0.6f), GrayMat.Wood);
            GrayboxKit.BoxMinMax(outside, "Bench", new Vector3(-hx - 0.45f, 0f, 0.9f), new Vector3(-hx - 0.1f, 0.45f, 2f), GrayMat.Wood);
            GrayboxKit.BoxMinMax(outside, "Woodpile", new Vector3(hx + 0.05f, -0.1f, -1.6f), new Vector3(hx + 0.6f, 0.9f, 1.2f), GrayMat.TreeTrunk);
            GrayboxKit.Box(outside, "Sign_Post", new Vector3(-hx - 1.6f, 0.9f, -1.8f), new Vector3(0.08f, 1.8f, 0.08f), GrayMat.Wood);
            GrayboxKit.Box(outside, "Sign_Board", new Vector3(-hx - 1.6f, 1.75f, -1.8f), new Vector3(0.04f, 0.35f, 0.7f), GrayMat.Wood, false);
        }

        private static void BuildSwampWater(Transform parent, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, "Swamp").transform;
            const float step = 4f;
            var from = SwampStart - 2f;
            var to = SwampEnd + 2f;
            var rows = Mathf.CeilToInt((to - from) / step) + 1;
            const int columns = 17;
            var halfWidth = SwampHalfWidth + 6f;
            var origin = layout.Evaluate(layout.forest, from).position;
            var points = new Vector3[rows, columns];
            for (var i = 0; i < rows; i++)
            {
                var s = Mathf.Lerp(from, to, i / (rows - 1f));
                var pose = layout.Evaluate(layout.forest, s);
                var waterY = WaterY(layout, s);
                for (var j = 0; j < columns; j++)
                {
                    var lateral = Mathf.Lerp(-halfWidth, halfWidth, j / (columns - 1f));
                    var p = pose.position + pose.Right * lateral;
                    p.y = waterY;
                    points[i, j] = p - origin;
                }
            }

            var builder = new MeshBuilder(1);
            builder.AddGrid(0, points);
            var water = GrayboxKit.MeshObject(group, "Water", origin, builder.ToMesh("Forest_SwampWater", true), new[] { GrayboxKit.Mat(GrayMat.Water) }, false, false);
            water.GetComponent<MeshRenderer>().receiveShadows = true;
        }

        private static void BuildFork(Transform parent, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, "Fork").transform;
            var branch = Branch(layout);
            GrayboxTrack.Build(group, layout, branch, true);

            var fork = layout.Evaluate(layout.forest, ForkS - 3f);
            var stand = GrayboxKit.Frame(group, "SwitchStand", fork.position + fork.Right * -2.4f, fork.FlatRotation).transform;
            var bed = GrayboxTrack.BedDepth;
            GrayboxKit.Box(stand, "Base", new Vector3(0f, -bed + 0.15f, 0f), new Vector3(0.5f, 0.3f, 0.7f), GrayMat.Metal);
            GrayboxKit.Box(stand, "Lever", new Vector3(0f, -bed + 0.7f, 0.1f), new Vector3(0.05f, 0.9f, 0.05f), GrayMat.Metal, false, Quaternion.Euler(25f, 0f, 0f));
            GrayboxKit.Box(stand, "Weight", new Vector3(0f, -bed + 0.4f, -0.25f), new Vector3(0.18f, 0.18f, 0.18f), GrayMat.Metal, false);
            GrayboxKit.Box(stand, "Rod", new Vector3(1.25f, -bed + 0.08f, 0f), new Vector3(2.1f, 0.05f, 0.05f), GrayMat.Metal, false);

            var end = layout.Evaluate(branch, branch.length);
            var stop = GrayboxKit.Frame(group, "Branch_End", end.position, end.FlatRotation).transform;
            GrayboxKit.Box(stop, "Buffer_Fallen", new Vector3(0.4f, -bed + 0.25f, 0.6f), new Vector3(2.2f, 0.3f, 0.3f), GrayMat.Wood, true,
                Quaternion.Euler(0f, 18f, 70f));
            GrayboxKit.Box(stop, "Buffer_Post", new Vector3(-0.9f, -bed + 0.3f, 0.4f), new Vector3(0.2f, 0.6f + bed, 0.2f), GrayMat.Wood);
        }

        private static void BuildBooth(Transform parent, LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.forest, BoothS);
            var ground = ForestGraybox.GroundPoint(layout, BoothS, BoothLateral);
            var booth = GrayboxKit.Frame(parent, "SwitchmanBooth", ground, pose.FlatRotation).transform;
            const float h = BoothHalf;
            const float wall = 0.2f;
            const float top = 2.6f;

            GrayboxKit.BoxMinMax(booth, "Plinth", new Vector3(-h - 0.2f, -0.4f, -h - 0.2f), new Vector3(h + 0.2f, 0.2f, h + 0.2f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(booth, "Wall_Track_Low", new Vector3(h - wall, 0.2f, -h), new Vector3(h, 1.05f, h), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(booth, "Wall_Track_High", new Vector3(h - wall, 1.95f, -h), new Vector3(h, top, h), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(booth, "Wall_Track_Pier", new Vector3(h - wall, 1.05f, -0.15f), new Vector3(h, 1.95f, 0.15f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(booth, "Wall_Back", new Vector3(-h, 0.2f, -h), new Vector3(-h + wall, top, h), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(booth, "Wall_North", new Vector3(-h, 0.2f, h - wall), new Vector3(h, top, h), GrayMat.Concrete);
            GrayboxKit.WallAlongX(booth, "Wall_South", -h, -h + wall, -h, h, 0.2f, top, GrayMat.Concrete, new Vector3(-0.3f, 0.9f, 2.1f));
            GrayboxKit.Box(booth, "Roof", new Vector3(0f, top + 0.12f, 0f), new Vector3(h * 2f + 0.6f, 0.12f, h * 2f + 0.6f), GrayMat.Metal, false,
                Quaternion.Euler(0f, 0f, 6f));
            GrayboxKit.BoxMinMax(booth, "LeverFrame", new Vector3(0.3f, 0.2f, -0.8f), new Vector3(0.9f, 0.95f, 0.8f), GrayMat.Metal);
            for (var i = 0; i < 4; i++)
                GrayboxKit.Box(booth, $"Lever_{i}", new Vector3(0.6f, 1.25f, -0.6f + i * 0.4f), new Vector3(0.04f, 0.6f, 0.04f), GrayMat.Metal, false,
                    Quaternion.Euler(i % 2 == 0 ? 20f : -15f, 0f, 0f));
            GrayboxKit.Box(booth, "Lamp_Bracket", new Vector3(h + 0.25f, 2.3f, 0.7f), new Vector3(0.5f, 0.05f, 0.05f), GrayMat.Metal, false);
        }

        public static Vector3 MastViewPosition(LevelLayout layout) => ForestGraybox.GroundPoint(layout, MastViewS, MastViewLateral);

        public static Vector3 DistantBeaconDirection(LevelLayout layout)
        {
            var from = MastViewPosition(layout);
            var mast = BaseGraybox.MastTop(layout) - from;
            mast.y = 0f;
            return mast.sqrMagnitude > 1f ? mast.normalized : layout.Evaluate(layout.forest, MastViewS).FlatForward;
        }

        private static void BuildDistantBeacon(Transform parent, LevelLayout layout)
        {
            var group = GrayboxKit.Group(parent, BeaconGroup).transform;
            var from = MastViewPosition(layout);
            var dir = DistantBeaconDirection(layout);
            const float distance = 320f;
            var top = from + dir * distance + Vector3.up * (distance * Mathf.Tan(8.5f * Mathf.Deg2Rad));
            var mid = from + dir * distance + Vector3.up * (distance * Mathf.Tan(5.6f * Mathf.Deg2Rad));
            Beacon(group, "Top", top, 16f, new Color(6f, 0.35f, 0.2f));
            Beacon(group, "Mid", mid, 10f, new Color(3.5f, 0.2f, 0.12f));
        }

        private static void Beacon(Transform group, string name, Vector3 position, float size, Color color)
        {
            var halo = GrayboxKit.Halo(group, $"Beacon_{name}", position, GrayboxKit.GlowMat($"BeaconFar_{name}", color, size, 0.93f), size);
            halo.shadowCastingMode = ShadowCastingMode.Off;
            halo.gameObject.AddComponent<BeaconBlink>().Setup(null, null, Color.black, halo, color);
        }

        public static void BuildMarkers(Transform markers, LevelLayout layout)
        {
            var hutPose = layout.Evaluate(layout.forest, HutS);
            GrayboxKit.Marker(markers, "Marker_HutStop", hutPose.position, hutPose.FlatRotation);
            HutFrame(layout, out var hutPosition, out var hutRotation);
            var frame = Matrix4x4.TRS(hutPosition, hutRotation, Vector3.one);
            GrayboxKit.Marker(markers, "Marker_HutNote", frame.MultiplyPoint3x4(HutNoteLocal), hutRotation * Quaternion.Euler(0f, 90f, 0f));
            GrayboxKit.Marker(markers, "Marker_HutDoorNote", frame.MultiplyPoint3x4(HutDoorNoteLocal), Quaternion.LookRotation(hutRotation * Vector3.left));
            GrayboxKit.Marker(markers, "Marker_HutAmmo", frame.MultiplyPoint3x4(HutAmmoLocal), hutRotation * Quaternion.Euler(0f, 90f, 0f));

            foreach (var spawn in SwampSpawns)
            {
                var pose = layout.Evaluate(layout.forest, spawn.x);
                var facing = spawn.y > 0f ? -pose.Right : pose.Right;
                GrayboxKit.Marker(markers, "Marker_MutantSpawn", ForestGraybox.GroundPoint(layout, spawn.x, spawn.y), Quaternion.LookRotation(facing));
            }

            GrayboxKit.Marker(markers, "Marker_MastView", MastViewPosition(layout), Quaternion.LookRotation(DistantBeaconDirection(layout)));
        }
    }
}
