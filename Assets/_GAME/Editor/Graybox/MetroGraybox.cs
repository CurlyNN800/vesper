using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal static class MetroGraybox
    {
        public const string SceneName = "Metro";
        public const string RootName = "Metro_Graybox";

        public const float InnerHalfWidth = 2.5f;
        public const float WallThickness = 0.4f;
        public const float CeilingHeight = 5f;
        public const float SlabThickness = 0.4f;

        private const string Title = "Graybox: Metro";
        private const float PassageDepth = 12f;
        private const float PassageWidth = 3f;
        private const float PassageHeight = 3.5f;
        private const float PlatformEdge = 1.45f;
        private const float PlatformTop = 0.9f;
        private const int PassageCount = 6;

        private static float FloorTop => -GrayboxTrack.BedDepth;
        private static float OuterHalfWidth => InnerHalfWidth + WallThickness;

        public static void Build(Scene scene, LevelLayout layout)
        {
            var segment = layout.metro;
            if (!layout.IsStraightAndFlat(segment, layout.metroStationStart, layout.MetroStationEnd))
                Debug.LogWarning("[Graybox] Станция в LevelLayout попадает на кривую или уклон.");
            if (!layout.IsStraightAndFlat(segment, layout.metroLoopStart, layout.MetroLoopEnd))
                Debug.LogWarning("[Graybox] Петля в LevelLayout попадает на кривую или уклон — модуль нельзя будет повторять.");
            else if (!layout.IsStraightAndFlat(segment, layout.MetroLoopZoneStart, layout.MetroLoopZoneEnd))
                Debug.LogWarning("[Graybox] Полосы до/после петли (metroLoopGuardBehind/Ahead) попадают на кривую или уклон — в момент переноса может быть заметен шов.");

            var root = GrayboxKit.BeginRoot(scene, RootName);
            var t = root.transform;
            var markers = GrayboxKit.Group(t, "Markers").transform;

            GrayboxKit.Progress(Title, "Rails", 0.1f);
            GrayboxTrack.Build(t, layout, segment, true);

            GrayboxKit.Progress(Title, "Tunnel", 0.4f);
            BuildTunnel(t, markers, layout);

            GrayboxKit.Progress(Title, "Station", 0.6f);
            BuildStation(t, markers, layout);

            GrayboxKit.Progress(Title, "Loop", 0.8f);
            BuildLoopModule(t, layout);
            BuildDepotGates(t, markers, layout);

            var turret = layout.Evaluate(segment, layout.metroAmbushStart + 2f);
            GrayboxKit.Marker(markers, "Marker_Turret", turret.position, turret.FlatRotation);
            for (var i = 0; i < 2; i++)
            {
                var behind = layout.Evaluate(segment, layout.metroAmbushStart - 5f - i * 10f);
                GrayboxKit.Marker(markers, "Marker_MutantSpawn", behind.position, Quaternion.LookRotation(behind.FlatForward));
            }

            var stop = layout.Evaluate(segment, layout.metroDarkHourStop);
            GrayboxKit.Marker(markers, "Marker_DarkHourStop", stop.position, stop.FlatRotation);

            foreach (Transform child in t)
            {
                if (child == markers || child.name == "Lights")
                    continue;
                GrayboxKit.MarkStatic(child.gameObject);
            }

            var loopProps = t.Find("LoopModule/LoopProps");
            if (loopProps != null)
            {
                foreach (var prop in loopProps.GetComponentsInChildren<Transform>(true))
                    UnityEditor.GameObjectUtility.SetStaticEditorFlags(prop.gameObject, 0);
            }

            if (layout.MetroLoopZoneEnd - layout.MetroLoopEnd < layout.metroLoopGuardAhead - 0.01f)
                Debug.LogWarning($"[Graybox] После петли до конца метро меньше {layout.metroLoopGuardAhead:0} м — взгляд вперёд в момент переноса может выдать шов.");

            GrayboxKit.EndRoot(scene, root);
        }

        private static void BuildTunnel(Transform parent, Transform markers, LevelLayout layout)
        {
            var segment = layout.metro;
            var group = GrayboxKit.Group(parent, "Tunnel").transform;
            var module = layout.metroModuleLength;

            var passages = new Dictionary<int, int>();
            for (var k = 0; k < PassageCount; k++)
            {
                var s = layout.metroAmbushStart + module + k * module * 2f;
                if (s + module > layout.MetroAmbushEnd + 0.01f)
                    break;
                passages[Mathf.RoundToInt(s / module)] = k % 2 == 0 ? -1 : 1;
            }

            var nicheIndex = Mathf.FloorToInt(layout.metroDarkHourStop / module);

            for (var s = 0f; s < segment.length - 0.01f; s += module)
            {
                var length = Mathf.Min(module, segment.length - s);
                var mid = s + length * 0.5f;
                if (Inside(mid, layout.metroStationStart, layout.MetroStationEnd) || Inside(mid, layout.metroLoopStart, layout.MetroLoopEnd))
                    continue;

                var index = Mathf.RoundToInt(s / module);
                var pose = layout.Evaluate(segment, mid);
                var frame = GrayboxKit.Frame(group, $"Tunnel_{s:000}", pose.position, pose.Rotation).transform;

                var openings = new List<Vector3>[] { new List<Vector3>(), new List<Vector3>() };
                if (passages.TryGetValue(index, out var passageSide))
                    openings[passageSide < 0 ? 0 : 1].Add(new Vector3(0f, PassageWidth, PassageHeight));

                var hasNiche = index == nicheIndex;
                var nicheZ = layout.metroDarkHourStop - mid;
                if (hasNiche)
                    openings[1].Add(new Vector3(nicheZ, 4f, 3f));

                BuildTunnelBoxes(frame, 0f, length + 0.15f, GrayMat.Concrete, openings[0].ToArray(), openings[1].ToArray());

                if (passages.ContainsKey(index))
                {
                    BuildSidePassage(frame, passageSide);
                    var spawnLocal = new Vector3(passageSide * (OuterHalfWidth + PassageDepth - 3.5f), FloorTop, 0f);
                    var facing = frame.TransformDirection(new Vector3(-passageSide, 0f, 0f));
                    facing.y = 0f;
                    GrayboxKit.Marker(markers, "Marker_MutantSpawn", frame.TransformPoint(spawnLocal), Quaternion.LookRotation(facing));
                }

                if (hasNiche)
                    BuildNiche(frame, nicheZ);
            }
        }

        private static bool Inside(float s, float from, float to) => s > from && s < to;

        public static void BuildTunnelBoxes(Transform frame, float zCenter, float length, GrayMat mat, Vector3[] leftOpenings, Vector3[] rightOpenings)
        {
            var z0 = zCenter - length * 0.5f;
            var z1 = zCenter + length * 0.5f;
            var outer = OuterHalfWidth;

            GrayboxKit.BoxMinMax(frame, "Floor", new Vector3(-outer, FloorTop - SlabThickness, z0), new Vector3(outer, FloorTop, z1), mat);
            GrayboxKit.BoxMinMax(frame, "Ceiling", new Vector3(-outer, CeilingHeight, z0), new Vector3(outer, CeilingHeight + SlabThickness, z1), mat);

            var left = Shift(leftOpenings, zCenter);
            var right = Shift(rightOpenings, zCenter);
            GrayboxKit.WallAlongZ(frame, "Wall_L", -outer, -InnerHalfWidth, z0, z1, FloorTop, CeilingHeight, mat, left);
            GrayboxKit.WallAlongZ(frame, "Wall_R", InnerHalfWidth, outer, z0, z1, FloorTop, CeilingHeight, mat, right);
        }

        private static Vector3[] Shift(Vector3[] openings, float zCenter)
        {
            var result = new Vector3[openings.Length];
            for (var i = 0; i < openings.Length; i++)
                result[i] = new Vector3(openings[i].x + zCenter, openings[i].y, openings[i].z);
            return result;
        }

        private static void BuildSidePassage(Transform frame, int side)
        {
            var passage = GrayboxKit.Group(frame, side < 0 ? "Passage_L" : "Passage_R").transform;
            var x0 = side * OuterHalfWidth;
            var x1 = side * (OuterHalfWidth + PassageDepth);
            var halfWidth = PassageWidth * 0.5f;
            var top = FloorTop + PassageHeight;

            GrayboxKit.BoxMinMax(passage, "Floor", new Vector3(x0, FloorTop - SlabThickness, -halfWidth - WallThickness),
                new Vector3(x1, FloorTop, halfWidth + WallThickness), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(passage, "Ceiling", new Vector3(x0, top, -halfWidth - WallThickness),
                new Vector3(x1, top + SlabThickness, halfWidth + WallThickness), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(passage, "Wall_Back", new Vector3(x0, FloorTop, -halfWidth - WallThickness),
                new Vector3(x1, top, -halfWidth), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(passage, "Wall_Front", new Vector3(x0, FloorTop, halfWidth),
                new Vector3(x1, top, halfWidth + WallThickness), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(passage, "Wall_End", new Vector3(x1, FloorTop, -halfWidth),
                new Vector3(x1 + side * WallThickness, top, halfWidth), GrayMat.Concrete);
        }

        private static void BuildNiche(Transform frame, float zCenter)
        {
            var niche = GrayboxKit.Group(frame, "Niche_DarkHour").transform;
            var x0 = OuterHalfWidth;
            var x1 = OuterHalfWidth + 2.5f;
            var z0 = zCenter - 2f;
            var z1 = zCenter + 2f;
            var top = FloorTop + 3f;

            GrayboxKit.BoxMinMax(niche, "Floor", new Vector3(x0, FloorTop - SlabThickness, z0 - WallThickness), new Vector3(x1, FloorTop, z1 + WallThickness), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(niche, "Ceiling", new Vector3(x0, top, z0 - WallThickness), new Vector3(x1, top + SlabThickness, z1 + WallThickness), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(niche, "Wall_Back", new Vector3(x0, FloorTop, z0 - WallThickness), new Vector3(x1, top, z0), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(niche, "Wall_Front", new Vector3(x0, FloorTop, z1), new Vector3(x1, top, z1 + WallThickness), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(niche, "Wall_End", new Vector3(x1, FloorTop, z0), new Vector3(x1 + WallThickness, top, z1), GrayMat.Concrete);
            GrayboxKit.Box(niche, "Bench", new Vector3(x1 - 0.4f, FloorTop + 0.25f, zCenter), new Vector3(0.6f, 0.5f, 2.5f), GrayMat.Wood);
        }

        private static void BuildStation(Transform parent, Transform markers, LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.metro, layout.metroStationStart);
            var station = GrayboxKit.Frame(parent, "Station", pose.position, pose.FlatRotation).transform;
            var length = layout.metroStationLength;
            var outer = OuterHalfWidth;
            const float hallRight = 150f;
            const float hallTop = 6f;

            GrayboxKit.BoxMinMax(station, "Floor", new Vector3(-outer, FloorTop - SlabThickness, 0f), new Vector3(hallRight + WallThickness, FloorTop, length), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(station, "Ceiling", new Vector3(-outer, hallTop, 0f), new Vector3(hallRight + WallThickness, hallTop + SlabThickness, length), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(station, "Wall_L", new Vector3(-outer, FloorTop, 0f), new Vector3(-InnerHalfWidth, hallTop, length), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(station, "Wall_R", new Vector3(hallRight, FloorTop, 0f), new Vector3(hallRight + WallThickness, hallTop, length), GrayMat.Concrete);

            foreach (var end in new[] { (name: "Start", z0: -WallThickness, z1: 0f), (name: "End", z0: length, z1: length + WallThickness) })
            {
                GrayboxKit.BoxMinMax(station, $"EndWall_{end.name}", new Vector3(InnerHalfWidth, FloorTop, end.z0), new Vector3(hallRight + WallThickness, hallTop + SlabThickness, end.z1), GrayMat.Concrete);
                GrayboxKit.BoxMinMax(station, $"Lintel_{end.name}", new Vector3(-outer, CeilingHeight, end.z0), new Vector3(InnerHalfWidth, hallTop + SlabThickness, end.z1), GrayMat.Concrete);
            }

            GrayboxKit.BoxMinMax(station, "Platform", new Vector3(PlatformEdge, FloorTop, 3f), new Vector3(hallRight, PlatformTop, length - 3f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(station, "Platform_EdgeStripe", new Vector3(PlatformEdge, PlatformTop, 3f), new Vector3(PlatformEdge + 0.3f, PlatformTop + 0.01f, length - 3f), GrayMat.Props, false);

            var column = 0;
            for (var z = 8f; z <= length - 8f; z += 9f)
            {
                for (var x = 5.3f; x < hallRight - 2f; x += 10f)
                    GrayboxKit.BoxMinMax(station, $"Column_{column++}", new Vector3(x, PlatformTop, z - 0.3f), new Vector3(x + 0.6f, hallTop, z + 0.3f), GrayMat.Concrete);
            }

            GrayboxKit.Box(station, "Bench_A", new Vector3(11.8f, PlatformTop + 0.25f, 20f), new Vector3(0.6f, 0.5f, 2.2f), GrayMat.Wood);
            GrayboxKit.Box(station, "Bench_B", new Vector3(11.8f, PlatformTop + 0.25f, 50f), new Vector3(0.6f, 0.5f, 2.2f), GrayMat.Wood);
            GrayboxKit.Box(station, "Crate", new Vector3(3.5f, PlatformTop + 0.4f, 28f), new Vector3(0.8f, 0.8f, 0.8f), GrayMat.Wood);

            var bodyPosition = station.TransformPoint(new Vector3(4f, PlatformTop, length * 0.5f));
            GrayboxKit.Body(station, "Body", bodyPosition, pose.yaw + 75f);
            GrayboxKit.Marker(markers, "Marker_Body", bodyPosition, Quaternion.LookRotation(-pose.Right));

            var notePosition = station.TransformPoint(new Vector3(PlatformEdge + 0.15f, PlatformTop, length * 0.5f + 7f));
            GrayboxKit.Note(station, "Note", notePosition, pose.yaw + 10f);
            GrayboxKit.Marker(markers, "Marker_Note", notePosition, Quaternion.LookRotation(-pose.Right));

            var lights = GrayboxKit.Group(parent, "Lights").transform;
            var lightIndex = 0;
            for (var x = 3f; x < hallRight; x += 30f)
            for (var i = 0; i < 3; i++)
                GrayboxKit.PointLight(lights, $"StationLight_{lightIndex++}", station.TransformPoint(new Vector3(x, hallTop - 0.5f, length * (i + 1) / 4f)),
                    20f, 3f, new Color(1f, 0.85f, 0.65f));
        }

        // Модуль петли. Всё в зоне [MetroLoopZoneStart, MetroLoopZoneEnd) повторяется с периодом metroLoopLength:
        // ниша «тёмного часа» перед петлёй продублирована внутри модуля, а предметы — в полосах до и после него.
        private static void BuildLoopModule(Transform parent, LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.metro, layout.metroLoopStart);
            var loop = GrayboxKit.Frame(parent, "LoopModule", pose.position, pose.FlatRotation).transform;
            var length = layout.metroLoopLength;
            var module = layout.metroModuleLength;
            var count = Mathf.Max(1, Mathf.RoundToInt(length / module));
            var step = length / count;
            var nicheZ = layout.metroDarkHourStop + length - layout.metroLoopStart;
            var nicheAlias = layout.InMetroLoopZone(layout.metroDarkHourStop) && nicheZ > 0f && nicheZ < length;

            for (var i = 0; i < count; i++)
            {
                var piece = GrayboxKit.Group(loop, $"Loop_{i:00}").transform;
                var center = step * (i + 0.5f);
                var hasNiche = nicheAlias && Mathf.Abs(nicheZ - center) < step * 0.5f;
                var right = hasNiche ? new[] { new Vector3(nicheZ - center, 4f, 3f) } : new Vector3[0];
                BuildTunnelBoxes(piece, center, step + 0.15f, GrayMat.Concrete, new Vector3[0], right);
                if (hasNiche)
                    BuildNiche(piece, nicheZ);
            }

            // Предметы стоят у правой стены — там лампы петли (каждые 20 м), иначе в темноте подмен не разглядеть.
            var props = GrayboxKit.Group(loop, "LoopProps").transform;
            var signMaterial = LoopSignMaterial(layout);
            LoopProp(props, layout, "Glitch_Bench", InnerHalfWidth - 0.35f, 9f, frame =>
                GrayboxKit.Box(frame, "Body", new Vector3(0f, 0.25f, 0f), new Vector3(0.5f, 0.5f, 1.8f), GrayMat.Wood));
            LoopProp(props, layout, "Glitch_Crate", InnerHalfWidth - 0.45f, 33f, frame =>
                GrayboxKit.Box(frame, "Body", new Vector3(0f, 0.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f), GrayMat.Wood));
            LoopProp(props, layout, "Glitch_Barrel", InnerHalfWidth - 0.45f, 26f, frame =>
                GrayboxKit.Cylinder(frame, "Body", new Vector3(0f, 0.45f, 0f), 0.32f, 0.9f, GrayMat.Metal));
            LoopProp(props, layout, "Glitch_Sign", InnerHalfWidth - 0.03f, 18f, frame =>
            {
                frame.position += Vector3.up * (2.2f - FloorTop);
                frame.rotation *= Quaternion.Euler(0f, 90f, 0f);
                GrayboxKit.Box(frame, "Board", new Vector3(0f, 0f, 0.01f), new Vector3(0.88f, 0.48f, 0.04f), GrayMat.Props, false);
                var face = GrayboxKit.Primitive(PrimitiveType.Quad, frame, Vesper.Events.LoopController.SignFaceName, GrayMat.Props, false);
                face.transform.localPosition = new Vector3(0f, 0f, -0.012f);
                face.transform.localScale = new Vector3(0.8f, 0.4f, 1f);
                face.GetComponent<MeshRenderer>().sharedMaterial = signMaterial;
            });
            LoopProp(props, layout, "Glitch_Figure", -1.6f, 38f, frame =>
            {
                var figure = GrayboxKit.Primitive(PrimitiveType.Capsule, frame, "Body", GrayMat.Props, false);
                figure.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                figure.transform.localScale = new Vector3(0.5f, 0.95f, 0.4f);
                figure.GetComponent<MeshRenderer>().enabled = false;
            });

            GrayboxKit.Marker(loop, "Marker_LoopStart", pose.position, pose.FlatRotation);
            GrayboxKit.Marker(loop, "Marker_LoopEnd", pose.Offset(0f, 0f, length), pose.FlatRotation);
        }

        // Предмет петли и его копии на ±длину модуля, если копия попадает в зону повтора (имя «…@+1» / «…@-1»).
        private static void LoopProp(Transform parent, LevelLayout layout, string name, float lateral, float z, System.Action<Transform> build)
        {
            for (var layer = -1; layer <= 1; layer++)
            {
                var s = layout.metroLoopStart + z + layer * layout.metroLoopLength;
                if (layer != 0 && !layout.InMetroLoopZone(s))
                    continue;
                var pose = layout.Evaluate(layout.metro, s);
                var frame = GrayboxKit.Frame(parent, layer == 0 ? name : $"{name}@{layer:+0;-0}", pose.position + pose.Right * lateral + Vector3.up * FloorTop,
                    pose.FlatRotation).transform;
                build(frame);
            }
        }

        public const string LoopSignTexturePath = "Assets/_GAME/Textures/Detail/T_LoopSign.png";
        private const string LoopSignMaterialPath = GrayboxKit.MaterialFolder + "/Graybox_LoopSign.mat";

        // Строки таблички — по проходам петли (см. LoopController): пикет здесь, пикет на модуль назад, «нет выхода», пусто.
        private static Material LoopSignMaterial(LevelLayout layout)
        {
            string Picket(float s) => $"ПК {Mathf.FloorToInt(s / 100f)}+{Mathf.FloorToInt(Mathf.Repeat(s, 100f)):00}";
            var at = layout.metroLoopStart + 18f;
            var dark = new Color(0.1f, 0.09f, 0.08f);
            Vesper.Detail.StationSignBaker.BakeRows(LoopSignTexturePath, new[] { Picket(at), Picket(at - layout.metroLoopLength), "НЕТ ВЫХОДА", "" },
                new[] { dark, dark, new Color(0.55f, 0.04f, 0.03f), dark }, 512, 256, 42);
            var texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(LoopSignTexturePath);

            var material = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(LoopSignMaterialPath);
            if (material == null)
            {
                GrayboxKit.EnsureFolder(GrayboxKit.MaterialFolder);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                UnityEditor.AssetDatabase.CreateAsset(material, LoopSignMaterialPath);
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.25f);
            material.SetTextureScale("_BaseMap", new Vector2(1f, 1f / Vesper.Events.LoopController.SignRows));
            material.SetTextureOffset("_BaseMap", new Vector2(0f, (Vesper.Events.LoopController.SignRows - 1f) / Vesper.Events.LoopController.SignRows));
            material.enableInstancing = true;
            UnityEditor.EditorUtility.SetDirty(material);
            return material;
        }

        private static void BuildDepotGates(Transform parent, Transform markers, LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.metro, layout.metro.length);
            var gates = GrayboxKit.Frame(parent, "DepotGates", pose.position, pose.FlatRotation).transform;

            GrayboxKit.BoxMinMax(gates, "Pillar_L", new Vector3(-4f, FloorTop, -1f), new Vector3(-InnerHalfWidth, 6f, 0f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(gates, "Pillar_R", new Vector3(InnerHalfWidth, FloorTop, -1f), new Vector3(4f, 6f, 0f), GrayMat.Concrete);
            GrayboxKit.BoxMinMax(gates, "Lintel", new Vector3(-InnerHalfWidth, CeilingHeight, -1f), new Vector3(InnerHalfWidth, 6f, 0f), GrayMat.Concrete);

            for (var side = -1; side <= 1; side += 2)
            {
                var hinge = GrayboxKit.Group(gates, side < 0 ? "Leaf_L" : "Leaf_R").transform;
                hinge.localPosition = new Vector3(side * InnerHalfWidth, 0f, 0f);
                hinge.localRotation = Quaternion.Euler(0f, side * 95f, 0f);
                GrayboxKit.Box(hinge, "Leaf", new Vector3(-side * 1.2f, FloorTop + 2.4f, 0.1f), new Vector3(2.4f, 4.8f, 0.08f), GrayMat.Metal);
            }

            var marker = layout.Evaluate(layout.metro, layout.metro.length - 2f);
            GrayboxKit.Marker(markers, "Marker_DepotGates", marker.position, marker.FlatRotation);
        }
    }
}
