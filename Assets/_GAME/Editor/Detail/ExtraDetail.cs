using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.Detail
{
    internal static class ExtraDetail
    {
        public const string RootName = "Detail_Extra";
        public const string TexFolder = "Assets/_GAME/Textures/Extra";
        public const string MatFolder = "Assets/_GAME/Materials/Extra";

        private const int TexSize = 256;
        private const float Chunk = 50f;
        private const float TubingStep = 1.5f;

        private enum Decal
        {
            Moss,
            Blood,
            Smear,
            Streak,
            Grime,
            Poster0,
            Poster1,
            Poster2
        }

        private class Batch
        {
            private class Part
            {
                public readonly List<Vector3> v = new List<Vector3>();
                public readonly List<Vector3> n = new List<Vector3>();
                public readonly List<Vector2> uv = new List<Vector2>();
                public readonly List<int> t = new List<int>();
            }

            private readonly Dictionary<Material, Part> parts = new Dictionary<Material, Part>();
            public Vector3 origin;
            public bool HasData => parts.Count > 0;

            public void Quad(Material m, Vector3 center, Quaternion rotation, Vector2 size, Rect uv)
            {
                if (!parts.TryGetValue(m, out var p))
                {
                    p = new Part();
                    parts[m] = p;
                }

                var right = rotation * Vector3.right * (size.x * 0.5f);
                var up = rotation * Vector3.up * (size.y * 0.5f);
                var normal = rotation * Vector3.back;
                var i = p.v.Count;
                p.v.Add(center - right - up - origin);
                p.v.Add(center + right - up - origin);
                p.v.Add(center + right + up - origin);
                p.v.Add(center - right + up - origin);
                for (var k = 0; k < 4; k++)
                    p.n.Add(normal);
                p.uv.Add(new Vector2(uv.xMin, uv.yMin));
                p.uv.Add(new Vector2(uv.xMax, uv.yMin));
                p.uv.Add(new Vector2(uv.xMax, uv.yMax));
                p.uv.Add(new Vector2(uv.xMin, uv.yMax));
                p.t.Add(i);
                p.t.Add(i + 2);
                p.t.Add(i + 1);
                p.t.Add(i);
                p.t.Add(i + 3);
                p.t.Add(i + 2);
            }

            public void Box(Material m, Vector3 center, Quaternion rotation, Vector3 size, float tiling = 0.5f)
            {
                var h = size * 0.5f;
                void Face(Vector3 normal, Vector3 up, float w, float hgt, float depth)
                {
                    var r = Quaternion.LookRotation(-normal, up);
                    Quad(m, center + rotation * (normal * depth), rotation * r, new Vector2(w, hgt), new Rect(0f, 0f, w * tiling, hgt * tiling));
                }

                Face(Vector3.forward, Vector3.up, size.x, size.y, h.z);
                Face(Vector3.back, Vector3.up, size.x, size.y, h.z);
                Face(Vector3.right, Vector3.up, size.z, size.y, h.x);
                Face(Vector3.left, Vector3.up, size.z, size.y, h.x);
                Face(Vector3.up, Vector3.forward, size.x, size.z, h.y);
                Face(Vector3.down, Vector3.forward, size.x, size.z, h.y);
            }

            public void Emit(Transform parent, string name, bool shadows)
            {
                if (!HasData)
                    return;
                var vertices = new List<Vector3>();
                var normals = new List<Vector3>();
                var uvs = new List<Vector2>();
                var materials = new List<Material>();
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                var triangles = new List<int[]>();
                foreach (var pair in parts)
                {
                    var offset = vertices.Count;
                    vertices.AddRange(pair.Value.v);
                    normals.AddRange(pair.Value.n);
                    uvs.AddRange(pair.Value.uv);
                    var tris = pair.Value.t.ToArray();
                    for (var i = 0; i < tris.Length; i++)
                        tris[i] += offset;
                    triangles.Add(tris);
                    materials.Add(pair.Key);
                }

                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = triangles.Count;
                for (var i = 0; i < triangles.Count; i++)
                    mesh.SetTriangles(triangles[i], i);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                GrayboxKit.MeshObject(parent, name, origin, mesh, materials.ToArray(), false, shadows);
            }
        }

        private class Chunks
        {
            private readonly SortedDictionary<int, Batch> map = new SortedDictionary<int, Batch>();

            public Batch At(float s, Vector3 origin)
            {
                var key = Mathf.FloorToInt(s / Chunk);
                if (!map.TryGetValue(key, out var b))
                {
                    b = new Batch { origin = origin };
                    map[key] = b;
                }

                return b;
            }

            public void Emit(Transform parent, string prefix, bool shadows)
            {
                foreach (var pair in map)
                    pair.Value.Emit(parent, $"{prefix}_{pair.Key:000}", shadows);
            }
        }

        [MenuItem("Vesper/Detail/Rebuild Extra Detail", priority = 120)]
        private static void Menu()
        {
            if (!GrayboxKit.PrepareScenes(ForestGraybox.SceneName, MetroGraybox.SceneName, BaseGraybox.SceneName))
                return;
            RebuildAll();
        }

        public static void RebuildAll()
        {
            EnsureTextures();
            var layout = GrayboxKit.LoadLayout();
            WithScene(MetroGraybox.SceneName, scene => BuildMetro(scene, layout));
            WithScene(BaseGraybox.SceneName, BuildBase);
            WithScene(ForestGraybox.SceneName, scene => BuildForest(scene, layout));
            AssetDatabase.SaveAssets();
        }

        private static void WithScene(string sceneName, Action<Scene> build)
        {
            var path = GrayboxKit.ScenePath(sceneName);
            var scene = SceneManager.GetSceneByPath(path);
            var opened = !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var root = GrayboxKit.BeginRoot(scene, RootName);
            Physics.SyncTransforms();
            build(scene);
            GrayboxKit.EndRoot(scene, root);
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
        }

        private static Transform Root(Scene scene)
        {
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name == RootName)
                    return r.transform;
            }

            return null;
        }

        private static bool Own(Collider c) => c == null || c.transform.root.name == RootName;

        private static bool Cast(Vector3 from, Vector3 direction, float distance, out RaycastHit hit)
        {
            var hits = Physics.RaycastAll(from, direction, distance, ~0, QueryTriggerInteraction.Ignore);
            hit = default;
            var best = float.MaxValue;
            foreach (var h in hits)
            {
                if (Own(h.collider) || h.distance >= best)
                    continue;
                best = h.distance;
                hit = h;
            }

            return best < float.MaxValue;
        }

        private static void Stick(Batch b, Material m, RaycastHit hit, Vector2 size, float spin, Rect uv, float lift = 0.012f)
        {
            var up = Mathf.Abs(hit.normal.y) > 0.9f ? Quaternion.AngleAxis(spin, hit.normal) * Vector3.forward : Vector3.up;
            b.Quad(m, hit.point + hit.normal * lift, Quaternion.LookRotation(-hit.normal, up), size, uv);
        }

        private static Rect Full => new Rect(0f, 0f, 1f, 1f);

        private static void BuildMetro(Scene scene, LevelLayout layout)
        {
            var root = Root(scene);
            var seg = layout.metro;
            var concrete = DetailMaterials.Get(DetailMat.Concrete);
            var rust = DetailMaterials.Get(DetailMat.Rust);
            var streak = Mat(Decal.Streak);
            var grime = Mat(Decal.Grime);
            var ribs = new Chunks();
            var decals = new Chunks();
            var random = new System.Random(4242);
            var wall = MetroGraybox.InnerHalfWidth;
            var top = MetroGraybox.CeilingHeight;
            var ribCount = 0;
            var decalCount = 0;

            for (var s = TubingStep; s < seg.length - 1f; s += TubingStep)
            {
                if (s > layout.metroStationStart - 1f && s < layout.MetroStationEnd + 1f)
                    continue;
                var pose = layout.Evaluate(seg, s);
                var rot = pose.FlatRotation;
                var mid = pose.position + Vector3.up * 2f;
                var b = ribs.At(s, pose.position);
                foreach (var side in new[] { -1f, 1f })
                {
                    if (!Cast(mid, pose.Right * side, wall + 0.6f, out var hit) || hit.distance < wall - 0.4f)
                        continue;
                    var x = side * (hit.distance - 0.06f);
                    var floor = -GrayboxTrack.BedDepth;
                    b.Box(concrete, pose.position + pose.Right * x + Vector3.up * ((floor + top) * 0.5f), rot, new Vector3(0.12f, top - floor, 0.22f));
                    if (ribCount % 4 == 0)
                        b.Box(rust, pose.position + pose.Right * (x - side * 0.07f) + Vector3.up * 1.2f, rot, new Vector3(0.04f, 0.06f, 0.3f));
                    ribCount++;
                }

                if (Cast(mid, Vector3.up, top + 1f, out var ceil))
                    b.Box(concrete, ceil.point - Vector3.up * 0.06f, rot, new Vector3(wall * 2f, 0.12f, 0.22f));

                if (layout.InMetroLoopZone(s) || random.NextDouble() > 0.4)
                    continue;
                var sideDecal = random.NextDouble() < 0.5 ? -1f : 1f;
                var probe = mid + Vector3.up * (float)(random.NextDouble() * 1.5f) + pose.FlatForward * (TubingStep * 0.5f);
                if (!Cast(probe, pose.Right * sideDecal, wall + 0.6f, out var wallHit) || wallHit.distance < wall - 0.4f)
                    continue;
                var height = 1.5f + (float)random.NextDouble() * 2f;
                var spot = wallHit;
                spot.point = new Vector3(wallHit.point.x, pose.position.y + top - 0.3f - height * 0.5f, wallHit.point.z);
                Stick(decals.At(s, pose.position), random.NextDouble() < 0.7 ? streak : grime, spot, new Vector2(0.5f + (float)random.NextDouble() * 0.7f, height), 0f, Full, 0.13f);
                decalCount++;
            }

            ribs.Emit(GrayboxKit.Group(root, "Tubing").transform, "Tubing", true);
            decals.Emit(GrayboxKit.Group(root, "Decals").transform, "Streaks", false);
            Debug.Log($"[ExtraDetail] Metro: рёбер тюбингов {ribCount}, потёков {decalCount}");
        }

        private static Transform Find(Scene scene, string name, string child)
        {
            foreach (var r in scene.GetRootGameObjects())
            foreach (var t in r.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name && (child == null || t.Find(child) != null))
                    return t;
            }

            return null;
        }

        private static void BuildBase(Scene scene)
        {
            var root = Root(scene);
            var w = Find(scene, "Walkable", "RadioRoom");
            if (w == null)
            {
                Debug.LogError("[ExtraDetail] В Base не найден Walkable/RadioRoom.");
                return;
            }

            var b = new Batch { origin = w.position };
            var blood = Mat(Decal.Blood);
            var smear = Mat(Decal.Smear);
            var grime = Mat(Decal.Grime);
            var door = DetailMaterials.Get(DetailMat.Rust);
            var metal = DetailMaterials.Get(DetailMat.Metal);
            var floorY = BaseGraybox.InnerFloor;
            var count = 0;

            Vector3 P(float x, float y, float z) => w.TransformPoint(new Vector3(x, y, z));

            void Floor(Material m, float x, float z, float size, float spin, float startY)
            {
                if (!Cast(P(x, startY + 1.2f, z), Vector3.down, 3f, out var hit))
                    return;
                Stick(b, m, hit, new Vector2(size, size), spin, Full);
                count++;
            }

            void OnWall(Material m, float x, float y, float z, Vector3 localDir, Vector2 size)
            {
                if (!Cast(P(x, y, z), w.TransformDirection(localDir), 3f, out var hit))
                    return;
                Stick(b, m, hit, size, 0f, Full);
                count++;
            }

            Floor(blood, 9.2f, 22.6f, 1.3f, 20f, floorY);
            Floor(smear, 9.3f, 25.8f, 1.6f, 80f, floorY);
            Floor(blood, 9.0f, 29.6f, 1.1f, 140f, floorY);
            Floor(grime, 9.4f, 32.3f, 1.4f, 10f, floorY);
            Floor(blood, 12.6f, 29.4f, 1.5f, 200f, floorY);
            Floor(smear, 13.4f, 32.9f, 1.2f, 260f, floorY);
            Floor(blood, 6.6f, 26.6f, 1.0f, 300f, floorY);
            Floor(grime, 5.9f, 31.2f, 1.6f, 45f, floorY);
            Floor(blood, 12.2f, 24.9f, 0.9f, 75f, floorY);
            Floor(blood, 0.6f, 36f, 1.4f, 30f, BaseGraybox.FloorTop);
            Floor(smear, 2.2f, 38.8f, 1.8f, 110f, BaseGraybox.FloorTop);
            Floor(grime, -2f, 30f, 2.2f, 0f, BaseGraybox.FloorTop);

            OnWall(smear, 9.3f, floorY + 1.1f, 28.6f, Vector3.right, new Vector2(1.2f, 0.9f));
            OnWall(blood, 9.3f, floorY + 1.4f, 31.6f, Vector3.left, new Vector2(0.7f, 0.7f));
            OnWall(smear, 12.5f, floorY + 1.0f, 31.0f, Vector3.forward, new Vector2(1.0f, 1.3f));

            var posters = new[] { Mat(Decal.Poster0), Mat(Decal.Poster1), Mat(Decal.Poster2) };
            OnWall(posters[0], 9.3f, floorY + 1.55f, 23.2f, Vector3.left, new Vector2(0.5f, 0.7f));
            OnWall(posters[1], 9.3f, floorY + 1.5f, 31.9f, Vector3.right, new Vector2(0.5f, 0.7f));
            OnWall(posters[2], 12.8f, floorY + 1.5f, 25.5f, Vector3.forward, new Vector2(0.5f, 0.7f));
            OnWall(posters[0], 6.5f, floorY + 1.6f, 21.5f, Vector3.back, new Vector2(0.5f, 0.7f));

            void Door(float hingeX, float hingeZ, Vector3 closedDir, float openSign, float angle)
            {
                var dir = Quaternion.Euler(0f, openSign * angle, 0f) * closedDir;
                var width = BaseGraybox.DoorWidth - 0.06f;
                var height = BaseGraybox.DoorHeight - 0.05f;
                var center = P(hingeX, floorY + height * 0.5f + 0.02f, hingeZ) + w.TransformDirection(dir) * (width * 0.5f);
                var rot = w.rotation * Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 90f, 0f);
                b.Box(door, center, rot, new Vector3(width, height, 0.05f), 0.8f);
                var handle = P(hingeX, floorY + 1.0f, hingeZ) + w.TransformDirection(dir) * (width - 0.12f);
                b.Box(metal, handle, rot, new Vector3(0.04f, 0.12f, 0.14f));
                count++;
            }

            var barracksX = BaseGraybox.CorridorX0 - BaseGraybox.Partition * 0.5f;
            var eastX = BaseGraybox.CorridorX1 + BaseGraybox.Partition * 0.5f;
            Door(barracksX, BaseGraybox.BarracksDoorZ + BaseGraybox.DoorWidth * 0.5f, Vector3.back, 1f, 100f);
            Door(eastX, BaseGraybox.RadioDoorZ + BaseGraybox.DoorWidth * 0.5f, Vector3.back, -1f, 95f);
            Door(eastX, BaseGraybox.InfirmaryDoorZ + BaseGraybox.DoorWidth * 0.5f, Vector3.back, -1f, 35f);

            if (Cast(P(BaseGraybox.DoorX + 1.6f, BaseGraybox.FloorTop + 1.5f, BaseGraybox.BunkerZ0 - 2.2f), Vector3.down, 4f, out var ground))
            {
                var rot = Quaternion.LookRotation(w.TransformDirection(new Vector3(0.3f, 0f, 1f)), Vector3.up) * Quaternion.Euler(-88f, 0f, 0f);
                b.Box(door, ground.point + Vector3.up * 0.04f, rot, new Vector3(BaseGraybox.FrontDoorWidth - 0.05f, 2.05f, 0.06f), 0.8f);
                count++;
            }

            b.Emit(root, "Bunker_Extra", false);
            Debug.Log($"[ExtraDetail] Base: деталей {count}");
        }

        private static void BuildForest(Scene scene, LevelLayout layout)
        {
            var root = Root(scene);
            var seg = layout.forest;
            var moss = Mat(Decal.Moss);
            var chunks = new Chunks();
            var random = new System.Random(777);
            var keepout = DetailKit.MarkerKeepout(scene, 2.5f);
            var count = 0;
            for (var s = 4f; s < seg.length - 6f; s += 2.2f)
            {
                var pose = layout.Evaluate(seg, s);
                for (var k = 0; k < 2; k++)
                {
                    if (random.NextDouble() > 0.55)
                        continue;
                    var side = random.NextDouble() < 0.5 ? -1f : 1f;
                    var lateral = side * (3.2f + (float)random.NextDouble() * 10f);
                    var point = pose.position + pose.Right * lateral + pose.FlatForward * (float)(random.NextDouble() * 2f) + Vector3.up * 25f;
                    if (!Cast(point, Vector3.down, 60f, out var hit) || hit.normal.y < 0.75f || keepout.Blocked(hit.point, 0.5f))
                        continue;
                    var size = 0.7f + (float)random.NextDouble() * 1.6f;
                    Stick(chunks.At(s, pose.position), moss, hit, new Vector2(size, size * (0.7f + (float)random.NextDouble() * 0.6f)), (float)random.NextDouble() * 360f, Full, 0.02f);
                    count++;
                }
            }

            chunks.Emit(GrayboxKit.Group(root, "Moss").transform, "Moss", false);
            Debug.Log($"[ExtraDetail] Forest: пятен мха {count}");
        }

        private static string TexPath(Decal d) => $"{TexFolder}/T_{d}.png";

        private static Material Mat(Decal d)
        {
            GrayboxKit.EnsureFolder(MatFolder);
            var path = $"{MatFolder}/Extra_{d}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath(d)));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 2f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("ShadowCaster", false);
            var wet = d == Decal.Blood || d == Decal.Smear || d == Decal.Streak;
            material.SetColor("_SpecColor", wet ? new Color(0.35f, 0.3f, 0.3f, 0.7f) : new Color(0.05f, 0.05f, 0.05f, 0.2f));
            material.EnableKeyword("_SPECULAR_COLOR");
            material.renderQueue = 2450 + (int)d;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureTextures()
        {
            GrayboxKit.EnsureFolder(TexFolder);
            var made = false;
            foreach (Decal d in Enum.GetValues(typeof(Decal)))
            {
                var path = TexPath(d);
                if (File.Exists(path))
                    continue;
                var pixels = new Color[TexSize * TexSize];
                for (var y = 0; y < TexSize; y++)
                for (var x = 0; x < TexSize; x++)
                    pixels[y * TexSize + x] = Pixel(d, (x + 0.5f) / TexSize, (y + 0.5f) / TexSize);
                var texture = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
                texture.SetPixels(pixels);
                texture.Apply(false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                made = true;
            }

            if (!made)
                return;
            AssetDatabase.Refresh();
            foreach (Decal d in Enum.GetValues(typeof(Decal)))
            {
                if (AssetImporter.GetAtPath(TexPath(d)) is not TextureImporter importer)
                    continue;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }
        }

        private static float Hash(int x, int y, int seed)
        {
            var h = (uint)(x * 374761393 + y * 668265263 + seed * 2246822519u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
        }

        private static float Noise(float x, float y, int seed)
        {
            var ix = Mathf.FloorToInt(x);
            var iy = Mathf.FloorToInt(y);
            var fx = x - ix;
            var fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            var a = Mathf.Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), fx);
            var b = Mathf.Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        private static float Fbm(float x, float y, int seed, int octaves = 4)
        {
            var sum = 0f;
            var amp = 0.5f;
            for (var i = 0; i < octaves; i++)
            {
                sum += Noise(x, y, seed + i * 31) * amp;
                x *= 2.03f;
                y *= 2.03f;
                amp *= 0.5f;
            }

            return sum / (1f - Mathf.Pow(0.5f, octaves));
        }

        private static Color Pixel(Decal d, float u, float v)
        {
            var dx = u - 0.5f;
            var dy = v - 0.5f;
            var r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            switch (d)
            {
                case Decal.Moss:
                {
                    var n = Fbm(u * 6f, v * 6f, 11);
                    var a = Mathf.Clamp01((n - r * 0.75f - 0.05f) * 4f);
                    var tone = Fbm(u * 24f, v * 24f, 12);
                    return new Color(0.16f + tone * 0.1f, 0.24f + tone * 0.14f, 0.08f + tone * 0.04f, a);
                }
                case Decal.Blood:
                {
                    var edge = Fbm(u * 5f, v * 5f, 21) * 0.5f;
                    var main = Mathf.Clamp01((0.55f + edge - r) * 6f);
                    var drops = 0f;
                    for (var i = 0; i < 14; i++)
                    {
                        var px = 0.1f + Hash(i, 1, 22) * 0.8f;
                        var py = 0.1f + Hash(i, 2, 22) * 0.8f;
                        var pr = 0.01f + Hash(i, 3, 22) * 0.035f;
                        var dd = Vector2.Distance(new Vector2(u, v), new Vector2(px, py));
                        drops = Mathf.Max(drops, Mathf.Clamp01((pr - dd) * 120f));
                    }

                    var a = Mathf.Max(main, drops) * 0.92f;
                    var dark = Fbm(u * 14f, v * 14f, 23);
                    return new Color(0.22f + dark * 0.12f, 0.01f, 0.01f, a);
                }
                case Decal.Smear:
                {
                    var along = Mathf.Clamp01(1f - Mathf.Abs(dx) * 2.2f);
                    var streaks = Fbm(u * 3f, v * 40f, 31);
                    var a = Mathf.Clamp01((along * (0.4f + streaks) - 0.35f - Mathf.Abs(dy) * 0.8f) * 3f) * 0.85f;
                    return new Color(0.2f, 0.015f, 0.01f, a);
                }
                case Decal.Streak:
                {
                    var width = 0.18f + Fbm(v * 3f, 0.5f, 41) * 0.2f;
                    var core = Mathf.Clamp01(1f - Mathf.Abs(dx + (Fbm(v * 4f, 2f, 42) - 0.5f) * 0.2f) / width);
                    var fall = Mathf.Pow(v, 0.7f);
                    var a = Mathf.Clamp01(core * fall * (0.5f + Fbm(u * 20f, v * 6f, 43))) * 0.8f;
                    return new Color(0.22f, 0.14f, 0.08f, a);
                }
                case Decal.Grime:
                {
                    var n = Fbm(u * 4f, v * 4f, 51);
                    var a = Mathf.Clamp01((n - r * 0.6f - 0.15f) * 3f) * 0.75f;
                    return new Color(0.07f, 0.06f, 0.05f, a);
                }
                default:
                    return Poster((int)d - (int)Decal.Poster0, u, v);
            }
        }

        private static Color Poster(int variant, float u, float v)
        {
            var accents = new[] { new Color(0.55f, 0.12f, 0.1f), new Color(0.22f, 0.32f, 0.22f), new Color(0.18f, 0.24f, 0.36f) };
            var accent = accents[variant % accents.Length];
            var paper = new Color(0.72f, 0.67f, 0.55f);
            var age = Fbm(u * 8f, v * 8f, 61 + variant);
            var tear = Fbm(u * 12f, v * 12f, 71 + variant);
            var border = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            var alpha = border < 0.02f + tear * 0.05f ? 0f : 1f;
            if (variant == 1 && v > 0.82f && u > 0.6f + tear * 0.1f)
                alpha = 0f;
            var c = paper * (0.75f + age * 0.3f);
            if (v > 0.78f && v < 0.92f && u > 0.08f && u < 0.92f)
                c = accent;
            var figure = variant switch
            {
                0 => Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) < 0.17f,
                1 => v > 0.3f && v < 0.68f && Mathf.Abs(u - 0.5f) < (0.68f - v) * 0.6f,
                _ => Mathf.Abs(u - 0.5f) < 0.07f && v > 0.32f && v < 0.68f || Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.72f)) < 0.06f
            };
            if (figure)
                c = Color.Lerp(accent, Color.black, 0.45f);
            for (var line = 0; line < 4; line++)
            {
                var ly = 0.1f + line * 0.045f;
                if (v > ly && v < ly + 0.018f && u > 0.12f && u < 0.88f - line * 0.08f)
                    c = new Color(0.15f, 0.13f, 0.12f);
            }

            c *= 0.85f + Fbm(u * 30f, v * 30f, 81) * 0.2f;
            c.a = alpha;
            return c;
        }
    }
}
