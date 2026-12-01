using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.EditorEnemies;
using Vesper.Flashbacks;
using Vesper.Graybox;

namespace Vesper.EditorFlashback
{
    public static class FlashbackBuilder
    {
        public const string RootName = "Flashback_Station";

        private static readonly Vector3[] LightSpots =
        {
            new Vector3(3.5f, 5.3f, -24f), new Vector3(3.5f, 5.3f, -8f), new Vector3(3.5f, 5.3f, 8f), new Vector3(3.5f, 5.3f, 24f), new Vector3(12f, 5.3f, 0f)
        };

        [MenuItem("Vesper/Story/Rebuild Metro Flashback", priority = 87)]
        private static void Menu()
        {
            if (!GrayboxKit.PrepareScenes(MetroGraybox.SceneName))
                return;
            RebuildInMetro();
        }

        public static bool RebuildInMetro()
        {
            try
            {
                var layout = GrayboxKit.LoadLayout();
                var path = GrayboxKit.ScenePath(MetroGraybox.SceneName);
                var scene = SceneManager.GetSceneByPath(path);
                var opened = !scene.isLoaded;
                if (opened)
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                var root = GrayboxKit.BeginRoot(scene, RootName);
                Build(root, layout);
                GrayboxKit.EndRoot(scene, root);
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.SaveAssets();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }
        }

        private static void Build(GameObject root, Vesper.Level.LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.metro, layout.metroStationStart);
            root.transform.SetPositionAndRotation(pose.position, pose.FlatRotation);
            var metroOffset = layout.GetSegmentOffset(1);
            var middle = layout.metroStationLength * 0.5f;
            var stationFrom = metroOffset + layout.metroStationStart;
            var stationTo = metroOffset + layout.MetroStationEnd;
            var top = MetroGraybox.PlatformTop;

            var stage = GrayboxKit.Group(root.transform, "Flashback_Stage");
            var shadow = MutantPrefabBuilder.Mat("Cutscene_Shadow", new Color(0.02f, 0.02f, 0.025f), Color.black);
            var warm = new Color(1f, 0.78f, 0.5f);
            var bulb = MutantPrefabBuilder.Mat("Flashback_Lamp", warm, warm * 2.5f);

            var lights = new List<Light>();
            for (var i = 0; i < LightSpots.Length; i++)
            {
                var spot = LightSpots[i];
                var local = new Vector3(spot.x, spot.y, middle + spot.z);
                var light = GrayboxKit.PointLight(stage.transform, $"Flashback_Light_{i}", root.transform.TransformPoint(local), 16f, 2.6f, warm);
                light.renderMode = LightRenderMode.Auto;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                lights.Add(light);
                Part(light.transform, "Flashback_Bulb", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.2f, bulb);
                Part(light.transform, "Flashback_Cord", PrimitiveType.Cylinder, new Vector3(0f, 0.35f, 0f), new Vector3(0.02f, 0.35f, 0.02f), shadow);
            }

            var comrade = Figure(stage.transform, "Flashback_Comrade", root.transform.TransformPoint(new Vector3(5.4f, top, middle - 3.6f)), shadow, 1.84f);
            var third = Figure(stage.transform, "Flashback_Third", root.transform.TransformPoint(new Vector3(8.9f, top, middle + 1.9f)), shadow, 1.76f);

            var breath = root.AddComponent<AudioSource>();
            breath.playOnAwake = false;
            breath.loop = true;
            breath.spatialBlend = 0f;

            var flashback = root.AddComponent<Flashback>();
            flashback.Setup(layout, root.transform, middle, top, MetroGraybox.PlatformEdge, -GrayboxTrack.BedDepth, new Vector2(stationFrom, stationTo),
                stationFrom + middle, stage, lights.ToArray(), comrade, third, breath);
            stage.SetActive(false);
            EditorUtility.SetDirty(flashback);
            Debug.Log($"[Flashback] Metro: постановка у тела третьего ({stationFrom + middle:0} м), {lights.Count} ламп без теней, 2 силуэта");
        }

        private static FlashbackFigure Figure(Transform parent, string name, Vector3 position, Material material, float height)
        {
            var root = GrayboxKit.Group(parent, name);
            root.transform.position = position;
            var pose = GrayboxKit.Group(root.transform, "Pose").transform;
            var k = height / 1.8f;
            Part(pose, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.81f * k, 0f), new Vector3(0.45f, 0.756f * k, 0.32f), material);
            var head = Part(pose, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.66f * k, 0.02f), Vector3.one * 0.24f, material);
            var left = GrayboxKit.Group(pose, "Arm_L").transform;
            left.localPosition = new Vector3(-0.27f, 1.42f * k, 0f);
            Part(left, "Arm", PrimitiveType.Capsule, new Vector3(0f, -0.34f * k, 0f), new Vector3(0.12f, 0.34f * k, 0.12f), material);
            var right = GrayboxKit.Group(pose, "Arm_R").transform;
            right.localPosition = new Vector3(0.27f, 1.42f * k, 0f);
            Part(right, "Arm", PrimitiveType.Capsule, new Vector3(0f, -0.34f * k, 0f), new Vector3(0.12f, 0.34f * k, 0.12f), material);

            var voice = Source(head.gameObject);
            var breath = Source(head.gameObject);
            breath.loop = true;
            var figure = root.AddComponent<FlashbackFigure>();
            figure.Setup(pose, left, right, voice, breath);
            return figure;
        }

        private static AudioSource Source(GameObject go)
        {
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2f;
            s.maxDistance = 45f;
            s.dopplerLevel = 0f;
            return s;
        }

        private static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 local, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
