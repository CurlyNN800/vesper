using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vesper.Detail
{
    internal class DetailMesh
    {
        private static readonly Vector3[] FaceNormals =
        {
            Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back
        };

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly Dictionary<DetailMat, List<int>> triangles = new Dictionary<DetailMat, List<int>>();

        public Vector3 Origin { get; }
        public Color Tint { get; set; } = Color.white;
        public bool IsEmpty => vertices.Count == 0;
        public int VertexCount => vertices.Count;

        public DetailMesh(Vector3 origin)
        {
            Origin = origin;
        }

        private List<int> Tris(DetailMat mat)
        {
            if (!triangles.TryGetValue(mat, out var list))
            {
                list = new List<int>();
                triangles[mat] = list;
            }

            return list;
        }

        private int Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            vertices.Add(position - Origin);
            normals.Add(normal);
            uvs.Add(uv);
            colors.Add(Encode(Tint));
            return vertices.Count - 1;
        }

        public int Point(Vector3 position, Vector3 normal, Vector2 uv) => Vertex(position, normal, uv);

        public void Triangle(DetailMat mat, int a, int b, int c)
        {
            var list = Tris(mat);
            list.Add(a);
            list.Add(b);
            list.Add(c);
        }

        public void Face(DetailMat mat, int a, int b, int c, Vector3 normal) => AddTriangle(Tris(mat), a, b, c, normal);

        public void Box(DetailMat mat, Vector3 center, Quaternion rotation, Vector3 size, float uvScale = 1f)
        {
            var list = Tris(mat);
            foreach (var n in FaceNormals)
            {
                var u = new Vector3(n.y, n.z, n.x);
                var v = Vector3.Cross(n, u);
                var su = Mathf.Abs(Vector3.Dot(u, size));
                var sv = Mathf.Abs(Vector3.Dot(v, size));
                var normal = rotation * n;
                var c = Vector3.Scale(n * 0.5f, size);
                var hu = Vector3.Scale(u * 0.5f, size);
                var hv = Vector3.Scale(v * 0.5f, size);

                var i0 = Vertex(center + rotation * (c - hu - hv), normal, new Vector2(0f, 0f));
                var i1 = Vertex(center + rotation * (c - hu + hv), normal, new Vector2(0f, sv * uvScale));
                var i2 = Vertex(center + rotation * (c + hu + hv), normal, new Vector2(su * uvScale, sv * uvScale));
                var i3 = Vertex(center + rotation * (c + hu - hv), normal, new Vector2(su * uvScale, 0f));
                AddQuad(list, i0, i1, i2, i3, normal);
            }
        }

        public void BoxMinMax(DetailMat mat, Transform frame, Vector3 a, Vector3 b, float uvScale = 1f)
        {
            var min = Vector3.Min(a, b);
            var max = Vector3.Max(a, b);
            Box(mat, frame.TransformPoint((min + max) * 0.5f), frame.rotation, max - min, uvScale);
        }

        public void Quad(DetailMat mat, Vector3 center, Quaternion rotation, Vector2 size, Rect uvRect)
        {
            var list = Tris(mat);
            var normal = rotation * Vector3.back;
            var right = rotation * Vector3.right * (size.x * 0.5f);
            var up = rotation * Vector3.up * (size.y * 0.5f);
            var i0 = Vertex(center - right - up, normal, new Vector2(uvRect.xMin, uvRect.yMin));
            var i1 = Vertex(center - right + up, normal, new Vector2(uvRect.xMin, uvRect.yMax));
            var i2 = Vertex(center + right + up, normal, new Vector2(uvRect.xMax, uvRect.yMax));
            var i3 = Vertex(center + right - up, normal, new Vector2(uvRect.xMax, uvRect.yMin));
            AddQuad(list, i0, i1, i2, i3, normal);
        }

        public void Cylinder(DetailMat mat, Vector3 a, Vector3 b, float radiusA, float radiusB, int sides, bool caps = true, float uvScale = 1f)
        {
            var axis = b - a;
            var length = axis.magnitude;
            if (length < 1e-4f)
                return;

            var dir = axis / length;
            var rotation = Quaternion.FromToRotation(Vector3.up, dir);
            var list = Tris(mat);
            var slope = (radiusA - radiusB) / length;
            var start = vertices.Count;
            var circumference = Mathf.PI * (radiusA + radiusB);

            for (var i = 0; i <= sides; i++)
            {
                var angle = i * Mathf.PI * 2f / sides;
                var radial = rotation * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var normal = (radial + dir * slope).normalized;
                var u = (float)i / sides * circumference * uvScale;
                Vertex(a + radial * radiusA, normal, new Vector2(u, 0f));
                Vertex(b + radial * radiusB, normal, new Vector2(u, length * uvScale));
            }

            for (var i = 0; i < sides; i++)
            {
                var p0 = start + i * 2;
                var p1 = p0 + 1;
                var p2 = p0 + 2;
                var p3 = p0 + 3;
                Oriented(list, p0, p1, p3);
                Oriented(list, p0, p3, p2);
            }

            if (!caps)
                return;

            Cap(list, a, rotation, radiusA, sides, -dir, uvScale);
            if (radiusB > 0.001f)
                Cap(list, b, rotation, radiusB, sides, dir, uvScale);
        }

        private void Cap(List<int> list, Vector3 center, Quaternion rotation, float radius, int sides, Vector3 normal, float uvScale)
        {
            var c = Vertex(center, normal, new Vector2(0.5f, 0.5f));
            var ring = vertices.Count;
            for (var i = 0; i < sides; i++)
            {
                var angle = i * Mathf.PI * 2f / sides;
                var local = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vertex(center + rotation * local * radius, normal, new Vector2(local.x, local.z) * radius * uvScale);
            }

            for (var i = 0; i < sides; i++)
            {
                var p0 = ring + i;
                var p1 = ring + (i + 1) % sides;
                AddTriangle(list, c, p0, p1, normal);
            }
        }

        public void Tube(DetailMat mat, IReadOnlyList<Vector3> points, float radius, int sides, float uvScale = 1f)
        {
            if (points.Count < 2)
                return;

            var list = Tris(mat);
            var start = vertices.Count;
            var reference = Mathf.Abs(Vector3.Dot((points[1] - points[0]).normalized, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
            var distance = 0f;
            var circumference = Mathf.PI * 2f * radius;

            for (var p = 0; p < points.Count; p++)
            {
                var prev = points[Mathf.Max(0, p - 1)];
                var next = points[Mathf.Min(points.Count - 1, p + 1)];
                var tangent = (next - prev).normalized;
                var side = Vector3.Cross(tangent, reference).normalized;
                var up = Vector3.Cross(side, tangent);
                reference = up;
                if (p > 0)
                    distance += (points[p] - points[p - 1]).magnitude;

                for (var i = 0; i <= sides; i++)
                {
                    var angle = i * Mathf.PI * 2f / sides;
                    var radial = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    Vertex(points[p] + radial * radius, radial, new Vector2((float)i / sides * circumference * uvScale, distance * uvScale));
                }
            }

            var ringSize = sides + 1;
            for (var p = 0; p < points.Count - 1; p++)
            {
                for (var i = 0; i < sides; i++)
                {
                    var a = start + p * ringSize + i;
                    var b = a + 1;
                    var c = a + ringSize;
                    var d = c + 1;
                    Oriented(list, a, c, d);
                    Oriented(list, a, d, b);
                }
            }
        }

        public void Blob(DetailMat mat, Vector3 center, Quaternion rotation, Vector3 radii, int seed, float roughness, int rings = 5, int segments = 8,
            bool flatBottom = true)
        {
            var list = Tris(mat);
            var start = vertices.Count;
            for (var r = 0; r <= rings; r++)
            {
                var phi = Mathf.PI * r / rings;
                for (var s = 0; s <= segments; s++)
                {
                    var theta = Mathf.PI * 2f * (s % segments) / segments;
                    var dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    var jitter = 1f + (Hash(seed, r, s % segments) - 0.5f) * 2f * roughness;
                    if (r == 0 || r == rings)
                        jitter = 1f + (Hash(seed, r, 0) - 0.5f) * roughness;
                    var local = Vector3.Scale(dir * jitter, radii);
                    if (flatBottom && local.y < -radii.y * 0.35f)
                        local.y = -radii.y * 0.35f;
                    var normal = rotation * new Vector3(dir.x / radii.x, dir.y / radii.y, dir.z / radii.z).normalized;
                    Vertex(center + rotation * local, normal, new Vector2((float)s / segments * radii.x * 4f, (float)r / rings * radii.y * 3f));
                }
            }

            var row = segments + 1;
            for (var r = 0; r < rings; r++)
            {
                for (var s = 0; s < segments; s++)
                {
                    var a = start + r * row + s;
                    var b = a + 1;
                    var c = a + row;
                    var d = c + 1;
                    Oriented(list, a, b, d);
                    Oriented(list, a, d, c);
                }
            }
        }

        public void Disc(DetailMat mat, Vector3 center, float radiusX, float radiusZ, float yaw, int seed, int sides = 10)
        {
            var list = Tris(mat);
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var c = Vertex(center, Vector3.up, Vector2.zero);
            var ring = vertices.Count;
            for (var i = 0; i < sides; i++)
            {
                var angle = i * Mathf.PI * 2f / sides;
                var k = 0.75f + Hash(seed, i, 7) * 0.4f;
                var local = new Vector3(Mathf.Cos(angle) * radiusX * k, 0f, Mathf.Sin(angle) * radiusZ * k);
                Vertex(center + rotation * local, Vector3.up, new Vector2(local.x, local.z));
            }

            for (var i = 0; i < sides; i++)
                AddTriangle(list, c, ring + i, ring + (i + 1) % sides, Vector3.up);
        }

        public void Card(DetailMat mat, Vector3 a, Vector3 b, Vector3 c, Vector3 facing, float uvScale = 0.5f, float upBias = 0.35f)
        {
            var list = Tris(mat);
            foreach (var side in new[] { 1f, -1f })
            {
                var normal = (facing * (0.8f * side) + Vector3.up * upBias).normalized;
                var ia = Vertex(a, normal, new Vector2(a.x + a.z, a.y) * uvScale);
                var ib = Vertex(b, normal, new Vector2(b.x + b.z, b.y) * uvScale);
                var ic = Vertex(c, normal, new Vector2(c.x + c.z, c.y) * uvScale);
                AddTriangle(list, ia, ib, ic, facing * side);
            }
        }

        public void Append(DetailMesh other)
        {
            var offset = vertices.Count;
            var shift = other.Origin - Origin;
            for (var i = 0; i < other.vertices.Count; i++)
            {
                vertices.Add(other.vertices[i] + shift);
                normals.Add(other.normals[i]);
                uvs.Add(other.uvs[i]);
                colors.Add(other.colors[i]);
            }

            foreach (var pair in other.triangles)
            {
                var list = Tris(pair.Key);
                foreach (var index in pair.Value)
                    list.Add(index + offset);
            }
        }

        public Mesh ToMesh(string name, out Material[] materials)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);

            var keys = new List<DetailMat>();
            foreach (var pair in triangles)
            {
                if (pair.Value.Count > 0)
                    keys.Add(pair.Key);
            }

            keys.Sort();
            mesh.subMeshCount = keys.Count;
            materials = new Material[keys.Count];
            for (var i = 0; i < keys.Count; i++)
            {
                mesh.SetTriangles(triangles[keys[i]], i);
                materials[i] = DetailMaterials.Get(keys[i]);
            }

            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void AddQuad(List<int> list, int a, int b, int c, int d, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), normal) < 0f)
                (b, d) = (d, b);
            list.Add(a);
            list.Add(b);
            list.Add(c);
            list.Add(a);
            list.Add(c);
            list.Add(d);
        }

        private void Oriented(List<int> list, int a, int b, int c)
        {
            AddTriangle(list, a, b, c, normals[a] + normals[b] + normals[c]);
        }

        private void AddTriangle(List<int> list, int a, int b, int c, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), normal) < 0f)
                (b, c) = (c, b);
            list.Add(a);
            list.Add(b);
            list.Add(c);
        }

        private static Color32 Encode(Color tint) => new Color32(
            (byte)Mathf.RoundToInt(Mathf.Clamp01(tint.r * 0.5f) * 255f),
            (byte)Mathf.RoundToInt(Mathf.Clamp01(tint.g * 0.5f) * 255f),
            (byte)Mathf.RoundToInt(Mathf.Clamp01(tint.b * 0.5f) * 255f),
            (byte)Mathf.RoundToInt(Mathf.Clamp01(tint.a) * 255f));

        public static float Hash(int seed, int x, int y)
        {
            unchecked
            {
                var h = seed * 374761393 + x * 668265263 + y * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777215f;
            }
        }
    }
}
