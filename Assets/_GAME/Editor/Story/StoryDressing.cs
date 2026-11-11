using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Vesper.Detail;
using Vesper.EditorEnemies;
using Vesper.Finale;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.EditorStory
{
    internal static class StoryDressing
    {
        public const string RootName = "Story_Dressing";
        public const string LightsName = "StoryLights";

        private static readonly Color Skin = new Color(0.95f, 0.78f, 0.68f);
        private static readonly Color Trousers = new Color(0.5f, 0.5f, 0.56f);
        private static readonly Color Boots = new Color(0.3f, 0.28f, 0.27f);
        private static readonly Color Olive = new Color(0.62f, 0.66f, 0.45f);
        private static readonly Color Grey = new Color(0.7f, 0.7f, 0.72f);
        private static readonly Color Brown = new Color(0.72f, 0.58f, 0.44f);
        private static readonly Color Brass = new Color(1f, 0.82f, 0.4f);

        private const float RouteReach = 3.6f;

        private static Transform solids;
        private static List<Vector3> route;

        public static int Corpses { get; private set; }
        public static int Solids { get; private set; }

        private static bool OnRoute(Vector3 point)
        {
            if (route == null)
                return false;
            var p = new Vector2(point.x, point.z);
            for (var i = 0; i + 1 < route.Count; i++)
            {
                var a = new Vector2(route[i].x, route[i].z);
                var b = new Vector2(route[i + 1].x, route[i + 1].z);
                var ab = b - a;
                var t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                if ((a + ab * t - p).sqrMagnitude <= RouteReach * RouteReach)
                    return true;
            }

            return false;
        }

        private static void Solid(string name, Vector3 center, Quaternion rotation, Vector3 size)
        {
            if (solids == null || !OnRoute(center))
                return;
            DetailKit.Collider(solids, name, center, rotation, size);
            Solids++;
        }

        [MenuItem("Vesper/Story/Rebuild Story Dressing", priority = 86)]
        private static void Menu()
        {
            if (!GrayboxKit.PrepareScenes(MetroGraybox.SceneName, BaseGraybox.SceneName))
                return;
            RebuildAll();
        }

        public static void RebuildAll()
        {
            var layout = GrayboxKit.LoadLayout();
            WithScene(MetroGraybox.SceneName, (scene, root) => BuildMetro(scene, root, layout));
            WithScene(BaseGraybox.SceneName, (scene, root) =>
            {
                BuildBase(scene, root, layout);
                BaseGraybox.BakeNavMesh(scene);
            });
            AssetDatabase.SaveAssets();
        }

        private static void WithScene(string sceneName, Action<Scene, Transform> build)
        {
            var path = GrayboxKit.ScenePath(sceneName);
            var scene = SceneManager.GetSceneByPath(path);
            var opened = !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var root = GrayboxKit.BeginRoot(scene, RootName);
            Physics.SyncTransforms();
            build(scene, root.transform);
            GrayboxKit.EndRoot(scene, root);
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
        }

        private static void Limb(DetailMesh m, DetailMat mat, Vector3 a, Vector3 b, Vector3 c, float r0, float r1)
        {
            var mid = (r0 + r1) * 0.5f;
            m.Cylinder(mat, a, b, r0, mid, 6);
            m.Cylinder(mat, b, c, mid, r1, 6);
        }

        private static void Corpse(DetailMesh m, Vector3 ground, Quaternion q, int pose, int seed, DetailMat coat, Color coatTint, float blood = 1f)
        {
            Vector3 L(float x, float y, float z) => ground + q * new Vector3(x, y, z);
            Vector3 torso, torsoRadii, pelvis, pelvisRadii, head;
            Vector3[] armL, armR, legL, legR;
            switch (pose)
            {
                case 1:
                    torso = new Vector3(0f, 0.12f, 0.25f);
                    torsoRadii = new Vector3(0.2f, 0.12f, 0.32f);
                    pelvis = new Vector3(0f, 0.11f, -0.12f);
                    pelvisRadii = new Vector3(0.17f, 0.11f, 0.16f);
                    head = new Vector3(0.03f, 0.1f, 0.7f);
                    armR = new[] { new Vector3(0.2f, 0.1f, 0.48f), new Vector3(0.3f, 0.06f, 0.8f), new Vector3(0.26f, 0.04f, 1.08f) };
                    armL = new[] { new Vector3(-0.2f, 0.1f, 0.48f), new Vector3(-0.3f, 0.06f, 0.2f), new Vector3(-0.28f, 0.04f, -0.08f) };
                    legR = new[] { new Vector3(0.1f, 0.1f, -0.2f), new Vector3(0.32f, 0.08f, -0.5f), new Vector3(0.2f, 0.06f, -0.85f) };
                    legL = new[] { new Vector3(-0.1f, 0.1f, -0.2f), new Vector3(-0.13f, 0.08f, -0.62f), new Vector3(-0.16f, 0.06f, -1.02f) };
                    break;
                case 2:
                    torso = new Vector3(0f, 0.2f, 0.25f);
                    torsoRadii = new Vector3(0.13f, 0.2f, 0.32f);
                    pelvis = new Vector3(0f, 0.18f, -0.12f);
                    pelvisRadii = new Vector3(0.12f, 0.17f, 0.16f);
                    head = new Vector3(0.03f, 0.11f, 0.7f);
                    armR = new[] { new Vector3(0.05f, 0.3f, 0.48f), new Vector3(0.3f, 0.15f, 0.5f), new Vector3(0.42f, 0.06f, 0.7f) };
                    armL = new[] { new Vector3(0.05f, 0.1f, 0.45f), new Vector3(0.28f, 0.06f, 0.3f), new Vector3(0.4f, 0.05f, 0.48f) };
                    legR = new[] { new Vector3(0f, 0.28f, -0.2f), new Vector3(0.4f, 0.26f, -0.3f), new Vector3(0.22f, 0.2f, -0.72f) };
                    legL = new[] { new Vector3(0f, 0.12f, -0.2f), new Vector3(0.42f, 0.1f, -0.38f), new Vector3(0.3f, 0.07f, -0.78f) };
                    break;
                case 3:
                    torso = new Vector3(0f, 0.42f, -0.05f);
                    torsoRadii = new Vector3(0.2f, 0.3f, 0.13f);
                    pelvis = new Vector3(0f, 0.12f, 0f);
                    pelvisRadii = new Vector3(0.18f, 0.12f, 0.17f);
                    head = new Vector3(0.02f, 0.78f, 0.07f);
                    armR = new[] { new Vector3(0.22f, 0.62f, -0.04f), new Vector3(0.27f, 0.34f, 0.04f), new Vector3(0.2f, 0.1f, 0.2f) };
                    armL = new[] { new Vector3(-0.22f, 0.62f, -0.04f), new Vector3(-0.29f, 0.34f, 0.02f), new Vector3(-0.34f, 0.06f, 0.1f) };
                    legR = new[] { new Vector3(0.1f, 0.1f, 0.1f), new Vector3(0.13f, 0.12f, 0.52f), new Vector3(0.16f, 0.07f, 0.95f) };
                    legL = new[] { new Vector3(-0.1f, 0.1f, 0.1f), new Vector3(-0.2f, 0.2f, 0.45f), new Vector3(-0.24f, 0.07f, 0.8f) };
                    break;
                default:
                    torso = new Vector3(0f, 0.12f, 0.25f);
                    torsoRadii = new Vector3(0.2f, 0.12f, 0.32f);
                    pelvis = new Vector3(0f, 0.11f, -0.12f);
                    pelvisRadii = new Vector3(0.17f, 0.11f, 0.16f);
                    head = new Vector3(-0.02f, 0.11f, 0.71f);
                    armR = new[] { new Vector3(0.2f, 0.12f, 0.48f), new Vector3(0.48f, 0.07f, 0.4f), new Vector3(0.62f, 0.05f, 0.12f) };
                    armL = new[] { new Vector3(-0.2f, 0.12f, 0.48f), new Vector3(-0.44f, 0.07f, 0.62f), new Vector3(-0.5f, 0.05f, 0.92f) };
                    legR = new[] { new Vector3(0.1f, 0.1f, -0.2f), new Vector3(0.18f, 0.1f, -0.62f), new Vector3(0.24f, 0.07f, -1.02f) };
                    legL = new[] { new Vector3(-0.1f, 0.1f, -0.2f), new Vector3(-0.2f, 0.16f, -0.55f), new Vector3(-0.12f, 0.07f, -0.92f) };
                    break;
            }

            if (blood > 0f)
            {
                m.Tint = Color.white;
                var pool = pose == 3 ? new Vector3(0f, 0f, 0.3f) : new Vector3(0.05f, 0f, 0.15f);
                m.Disc(DetailMat.Blood, L(pool.x, 0.02f, pool.z), 0.75f * blood, 0.55f * blood, seed * 37f, seed, 12);
                m.Disc(DetailMat.Blood, L(pool.x + 0.5f * blood, 0.021f, pool.z - 0.35f), 0.3f * blood, 0.22f * blood, seed * 11f, seed + 1, 9);
            }

            m.Tint = coatTint;
            m.Blob(coat, L(torso.x, torso.y, torso.z), q, torsoRadii, seed + 2, 0.12f, 5, 8, false);
            foreach (var arm in new[] { armL, armR })
                Limb(m, coat, L(arm[0].x, arm[0].y, arm[0].z), L(arm[1].x, arm[1].y, arm[1].z), L(arm[2].x, arm[2].y, arm[2].z), 0.055f, 0.04f);

            m.Tint = Trousers;
            m.Blob(DetailMat.Fabric, L(pelvis.x, pelvis.y, pelvis.z), q, pelvisRadii, seed + 3, 0.1f, 4, 8, false);
            foreach (var leg in new[] { legL, legR })
                Limb(m, DetailMat.Fabric, L(leg[0].x, leg[0].y, leg[0].z), L(leg[1].x, leg[1].y, leg[1].z), L(leg[2].x, leg[2].y, leg[2].z), 0.08f, 0.055f);

            m.Tint = Boots;
            foreach (var leg in new[] { legL, legR })
            {
                var foot = L(leg[2].x, leg[2].y, leg[2].z);
                var dir = (foot - L(leg[1].x, leg[1].y, leg[1].z)).normalized;
                var toe = Vector3.Cross(dir, q * Vector3.right);
                if (toe.y < 0f)
                    toe = -toe;
                if (pose == 1)
                    toe = -toe;
                m.Box(DetailMat.DarkPaint, foot + toe * 0.07f, Quaternion.LookRotation(toe, -dir), new Vector3(0.1f, 0.1f, 0.24f));
            }

            m.Tint = Skin;
            m.Blob(DetailMat.Chalk, L(head.x, head.y, head.z), q, new Vector3(0.095f, 0.105f, 0.115f), seed + 4, 0.08f, 5, 8, false);
            foreach (var arm in new[] { armL, armR })
                m.Blob(DetailMat.Chalk, L(arm[2].x, arm[2].y, arm[2].z), q, new Vector3(0.045f, 0.03f, 0.06f), seed + 5, 0.1f, 3, 6, false);
            m.Tint = Color.white;
            Corpses++;
            switch (pose)
            {
                case 2:
                    Solid("Corpse", L(0.18f, 0.2f, 0.02f), q, new Vector3(0.62f, 0.4f, 1.7f));
                    break;
                case 3:
                    Solid("Corpse", L(0f, 0.45f, -0.03f), q, new Vector3(0.5f, 0.9f, 0.32f));
                    Solid("Corpse_Legs", L(0f, 0.12f, 0.52f), q, new Vector3(0.5f, 0.24f, 0.9f));
                    break;
                default:
                    Solid("Corpse", L(0f, 0.12f, -0.1f), q, new Vector3(0.5f, 0.24f, 1.9f));
                    break;
            }
        }

        private static void Rifle(DetailMesh m, Vector3 position, Quaternion q)
        {
            m.Tint = Brown;
            m.Box(DetailMat.Wood, position + q * new Vector3(0f, 0.03f, -0.3f), q, new Vector3(0.045f, 0.1f, 0.34f));
            m.Box(DetailMat.Wood, position + q * new Vector3(0f, 0.03f, 0.22f), q, new Vector3(0.04f, 0.05f, 0.4f));
            m.Tint = Color.white;
            m.Box(DetailMat.DarkPaint, position + q * new Vector3(0f, 0.045f, -0.04f), q, new Vector3(0.045f, 0.07f, 0.22f));
            m.Box(DetailMat.DarkPaint, position + q * new Vector3(0f, -0.02f, 0.02f), q * Quaternion.Euler(12f, 0f, 0f), new Vector3(0.03f, 0.16f, 0.06f));
            m.Cylinder(DetailMat.Metal, position + q * new Vector3(0f, 0.055f, 0.05f), position + q * new Vector3(0f, 0.055f, 0.72f), 0.013f, 0.011f, 6);
        }

        private static void Casings(DetailMesh m, Vector3 center, Quaternion q, float spreadX, float spreadZ, int count, System.Random random)
        {
            m.Tint = Brass;
            for (var i = 0; i < count; i++)
            {
                var p = center + q * new Vector3(DetailKit.Range(random, -spreadX, spreadX), 0.008f, DetailKit.Range(random, -spreadZ, spreadZ));
                var dir = Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f) * Vector3.forward;
                m.Cylinder(DetailMat.Metal, p - dir * 0.016f, p + dir * 0.016f, 0.0065f, 0.0055f, 5);
            }

            m.Tint = Color.white;
        }

        private static void Sandbag(DetailMesh m, Vector3 position, Quaternion q, int seed, bool torn = false)
        {
            m.Tint = new Color(0.86f, 0.8f, 0.66f);
            m.Blob(DetailMat.Fabric, position + Vector3.up * 0.1f, q, new Vector3(0.3f, torn ? 0.09f : 0.14f, 0.22f), seed, 0.14f, 3, 6);
            if (torn)
            {
                m.Tint = new Color(0.9f, 0.82f, 0.62f);
                m.Disc(DetailMat.Dirt, position + q * new Vector3(0.3f, 0.015f, 0.1f), 0.42f, 0.3f, seed * 19f, seed + 9, 9);
            }

            m.Tint = Color.white;
            Solid("Sandbag", position + Vector3.up * 0.1f, q, new Vector3(0.6f, torn ? 0.18f : 0.28f, 0.44f));
        }

        private static void Plank(DetailMesh m, Vector3 center, Quaternion q, float length, bool snapped = false)
        {
            m.Tint = Color.white;
            if (!snapped)
            {
                m.Box(DetailMat.Wood, center, q, new Vector3(0.15f, 0.03f, length));
                return;
            }

            var half = length * 0.5f;
            m.Box(DetailMat.Wood, center + q * new Vector3(0f, 0f, -half * 0.52f), q * Quaternion.Euler(-9f, 4f, 0f), new Vector3(0.15f, 0.03f, half * 0.96f));
            m.Box(DetailMat.DeadWood, center + q * new Vector3(0.03f, 0.02f, half * 0.5f), q * Quaternion.Euler(14f, -11f, 6f), new Vector3(0.15f, 0.03f, half * 0.9f));
        }

        private static void Hedgehog(DetailMesh m, Vector3 ground, Quaternion q, float size)
        {
            m.Tint = Color.white;
            var center = ground + Vector3.up * size * 0.3f;
            m.Box(DetailMat.Rust, center, q * Quaternion.Euler(52f, 0f, 0f), new Vector3(0.1f, 0.1f, size));
            m.Box(DetailMat.Rust, center, q * Quaternion.Euler(-48f, 62f, 0f), new Vector3(0.1f, 0.1f, size));
            m.Box(DetailMat.Rust, center + Vector3.up * 0.05f, q * Quaternion.Euler(4f, 122f, 0f), new Vector3(0.1f, 0.1f, size));
            Solid("Hedgehog", center, q, Vector3.one * size * 0.6f);
        }

        private static void Table(DetailMesh m, Vector3 foot, Quaternion q, Vector3 size, DetailMat mat = DetailMat.Wood)
        {
            m.Tint = Color.white;
            m.Box(mat, foot + q * new Vector3(0f, size.y - 0.02f, 0f), q, new Vector3(size.x, 0.04f, size.z));
            var hx = size.x * 0.5f - 0.05f;
            var hz = size.z * 0.5f - 0.05f;
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
                m.Box(mat == DetailMat.Wood ? DetailMat.DeadWood : mat, foot + q * new Vector3(sx * hx, (size.y - 0.04f) * 0.5f, sz * hz), q, new Vector3(0.05f, size.y - 0.04f, 0.05f));
            Solid("Table", foot + q * new Vector3(0f, size.y * 0.5f, 0f), q, size);
        }

        private static void Stool(DetailMesh m, Vector3 foot, Quaternion q)
        {
            m.Tint = Color.white;
            m.Cylinder(DetailMat.Wood, foot + q * new Vector3(0f, 0.42f, 0f), foot + q * new Vector3(0f, 0.46f, 0f), 0.17f, 0.17f, 10);
            for (var i = 0; i < 3; i++)
            {
                var spread = Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0.14f, 0f, 0f);
                m.Cylinder(DetailMat.DeadWood, foot + q * spread, foot + q * (spread * 0.6f + new Vector3(0f, 0.42f, 0f)), 0.018f, 0.018f, 5);
            }
        }

        private static void Papers(DetailMesh m, Vector3 center, Quaternion q, float spread, int count, System.Random random)
        {
            m.Tint = Color.white;
            for (var i = 0; i < count; i++)
            {
                var p = center + q * new Vector3(DetailKit.Range(random, -spread, spread), 0.004f + i * 0.0006f, DetailKit.Range(random, -spread, spread));
                m.Box(DetailMat.Paper, p, q * Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f), new Vector3(0.21f, 0.003f, 0.3f));
            }
        }

        private static void Shards(DetailMesh m, Vector3 center, float spread, int count, System.Random random)
        {
            m.Tint = new Color(0.82f, 0.9f, 0.92f);
            for (var i = 0; i < count; i++)
            {
                var p = center + new Vector3(DetailKit.Range(random, -spread, spread), 0.006f, DetailKit.Range(random, -spread, spread));
                var size = DetailKit.Range(random, 0.02f, 0.07f);
                m.Box(DetailMat.Metal, p, Quaternion.Euler(DetailKit.Range(random, -12f, 12f), DetailKit.Range(random, 0f, 360f), 0f), new Vector3(size, 0.004f, size * 0.6f));
            }

            m.Tint = Color.white;
        }

        private static void BrokenFixture(DetailMesh m, Vector3 ceiling, Quaternion q, float drop, System.Random random)
        {
            m.Tint = Color.white;
            var hang = ceiling + q * new Vector3(0f, -drop, 0.22f);
            m.Cylinder(DetailMat.Cable, ceiling + q * new Vector3(0f, 0f, -0.2f), hang + q * new Vector3(0f, 0.04f, -0.26f), 0.008f, 0.008f, 4, false);
            m.Box(DetailMat.DarkPaint, hang, q * Quaternion.Euler(38f, 9f, 14f), new Vector3(0.25f, 0.08f, 0.6f));
            Shards(m, ceiling - Vector3.up * (BaseGraybox.Ceiling - 0.09f - BaseGraybox.InnerFloor), 0.55f, 16, random);
        }

        private static void BloodTrail(DetailMesh m, Vector3 from, Vector3 to, int seed, int steps)
        {
            m.Tint = Color.white;
            var dir = to - from;
            var yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            steps = Mathf.Max(steps, Mathf.CeilToInt(dir.magnitude / 0.45f));
            for (var i = 0; i < steps; i++)
            {
                var t = (i + 0.5f) / steps;
                var p = Vector3.Lerp(from, to, t) + Quaternion.Euler(0f, yaw, 0f) * new Vector3((DetailMesh.Hash(seed, i, 3) - 0.5f) * 0.18f, 0f, 0f);
                m.Disc(DetailMat.Blood, p + Vector3.up * 0.018f, 0.1f + DetailMesh.Hash(seed, i, 5) * 0.07f, dir.magnitude / steps * 0.6f, yaw, seed + i, 8);
            }
        }

        private static void Backpack(DetailMesh m, Vector3 ground, Quaternion q, System.Random random)
        {
            m.Tint = Olive;
            m.Blob(DetailMat.Fabric, ground + q * new Vector3(0f, 0.14f, 0f), q, new Vector3(0.2f, 0.17f, 0.27f), 811, 0.1f, 5, 8);
            m.Blob(DetailMat.Fabric, ground + q * new Vector3(0.19f, 0.1f, 0.02f), q, new Vector3(0.07f, 0.09f, 0.14f), 812, 0.08f, 3, 6);
            m.Tint = new Color(0.5f, 0.54f, 0.36f);
            m.Box(DetailMat.Fabric, ground + q * new Vector3(0f, 0.3f, 0.12f), q * Quaternion.Euler(-24f, 0f, 0f), new Vector3(0.34f, 0.02f, 0.3f));
            m.Tint = Color.white;
            foreach (var x in new[] { -0.1f, 0.1f })
                m.Tube(DetailMat.Cable, new List<Vector3>
                {
                    ground + q * new Vector3(x, 0.26f, -0.2f),
                    ground + q * new Vector3(x * 1.6f, 0.03f, -0.42f),
                    ground + q * new Vector3(x * 2.4f, 0.015f, -0.2f),
                    ground + q * new Vector3(x * 1.3f, 0.04f, -0.05f)
                }, 0.015f, 4);
            foreach (var (x, z, lying) in new[] { (0.42f, 0.3f, true), (0.5f, 0.05f, false), (0.3f, 0.48f, true) })
            {
                var p = ground + q * new Vector3(x, 0f, z);
                if (lying)
                {
                    var dir = Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f) * Vector3.forward;
                    m.Cylinder(DetailMat.Metal, p + Vector3.up * 0.04f - dir * 0.05f, p + Vector3.up * 0.04f + dir * 0.05f, 0.04f, 0.04f, 8);
                }
                else
                {
                    m.Cylinder(DetailMat.Metal, p, p + Vector3.up * 0.1f, 0.04f, 0.04f, 8);
                }
            }

            m.Tint = Olive;
            m.Blob(DetailMat.Equipment, ground + q * new Vector3(-0.38f, 0.05f, 0.22f), q * Quaternion.Euler(0f, 40f, 0f), new Vector3(0.08f, 0.05f, 0.11f), 813, 0.05f, 4, 8);
            m.Tint = Color.white;
            m.Blob(DetailMat.Cloth, ground + q * new Vector3(0.1f, 0.03f, 0.42f), q, new Vector3(0.16f, 0.03f, 0.12f), 814, 0.3f, 3, 6);
        }

        private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 position, Quaternion rotation, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void DeadMutant(Transform parent, DetailMesh m, string name, Vector3 ground, Quaternion q, int seed)
        {
            var skin = MutantPrefabBuilder.Mat("Mutant_Skin", new Color(0.32f, 0.16f, 0.13f), Color.black);
            var eyes = MutantPrefabBuilder.Mat("Mutant_EyesDead", new Color(0.08f, 0.02f, 0.02f), Color.black);
            var root = GrayboxKit.Frame(parent, name, ground, q).transform;
            Part(root, "Body", PrimitiveType.Capsule, ground + q * new Vector3(0f, 0.3f, 0f), q * Quaternion.Euler(90f, 0f, 14f), new Vector3(0.7f, 0.95f, 0.6f), skin);
            Part(root, "Head", PrimitiveType.Sphere, ground + q * new Vector3(0.08f, 0.2f, 1.02f), q * Quaternion.Euler(0f, 25f, 20f), new Vector3(0.36f, 0.34f, 0.4f), skin);
            Part(root, "Eye_L", PrimitiveType.Sphere, ground + q * new Vector3(0.03f, 0.27f, 1.2f), q, Vector3.one * 0.07f, eyes);
            Part(root, "Eye_R", PrimitiveType.Sphere, ground + q * new Vector3(0.2f, 0.24f, 1.17f), q, Vector3.one * 0.07f, eyes);
            Part(root, "Arm_L", PrimitiveType.Capsule, ground + q * new Vector3(-0.5f, 0.1f, 0.55f), q * Quaternion.Euler(90f, -50f, 0f), new Vector3(0.17f, 0.5f, 0.17f), skin);
            Part(root, "Arm_R", PrimitiveType.Capsule, ground + q * new Vector3(0.52f, 0.1f, 0.3f), q * Quaternion.Euler(90f, 70f, 0f), new Vector3(0.17f, 0.5f, 0.17f), skin);
            Part(root, "Leg_L", PrimitiveType.Capsule, ground + q * new Vector3(-0.28f, 0.11f, -1.05f), q * Quaternion.Euler(90f, 12f, 0f), new Vector3(0.2f, 0.5f, 0.2f), skin);
            Part(root, "Leg_R", PrimitiveType.Capsule, ground + q * new Vector3(0.3f, 0.11f, -0.95f), q * Quaternion.Euler(90f, -28f, 0f), new Vector3(0.2f, 0.5f, 0.2f), skin);
            GrayboxKit.MarkStatic(root.gameObject);
            m.Tint = new Color(0.55f, 0.5f, 0.5f);
            m.Disc(DetailMat.Blood, ground + q * new Vector3(0.1f, 0.022f, 0.2f), 0.95f, 0.7f, seed * 23f, seed, 12);
            m.Tint = Color.white;
            Solid("DeadMutant", ground + q * new Vector3(0f, 0.28f, -0.1f), q, new Vector3(0.8f, 0.56f, 2.3f));
        }

        private static int HideBodies(Scene scene, string rootName, string parentName)
        {
            var graybox = DetailKit.FindGraybox(scene, rootName);
            if (graybox == null)
                return 0;
            var hidden = 0;
            foreach (var renderer in graybox.GetComponentsInChildren<MeshRenderer>(true))
            {
                var t = renderer.transform;
                if (t.name != "Body" || t.parent == null || t.parent.name != parentName)
                    continue;
                renderer.enabled = false;
                hidden++;
            }

            return hidden;
        }

        private static Transform FindByName(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }

            return null;
        }

        private static void BuildMetro(Scene scene, Transform root, LevelLayout layout)
        {
            Corpses = 0;
            solids = null;
            route = null;
            var pose = layout.Evaluate(layout.metro, layout.metroStationStart);
            var rotation = pose.FlatRotation;
            var top = MetroGraybox.PlatformTop;
            var mid = layout.metroStationLength * 0.5f;
            Vector3 S(float x, float y, float z) => pose.position + rotation * new Vector3(x, y, z);
            Quaternion R(float yaw) => rotation * Quaternion.Euler(0f, yaw, 0f);
            var random = new System.Random(6106);
            var m = new DetailMesh(S(0f, 0f, mid));

            var hidden = HideBodies(scene, MetroGraybox.RootName, "Station");
            var marker = FindByName(scene, "Marker_Body");
            if (marker != null)
                marker.position = S(MetroGraybox.BodyX, top, mid);
            else
                Debug.LogWarning("[Story] В Metro нет Marker_Body.");

            var body = S(2.75f, top, mid);
            BloodTrail(m, S(7.6f, top, mid + 1.7f), S(3.3f, top, mid + 0.15f), 61, 9);
            Corpse(m, body, R(-90f), 1, 601, DetailMat.Fabric, Olive, 1.15f);
            Backpack(m, S(3.35f, top, mid - 0.85f), R(-35f), random);
            Rifle(m, S(2.35f, top + 0.012f, mid - 0.55f), R(-62f) * Quaternion.Euler(0f, 0f, 90f));

            Casings(m, S(4.2f, top, mid + 0.4f), rotation, 1.6f, 1.5f, 26, random);
            Casings(m, S(7.4f, top, mid + 2.2f), rotation, 0.9f, 0.9f, 12, random);
            foreach (var (x, z, rx, rz) in new[] { (4.6f, 1.9f, 0.35f, 0.22f), (5.6f, -1.2f, 0.28f, 0.2f), (6.4f, 2.6f, 0.4f, 0.26f), (3.6f, 2.4f, 0.2f, 0.16f), (8.2f, 0.6f, 0.3f, 0.2f), (2.2f, -1.6f, 0.18f, 0.14f) })
                m.Disc(DetailMat.Blood, S(x, top + 0.019f, mid + z), rx, rz, x * 53f, Mathf.RoundToInt(x * 10f + z * 7f), 9);

            m.Tint = new Color(0.4f, 0.4f, 0.4f);
            for (var i = 0; i < 4; i++)
                m.Box(DetailMat.DarkPaint, S(4.25f + i * 0.09f, top + 0.004f, mid + 1.55f + i * 0.03f), R(24f), new Vector3(0.022f, 0.006f, 0.62f - i * 0.05f));
            for (var i = 0; i < 3; i++)
                m.Box(DetailMat.DarkPaint, S(6.9f + i * 0.1f, top + 0.004f, mid - 0.5f), R(-40f), new Vector3(0.022f, 0.006f, 0.5f));
            m.Tint = Color.white;

            var lantern = S(3.05f, top, mid + 1.45f);
            m.Cylinder(DetailMat.Rust, lantern + Vector3.up * 0.06f + rotation * new Vector3(-0.11f, 0f, 0f), lantern + Vector3.up * 0.06f + rotation * new Vector3(0.11f, 0f, 0.03f), 0.06f, 0.05f, 8);
            Shards(m, lantern + rotation * new Vector3(0.25f, 0f, 0.1f), 0.22f, 10, random);
            Sandbag(m, S(5.3f, top, mid - 2.3f), R(15f), 71, true);
            Plank(m, S(6.3f, top + 0.02f, mid - 1.9f), R(70f), 1.8f, true);

            DeadMutant(root, m, "DeadMutant_0", S(5.6f, top, mid + 3.6f), R(205f), 92);

            var props = DetailKit.Emit(root, "Station_Fight", m, false);
            GrayboxKit.MarkStatic(props);
            Debug.Log($"[Story] Metro: труп третьего у края платформы ({MetroGraybox.BodyX:0.0} м от оси пути, {layout.metroStationStart + mid:0} м метро), " +
                      $"рюкзак, оружие, гильзы, 1 убитый мутант; серых заглушек тел скрыто {hidden}.");
        }

        private class Glow
        {
            public Transform group;
            public Material bulb;
            public Material lantern;
            public readonly List<Renderer> halos = new List<Renderer>();
            public readonly List<Light> lights = new List<Light>();
            public readonly List<Renderer> covers = new List<Renderer>();
            public readonly List<Vector3> broken = new List<Vector3>();
            public DetailMesh mesh;

            public void Bulb(Vector3 position, float size = 1.4f)
            {
                mesh.Tint = Color.white;
                mesh.Box(DetailMat.LampGlow, position, Quaternion.identity, new Vector3(0.07f, 0.09f, 0.07f));
                halos.Add(GrayboxKit.Halo(group, $"Bulb_{halos.Count:000}", position, bulb, size));
            }

            public void Lantern(Vector3 position, bool real)
            {
                mesh.Tint = Color.white;
                mesh.Box(DetailMat.DarkPaint, position + Vector3.up * 0.12f, Quaternion.identity, new Vector3(0.2f, 0.03f, 0.2f));
                mesh.Box(DetailMat.LampGlow, position, Quaternion.identity, new Vector3(0.13f, 0.2f, 0.13f));
                halos.Add(GrayboxKit.Halo(group, $"Lantern_{halos.Count:000}", position, lantern, 2.4f));
                if (real)
                    lights.Add(GrayboxKit.PointLight(group, $"Lantern_{halos.Count:000}_Light", position - Vector3.up * 0.15f, 7f, 1.3f, new Color(1f, 0.78f, 0.5f)));
            }
        }

        private static void BuildBase(Scene scene, Transform root, LevelLayout layout)
        {
            Corpses = 0;
            BaseGraybox.Frame(layout, out var origin, out var rotation);
            var inner = BaseGraybox.InnerFloor;
            var yard = BaseGraybox.FloorTop;
            var z0 = BaseGraybox.YardZ0(layout);
            Vector3 P(float x, float y, float z) => origin + rotation * new Vector3(x, y, z);
            Quaternion R(float yaw) => rotation * Quaternion.Euler(0f, yaw, 0f);
            var random = new System.Random(2340);
            var m = new DetailMesh(origin);
            var outside = new DetailMesh(origin);

            var hidden = HideBodies(scene, BaseGraybox.RootName, "Props");
            Solids = 0;
            solids = GrayboxKit.Group(root, "Colliders").transform;
            route = BaseGraybox.PathPoints(layout);
            route.Add(P(BaseGraybox.DoorX, yard, 8f));
            route.Add(P(BaseGraybox.DoorX, yard, BaseGraybox.RampStart));
            route.Add(P(BaseGraybox.DoorX, inner, BaseGraybox.BunkerZ0));
            route.Add(P(BaseGraybox.DoorX, inner, BaseGraybox.RadioDoorZ));
            route.Add(P(14.2f, inner, BaseGraybox.RadioDoorZ));

            Corpse(m, P(6.4f, inner, 28.4f), R(10f), 1, 701, DetailMat.Fabric, Grey);
            Corpse(m, P(4.78f, inner, 26.75f), R(90f), 3, 702, DetailMat.Fabric, Olive, 0.8f);
            Corpse(m, P(7.3f, inner, 31.9f), R(-140f), 2, 703, DetailMat.Cloth, Grey, 0.9f);
            Table(m, P(6.5f, inner + 0.4f, 26.1f), R(25f) * Quaternion.Euler(0f, 0f, 92f), new Vector3(0.8f, 0.75f, 1.4f));
            Stool(m, P(7.2f, inner + 0.16f, 25.2f), R(40f) * Quaternion.Euler(88f, 0f, 0f));
            Stool(m, P(5.9f, inner + 0.16f, 30.3f), R(-70f) * Quaternion.Euler(88f, 0f, 0f));
            m.Tint = Color.white;
            m.Blob(DetailMat.Cloth, P(5.9f, inner + 0.05f, 25.2f), R(30f), new Vector3(0.5f, 0.07f, 0.35f), 721, 0.35f, 3, 8);
            m.Blob(DetailMat.Cloth, P(6.2f, inner + 0.05f, 32.8f), R(-20f), new Vector3(0.45f, 0.06f, 0.4f), 722, 0.35f, 3, 8);
            Plank(m, P(5.75f, inner + 0.3f, 24.1f), R(8f) * Quaternion.Euler(-28f, 0f, 12f), 1.9f, true);
            Plank(m, P(5.7f, inner + 0.02f, 29.6f), R(64f), 1.7f, true);
            Rifle(m, P(6.95f, inner + 0.012f, 28.9f), R(140f) * Quaternion.Euler(0f, 0f, 90f));
            Casings(m, P(6.6f, inner, 27.6f), rotation, 1.1f, 1.6f, 22, random);
            BloodTrail(m, P(7.9f, inner, 27.2f), P(6.6f, inner, 28.2f), 73, 5);

            Corpse(m, P(9.3f, inner, 32.6f), R(0f), 0, 704, DetailMat.Fabric, Brown);
            Corpse(m, P(8.86f, inner, 25.1f), R(4f), 2, 705, DetailMat.Fabric, Olive, 0.8f);
            var barricade = P(9.3f, inner, 28.9f);
            m.Tint = Color.white;
            m.Box(DetailMat.Metal, barricade + rotation * new Vector3(-0.2f, 0.26f, 0f), R(68f) * Quaternion.Euler(0f, 0f, 4f), new Vector3(0.5f, 0.52f, 1.5f));
            Table(m, barricade + rotation * new Vector3(0.38f, 0.38f, 0.35f), R(-12f) * Quaternion.Euler(86f, 0f, 0f), new Vector3(0.7f, 0.72f, 1.0f));
            Plank(m, barricade + rotation * new Vector3(-0.3f, 0.62f, 0.2f), R(80f) * Quaternion.Euler(22f, 0f, 0f), 1.5f, true);
            Plank(m, barricade + rotation * new Vector3(0.1f, 0.03f, -0.7f), R(35f), 1.3f);
            Plank(m, barricade + rotation * new Vector3(-0.45f, 0.03f, 0.9f), R(-50f), 1.2f, true);
            Sandbag(m, barricade + rotation * new Vector3(-0.55f, 0f, -0.45f), R(20f), 731);
            Sandbag(m, barricade + rotation * new Vector3(-0.1f, 0f, -0.95f), R(-65f), 732, true);
            Sandbag(m, barricade + rotation * new Vector3(0.5f, 0f, 1.0f), R(110f), 733, true);
            Casings(m, P(9.3f, inner, 30.6f), rotation, 0.6f, 1.2f, 18, random);
            BloodTrail(m, P(9.5f, inner, 29.8f), P(9.3f, inner, 32.1f), 74, 6);

            Corpse(m, P(11.9f, inner, 25.6f), R(95f), 1, 706, DetailMat.Fabric, Grey);
            Corpse(m, P(11.0f, inner, 20.66f), R(0f), 3, 707, DetailMat.Fabric, Brown, 0.8f);
            Stool(m, P(12.05f, inner + 0.16f, 22.5f), R(110f) * Quaternion.Euler(88f, 0f, 0f));
            Papers(m, P(12.2f, inner, 22.6f), rotation, 0.9f, 14, random);
            m.Tint = Color.white;
            m.Box(DetailMat.Equipment, P(11.3f, inner + 0.12f, 23.9f), R(33f) * Quaternion.Euler(0f, 0f, 78f), new Vector3(0.36f, 0.28f, 0.34f));
            m.Tube(DetailMat.Cable, new List<Vector3> { P(11.35f, inner + 0.1f, 23.8f), P(11.8f, inner + 0.02f, 23.3f), P(12.3f, inner + 0.02f, 22.2f), P(12.2f, inner + 0.5f, 21.3f) }, 0.012f, 4);
            BloodTrail(m, P(10.7f, inner, 23.6f), P(11.6f, inner, 25.4f), 75, 5);
            Casings(m, P(11.4f, inner, 22.6f), rotation, 0.7f, 0.9f, 14, random);

            Corpse(m, P(14.55f, inner + 0.6f, 32.5f), R(90f), 0, 708, DetailMat.Cloth, Grey, 0.55f);
            Corpse(m, P(11.6f, inner, 29.3f), R(-30f), 2, 709, DetailMat.Cloth, Grey);
            Table(m, P(12.25f, inner + 0.3f, 32.3f), R(60f) * Quaternion.Euler(0f, 0f, 90f), new Vector3(0.6f, 0.75f, 0.5f));
            m.Tint = Color.white;
            m.Cylinder(DetailMat.Metal, P(12.4f, inner + 0.03f, 28.2f), P(13.9f, inner + 0.05f, 28.9f), 0.015f, 0.015f, 5);
            m.Box(DetailMat.Metal, P(11.2f, inner + 0.05f, 27.7f), R(22f) * Quaternion.Euler(0f, 0f, 4f), new Vector3(0.6f, 0.04f, 1.9f));
            m.Blob(DetailMat.Cloth, P(11.3f, inner + 0.09f, 27.8f), R(22f), new Vector3(0.33f, 0.05f, 0.7f), 741, 0.3f, 3, 8);
            Shards(m, P(13.0f, inner, 31.6f), 0.5f, 14, random);
            BloodTrail(m, P(10.6f, inner, 30.5f), P(11.5f, inner, 29.5f), 76, 4);

            Vector3 Fixture(float x, float z) => P(x, BaseGraybox.Ceiling - 0.09f, z);
            BrokenFixture(m, Fixture(13f, 30.2f), rotation, 0.5f, random);
            BrokenFixture(m, Fixture(BaseGraybox.DoorX, 31.5f), R(90f), 0.38f, random);

            Corpse(outside, P(-3.6f, yard, -2f), R(30f), 0, 801, DetailMat.Fabric, Olive);
            Corpse(outside, P(11.8f, yard, 12.4f), R(-60f), 1, 802, DetailMat.Fabric, Grey);
            Corpse(outside, P(1.8f, yard, 4.5f), R(160f), 2, 803, DetailMat.Fabric, Brown);
            Corpse(outside, P(-2f, yard, 18.5f), R(75f), 0, 804, DetailMat.Fabric, Grey);
            Corpse(outside, P(18f, yard, 27f), R(-110f), 1, 805, DetailMat.Fabric, Olive);
            Corpse(outside, P(6.9f, yard, 12.3f), R(200f), 2, 806, DetailMat.Cloth, Grey);
            Corpse(outside, P(-4.6f, yard, 31.2f), R(20f), 0, 807, DetailMat.Fabric, Brown, 0.9f);
            BloodTrail(outside, P(0.4f, yard, z0 + 3f), P(1.6f, yard, 4.2f), 81, 8);
            BloodTrail(outside, P(9.3f, yard, 10.5f), P(7.2f, yard, 12.2f), 82, 5);
            BloodTrail(outside, P(9.3f, yard, 13.2f), P(9.3f, yard - 0.02f, 13.9f), 83, 2);
            Rifle(outside, P(-2.9f, yard + 0.012f, -1.4f), R(-20f) * Quaternion.Euler(0f, 0f, 90f));
            Rifle(outside, P(12.6f, yard + 0.012f, 11.9f), R(100f) * Quaternion.Euler(0f, 0f, 90f));
            Rifle(outside, P(-1.3f, yard + 0.012f, 18.1f), R(40f) * Quaternion.Euler(0f, 0f, 90f));
            Casings(outside, P(-3.8f, yard, -3.2f), rotation, 1.4f, 1.2f, 30, random);
            Casings(outside, P(9.3f, yard, 11.6f), rotation, 2.6f, 1.6f, 34, random);
            Casings(outside, P(0.6f, yard, 3f), rotation, 1.6f, 1.6f, 20, random);

            var gate = z0 + 3.6f;
            foreach (var (x, lean) in new[] { (-2.5f, 8f), (-1.7f, -6f), (-1.0f, 31f) })
            {
                outside.Tint = Color.white;
                outside.Box(DetailMat.DeadWood, P(x, yard + 0.75f, gate), R(0f) * Quaternion.Euler(lean * 0.3f, 0f, lean), new Vector3(0.12f, 1.5f, 0.12f));
            }

            Solid("Barricade", P(-1.8f, yard + 0.75f, gate), R(0f), new Vector3(2.1f, 1.5f, 0.3f));
            Plank(outside, P(-1.8f, yard + 1.05f, gate - 0.07f), R(90f) * Quaternion.Euler(0f, 0f, 90f), 1.9f);
            Plank(outside, P(-1.9f, yard + 0.55f, gate - 0.07f), R(84f) * Quaternion.Euler(6f, 0f, 90f), 1.8f, true);
            Plank(outside, P(0.6f, yard + 0.03f, gate + 0.7f), R(38f), 2.1f, true);
            Plank(outside, P(1.9f, yard + 0.03f, gate - 0.4f), R(-58f), 1.9f);
            Plank(outside, P(2.6f, yard + 0.2f, gate + 0.3f), R(12f) * Quaternion.Euler(-14f, 0f, 20f), 2f, true);
            outside.Tint = Color.white;
            outside.Box(DetailMat.DeadWood, P(2.3f, yard + 0.07f, gate + 0.2f), R(72f) * Quaternion.Euler(0f, 0f, 86f), new Vector3(0.12f, 1.5f, 0.12f));
            outside.Box(DetailMat.DeadWood, P(3.1f, yard + 0.07f, gate - 0.6f), R(-20f) * Quaternion.Euler(0f, 0f, 90f), new Vector3(0.12f, 1.5f, 0.12f));
            Hedgehog(outside, P(-1.4f, yard, z0 + 6.2f), R(20f) * Quaternion.Euler(0f, 0f, 58f), 1.7f);
            Hedgehog(outside, P(3.8f, yard, z0 + 7.4f), R(-35f), 1.7f);
            Hedgehog(outside, P(13.2f, yard, 7.2f), R(70f) * Quaternion.Euler(64f, 0f, 0f), 1.7f);

            var bag = 0;
            foreach (var (x, z, yaw, torn) in new[]
                     {
                         (-4.4f, -3.9f, 10f, true), (-3.6f, -4.6f, 80f, false), (-2.2f, -3.6f, 140f, true), (-4.9f, -1.6f, 30f, true),
                         (5.2f, 18.4f, 0f, true), (6.4f, 18.9f, 60f, false), (7.2f, 17.6f, 120f, true), (11.4f, 18.6f, 20f, true), (12.6f, 17.8f, 95f, false), (13.3f, 19f, 150f, true),
                         (7.6f, 14.6f, 40f, true), (10.9f, 15.3f, 100f, true), (16.2f, 4.2f, 15f, true), (16.6f, 8.1f, 70f, false)
                     })
                Sandbag(outside, P(x, yard, z), R(yaw), 760 + bag++, torn);

            Table(outside, P(5.4f, yard + 0.45f, 9.4f), R(78f) * Quaternion.Euler(0f, 0f, 94f), new Vector3(0.9f, 0.78f, 2.2f));
            Table(outside, P(12.5f, yard + 0.45f, 9.1f), R(-70f) * Quaternion.Euler(0f, 0f, 88f), new Vector3(0.9f, 0.78f, 2.2f));
            Table(outside, P(-2.6f, yard + 0.76f, 24.2f), R(15f) * Quaternion.Euler(0f, 0f, 178f), new Vector3(0.9f, 0.78f, 1.8f));
            Table(outside, P(4.2f, yard + 0.2f, 10.6f), R(30f) * Quaternion.Euler(0f, 0f, 90f), new Vector3(0.35f, 0.45f, 1.9f));
            Stool(outside, P(-1.6f, yard + 0.16f, 23.3f), R(10f) * Quaternion.Euler(88f, 0f, 0f));
            Stool(outside, P(-3.4f, yard + 0.16f, 25.4f), R(150f) * Quaternion.Euler(88f, 0f, 0f));
            Papers(outside, P(-2.4f, yard, 23.2f), rotation, 1.3f, 10, random);

            Shards(outside, P(BaseGraybox.YardX0 + 1f, yard, BaseGraybox.YardZ1 - 2.5f), 0.9f, 22, random);
            outside.Tint = Color.white;
            outside.Box(DetailMat.Metal, P(BaseGraybox.YardX0 + 1.3f, yard + 0.13f, BaseGraybox.YardZ1 - 2.9f), R(40f) * Quaternion.Euler(12f, 0f, 6f), new Vector3(0.7f, 0.25f, 0.45f));

            DeadMutant(root, outside, "DeadMutant_0", P(3.6f, yard, 1.4f), R(-150f), 93);
            DeadMutant(root, outside, "DeadMutant_1", P(12.8f, yard, 15.6f), R(60f), 94);
            DeadMutant(root, outside, "DeadMutant_2", P(-4.2f, yard, 28.2f), R(10f), 95);
            DeadMutant(root, m, "DeadMutant_3", P(11.9f, inner, 31.3f), R(80f), 96);

            var glow = new Glow
            {
                group = GrayboxKit.Group(root, LightsName).transform,
                bulb = GrayboxKit.GlowMat("VesperBulb", new Color(1.5f, 0.78f, 0.28f), 1.4f, 0.85f),
                lantern = GrayboxKit.GlowMat("VesperLantern", new Color(1.7f, 0.9f, 0.34f), 2.4f, 0.85f),
                mesh = outside
            };

            const float wireY = 2.75f;
            const float step = 3.75f;
            var corners = new[]
            {
                new Vector3(BaseGraybox.YardX0, 0f, z0), new Vector3(-2.8f, 0f, z0), new Vector3(2.8f, 0f, z0), new Vector3(BaseGraybox.YardX1, 0f, z0),
                new Vector3(BaseGraybox.YardX1, 0f, BaseGraybox.YardZ1), new Vector3(BaseGraybox.YardX0, 0f, BaseGraybox.YardZ1), new Vector3(BaseGraybox.YardX0, 0f, z0)
            };
            for (var i = 0; i + 1 < corners.Length; i++)
            {
                if (i == 1)
                    continue;
                var a = corners[i];
                var b = corners[i + 1];
                var count = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / step));
                for (var k = 0; k < count; k++)
                {
                    var p0 = Vector3.Lerp(a, b, (float)k / count);
                    var p1 = Vector3.Lerp(a, b, (k + 1f) / count);
                    var wa = P(p0.x, yard + wireY, p0.z);
                    var wb = P(p1.x, yard + wireY, p1.z);
                    outside.Tint = Color.white;
                    outside.Tube(DetailMat.Cable, DetailKit.Catenary(wa, wb, 0.22f, 4), 0.008f, 4);
                    glow.Bulb((wa + wb) * 0.5f - Vector3.up * 0.28f);
                }
            }

            for (var y = 4f; y < BaseGraybox.MastHeight - 1f; y += 4.2f)
            {
                var r = Mathf.Lerp(1.8f, 0.35f, y / BaseGraybox.MastHeight) + 0.18f;
                glow.Bulb(P(BaseGraybox.MastX, yard + y, BaseGraybox.MastZ + r), 1.7f);
            }

            foreach (var x in new[] { BaseGraybox.TrenchX0 - 0.3f, BaseGraybox.DoorX, BaseGraybox.TrenchX1 + 0.3f })
                glow.Bulb(P(x, BaseGraybox.RoofTop + 0.1f, BaseGraybox.BunkerZ0 - 1.3f));

            var beaconMat = GrayboxKit.GlowMat("VesperBeacon", new Color(2.2f, 1.15f, 0.42f), 12f, 0.92f);
            glow.halos.Add(GrayboxKit.Halo(glow.group, "Beacon_Warm", P(BaseGraybox.MastX, yard + BaseGraybox.MastHeight + 2.2f, BaseGraybox.MastZ), beaconMat, 12f));

            var path = BaseGraybox.PathPoints(layout);
            var lanterns = 0;
            for (var i = 6; i + 1 < path.Count; i += 11)
            {
                if (BaseGraybox.IsInsidePerimeter(layout, path[i]))
                    break;
                var dir = path[i + 1] - path[i];
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-4f)
                    continue;
                var side = Vector3.Cross(Vector3.up, dir.normalized) * (lanterns % 2 == 0 ? 2.15f : -2.15f);
                var foot = path[i] + side;
                var guess = BaseGraybox.GroundAt(layout, foot).y;
                foot.y = Physics.Raycast(foot + Vector3.up * 6f, Vector3.down, out var hit, 14f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - guess) < 1.5f
                    ? hit.point.y
                    : guess;
                var lean = Quaternion.Euler(DetailKit.Range(random, -4f, 4f), DetailKit.Range(random, 0f, 360f), DetailKit.Range(random, -4f, 4f));
                outside.Tint = Color.white;
                outside.Box(DetailMat.DeadWood, foot + lean * new Vector3(0f, 1.1f, 0f), lean, new Vector3(0.09f, 2.4f, 0.09f));
                outside.Box(DetailMat.DeadWood, foot + lean * new Vector3(0.18f, 2.2f, 0f), lean, new Vector3(0.42f, 0.06f, 0.06f));
                glow.Lantern(foot + lean * new Vector3(0.34f, 2.02f, 0f), lanterns % 2 == 0);
                lanterns++;
            }

            var off = MutantPrefabBuilder.Mat("Story_LampOff", new Color(0.03f, 0.03f, 0.03f), Color.black);
            foreach (var (x, z) in new[] { (6.35f, 27f), (13f, 23.5f), (13f, 30.2f), (BaseGraybox.DoorX, 26f), (BaseGraybox.DoorX, 31.5f) })
            {
                var cover = Part(glow.group, $"LampCover_{glow.covers.Count}", PrimitiveType.Cube, P(x, BaseGraybox.Ceiling - 0.105f, z), rotation, new Vector3(0.21f, 0.04f, 0.56f), off);
                cover.GetComponent<Renderer>().enabled = false;
                glow.covers.Add(cover.GetComponent<Renderer>());
            }

            var entrance = Part(glow.group, $"LampCover_{glow.covers.Count}", PrimitiveType.Cube, P(BaseGraybox.DoorX, BaseGraybox.RoofTop - 0.458f, BaseGraybox.BunkerZ0 - 0.25f), rotation,
                new Vector3(0.27f, 0.04f, 0.23f), off);
            entrance.GetComponent<Renderer>().enabled = false;
            glow.covers.Add(entrance.GetComponent<Renderer>());

            glow.broken.Add(P(13f, BaseGraybox.Ceiling - 0.105f, 30.2f));
            glow.broken.Add(P(BaseGraybox.DoorX, BaseGraybox.Ceiling - 0.105f, 31.5f));
            glow.broken.Add(P(BaseGraybox.YardX0 + 1f, yard + 7.2f, BaseGraybox.YardZ1 - 2.6f));

            var lights = glow.group.gameObject.AddComponent<BaseLights>();
            lights.Setup(glow.halos.ToArray(), glow.lights.ToArray(), glow.covers.ToArray(), glow.broken.ToArray(), BaseGraybox.HillCenter(layout));

            GrayboxKit.MarkStatic(DetailKit.Emit(root, "Bunker_Wreck", m, false));
            GrayboxKit.MarkStatic(DetailKit.Emit(root, "Yard_Wreck", outside, false));
            GrayboxKit.MarkStatic(solids.gameObject);
            solids = null;
            route = null;
            Debug.Log($"[Story] Base: коллайдеров тел и завалов на пути от буфера до передатчика {Solids} (не дальше {RouteReach:0.0} м от маршрута), остальные тела и завалы без коллайдеров.");
            Debug.Log($"[Story] Base: трупов {Corpses}, убитых мутантов 4, тёплых огней {glow.halos.Count} (гирлянда периметра, мачта, козырёк, {lanterns} фонарей тропы, маяк), " +
                      $"настоящих источников света {glow.lights.Count}, разбитых ламп {glow.broken.Count}, серых заглушек тел скрыто {hidden}.");
        }
    }
}
