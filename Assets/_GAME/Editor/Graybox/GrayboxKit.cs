using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal enum GrayMat
    {
        Ground,
        Rails,
        Sleepers,
        TreeTrunk,
        TreeFoliage,
        Concrete,
        Metal,
        Wood,
        Props,
        Marker,
        Beacon,
        Lamp,
        Water,
        Snow,
        Path,
        RailHead,
        Ballast
    }

    internal static class GrayboxKit
    {
        public const string DataFolder = "Assets/_GAME/Data";
        public const string LayoutPath = DataFolder + "/LevelLayout.asset";
        public const string MaterialFolder = "Assets/_GAME/Materials/Graybox";
        public const string MeshFolder = "Assets/_GAME/Models/Graybox";
        public const string SceneFolder = "Assets/_GAME/Scenes";
        public const string GeneratedFolder = "Assets/_GAME/Generated";

        private static readonly HashSet<string> ClaimedMeshes = new HashSet<string>();

        private const StaticEditorFlags EnvironmentFlags =
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;

        private struct MatSpec
        {
            public Color color;
            public float smoothness;
            public float metallic;
            public bool instanced;
            public Color emission;
        }

        private static readonly Dictionary<GrayMat, MatSpec> Specs = new Dictionary<GrayMat, MatSpec>
        {
            { GrayMat.Ground, new MatSpec { color = new Color(0.29f, 0.36f, 0.22f), smoothness = 0.05f } },
            { GrayMat.Rails, new MatSpec { color = new Color(0.42f, 0.4f, 0.38f), smoothness = 0.55f, metallic = 0.8f } },
            { GrayMat.Sleepers, new MatSpec { color = new Color(0.3f, 0.22f, 0.16f), smoothness = 0.1f } },
            { GrayMat.TreeTrunk, new MatSpec { color = new Color(0.33f, 0.24f, 0.17f), smoothness = 0.05f, instanced = true } },
            { GrayMat.TreeFoliage, new MatSpec { color = new Color(0.13f, 0.3f, 0.17f), smoothness = 0.05f, instanced = true } },
            { GrayMat.Concrete, new MatSpec { color = new Color(0.58f, 0.58f, 0.56f), smoothness = 0.15f, instanced = true } },
            { GrayMat.Metal, new MatSpec { color = new Color(0.3f, 0.36f, 0.42f), smoothness = 0.45f, metallic = 0.7f, instanced = true } },
            { GrayMat.Wood, new MatSpec { color = new Color(0.55f, 0.4f, 0.26f), smoothness = 0.15f, instanced = true } },
            { GrayMat.Props, new MatSpec { color = new Color(0.78f, 0.74f, 0.66f), smoothness = 0.2f, instanced = true } },
            { GrayMat.Marker, new MatSpec { color = new Color(1f, 0.15f, 0.75f), smoothness = 0.3f, instanced = true } },
            { GrayMat.Beacon, new MatSpec { color = new Color(0.6f, 0.05f, 0.04f), smoothness = 0.6f, emission = new Color(12f, 0.6f, 0.4f) } },
            { GrayMat.Lamp, new MatSpec { color = new Color(1f, 0.92f, 0.75f), smoothness = 0.5f, instanced = true, emission = new Color(4f, 3.3f, 2.4f) } },
            { GrayMat.Water, new MatSpec { color = new Color(0.015f, 0.02f, 0.018f), smoothness = 0.92f, instanced = true } },
            { GrayMat.Snow, new MatSpec { color = new Color(0.58f, 0.61f, 0.68f), smoothness = 0.3f, instanced = true } },
            { GrayMat.Path, new MatSpec { color = new Color(0.34f, 0.27f, 0.2f), smoothness = 0.08f, instanced = true } },
            { GrayMat.RailHead, new MatSpec { color = new Color(0.62f, 0.62f, 0.63f), smoothness = 0.7f, metallic = 0.9f, instanced = true } },
            { GrayMat.Ballast, new MatSpec { color = new Color(0.36f, 0.34f, 0.31f), smoothness = 0.05f, instanced = true } }
        };

        private static readonly Dictionary<GrayMat, Material> MaterialCache = new Dictionary<GrayMat, Material>();
        private static Mesh coneMesh;

        public static LevelLayout LoadLayout()
        {
            var layout = AssetDatabase.LoadAssetAtPath<LevelLayout>(LayoutPath);
            if (layout == null)
            {
                EnsureFolder(DataFolder);
                layout = ScriptableObject.CreateInstance<LevelLayout>();
                AssetDatabase.CreateAsset(layout, LayoutPath);
            }

            layout.Recalculate();
            EditorUtility.SetDirty(layout);
            AssetDatabase.SaveAssetIfDirty(layout);
            return layout;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            var slash = path.LastIndexOf('/');
            var parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }

        public static Material Mat(GrayMat type)
        {
            if (MaterialCache.TryGetValue(type, out var cached) && cached != null)
                return cached;

            var path = $"{MaterialFolder}/Graybox_{type}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                EnsureFolder(MaterialFolder);
                var spec = Specs[type];
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetColor("_BaseColor", spec.color);
                material.SetFloat("_Smoothness", spec.smoothness);
                material.SetFloat("_Metallic", spec.metallic);
                material.enableInstancing = spec.instanced;
                if (spec.emission.maxColorComponent > 0f)
                {
                    material.SetColor("_EmissionColor", spec.emission);
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }

                AssetDatabase.CreateAsset(material, path);
            }

            MaterialCache[type] = material;
            return material;
        }

        public static Material GlowMat(string name, Color color, float size, float fogKeep)
        {
            var path = $"{MaterialFolder}/Glow_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Vesper/Glow");
            if (material == null)
            {
                EnsureFolder(MaterialFolder);
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.enableInstancing = true;
            material.SetColor("_Color", color);
            material.SetFloat("_Size", size);
            material.SetFloat("_FogKeep", fogKeep);
            EditorUtility.SetDirty(material);
            return material;
        }

        public static MeshRenderer Halo(Transform parent, string name, Vector3 position, Material material, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = HaloMesh();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private static Mesh haloMesh;

        public static Mesh HaloMesh()
        {
            if (haloMesh != null)
                return haloMesh;

            var path = $"{MeshFolder}/Graybox_Halo.asset";
            haloMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (haloMesh != null)
                return haloMesh;

            EnsureFolder(MeshFolder);
            haloMesh = new Mesh { name = "Graybox_Halo" };
            haloMesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            haloMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            haloMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            haloMesh.RecalculateNormals();
            haloMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1.5f);
            AssetDatabase.CreateAsset(haloMesh, path);
            return haloMesh;
        }

        public static int RefreshHalos(Scene scene)
        {
            var mesh = HaloMesh();
            var count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var material = renderer.sharedMaterial;
                    if (material == null || material.shader == null || material.shader.name != "Vesper/Glow")
                        continue;
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == mesh)
                        continue;
                    filter.sharedMesh = mesh;
                    count++;
                }
            }

            if (count > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            Debug.Log($"[Graybox] {scene.name}: ореолов переведено на меш с полными bounds: {count}.");
            return count;
        }

        public static Mesh Cone()
        {
            if (coneMesh != null)
                return coneMesh;

            var path = $"{MeshFolder}/Graybox_Cone.asset";
            coneMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (coneMesh != null)
                return coneMesh;

            const int sides = 12;
            var builder = new MeshBuilder(1);
            var apex = new Vector3(0f, 1f, 0f);
            for (var i = 0; i < sides; i++)
            {
                var a0 = i * Mathf.PI * 2f / sides;
                var a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                var mid = (a0 + a1) * 0.5f;
                var normal = new Vector3(Mathf.Cos(mid), 0.5f, Mathf.Sin(mid)).normalized;
                builder.AddTriangle(0, p0, apex, p1, normal);
                builder.AddTriangle(0, p0, p1, Vector3.zero, Vector3.down);
            }

            EnsureFolder(MeshFolder);
            coneMesh = builder.ToMesh("Graybox_Cone");
            AssetDatabase.CreateAsset(coneMesh, path);
            return coneMesh;
        }

        public static GameObject Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        public static GameObject Frame(Transform parent, string name, Vector3 position, Quaternion rotation)
        {
            var go = Group(parent, name);
            go.transform.SetPositionAndRotation(position, rotation);
            return go;
        }

        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, GrayMat mat,
            bool collider = true, Quaternion? rotation = null)
        {
            var go = Primitive(PrimitiveType.Cube, parent, name, mat, collider);
            go.transform.localPosition = center;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = size;
            return go;
        }

        public static GameObject BoxMinMax(Transform parent, string name, Vector3 a, Vector3 b, GrayMat mat, bool collider = true)
        {
            var min = Vector3.Min(a, b);
            var max = Vector3.Max(a, b);
            return Box(parent, name, (min + max) * 0.5f, max - min, mat, collider);
        }

        public static GameObject Blocker(Transform parent, string name, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        public static GameObject Cylinder(Transform parent, string name, Vector3 center, float radius, float height, GrayMat mat,
            bool collider = true, Quaternion? rotation = null)
        {
            var go = Primitive(PrimitiveType.Cylinder, parent, name, mat, collider);
            go.transform.localPosition = center;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            return go;
        }

        public static GameObject ConeObject(Transform parent, string name, Vector3 basePosition, float radius, float height, GrayMat mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = basePosition;
            go.transform.localScale = new Vector3(radius * 2f, height, radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = Cone();
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat(mat);
            return go;
        }

        public static GameObject Body(Transform parent, string name, Vector3 position, float yaw)
        {
            var body = Primitive(PrimitiveType.Capsule, parent, name, GrayMat.Props, false);
            body.transform.position = position + Vector3.up * 0.2f;
            body.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.4f, 0.9f, 0.4f);
            return body;
        }

        public static GameObject Note(Transform parent, string name, Vector3 position, float yaw)
        {
            var note = Primitive(PrimitiveType.Cube, parent, name, GrayMat.Props, false);
            note.transform.position = position + Vector3.up * 0.006f;
            note.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            note.transform.localScale = new Vector3(0.21f, 0.012f, 0.3f);
            return note;
        }

        public static Transform Marker(Transform parent, string name, Vector3 position, Quaternion rotation)
        {
            var marker = new GameObject(name);
            marker.transform.SetParent(parent, false);
            marker.transform.SetPositionAndRotation(position, rotation);

            var head = Primitive(PrimitiveType.Sphere, marker.transform, "Gizmo", GrayMat.Marker, false);
            head.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            head.transform.localScale = Vector3.one * 0.35f;

            var pole = Primitive(PrimitiveType.Cylinder, marker.transform, "Gizmo_Pole", GrayMat.Marker, false);
            pole.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            pole.transform.localScale = new Vector3(0.05f, 0.8f, 0.05f);

            var arrow = Primitive(PrimitiveType.Cube, marker.transform, "Gizmo_Facing", GrayMat.Marker, false);
            arrow.transform.localPosition = new Vector3(0f, 1.6f, 0.35f);
            arrow.transform.localScale = new Vector3(0.08f, 0.08f, 0.5f);

            foreach (var renderer in marker.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.gameObject.tag = "EditorOnly";
            }

            return marker.transform;
        }

        public static Light PointLight(Transform parent, string name, Vector3 position, float range, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
            return light;
        }

        public static GameObject MeshObject(Transform parent, string name, Vector3 position, Mesh mesh, Material[] materials,
            bool collider, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            mesh = StoreMesh(mesh, go.transform);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (collider)
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        public static Mesh StoreMesh(Mesh mesh, Transform owner)
        {
            var sceneName = owner.gameObject.scene.name;
            if (string.IsNullOrEmpty(sceneName))
                return mesh;

            var parts = new List<string>();
            for (var t = owner; t != null; t = t.parent)
                parts.Insert(0, t.name);
            var fileName = Sanitize(string.Join("__", parts));
            var folder = $"{GeneratedFolder}/{sceneName}";
            var path = $"{folder}/{fileName}.asset";
            for (var i = 2; ClaimedMeshes.Contains(path); i++)
                path = $"{folder}/{fileName}_{i}.asset";
            ClaimedMeshes.Add(path);

            mesh.name = System.IO.Path.GetFileNameWithoutExtension(path);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                existing.name = mesh.name;
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            EnsureFolder(folder);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        public static void DeleteGeneratedMeshes(string sceneName, string rootName, bool keepClaimed)
        {
            var folder = $"{GeneratedFolder}/{sceneName}";
            if (!AssetDatabase.IsValidFolder(folder))
                return;

            var prefix = $"{folder}/{Sanitize(rootName)}__";
            var stale = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(prefix) && !(keepClaimed && ClaimedMeshes.Contains(path)))
                    stale.Add(path);
            }

            if (stale.Count > 0)
                AssetDatabase.DeleteAssets(stale.ToArray(), new List<string>());
            ClaimedMeshes.RemoveWhere(p => p.StartsWith(prefix));
        }

        private static string Sanitize(string value)
        {
            var chars = value.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                if (System.Array.IndexOf(System.IO.Path.GetInvalidFileNameChars(), chars[i]) >= 0 || chars[i] == ' ')
                    chars[i] = '_';
            }

            return new string(chars);
        }

        public static void MarkStatic(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, EnvironmentFlags);
        }

        public static void WallAlongZ(Transform parent, string name, float x0, float x1, float z0, float z1, float y0, float y1,
            GrayMat mat, params Vector3[] openings)
        {
            var pieces = SplitWall(z0, z1, y0, y1, openings);
            for (var i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];
                BoxMinMax(parent, $"{name}_{i}", new Vector3(x0, p.y, p.x), new Vector3(x1, p.w, p.z), mat, p.y <= y0 + 0.01f);
            }
        }

        public static void WallAlongX(Transform parent, string name, float z0, float z1, float x0, float x1, float y0, float y1,
            GrayMat mat, params Vector3[] openings)
        {
            var pieces = SplitWall(x0, x1, y0, y1, openings);
            for (var i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];
                BoxMinMax(parent, $"{name}_{i}", new Vector3(p.x, p.y, z0), new Vector3(p.z, p.w, z1), mat, p.y <= y0 + 0.01f);
            }
        }

        private static List<Vector4> SplitWall(float from, float to, float y0, float y1, Vector3[] openings)
        {
            var result = new List<Vector4>();
            var cursor = from;
            foreach (var opening in openings.OrderBy(o => o.x))
            {
                var a = Mathf.Max(from, opening.x - opening.y * 0.5f);
                var b = Mathf.Min(to, opening.x + opening.y * 0.5f);
                if (a > cursor + 0.01f)
                    result.Add(new Vector4(cursor, y0, a, y1));
                var top = y0 + opening.z;
                if (top < y1 - 0.01f)
                    result.Add(new Vector4(a, top, b, y1));
                cursor = Mathf.Max(cursor, b);
            }

            if (to > cursor + 0.01f)
                result.Add(new Vector4(cursor, y0, to, y1));
            return result;
        }

        public static bool PrepareScenes(params string[] sceneNames)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Graybox] Выйдите из Play Mode перед сборкой.");
                return false;
            }

            var allLoaded = sceneNames.All(n => SceneManager.GetSceneByPath(ScenePath(n)).isLoaded);
            if (allLoaded)
                return true;

            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }

        public static string ScenePath(string sceneName) => $"{SceneFolder}/{sceneName}.unity";

        public static Scene OpenScene(string sceneName, bool additive)
        {
            var path = ScenePath(sceneName);
            var loaded = SceneManager.GetSceneByPath(path);
            if (loaded.isLoaded)
                return loaded;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                return EditorSceneManager.OpenScene(path, additive ? OpenSceneMode.Additive : OpenSceneMode.Single);

            EnsureFolder(SceneFolder);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, path);
            AddToBuildSettings(path);
            return scene;
        }

        public static void AddToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path))
                return;

            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        public static GameObject BeginRoot(Scene scene, string rootName)
        {
            SceneManager.SetActiveScene(scene);
            foreach (var existing in scene.GetRootGameObjects())
            {
                if (existing.name == rootName)
                    Undo.DestroyObjectImmediate(existing);
            }

            ClaimedMeshes.RemoveWhere(p => p.StartsWith($"{GeneratedFolder}/{scene.name}/{Sanitize(rootName)}__"));
            var root = new GameObject(rootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            return root;
        }

        public static void EndRoot(Scene scene, GameObject root)
        {
            DeleteGeneratedMeshes(scene.name, root.name, true);
            AssetDatabase.SaveAssets();
            Undo.RegisterCreatedObjectUndo(root, $"Build {root.name}");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings(scene.path);
        }

        public static void Progress(string title, string info, float progress)
        {
            EditorUtility.DisplayProgressBar(title, info, progress);
        }

        public static GameObject Primitive(PrimitiveType type, Transform parent, string name, GrayMat mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshRenderer>().sharedMaterial = Mat(mat);
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
