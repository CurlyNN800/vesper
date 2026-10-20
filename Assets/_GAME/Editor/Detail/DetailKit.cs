using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Graybox;

namespace Vesper.Detail
{
    internal class ChunkedMeshes
    {
        private readonly SortedDictionary<int, DetailMesh> chunks = new SortedDictionary<int, DetailMesh>();
        private readonly float chunkLength;

        public ChunkedMeshes(float chunkLength)
        {
            this.chunkLength = chunkLength;
        }

        public DetailMesh At(float s, Vector3 origin)
        {
            var key = Mathf.FloorToInt(s / chunkLength);
            if (!chunks.TryGetValue(key, out var mesh))
            {
                mesh = new DetailMesh(origin);
                chunks[key] = mesh;
            }

            return mesh;
        }

        public int Emit(Transform parent, string prefix, bool castShadows)
        {
            var count = 0;
            foreach (var pair in chunks)
            {
                if (pair.Value.IsEmpty)
                    continue;
                DetailKit.Emit(parent, $"{prefix}_{pair.Key:00}", pair.Value, castShadows);
                count++;
            }

            return count;
        }
    }

    internal class Keepout
    {
        private readonly List<Vector4> zones = new List<Vector4>();

        public void Add(Vector3 position, float radius) => zones.Add(new Vector4(position.x, position.y, position.z, radius));

        public bool Blocked(Vector3 position, float radius)
        {
            foreach (var z in zones)
            {
                var dx = position.x - z.x;
                var dz = position.z - z.z;
                var r = radius + z.w;
                if (dx * dx + dz * dz < r * r)
                    return true;
            }

            return false;
        }
    }

    internal static class DetailKit
    {
        public static GameObject Emit(Transform parent, string name, DetailMesh mesh, bool castShadows)
        {
            var unityMesh = mesh.ToMesh(name, out var materials);
            return GrayboxKit.MeshObject(parent, name, mesh.Origin, unityMesh, materials, false, castShadows);
        }

        public static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        public static bool Chance(System.Random random, float p) => random.NextDouble() < p;

        public static Keepout MarkerKeepout(Scene scene, float radius)
        {
            var keepout = new Keepout();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.name.EndsWith("_Graybox"))
                    continue;

                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("Marker_"))
                        keepout.Add(t.position, radius);
                }
            }

            return keepout;
        }

        public static Transform FindGraybox(Scene scene, string rootName)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == rootName)
                    return root.transform;
            }

            return null;
        }

        public static bool RemoveRoot(Scene scene, string rootName)
        {
            var removed = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != rootName)
                    continue;
                Undo.DestroyObjectImmediate(root);
                removed = true;
            }

            return removed;
        }

        public static List<Vector3> Catenary(Vector3 a, Vector3 b, float sag, int segments)
        {
            var points = new List<Vector3>(segments + 1);
            for (var i = 0; i <= segments; i++)
            {
                var t = (float)i / segments;
                var p = Vector3.Lerp(a, b, t);
                p.y -= sag * 4f * t * (1f - t);
                points.Add(p);
            }

            return points;
        }

        public static void Collider(Transform parent, string name, Vector3 center, Quaternion rotation, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rotation);
            go.AddComponent<BoxCollider>().size = size;
        }
    }
}
